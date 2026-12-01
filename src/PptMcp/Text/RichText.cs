using static PptMcp.Text.MarkdownDocument;

namespace PptMcp.Text;

/// <summary>
/// 轻量 markdown 与 PowerPoint 富文本之间的双向转换：
/// 每行一个段落；"- " / "* " 无序项目符号，"1. " 编号；每两个前导空格缩进一级；
/// **粗体**、*斜体*；[文字](网址) 超链接；[文字]{color=#C00000 size=24 u s sup sub} 局部样式；\* \[ 等输出字面字符。
/// </summary>
internal static partial class RichText
{
    private const float IndentStep = 18f;

    /// <summary>写入形状（或表格单元格）的文本框。</summary>
    /// <param name="style">整体样式，在局部样式之前应用，这样 markdown 里的颜色、字号等不会被它覆盖。</param>
    public static void Apply(Shape shape, string markdown, TextFormatting? style = null) =>
        Apply(shape.TextFrame2.TextRange, markdown, Ppt.IsPlaceholder(shape), () => shape.TextFrame.TextRange, style == null ? null : () => style.ApplyTo(shape));

    /// <param name="legacy">旧版 TextRange，只有它能设置文字超链接；为 null 时忽略链接（如 SmartArt 节点）。</param>
    /// <param name="applyBaseStyle">写入文字后、应用段落和局部样式前执行的整体样式。</param>
    public static void Apply(TextRange2 range, string markdown, bool isPlaceholder, Func<TextRange>? legacy, Action? applyBaseStyle = null)
    {
        var doc = MarkdownDocument.Parse(markdown);

        // 旧文本颜色/字号混杂时，新文本会继承第一个字符的样式；先记下主色/主字号，写入后统一恢复
        var baseline = doc.Runs.Any(r => r.Style.Color != null || r.Style.Size != null) ? Dominant(range) : default;

        range.Text = doc.Text;
        ResetStyles(range, doc, baseline);
        applyBaseStyle?.Invoke();
        if (doc.Text.Length == 0)
        {
            // 空文字没有段落可取（Paragraphs[1] 会报索引超出），比如表格里的空单元格
            return;
        }

        ApplyParagraphs(range, doc, isPlaceholder);

        foreach (var run in doc.Runs)
        {
            ApplyRun(range, run, legacy);
        }
    }

    private static void ResetStyles(TextRange2 range, MarkdownDocument doc, (ColorValue? Color, float? Size) baseline)
    {
        var font = range.Font;
        if (doc.Uses(s => s.Bold))
        {
            font.Bold = MsoTriState.msoFalse;
        }

        if (doc.Uses(s => s.Italic))
        {
            font.Italic = MsoTriState.msoFalse;
        }

        if (doc.Uses(s => s.Underline))
        {
            font.UnderlineStyle = MsoTextUnderlineType.msoNoUnderline;
        }

        if (doc.Uses(s => s.Strike))
        {
            font.Strike = MsoTextStrike.msoNoStrike;
        }

        if (doc.Uses(s => s.Superscript || s.Subscript))
        {
            font.BaselineOffset = 0;
        }

        if (baseline.Color is { } color)
        {
            color.ApplyTo(font.Fill.ForeColor);
        }

        if (baseline.Size is { } size)
        {
            font.Size = size;
        }
    }

    private static void ApplyParagraphs(TextRange2 range, MarkdownDocument doc, bool isPlaceholder)
    {
        // 占位符的项目符号和缩进由母版决定，只有显式写了标记时才覆盖；
        // 普通文本框没有这些默认值，每次都要明确设置，否则会沿用旧文本的格式。
        var setBullets = doc.HasBullets || !isPlaceholder;
        var setLevels = doc.HasLevels || !isPlaceholder;
        if (!setBullets && !setLevels)
        {
            return;
        }

        for (var i = 0; i < doc.Paragraphs.Count; i++)
        {
            var para = doc.Paragraphs[i];
            var format = range.Paragraphs[i + 1, 1].ParagraphFormat;
            var bulleted = para.Bullet != BulletKind.None;

            if (setLevels)
            {
                format.IndentLevel = para.Level;
            }

            if (setBullets)
            {
                format.Bullet.Visible = Ppt.Tri(bulleted);
                if (para.Bullet == BulletKind.Numbered)
                {
                    format.Bullet.Type = MsoBulletType.msoBulletNumbered;
                }
                else if (para.Bullet == BulletKind.Unnumbered && format.Bullet.Type != MsoBulletType.msoBulletUnnumbered)
                {
                    format.Bullet.Type = MsoBulletType.msoBulletUnnumbered;
                }
            }

            if (!isPlaceholder)
            {
                format.LeftIndent = (para.Level - 1) * IndentStep + (bulleted ? IndentStep : 0);
                format.FirstLineIndent = bulleted ? -IndentStep : 0;
            }
        }
    }

    private static void ApplyRun(TextRange2 range, Run run, Func<TextRange>? legacy)
    {
        var style = run.Style;
        var font = range.Characters[run.Start + 1, run.Length].Font;

        if (style.Bold)
        {
            font.Bold = MsoTriState.msoTrue;
        }

        if (style.Italic)
        {
            font.Italic = MsoTriState.msoTrue;
        }

        if (style.Underline)
        {
            font.UnderlineStyle = MsoTextUnderlineType.msoUnderlineSingleLine;
        }

        if (style.Strike)
        {
            font.Strike = MsoTextStrike.msoSingleStrike;
        }

        if (style.Superscript)
        {
            font.Superscript = MsoTriState.msoTrue;
        }

        if (style.Subscript)
        {
            font.Subscript = MsoTriState.msoTrue;
        }

        if (style.Color is { } color)
        {
            color.ApplyTo(font.Fill.ForeColor);
        }

        if (style.Size is { } size)
        {
            font.Size = size;
        }

        if (style.Link != null && legacy != null)
        {
            legacy().Characters(run.Start + 1, run.Length).ActionSettings[PpMouseActivation.ppMouseClick].Hyperlink.Address = style.Link;
        }
    }

    /// <summary>按非空白字数统计的主色、主字号（和读回 markdown 的基准算法一致）；只有一种值时返回 null（无需恢复）。</summary>
    private static (ColorValue? Color, float? Size) Dominant(TextRange2 range)
    {
        var colors = new Dictionary<ColorValue, int>();
        var sizes = new Dictionary<float, int>();
        var count = range.Runs.Count;
        for (var i = 1; i <= count; i++)
        {
            var run = range.Runs[i, 1];
            var length = VisibleLength(run.Text);
            if (length == 0)
            {
                continue;
            }

            if (ColorValue.Read(run.Font.Fill.ForeColor) is { } color)
            {
                colors[color] = colors.GetValueOrDefault(color) + length;
            }

            var size = run.Font.Size;
            sizes[size] = sizes.GetValueOrDefault(size) + length;
        }

        return (
            colors.Count > 1 ? colors.MaxBy(kv => kv.Value).Key : null,
            sizes.Count > 1 ? sizes.MaxBy(kv => kv.Value).Key : null);
    }
}
