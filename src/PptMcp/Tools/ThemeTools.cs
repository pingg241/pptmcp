using ModelContextProtocol.Server;
using PptMcp.Builders;

namespace PptMcp.Tools;

[McpServerToolType]
public sealed class ThemeTools(PowerPointSession ppt)
{
    private static readonly (string Key, MsoThemeColorSchemeIndex Index)[] ColorSlots =
    [
        ("dark1", MsoThemeColorSchemeIndex.msoThemeDark1),
        ("light1", MsoThemeColorSchemeIndex.msoThemeLight1),
        ("dark2", MsoThemeColorSchemeIndex.msoThemeDark2),
        ("light2", MsoThemeColorSchemeIndex.msoThemeLight2),
        ("accent1", MsoThemeColorSchemeIndex.msoThemeAccent1),
        ("accent2", MsoThemeColorSchemeIndex.msoThemeAccent2),
        ("accent3", MsoThemeColorSchemeIndex.msoThemeAccent3),
        ("accent4", MsoThemeColorSchemeIndex.msoThemeAccent4),
        ("accent5", MsoThemeColorSchemeIndex.msoThemeAccent5),
        ("accent6", MsoThemeColorSchemeIndex.msoThemeAccent6),
        ("hyperlink", MsoThemeColorSchemeIndex.msoThemeHyperlink),
        ("followedHyperlink", MsoThemeColorSchemeIndex.msoThemeFollowedHyperlink),
    ];

    [McpServerTool(Name = "get_theme", ReadOnly = true)]
    [Description("Theme colors and fonts of the presentation, plus the names of Office's built-in themes usable with set_theme.")]
    public Task<string> GetTheme(
        [Description(Params.Presentation)] string? presentation = null,
        CancellationToken cancellationToken = default) =>
        ppt.RunAsync(presentation, p => Json.Serialize(Describe(p)), cancellationToken);

    [McpServerTool(Name = "set_theme")]
    [Description("Apply a theme (built-in name from get_theme, or a .thmx/.potx path) and/or override theme colors and fonts. Shapes using theme colors/fonts update automatically.")]
    public Task<string> SetTheme(
        [Description("Built-in theme name or absolute path of a .thmx/.potx file.")] string? theme = null,
        [Description("Theme color overrides, #RRGGBB.")] ThemeColorsSpec? colors = null,
        [Description("Theme font overrides.")] ThemeFontsSpec? fonts = null,
        [Description("Shorthand heading font ('Latin|EastAsian' or single font name).")] string? majorFont = null,
        [Description("Shorthand body font ('Latin|EastAsian' or single font name).")] string? minorFont = null,
        [Description(Params.Presentation)] string? presentation = null,
        CancellationToken cancellationToken = default) =>
        ppt.RunAsync(presentation, p =>
        {
            if (theme != null)
            {
                p.ApplyTheme(ResolveTheme(p.Application, theme));
            }

            if (majorFont != null || minorFont != null)
            {
                var (majLat, majEa) = SplitFontPair(majorFont);
                var (minLat, minEa) = SplitFontPair(minorFont);
                fonts = new ThemeFontsSpec
                {
                    MajorLatin = fonts?.MajorLatin ?? majLat,
                    MajorEastAsian = fonts?.MajorEastAsian ?? majEa,
                    MinorLatin = fonts?.MinorLatin ?? minLat,
                    MinorEastAsian = fonts?.MinorEastAsian ?? minEa,
                };
            }

            // 一个文稿可能有多个母版（设计），全部更新
            foreach (Design design in p.Designs)
            {
                var officeTheme = design.SlideMaster.Theme;
                if (colors != null)
                {
                    var scheme = officeTheme.ThemeColorScheme;
                    foreach (var (key, index) in ColorSlots)
                    {
                        if (colors.Get(key) is { } value)
                        {
                            scheme.Colors(index).RGB = Colors.Parse(value);
                        }
                    }
                }

                if (fonts != null)
                {
                    var scheme = officeTheme.ThemeFontScheme;
                    SetFont(scheme.MajorFont, MsoFontLanguageIndex.msoThemeLatin, fonts.MajorLatin);
                    SetFont(scheme.MinorFont, MsoFontLanguageIndex.msoThemeLatin, fonts.MinorLatin);
                    EastAsianThemeFonts.Set(scheme, fonts.MajorEastAsian, fonts.MinorEastAsian);
                }
            }

            return Json.Serialize(Describe(p));
        }, cancellationToken);

