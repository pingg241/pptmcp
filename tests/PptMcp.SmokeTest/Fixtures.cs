using System.Diagnostics;
using System.Runtime.InteropServices;

/// <summary>测试环境：仓库位置、测试素材、Excel 进程数、PowerPoint 是否在运行和用户剪贴板上的文字（只读）。</summary>
internal static class Fixtures
{
    public static int ExcelProcessCount() => Process.GetProcessesByName("EXCEL").Length;

    public static bool PowerPointRunning() => Process.GetProcessesByName("POWERPNT").Length > 0;

    // 剪贴板上的文字；没有文字时为 null。只读，不动用户的剪贴板
    public static string? ClipboardText()
    {
        const uint CfUnicodeText = 13;
        for (var i = 0; !OpenClipboard(0); i++)
        {
            if (i == 50)
            {
                throw new InvalidOperationException("The clipboard is held by another program.");
            }

            Thread.Sleep(20);
        }

        try
        {
            var handle = GetClipboardData(CfUnicodeText);
            if (handle == 0)
            {
                return null;
            }

            var text = Marshal.PtrToStringUni(GlobalLock(handle));
            GlobalUnlock(handle);
            return text;
        }
        finally
        {
            CloseClipboard();
        }
    }

    [DllImport("user32.dll")]
    private static extern bool OpenClipboard(nint owner);

    [DllImport("user32.dll")]
    private static extern bool CloseClipboard();

    [DllImport("user32.dll")]
    private static extern nint GetClipboardData(uint format);

    [DllImport("kernel32.dll")]
    private static extern nint GlobalLock(nint handle);

    [DllImport("kernel32.dll")]
    private static extern bool GlobalUnlock(nint handle);

    // 生成一秒 440Hz 正弦波 WAV，作为 add_media 的测试素材
    public static void WriteTone(string path)
    {
        const int sampleRate = 8000;
        var samples = Enumerable.Range(0, sampleRate).Select(i => (short)(Math.Sin(2 * Math.PI * 440 * i / sampleRate) * 8000)).ToArray();
        using var writer = new BinaryWriter(File.Create(path));
        writer.Write("RIFF"u8);
        writer.Write(36 + samples.Length * 2);
        writer.Write("WAVEfmt "u8);
        writer.Write(16);
        writer.Write((short)1);
        writer.Write((short)1);
        writer.Write(sampleRate);
        writer.Write(sampleRate * 2);
        writer.Write((short)2);
        writer.Write((short)16);
        writer.Write("data"u8);
        writer.Write(samples.Length * 2);
        foreach (var sample in samples)
        {
            writer.Write(sample);
        }
    }

    public static string FindRepoRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir != null; dir = dir.Parent)
        {
            if (File.Exists(Path.Combine(dir.FullName, "PptMcp.sln")))
            {
                return dir.FullName;
            }
        }

        throw new InvalidOperationException("PptMcp.sln not found above " + AppContext.BaseDirectory);
    }
}
