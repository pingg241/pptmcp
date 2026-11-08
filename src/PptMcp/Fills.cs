using System.Globalization;
using MsoPatternType = Microsoft.Office.Core.MsoPatternType;

namespace PptMcp;

/// <summary>
/// 填充的写法：纯色（#RRGGBB 或主题色名，见 <see cref="ColorValue"/>）、渐变 "颜色,颜色[,角度]"、
/// 原生图案 "pattern:名称,前景色,背景色"、图片路径或 "none"。形状填充和幻灯片背景共用。
/// </summary>
internal static class Fills
{
    private const string PatternPrefix = "pattern:";

    public static bool IsNone(string? value) => string.Equals(value, "none", StringComparison.OrdinalIgnoreCase);

    public static void Apply(FillFormat fill, string value)
    {
        if (IsNone(value))
        {
            fill.Visible = MsoTriState.msoFalse;
            return;
        }

        fill.Visible = MsoTriState.msoTrue;
        if (value.Trim().StartsWith(PatternPrefix, StringComparison.OrdinalIgnoreCase))
        {
            ApplyPattern(fill, value.Trim()[PatternPrefix.Length..]);
            return;
        }

        var parts = value.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0 || !ColorValue.IsColor(parts[0]))
        {
            fill.UserPicture(Ppt.FullPath(value, "Image"));
            return;
        }

        if (parts.Length == 1)
        {
            fill.Solid();
            ColorValue.Parse(parts[0]).ApplyTo(fill.ForeColor);
            return;
        }

        fill.TwoColorGradient(MsoGradientStyle.msoGradientHorizontal, 1);
        ColorValue.Parse(parts[0]).ApplyTo(fill.ForeColor);
        ColorValue.Parse(parts[1]).ApplyTo(fill.BackColor);
        if (parts.Length > 2)
        {
            fill.GradientAngle = float.TryParse(parts[2], CultureInfo.InvariantCulture, out var angle)
                ? angle
                : throw new McpException($"Invalid gradient angle '{parts[2]}'.");
        }
    }

    // "DottedGrid,light2,light1"：图案名是 MsoPatternType 去掉 msoPattern 前缀；颜色缺省为 dark1 / light1
    private static void ApplyPattern(FillFormat fill, string spec)
    {
        var parts = spec.Split(',', StringSplitOptions.TrimEntries);
        if (!Enum.TryParse<MsoPatternType>("msoPattern" + parts[0], ignoreCase: true, out var pattern) || (int)pattern <= 0)
        {
            throw new McpException($"Unknown pattern '{parts[0]}'. Use e.g. 5Percent, 10Percent, 20Percent, DottedGrid, SmallGrid, LargeGrid, " +
                "DottedDiamond, LightHorizontal, NarrowHorizontal, LightUpwardDiagonal, WideUpwardDiagonal, SmallConfetti.");
        }

        fill.Patterned(pattern);
        ColorValue.Parse(parts.Length > 1 ? parts[1] : "dark1").ApplyTo(fill.ForeColor);
        ColorValue.Parse(parts.Length > 2 ? parts[2] : "light1").ApplyTo(fill.BackColor);
    }

    /// <summary>按同样的写法描述填充；没有填充或看不出颜色时为 null。</summary>
    public static string? Describe(FillFormat fill) => Ppt.Try(() =>
    {
        if (!Ppt.IsTrue(fill.Visible))
        {
            return null;
        }

        return fill.Type switch
        {
            MsoFillType.msoFillSolid => Colors.Format(fill.ForeColor.RGB),
            MsoFillType.msoFillGradient => $"gradient {Colors.Format(fill.ForeColor.RGB)},{Colors.Format(fill.BackColor.RGB)}",
            MsoFillType.msoFillPatterned =>
                $"{PatternPrefix}{Ppt.TrimPrefix(fill.Pattern.ToString(), "msoPattern")},{Colors.Format(fill.ForeColor.RGB)},{Colors.Format(fill.BackColor.RGB)}",
            MsoFillType.msoFillPicture or MsoFillType.msoFillTextured => "picture",
            _ => null,
        };
    });
}
