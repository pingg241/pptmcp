using System.Drawing;
using System.Text.RegularExpressions;

namespace PptMcp.Scoring;

/// <summary>把幻灯片上的形状读成评分用的 <see cref="Part"/>：组合展开，看不见的跳过。</summary>
internal static partial class PartReader
{
    // 一条列表项超过这么多阅读量（约两行）就算长
    private const int LongBulletUnits = 45;

    // 流程图的起止框、可选过程框虽然是圆角，但它们是示意图的符号，不算圆角卡片
    private static readonly HashSet<MsoAutoShapeType> RoundedTypes =
    [
        MsoAutoShapeType.msoShapeRoundedRectangle,
        MsoAutoShapeType.msoShapeRound1Rectangle,
        MsoAutoShapeType.msoShapeRound2SameRectangle,
        MsoAutoShapeType.msoShapeRound2DiagRectangle,
        MsoAutoShapeType.msoShapeSnipRoundRectangle,
        MsoAutoShapeType.msoShapeRoundedRectangularCallout,
    ];

    public static IEnumerable<Part> Read(Shape shape)
    {
        if (!Ppt.IsTrue(shape.Visible))
        {
            return [];
        }

        if (shape.Type == MsoShapeType.msoGroup)
        {
            var parts = new List<Part>();
            foreach (Shape child in shape.GroupItems)
            {
                parts.AddRange(Read(child));
            }

            return parts;
        }

        return [ReadOne(shape)];
    }

    /// <summary>阅读量：一个汉字算 1，一个西文单词或一串数字也算 1。</summary>
    public static int Units(string text) => UnitPattern().Count(text);

    private static Part ReadOne(Shape shape)
    {
        var kind = KindOf(shape);
        var hasFill = kind is PartKind.Box or PartKind.Text or PartKind.Furniture && Ppt.Try(() => Ppt.IsTrue(shape.Fill.Visible));
        var fillType = hasFill ? Ppt.Try(() => (MsoFillType?)shape.Fill.Type) : null;
        if (fillType == MsoFillType.msoFillPicture)
        {
            kind = PartKind.Picture;
        }

        var fillRgb = fillType is MsoFillType.msoFillSolid or MsoFillType.msoFillGradient ? Ppt.Try(() => (int?)shape.Fill.ForeColor.RGB) : null;
        var opacity = fillRgb != null ? 1 - Ppt.Try(() => shape.Fill.Transparency) : 1;
        var lineRgb = kind is PartKind.Box or PartKind.Text or PartKind.Line && Ppt.Try(() => Ppt.IsTrue(shape.Line.Visible))
            ? Ppt.Try(() => (int?)shape.Line.ForeColor.RGB)
            : null;
        var text = kind is PartKind.Text or PartKind.Box or PartKind.Furniture && Ppt.HasText(shape) ? ReadText(shape) : null;

        return new Part(
            shape.Id,
            shape.Name,
            kind,
            new RectangleF(shape.Left, shape.Top, shape.Width, shape.Height),
            shape.Type == MsoShapeType.msoPlaceholder && Ppt.IsTitleLike(shape.PlaceholderFormat.Type),
            kind is PartKind.Box or PartKind.Text && RoundedTypes.Contains(Ppt.Try(() => shape.AutoShapeType)),
            CountEffects(shape),
            fillType == MsoFillType.msoFillGradient,
            fillRgb,
            opacity,
            lineRgb,
            text,
            lineRgb != null ? Ppt.Try(() => shape.Line.Weight) : 0);
    }

