using System.Globalization;
using MsoPatternType = Microsoft.Office.Core.MsoPatternType;

namespace PptMcp;

/// <summary>
/// 填充的写法：纯色（#RRGGBB 或主题色名，见 <see cref="ColorValue"/>，可带 @透明度 如 dark1@0.4）、
/// 线性渐变 "颜色[@透明度],颜色[@透明度][,角度]"、径向渐变 "radial:颜色[@透明度],颜色[@透明度]"、
/// 原生图案 "pattern:名称,前景色,背景色"、图片路径或 "none"。形状填充和幻灯片背景共用。
/// </summary>
internal static class Fills
{
    private const string PatternPrefix = "pattern:";
    private const string RadialPrefix = "radial:";

    public static bool IsNone(string? value) => string.Equals(value, "none", StringComparison.OrdinalIgnoreCase);

    public static void Apply(FillFormat fill, string value)
    {
        if (IsNone(value))
        {
            fill.Visible = MsoTriState.msoFalse;
            return;
        }

        fill.Visible = MsoTriState.msoTrue;
        var trimmed = value.Trim();
        if (trimmed.StartsWith(PatternPrefix, StringComparison.OrdinalIgnoreCase))
        {
            ApplyPattern(fill, trimmed[PatternPrefix.Length..]);
            return;
        }

        var radial = trimmed.StartsWith(RadialPrefix, StringComparison.OrdinalIgnoreCase);
        var body = radial ? trimmed[RadialPrefix.Length..].Trim() : trimmed;
        var parts = body.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0 || !IsStop(parts[0]))
        {
            if (radial)
            {
                throw new McpException($"Invalid radial gradient '{value}'. Use 'radial:color1[@transparency],color2[@transparency]'.");
            }

            fill.UserPicture(Ppt.FullPath(value, "Image"));
            return;
        }

        if (parts.Length == 1 && !radial)
        {
            var (color, transparency) = ParseStop(parts[0]);
            fill.Solid();
            color.ApplyTo(fill.ForeColor);
            if (transparency is { } t)
            {
                fill.Transparency = t;
            }

            return;
        }

        float? angle = null;
        var stopCount = parts.Length;
        if (!radial && parts.Length >= 3 && !IsStop(parts[^1]))
        {
            angle = float.TryParse(parts[^1], CultureInfo.InvariantCulture, out var parsedAngle)
                ? parsedAngle
                : throw new McpException($"Invalid gradient angle '{parts[^1]}'.");
            stopCount--;
        }

        if (stopCount < 2)
        {
            throw new McpException($"Gradient '{value}' needs at least two colors.");
        }

        var stops = parts.Take(stopCount).Select(ParseStop).ToArray();
        fill.TwoColorGradient(radial ? MsoGradientStyle.msoGradientFromCenter : MsoGradientStyle.msoGradientHorizontal, 1);
        stops[0].Color.ApplyTo(fill.ForeColor);
        stops[^1].Color.ApplyTo(fill.BackColor);
        if (angle is { } deg)
        {
            fill.GradientAngle = deg;
        }

        if (stops.Any(s => s.Transparency != null) || stops.Length > 2)
        {
            var gs = fill.GradientStops;
            stops[0].Color.ApplyTo(gs[1].Color);
            gs[1].Position = 0f;
            gs[1].Transparency = stops[0].Transparency ?? 0f;

            stops[^1].Color.ApplyTo(gs[2].Color);
            gs[2].Position = 1f;
            gs[2].Transparency = stops[^1].Transparency ?? 0f;

            for (var i = 1; i < stops.Length - 1; i++)
            {
                var pos = (float)i / (stops.Length - 1);
                gs.Insert(0, pos, stops[i].Transparency ?? 0f, i + 1);
                stops[i].Color.ApplyTo(gs[i + 1].Color);
                gs[i + 1].Transparency = stops[i].Transparency ?? 0f;
            }
        }
    }

    private static bool IsStop(string token)
    {
        var at = token.IndexOf('@');
        return ColorValue.IsColor(at >= 0 ? token[..at] : token);
    }

    private static (ColorValue Color, float? Transparency) ParseStop(string token)
    {
        var at = token.IndexOf('@');
        if (at < 0)
        {
            return (ColorValue.Parse(token), null);
        }

        var color = ColorValue.Parse(token[..at]);
        var text = token[(at + 1)..].Trim();
        if (!float.TryParse(text, CultureInfo.InvariantCulture, out var transparency) || transparency is < 0f or > 1f)
        {
            throw new McpException($"Invalid stop transparency '{text}' in '{token}'. Use a number between 0 (opaque) and 1 (transparent).");
        }

        return (color, transparency);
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
