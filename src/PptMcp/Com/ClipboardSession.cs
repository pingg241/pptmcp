using System.Runtime.InteropServices;
using static PptMcp.Com.ClipboardNative;

namespace PptMcp.Com;

/// <summary>
/// 一次剪贴板打开。用一个临时的纯消息窗口作所有者：只有用有效窗口打开，别的程序才打不开剪贴板
/// （实测用空所有者打开时，别的进程照样能打开，之后我们的清空会失败），比较序号再恢复才真正不被插队。
/// 窗口关闭剪贴板后立即销毁，不跨 COM 调用存在：STA 线程没有消息循环，常驻的所有者窗口会让别的程序清空剪贴板时等它回消息。
/// 别的程序正占着剪贴板时重试约 1 秒。
/// </summary>
internal sealed class ClipboardSession : IDisposable
{
    private const nint MessageOnly = -3;
    private readonly nint _window;

    private ClipboardSession(nint window) => _window = window;

    /// <summary>剪贴板内容每变一次加一；用来判断这期间有没有别的程序放了新内容。</summary>
    public static uint SequenceNumber => GetClipboardSequenceNumber();

    public static ClipboardSession Open()
    {
        var window = CreateWindowEx(0, "STATIC", null, 0, 0, 0, 0, 0, MessageOnly, 0, 0, 0);
        if (window == 0)
        {
            throw new McpException($"Could not create a clipboard owner window (error {Marshal.GetLastWin32Error()}).");
        }

        for (var attempt = 0; attempt < 50; attempt++)
        {
            if (OpenClipboard(window))
            {
                return new ClipboardSession(window);
            }

            Thread.Sleep(20);
        }

        DestroyWindow(window);
        throw new McpException("The clipboard is in use by another program. Retry in a moment.");
    }

    public void Dispose()
    {
        CloseClipboard();
        DestroyWindow(_window);
    }
}
