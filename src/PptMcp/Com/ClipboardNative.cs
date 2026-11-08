using System.Runtime.InteropServices;
using System.Text;

namespace PptMcp.Com;

/// <summary>剪贴板、全局内存和增强图元文件的 Win32 函数。</summary>
internal static class ClipboardNative
{
    [DllImport("user32.dll", SetLastError = true)]
    public static extern bool OpenClipboard(nint owner);

    [DllImport("user32.dll")]
    public static extern bool CloseClipboard();

    [DllImport("user32.dll", SetLastError = true)]
    public static extern bool EmptyClipboard();

    [DllImport("user32.dll")]
    public static extern uint GetClipboardSequenceNumber();

    [DllImport("user32.dll")]
    public static extern uint EnumClipboardFormats(uint format);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern int GetClipboardFormatName(uint format, StringBuilder name, int maxCount);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern uint RegisterClipboardFormat(string name);

    [DllImport("user32.dll")]
    public static extern nint GetClipboardData(uint format);

    [DllImport("user32.dll", SetLastError = true)]
    public static extern nint SetClipboardData(uint format, nint data);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    public static extern nint CreateWindowEx(uint exStyle, string className, string? windowName, uint style,
        int x, int y, int width, int height, nint parent, nint menu, nint instance, nint parameter);

    [DllImport("user32.dll")]
    public static extern bool DestroyWindow(nint window);

    [DllImport("kernel32.dll")]
    public static extern nint GlobalAlloc(uint flags, nuint bytes);

    [DllImport("kernel32.dll")]
    public static extern nint GlobalFree(nint memory);

    [DllImport("kernel32.dll")]
    public static extern nint GlobalLock(nint memory);

    [DllImport("kernel32.dll")]
    public static extern bool GlobalUnlock(nint memory);

    [DllImport("kernel32.dll")]
    public static extern nuint GlobalSize(nint memory);

    [DllImport("gdi32.dll")]
    public static extern uint GetEnhMetaFileBits(nint emf, uint size, byte[]? data);

    [DllImport("gdi32.dll")]
    public static extern nint SetEnhMetaFileBits(uint size, byte[] data);

    [DllImport("gdi32.dll")]
    public static extern bool DeleteEnhMetaFile(nint emf);
}
