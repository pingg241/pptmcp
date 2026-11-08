using CoreColorFormat = Microsoft.Office.Core.ColorFormat;
using MsoThemeColorIndex = Microsoft.Office.Core.MsoThemeColorIndex;

namespace PptMcp;

/// <summary>
/// 颜色参数：#RRGGBB，或主题色名 dark1 / light1 / dark2 / light2 / accent1–accent6。
/// 主题色写成对主题的引用（和 PowerPoint 颜色面板里的主题色一样），set_theme 改配色或换主题后自动跟着变。
/// Rgb 只在 Theme 为 null 时有意义。
/// </summary>
internal readonly record struct ColorValue(int Rgb, MsoThemeColorIndex? Theme)
{
    public const string Description =
        "#RRGGBB, or a theme color (dark1, light1, dark2, light2, accent1…accent6) that follows later set_theme changes";

    // dark / light 记成 Text / Background：它们经母版的颜色映射取色，深色主题对调映射时文字和背景仍然正确
    private static readonly Dictionary<string, MsoThemeColorIndex> ThemeNames = new(StringComparer.OrdinalIgnoreCase)
    {
        ["dark1"] = MsoThemeColorIndex.msoThemeColorText1,
        ["light1"] = MsoThemeColorIndex.msoThemeColorBackground1,
        ["dark2"] = MsoThemeColorIndex.msoThemeColorText2,
        ["light2"] = MsoThemeColorIndex.msoThemeColorBackground2,
        ["accent1"] = MsoThemeColorIndex.msoThemeColorAccent1,
        ["accent2"] = MsoThemeColorIndex.msoThemeColorAccent2,
        ["accent3"] = MsoThemeColorIndex.msoThemeColorAccent3,
        ["accent4"] = MsoThemeColorIndex.msoThemeColorAccent4,
        ["accent5"] = MsoThemeColorIndex.msoThemeColorAccent5,
        ["accent6"] = MsoThemeColorIndex.msoThemeColorAccent6,
    };

    // 读回时 PowerPoint 也可能直接引用 dk1 / lt1 等，一并认作对应的名字
    private static readonly Dictionary<MsoThemeColorIndex, string> NamesByTheme = ThemeNames
        .Select(kv => (kv.Value, kv.Key))
        .Concat([
            (MsoThemeColorIndex.msoThemeColorDark1, "dark1"),
            (MsoThemeColorIndex.msoThemeColorLight1, "light1"),
            (MsoThemeColorIndex.msoThemeColorDark2, "dark2"),
            (MsoThemeColorIndex.msoThemeColorLight2, "light2"),
        ])
        .ToDictionary(p => p.Item1, p => p.Item2);

    /// <summary>是颜色（而不是图片路径等其他写法）。</summary>
    public static bool IsColor(string value) => value.TrimStart().StartsWith('#') || ThemeNames.ContainsKey(value.Trim());

    public static ColorValue Parse(string value)
    {
        if (ThemeNames.TryGetValue(value.Trim(), out var theme))
        {
            return new(0, theme);
        }

        try
        {
            return new(Colors.Parse(value), null);
        }
        catch (McpException)
        {
            throw new McpException($"Invalid color '{value}'. Use #RRGGBB (e.g. #1F4E79) or a theme color: {string.Join(", ", ThemeNames.Keys)}.");
        }
    }

    /// <summary>读回颜色：没有调过明暗的主题色读成主题色，其余读成 RGB；读不出时为 null。</summary>
    public static ColorValue? Read(CoreColorFormat format) => Ppt.Try<ColorValue?>(() =>
        NamesByTheme.ContainsKey(format.ObjectThemeColor) && format.Brightness == 0 && format.TintAndShade == 0
            ? new ColorValue(0, format.ObjectThemeColor)
            : new ColorValue(format.RGB, null));

    /// <summary>参数里的写法：主题色名或 #RRGGBB。</summary>
    public override string ToString() => Theme is { } theme ? NamesByTheme[theme] : Colors.Format(Rgb);

    public void ApplyTo(ColorFormat format)
    {
        if (Theme is { } theme)
        {
            format.ObjectThemeColor = theme;
        }
        else
        {
            format.RGB = Rgb;
        }
    }

    public void ApplyTo(CoreColorFormat format)
    {
        if (Theme is { } theme)
        {
            format.ObjectThemeColor = theme;
        }
        else
        {
            format.RGB = Rgb;
        }
    }
}
