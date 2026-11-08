using System.Globalization;

namespace PptMcp.Text;

/// <summary>作用于整个文本框的样式；为 null 的字段保持不变。</summary>
internal sealed record TextFormatting(
    string? FontName = null,
    float? FontSize = null,
    string? Color = null,
    bool? Bold = null,
    bool? Italic = null,
    string? Align = null,
    string? VerticalAnchor = null,
    string? AutoFit = null,
    bool? Underline = null,
    float? LineSpacing = null,
    float? SpaceBefore = null,
    float? SpaceAfter = null,
    string? Margins = null,
    bool? Vertical = null,
    int? Columns = null)
{
    public const string FontNameDescription =
        "Font for Latin and East Asian text. Use 'Latin|EastAsian' to set them separately, e.g. 'Arial|微软雅黑'.";

    public const string AlignDescription = "left | center | right | justify";

    public const string VerticalAnchorDescription = "top | middle | bottom";

    public const string AutoFitDescription =
        "none | shrink (shrink text when it overflows) | resize (grow/shrink the shape to fit the text)";

    public const string MarginsDescription = "Inner margins in points: one value for all sides, or 'left,top,right,bottom'.";

    public void ApplyTo(Shape shape) => ApplyTo(shape.TextFrame2);

    public void ApplyTo(TextFrame2 frame)
    {
        var range = frame.TextRange;
        var font = range.Font;

        if (FontName != null)
        {
            var parts = FontName.Split('|', 2, StringSplitOptions.TrimEntries);
            font.Name = parts[0];
            font.NameFarEast = parts.Length > 1 ? parts[1] : parts[0];
        }

        if (FontSize is { } size)
        {
            font.Size = size;
        }

        if (Color != null)
        {
            ColorValue.Parse(Color).ApplyTo(font.Fill.ForeColor);
        }

        if (Bold is { } bold)
        {
            font.Bold = Ppt.Tri(bold);
        }

        if (Italic is { } italic)
        {
            font.Italic = Ppt.Tri(italic);
        }

        if (Underline is { } underline)
        {
            font.UnderlineStyle = underline ? MsoTextUnderlineType.msoUnderlineSingleLine : MsoTextUnderlineType.msoNoUnderline;
        }

        if (Align != null)
        {
            range.ParagraphFormat.Alignment = Align.ToLowerInvariant() switch
            {
                "left" => MsoParagraphAlignment.msoAlignLeft,
                "center" => MsoParagraphAlignment.msoAlignCenter,
                "right" => MsoParagraphAlignment.msoAlignRight,
                "justify" => MsoParagraphAlignment.msoAlignJustify,
                _ => throw new McpException($"Invalid align '{Align}'. Use {AlignDescription}."),
            };
        }

        if (LineSpacing is { } lines)
        {
            range.ParagraphFormat.LineRuleWithin = MsoTriState.msoTrue;
            range.ParagraphFormat.SpaceWithin = lines;
        }

        if (SpaceBefore is { } before)
        {
            range.ParagraphFormat.LineRuleBefore = MsoTriState.msoFalse;
            range.ParagraphFormat.SpaceBefore = before;
        }

        if (SpaceAfter is { } after)
        {
            range.ParagraphFormat.LineRuleAfter = MsoTriState.msoFalse;
            range.ParagraphFormat.SpaceAfter = after;
        }

        if (VerticalAnchor != null)
        {
            frame.VerticalAnchor = VerticalAnchor.ToLowerInvariant() switch
            {
                "top" => MsoVerticalAnchor.msoAnchorTop,
                "middle" => MsoVerticalAnchor.msoAnchorMiddle,
                "bottom" => MsoVerticalAnchor.msoAnchorBottom,
                _ => throw new McpException($"Invalid verticalAnchor '{VerticalAnchor}'. Use {VerticalAnchorDescription}."),
            };
        }

        if (Margins != null)
        {
            var values = Margins.Split(',', StringSplitOptions.TrimEntries)
                .Select(v => float.TryParse(v, CultureInfo.InvariantCulture, out var f) ? f : throw new McpException($"Invalid margins '{Margins}'. {MarginsDescription}"))
                .ToArray();
            if (values.Length is not (1 or 4))
            {
                throw new McpException($"Invalid margins '{Margins}'. {MarginsDescription}");
            }

            frame.MarginLeft = values[0];
            frame.MarginTop = values.Length == 4 ? values[1] : values[0];
            frame.MarginRight = values.Length == 4 ? values[2] : values[0];
            frame.MarginBottom = values.Length == 4 ? values[3] : values[0];
        }

        if (Vertical is { } vertical)
        {
            // 竖排使用东亚竖排方式，中文字符保持直立
            frame.Orientation = vertical ? MsoTextOrientation.msoTextOrientationVerticalFarEast : MsoTextOrientation.msoTextOrientationHorizontal;
        }

        if (Columns is { } columns)
        {
            frame.Column.Number = Math.Clamp(columns, 1, 16);
        }

        if (AutoFit != null)
        {
            frame.AutoSize = AutoFit.ToLowerInvariant() switch
            {
                "none" => MsoAutoSize.msoAutoSizeNone,
                "shrink" => MsoAutoSize.msoAutoSizeTextToFitShape,
                "resize" => MsoAutoSize.msoAutoSizeShapeToFitText,
                _ => throw new McpException($"Invalid autoFit '{AutoFit}'. Use {AutoFitDescription}."),
            };
        }
    }
}
