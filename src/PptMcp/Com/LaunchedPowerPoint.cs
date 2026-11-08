using System.Diagnostics;
using System.Runtime.InteropServices;

namespace PptMcp.Com;

/// <summary>
/// 记住本服务自己拉起的 PowerPoint：获取 Application 之前没有 PowerPoint 在运行，之后出现的那个进程就是我们启动的。
/// 服务退出时，如果还是这个进程、没有对话框、也没有打开的文稿，就让它正常退出，不在后台留一个空的 PowerPoint。
/// 用户自己打开的 PowerPoint、还开着文稿的 PowerPoint 从来不动。只在 STA 线程上使用。
/// </summary>
internal sealed class LaunchedPowerPoint
{
    private (int Id, DateTime Start)? _process;

    public static bool IsRunning() => Process.GetProcessesByName("POWERPNT").Length > 0;

    /// <summary>这次调用拉起了 PowerPoint：记下现在唯一的那个进程。</summary>
    public void Remember()
    {
        var running = Process.GetProcessesByName("POWERPNT");
        _process = running.Length == 1 && StartTime(running[0]) is { } start ? (running[0].Id, start) : null;
    }

    public void QuitIfIdle()
    {
        if (_process is not { } launched || !StillRunning(launched.Id, launched.Start) || ModalDialogs.Blocking() != null)
        {
            return;
        }

        try
        {
            var app = new Application();
            if (app.Presentations.Count == 0)
            {
                app.Quit();
            }

            Marshal.FinalReleaseComObject(app);
        }
        catch (COMException)
        {
            // PowerPoint 已经在退出或无响应：交给它自己
        }
    }

    // 进程号会被复用，所以连同启动时间一起比
    private static bool StillRunning(int id, DateTime start)
    {
        try
        {
            using var process = Process.GetProcessById(id);
            return process.ProcessName.Equals("POWERPNT", StringComparison.OrdinalIgnoreCase) && StartTime(process) == start;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    // 进程恰好退出时读不到启动时间
    private static DateTime? StartTime(Process process)
    {
        try
        {
            return process.StartTime;
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            return null;
        }
    }
}
