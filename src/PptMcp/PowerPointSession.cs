using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using PptMcp.Com;

namespace PptMcp;

/// <summary>
/// 所有 PowerPoint 访问的唯一入口：把工作排到 STA 线程执行，统一超时、异常转换和 COM 引用释放。
/// </summary>
public sealed class PowerPointSession : IDisposable
{
    private static readonly TimeSpan CallTimeout = TimeSpan.FromSeconds(60);

    // 退出时关掉自己启动的 PowerPoint 最多等这么久，卡住就算了
    private static readonly TimeSpan QuitTimeout = TimeSpan.FromSeconds(5);

    // 调用进行中多久检查一次对话框；新出现的对话框停留多久算是被本次调用卡住
    private static readonly TimeSpan DialogPoll = TimeSpan.FromMilliseconds(500);
    private static readonly TimeSpan DialogGrace = TimeSpan.FromSeconds(2);

    private const int RpcECallRejected = unchecked((int)0x80010001);
    private const int RpcEServerUnavailable = unchecked((int)0x800706BA);

    private readonly StaThread _sta = new("PowerPoint-STA");
    private readonly LaunchedPowerPoint _launched = new();

    // 当前演示文稿的 FullName。只在 STA 线程上读写，无需加锁。
    private string? _current;

    public static bool IsPowerPointRunning() => LaunchedPowerPoint.IsRunning();

    public async Task<T> RunAsync<T>(Func<Application, T> work, CancellationToken cancellationToken = default)
    {
        // PowerPoint 开着模态对话框时调用会一直挂起，直接说明原因
        if (ModalDialogs.Blocking() is { } open)
        {
            throw new McpException($"PowerPoint is showing a dialog{(open.Title.Length > 0 ? $" ('{open.Title}')" : "")}. Ask the user to close it, then retry.");
        }

        // 轮到本次调用、真正开始执行时记下当时已有的窗口；排队期间出现的对话框与本次调用无关
        var started = new TaskCompletionSource<HashSet<nint>>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var abandon = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var task = _sta.InvokeAsync(() =>
        {
            started.TrySetResult(ModalDialogs.Snapshot());
            var launching = !IsPowerPointRunning();
            try
            {
                return Execute(work);
            }
            finally
            {
                if (launching)
                {
                    _launched.Remember();
                }
            }
        }, abandon.Token);

        try
        {
            return await Watch(task, started.Task, cancellationToken);
        }
        catch (TimeoutException)
        {
            abandon.Cancel();
            throw new McpException(
                $"PowerPoint did not respond within {CallTimeout.TotalSeconds:0}s. Ask the user to check PowerPoint for an open dialog or a busy add-in; " +
                "the operation may still complete afterwards.");
        }
        catch (OperationCanceledException)
        {
            abandon.Cancel();
            throw;
        }
    }

    /// <summary>解析目标演示文稿后执行。</summary>
    public Task<T> RunAsync<T>(string? presentation, Func<Presentation, T> work, CancellationToken cancellationToken = default) =>
        RunAsync(app =>
        {
            var target = Resolve(app, presentation);
            var result = work(target);

            // FullName 可能在调用中变化（另存为；未保存的文稿加标题后会被自动按标题改名），
            // 所以每次结束都刷新。文稿已被关闭时读取会失败，当前文稿随之清空。
            _current = Ppt.Try(() => target.FullName);
            return result;
        }, cancellationToken);

    public void SetCurrent(Presentation presentation) => _current = presentation.FullName;

