using System.Collections.Concurrent;

namespace PptMcp.Com;

/// <summary>
/// 专用 STA 线程。PowerPoint 的 COM 对象只能在创建它的单线程套间里使用，
/// 所以所有 COM 调用都排队到这一个线程上串行执行。空闲时处理延后释放的 COM 引用。
/// </summary>
internal sealed class StaThread : IDisposable
{
    private static readonly TimeSpan IdlePoll = TimeSpan.FromMilliseconds(500);

    private readonly BlockingCollection<Action> _queue = new();
    private readonly Thread _thread;

    public StaThread(string name)
    {
        _thread = new Thread(Run) { IsBackground = true, Name = name };
        _thread.SetApartmentState(ApartmentState.STA);
        _thread.Start();
    }

    /// <summary>
    /// 排队执行。轮到它时调用方已经放弃（超时或取消）就不再执行：否则 PowerPoint 卡在对话框上时排起的工作，
    /// 会在对话框关掉之后突然全部执行。
    /// </summary>
    public Task<T> InvokeAsync<T>(Func<T> func, CancellationToken cancellationToken = default)
    {
        var tcs = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
        _queue.Add(() =>
        {
            if (cancellationToken.IsCancellationRequested)
            {
                tcs.SetCanceled(cancellationToken);
                return;
            }

            try
            {
                tcs.SetResult(func());
            }
            catch (Exception ex)
            {
                tcs.SetException(ex);
            }
        });
        return tcs.Task;
    }

    private void Run()
    {
        OleMessageFilter.Register();
        try
        {
            while (!_queue.IsCompleted)
            {
                // 连续有任务时队列不会空闲，所以每个任务结束后也检查一次到期的引用
                if (_queue.TryTake(out var action, IdlePoll))
                {
                    action();
                }

                DeferredRelease.ReleaseDue();
            }
        }
        finally
        {
            DeferredRelease.ReleaseDue(all: true);
            OleMessageFilter.Revoke();
        }
    }

    // 等线程处理完排队的工作和延后释放的引用，否则进程退出后 Excel 要等 COM 回收超时才会退出
    public void Dispose()
    {
        _queue.CompleteAdding();
        _thread.Join(TimeSpan.FromSeconds(10));
    }
}
