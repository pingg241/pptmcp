using System.Runtime.InteropServices;
using System.Text;
using static PptMcp.Com.ClipboardNative;

namespace PptMcp.Com;

/// <summary>
/// 剪贴板上的一组内容（每种格式一份数据）：读出用户剪贴板上所有能备份的格式，或写入我们自己的数据。
/// 写入时带上"不进剪贴板历史、不同步到云、监视程序忽略"三个标记。读写都要在打开的 <see cref="ClipboardSession"/> 里进行。
/// </summary>
internal sealed class ClipboardContents
{
    private const uint CfBitmap = 2;
    private const uint CfMetafilePict = 3;
    private const uint CfPalette = 9;
    private const uint CfEnhMetafile = 14;
    private const uint CfOwnerDisplay = 0x80;
    private const uint GmemMoveable = 0x0002;

    // 单个格式和全部内容的备份上限：超出的格式不备份（例如 Excel 复制了几十万个单元格时的某些格式）
    private const long MaxFormatBytes = 64L << 20;
    private const long MaxTotalBytes = 256L << 20;

    private static readonly string[] Exclusions =
        ["ExcludeClipboardContentFromMonitorProcessing", "CanIncludeInClipboardHistory", "CanUploadToCloudClipboard"];

    private readonly List<(uint Format, byte[] Data)> _items;

    private ClipboardContents(List<(uint Format, byte[] Data)> items) => _items = items;

    /// <summary>一份数据，格式按名称注册（如 "Art::GVML ClipFormat"）。</summary>
    public static ClipboardContents Of(string format, byte[] data) => new([(RegisterClipboardFormat(format), data)]);

    /// <summary>读出剪贴板上现有的内容。由别的格式合成、只在原所有者那里有效、或者太大的格式不读。</summary>
    public static ClipboardContents Read()
    {
        var items = new List<(uint, byte[])>();
        long total = 0;
        for (uint format = 0; (format = EnumClipboardFormats(format)) != 0;)
        {
            if (IsSynthesizedFromOthers(format))
            {
                continue;
            }

            var handle = GetClipboardData(format);
            var data = handle == 0 ? null : format == CfEnhMetafile ? EmfBytes(handle) : GlobalBytes(handle);
            if (data == null || IsPrivateHandle(format, data) || (total += data.Length) > MaxTotalBytes)
            {
                continue;
            }

            items.Add((format, data));
        }

        return new ClipboardContents(items);
    }

    /// <summary>清空剪贴板后写入这组内容。</summary>
    public void Write()
    {
        if (!EmptyClipboard())
        {
            throw new McpException($"Could not clear the clipboard (error {Marshal.GetLastWin32Error()}).");
        }

        if (_items.Count == 0)
        {
            return;
        }

        foreach (var (format, data) in _items)
        {
            Set(format, data);
        }

        foreach (var name in Exclusions)
        {
            Set(RegisterClipboardFormat(name), [0, 0, 0, 0]);
        }
    }

    private static void Set(uint format, byte[] data)
    {
        if (format == CfEnhMetafile)
        {
            var emf = SetEnhMetaFileBits((uint)data.Length, data);
            if (emf == 0)
            {
                throw new McpException("Could not put a picture on the clipboard.");
            }

            if (SetClipboardData(format, emf) == 0)
            {
                DeleteEnhMetaFile(emf);
                throw new McpException($"Could not write the clipboard (error {Marshal.GetLastWin32Error()}).");
            }

            return;
        }

        var memory = GlobalAlloc(GmemMoveable, (nuint)Math.Max(data.Length, 1));
        if (memory == 0)
        {
            throw new McpException("Out of memory while writing the clipboard.");
        }

        Marshal.Copy(data, 0, GlobalLock(memory), data.Length);
        GlobalUnlock(memory);
        if (SetClipboardData(format, memory) == 0)
        {
            GlobalFree(memory);
            throw new McpException($"Could not write the clipboard (error {Marshal.GetLastWin32Error()}).");
        }
    }

    // GDI 句柄类格式由系统从 DIB / EMF 合成，备份 DIB 和 EMF 就够了；私有和 GDI 区间的格式不是全局内存
    private static bool IsSynthesizedFromOthers(uint format) =>
        format is CfBitmap or CfMetafilePict or CfPalette or (>= CfOwnerDisplay and <= 0x8E) or (>= 0x200 and <= 0x3FF);

    /// <summary>
    /// 只在原来的剪贴板所有者那里有效的内部格式：OLE 的私有数据，以及 PowerPoint 等程序放的几个字节的内部句柄
    /// （"PowerPoint 12.0 Internal Shapes" 等）。恢复它们没有意义，还可能让读取方拿到无效指针。
    /// 资源管理器"剪切"文件时的 Preferred DropEffect 也只有 4 字节，必须保留。
    /// </summary>
    private static bool IsPrivateHandle(uint format, byte[] data)
    {
        if (format < 0xC000)
        {
            return false;
        }

        var name = FormatName(format);
        return name is "Ole Private Data" or "DataObject" || (data.Length <= 16 && !name.Contains("DropEffect", StringComparison.Ordinal));
    }

    private static string FormatName(uint format)
    {
        var name = new StringBuilder(256);
        return GetClipboardFormatName(format, name, name.Capacity) > 0 ? name.ToString() : "";
    }

    private static byte[]? GlobalBytes(nint handle)
    {
        var size = (long)GlobalSize(handle);
        var pointer = size is > 0 and <= MaxFormatBytes ? GlobalLock(handle) : 0;
        if (pointer == 0)
        {
            return null;
        }

        try
        {
            var data = new byte[size];
            Marshal.Copy(pointer, data, 0, data.Length);
            return data;
        }
        finally
        {
            GlobalUnlock(handle);
        }
    }

    private static byte[]? EmfBytes(nint emf)
    {
        var size = GetEnhMetaFileBits(emf, 0, null);
        if (size == 0 || size > MaxFormatBytes)
        {
            return null;
        }

        var data = new byte[size];
        return GetEnhMetaFileBits(emf, size, data) == size ? data : null;
    }
}