    public bool IsCurrent(Presentation presentation) =>
        string.Equals(presentation.FullName, _current, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// 优先级：显式指定 → 当前演示文稿 → 唯一打开的 → PowerPoint 活动窗口。
    /// </summary>
    public Presentation Resolve(Application app, string? presentation)
    {
        var presentations = app.Presentations;

        if (!string.IsNullOrWhiteSpace(presentation))
        {
            if (int.TryParse(presentation, out var index) && index >= 1 && index <= presentations.Count)
            {
                return Select(presentations[index]);
            }

            foreach (Presentation p in presentations)
            {
                if (Matches(p, presentation))
                {
                    return Select(p);
                }
            }

            throw new McpException($"Presentation '{presentation}' is not open. Open presentations: {ListNames(presentations)}");
        }

        if (_current != null)
        {
            foreach (Presentation p in presentations)
            {
                if (IsCurrent(p))
                {
                    return p;
                }
            }
        }

        if (presentations.Count == 0)
        {
            throw new McpException("No presentation is open. Call open_presentation or create_presentation first.");
        }

        if (presentations.Count == 1)
        {
            return Select(presentations[1]);
        }

        try
        {
            return Select(app.ActivePresentation);
        }
        catch (COMException)
        {
            throw new McpException(
                $"Several presentations are open; pass `presentation` (name, path or index). Open presentations: {ListNames(presentations)}");
        }
    }

    private Presentation Select(Presentation presentation)
    {
        SetCurrent(presentation);
        return presentation;
    }

    private static bool Matches(Presentation p, string query) =>
        string.Equals(p.FullName, query, StringComparison.OrdinalIgnoreCase) ||
        string.Equals(p.FullName, NormalizedPath(query), StringComparison.OrdinalIgnoreCase) ||
        string.Equals(p.Name, query, StringComparison.OrdinalIgnoreCase) ||
        string.Equals(Path.GetFileNameWithoutExtension(p.Name), query, StringComparison.OrdinalIgnoreCase);

    // 模型常写 E:/deck/a.pptx，PowerPoint 的 FullName 是 E:\deck\a.pptx：带分隔符的查询按完整路径规范后再比
    private static string? NormalizedPath(string query)
    {
        if (query.IndexOfAny(['/', '\\']) < 0)
        {
            return null;
        }

        try
        {
            return Path.GetFullPath(query);
        }
        catch (Exception e) when (e is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return null;
        }
    }

    private static string ListNames(Presentations presentations)
    {
        var names = new List<string>();
        foreach (Presentation p in presentations)
        {
            names.Add(p.Name);
        }

        return names.Count == 0 ? "(none)" : string.Join(", ", names);
    }

    /// <summary>
    /// 等调用完成，期间每 0.5 秒检查一次对话框和总时长。执行中出现、停留超过一小段时间的对话框会让本次调用一直等下去：
    /// 它可能是这次操作引发的（PowerPoint 报错），也可能是用户或加载项同时打开的，分不清归属，所以不替用户关，直接告诉调用方，免得空等到超时。
    /// </summary>
    private static async Task<T> Watch<T>(Task<T> task, Task<HashSet<nint>> started, CancellationToken cancellationToken)
    {
        var elapsed = Stopwatch.StartNew();
        var firstSeen = new Dictionary<nint, TimeSpan>();
        while (await Task.WhenAny(task, Task.Delay(DialogPoll, cancellationToken)) != task)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (started.IsCompleted)
            {
                foreach (var dialog in ModalDialogs.NewSince(started.Result))
                {
                    firstSeen.TryAdd(dialog.Handle, elapsed.Elapsed);
                    if (elapsed.Elapsed - firstSeen[dialog.Handle] >= DialogGrace)
                    {
                        throw new McpException(
                            $"PowerPoint is showing a dialog{(dialog.Title.Length > 0 ? $" ('{dialog.Title}')" : "")} and this call is waiting on it. " +
                            "It may come from this operation (an error PowerPoint reports) or from the user. Ask the user to look at PowerPoint and close it; " +
                            "the operation then finishes or fails on its own, so check the result afterwards.");
                    }
                }
            }

            if (elapsed.Elapsed > CallTimeout)
            {
                throw new TimeoutException();
            }
        }

        return await task;
    }

    /// <summary>在 STA 线程上执行一次调用：异常转成给模型看的说明，结果附上调用中记下的提示，结束时释放 COM 引用。</summary>
    private static T Execute<T>(Func<Application, T> work)
    {
        CallNotes.Begin();
        try
        {
            return CallNotes.AppendTo(Invoke(work));
        }
        catch (McpException)
        {
            throw;
        }
        catch (COMException ex)
        {
            throw new McpException(DescribeComError(ex), ex);
        }
        catch (Exception ex)
        {
            throw new McpException($"{ex.GetType().Name}: {ex.Message}", ex);
        }
        finally
        {
            ReleaseComObjects();
        }
    }

    // 单独一个不内联的方法：返回后本次调用的 RCW 都不再被栈引用，随后的 GC 才能真正释放它们。
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static T Invoke<T>(Func<Application, T> work) => work(new Application());

    internal static string DescribeComError(COMException ex) => ex.HResult switch
    {
        RpcECallRejected => "PowerPoint is busy (the user may be editing text or a menu is open). Retry in a moment.",
        RpcEServerUnavailable =>
            "PowerPoint (or the background Excel that holds chart data) stopped responding during the call. Retry; PowerPoint restarts if needed.",
        _ => $"PowerPoint error 0x{ex.HResult:X8}: {ex.Message}",
    };

    // 不缓存 Application：每次调用都重新获取，结束后释放全部 COM 引用，
    // 这样用户关闭 PowerPoint 时不会因为我们持有引用而残留后台进程。
    private static void ReleaseComObjects()
    {
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        GC.WaitForPendingFinalizers();
    }

    public void Dispose()
    {
        var quit = _sta.InvokeAsync(() =>
        {
            _launched.QuitIfIdle();
            return true;
        });
        Task.WaitAny([quit], QuitTimeout);
        _sta.Dispose();
    }
}