    private static void SetFont(Microsoft.Office.Core.ThemeFonts fonts, MsoFontLanguageIndex language, string? name)
    {
        if (name != null)
        {
            fonts.Item(language).Name = name;
        }
    }

    private static (string? Latin, string? EastAsian) SplitFontPair(string? spec)
    {
        if (string.IsNullOrWhiteSpace(spec))
        {
            return (null, null);
        }

        var parts = spec.Split('|', 2, StringSplitOptions.TrimEntries);
        return parts.Length == 2 ? (parts[0], parts[1]) : (parts[0], parts[0]);
    }

    private static object Describe(Presentation p)
    {
        var theme = p.SlideMaster.Theme;
        var scheme = theme.ThemeColorScheme;
        var fonts = theme.ThemeFontScheme;
        return new
        {
            colors = ColorSlots.ToDictionary(slot => slot.Key, slot => Colors.Format(scheme.Colors(slot.Index).RGB)),
            fonts = new
            {
                majorLatin = fonts.MajorFont.Item(MsoFontLanguageIndex.msoThemeLatin).Name,
                minorLatin = fonts.MinorFont.Item(MsoFontLanguageIndex.msoThemeLatin).Name,
                majorEastAsian = fonts.MajorFont.Item(MsoFontLanguageIndex.msoThemeEastAsian).Name,
                minorEastAsian = fonts.MinorFont.Item(MsoFontLanguageIndex.msoThemeEastAsian).Name,
            },
            builtInThemes = BuiltInThemes(p.Application).Select(Path.GetFileNameWithoutExtension),
        };
    }

    private static string ResolveTheme(Application app, string theme)
    {
        if (theme.Contains('\\') || theme.Contains('/') || Path.HasExtension(theme))
        {
            return Ppt.FullPath(theme, "Theme file");
        }

        return BuiltInThemes(app).FirstOrDefault(f => string.Equals(Path.GetFileNameWithoutExtension(f), theme, StringComparison.OrdinalIgnoreCase))
            ?? throw new McpException($"Built-in theme '{theme}' not found. Available: {string.Join(", ", BuiltInThemes(app).Select(Path.GetFileNameWithoutExtension))}");
    }

    // Office 的内置主题在 <Office 根目录>\Document Themes NN 下
    private static IEnumerable<string> BuiltInThemes(Application app)
    {
        var root = Path.GetDirectoryName(app.Path);
        if (root == null || !Directory.Exists(root))
        {
            return [];
        }

        return Directory.EnumerateDirectories(root, "Document Themes*")
            .SelectMany(dir => Directory.EnumerateFiles(dir, "*.thmx"))
            .OrderBy(Path.GetFileName, StringComparer.OrdinalIgnoreCase);
    }
}

public sealed class ThemeColorsSpec
{
    public string? Dark1 { get; init; }
    public string? Light1 { get; init; }
    public string? Dark2 { get; init; }
    public string? Light2 { get; init; }
    public string? Accent1 { get; init; }
    public string? Accent2 { get; init; }
    public string? Accent3 { get; init; }
    public string? Accent4 { get; init; }
    public string? Accent5 { get; init; }
    public string? Accent6 { get; init; }
    public string? Hyperlink { get; init; }
    public string? FollowedHyperlink { get; init; }

    internal string? Get(string key) => key switch
    {
        "dark1" => Dark1,
        "light1" => Light1,
        "dark2" => Dark2,
        "light2" => Light2,
        "accent1" => Accent1,
        "accent2" => Accent2,
        "accent3" => Accent3,
        "accent4" => Accent4,
        "accent5" => Accent5,
        "accent6" => Accent6,
        "hyperlink" => Hyperlink,
        "followedHyperlink" => FollowedHyperlink,
        _ => null,
    };
}

public sealed class ThemeFontsSpec
{
    [Description("Heading font for Latin text.")]
    public string? MajorLatin { get; init; }

    [Description("Body font for Latin text.")]
    public string? MinorLatin { get; init; }

    [Description("Heading font for East Asian text, e.g. 微软雅黑.")]
    public string? MajorEastAsian { get; init; }

    [Description("Body font for East Asian text.")]
    public string? MinorEastAsian { get; init; }
}