    private static PartKind KindOf(Shape shape)
    {
        if (Ppt.IsTrue(shape.HasChart))
        {
            return PartKind.Chart;
        }

        if (Ppt.IsTrue(shape.HasTable))
        {
            return PartKind.Table;
        }

        if (Ppt.IsTrue(shape.HasSmartArt))
        {
            return PartKind.Diagram;
        }

        if (Ppt.IsTrue(shape.Connector) || shape.Type == MsoShapeType.msoLine)
        {
            return PartKind.Line;
        }

        return shape.Type switch
        {
            MsoShapeType.msoPicture or MsoShapeType.msoLinkedPicture => PartKind.Picture,
            MsoShapeType.msoMedia => PartKind.Media,
            MsoShapeType.msoTextBox => PartKind.Text,
            MsoShapeType.msoPlaceholder => shape.PlaceholderFormat.Type is
                PpPlaceholderType.ppPlaceholderSlideNumber or PpPlaceholderType.ppPlaceholderFooter or
                PpPlaceholderType.ppPlaceholderHeader or PpPlaceholderType.ppPlaceholderDate
                ? PartKind.Furniture
                : Ppt.IsTrue(shape.HasTextFrame) ? PartKind.Text : PartKind.Other,
            MsoShapeType.msoAutoShape or MsoShapeType.msoFreeform => PartKind.Box,
            _ => PartKind.Other,
        };
    }

    /// <summary>阴影、发光、柔化边缘、映像、棱台，形状和文字上的都算。</summary>
    private static int CountEffects(Shape shape)
    {
        var effects = new[]
        {
            Ppt.Try(() => Ppt.IsTrue(shape.Shadow.Visible)),
            Ppt.Try(() => shape.Glow.Radius > 0),
            Ppt.Try(() => shape.SoftEdge.Radius > 0),
            Ppt.Try(() => (int?)shape.Reflection.Type is { } type && type != (int)Microsoft.Office.Core.MsoReflectionType.msoReflectionTypeNone && type > 0),
            Ppt.Try(() => (int?)shape.ThreeD.BevelTopType is { } bevel && bevel != (int)Microsoft.Office.Core.MsoBevelType.msoBevelNone && bevel > 0),
            Ppt.HasText(shape) && Ppt.Try(() => shape.TextFrame2.TextRange.Font.Glow.Radius > 0),
            Ppt.HasText(shape) && Ppt.Try(() => Ppt.IsTrue(shape.TextFrame2.TextRange.Font.Shadow.Visible)),
        };
        return effects.Count(e => e);
    }

    private static TextFacts ReadText(Shape shape)
    {
        var frame = shape.TextFrame2;
        var range = frame.TextRange;
        var runs = new List<(float, int?, int)>();
        var fonts = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var runCount = range.Runs.Count;
        for (var i = 1; i <= runCount; i++)
        {
            // 只有符号的片段（如一个箭头"→"）没有阅读量，但字号照样算
            var run = range.Runs[i, 1];
            if (string.IsNullOrWhiteSpace(run.Text))
            {
                continue;
            }

            var font = run.Font;
            runs.Add((font.Size, Ppt.Try(() => (int?)font.Fill.ForeColor.RGB), Units(run.Text)));
            fonts.Add(font.Name);
            if (!string.IsNullOrEmpty(font.NameFarEast))
            {
                fonts.Add(font.NameFarEast);
            }
        }

        int bullets = 0, longBullets = 0;
        var paragraphCount = range.Paragraphs.Count;
        for (var i = 1; i <= paragraphCount; i++)
        {
            var paragraph = range.Paragraphs[i, 1];
            var units = Units(paragraph.Text);
            if (units > 0 && Ppt.Try(() => Ppt.IsTrue(paragraph.ParagraphFormat.Bullet.Visible)))
            {
                bullets++;
                longBullets += units > LongBulletUnits ? 1 : 0;
            }
        }

        var text = Ppt.GetText(range);
        var boundTop = Ppt.Try(() => range.BoundTop);
        var boundBottom = boundTop + Ppt.Try(() => range.BoundHeight);
        var anchoredTop = Ppt.Try(() => frame.VerticalAnchor) is MsoVerticalAnchor.msoAnchorTop or MsoVerticalAnchor.msoAnchorTopBaseline;
        return new TextFacts(text, Units(text), frame.MarginLeft, runs, fonts.ToList(), bullets, longBullets, boundTop, boundBottom, anchoredTop);
    }

    [GeneratedRegex(@"[\p{IsCJKUnifiedIdeographs}\p{IsCJKUnifiedIdeographsExtensionA}\p{IsCJKCompatibilityIdeographs}]|[A-Za-z0-9]+")]
    private static partial Regex UnitPattern();
}
