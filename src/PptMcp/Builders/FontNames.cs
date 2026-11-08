using System.Runtime.InteropServices;
using System.Text;

namespace PptMcp.Builders;

/// <summary>
/// 字体的规范名：同一款字体常有英文名和本地化名两个名字（DengXian / 等线、Microsoft YaHei / 微软雅黑），
/// 主题里写的和文件里记录的可能不是同一个。本机装了这款字体时，用 GDI 换成系统使用的名字；没装时原样返回。
/// </summary>
internal static class FontNames
{
    private const byte DefaultCharset = 1;

    public static string Canonical(string name)
    {
        if (name.Length is 0 or > 31 || !Installed(name))
        {
            return name;
        }

        var dc = CreateCompatibleDC(0);
        var font = CreateFontW(-20, 0, 0, 0, 400, 0, 0, 0, DefaultCharset, 0, 0, 0, 0, name);
        try
        {
            var old = SelectObject(dc, font);
            var face = new StringBuilder(64);
            GetTextFaceW(dc, face.Capacity, face);
            SelectObject(dc, old);
            return face.Length > 0 ? face.ToString() : name;
        }
        finally
        {
            DeleteObject(font);
            DeleteDC(dc);
        }
    }

    // 没装的字体 GDI 会悄悄换成宋体之类的替身，所以先确认这个名字（英文或本地化名都行）真的能枚举到
    private static bool Installed(string name)
    {
        var dc = CreateCompatibleDC(0);
        try
        {
            var found = false;
            var query = new LogFont { Charset = DefaultCharset, FaceName = name };
            EnumFontFamiliesExW(dc, query, (_, _, _, _) => { found = true; return 0; }, 0, 0);
            return found;
        }
        finally
        {
            DeleteDC(dc);
        }
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private sealed class LogFont
    {
        public int Height, Width, Escapement, Orientation, Weight;
        public byte Italic, Underline, StrikeOut, Charset, OutPrecision, ClipPrecision, Quality, PitchAndFamily;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
        public string FaceName = "";
    }

    private delegate int EnumFontProc(nint logFont, nint metrics, uint fontType, nint param);

    [DllImport("gdi32.dll", CharSet = CharSet.Unicode)]
    private static extern int EnumFontFamiliesExW(nint dc, LogFont logFont, EnumFontProc proc, nint param, uint flags);

    [DllImport("gdi32.dll", CharSet = CharSet.Unicode)]
    private static extern nint CreateFontW(int height, int width, int escapement, int orientation, int weight, uint italic, uint underline,
        uint strikeOut, uint charSet, uint outPrecision, uint clipPrecision, uint quality, uint pitchAndFamily, string face);

    [DllImport("gdi32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetTextFaceW(nint dc, int count, StringBuilder face);

    [DllImport("gdi32.dll")]
    private static extern nint CreateCompatibleDC(nint dc);

    [DllImport("gdi32.dll")]
    private static extern nint SelectObject(nint dc, nint obj);

    [DllImport("gdi32.dll")]
    private static extern bool DeleteObject(nint obj);

    [DllImport("gdi32.dll")]
    private static extern bool DeleteDC(nint dc);
}
