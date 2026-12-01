using System.Drawing;
using PptMcp.Gvml;

namespace PptMcp.Builders;

/// <summary>版面检查：文字溢出、越出页面、文字重叠、文字压住图表刻度或母版上的细线、文字被图片或色块挡住、孤字行、空占位符、过小字号。点缀（<see cref="Decoration"/>）不查。</summary>
internal static class SlideChecker
{
    // 允许的误差（pt），避免贴边对齐的形状被误报
    private const float Tolerance = 1f;
    private const float MinReadableFontSize = 10f;

    // 段落最后一行不超过这么多个字就算孤字行（"万。"）
    private const int OrphanChars = 2;

    public static List<Issue> Check(Presentation p, Slide slide)
    {
        var slideWidth = p.PageSetup.SlideWidth;
        var slideHeight = p.PageSetup.SlideHeight;
        var issues = new List<Issue>();
        var boxes = new List<Box>();
        var labelBands = new List<(Shape Chart, string Axis, RectangleF Rect)>();
        var texts = new List<Layer>();
        var covers = new List<Layer>();
        var z = 0;

        foreach (Shape shape in slide.Shapes)
        {
            z++;
            if (!Ppt.IsTrue(shape.Visible) || Decoration.Is(shape))
            {
                continue;
            }

            var id = shape.Id;
            var rect = new RectangleF(shape.Left, shape.Top, shape.Width, shape.Height);
            var hasText = Ppt.HasText(shape);

            if (rect.Left < -Tolerance || rect.Top < -Tolerance || rect.Right > slideWidth + Tolerance || rect.Bottom > slideHeight + Tolerance)
            {
                issues.Add(new("warning", [id],
                    $"'{shape.Name}' extends beyond the slide (left {rect.Left:0}, top {rect.Top:0}, right {rect.Right:0}, bottom {rect.Bottom:0}; slide is {slideWidth:0}x{slideHeight:0})."));
            }

            if (shape.Type == MsoShapeType.msoPlaceholder && Ppt.IsTrue(shape.HasTextFrame) && !hasText &&
                (Ppt.IsTitleLike(shape.PlaceholderFormat.Type) || Ppt.IsBodyLike(shape.PlaceholderFormat.Type)))
            {
                issues.Add(new("info", [id],
                    $"Empty {Ppt.PlaceholderTypeName(shape.PlaceholderFormat.Type)} placeholder '{shape.Name}' shows prompt text while editing; fill it or delete it."));
            }

            if (LinkedSource.Of(shape) is { } source && LinkedSource.IsMissing(source))
            {
                issues.Add(new("warning", [id],
                    $"'{shape.Name}' is linked to {source}, which is missing; it shows stale data and cannot update. " +
                    "Set LinkFormat.SourceFullName to the moved file (keep any !sheet!range suffix), or LinkFormat.BreakLink() to keep it as a picture."));
            }

            if (hasText)
            {
                CheckText(shape, slideWidth, slideHeight, issues);
                var range = shape.TextFrame2.TextRange;
                texts.Add(new(z, id, shape.Name, new RectangleF(range.BoundLeft, range.BoundTop, range.BoundWidth, range.BoundHeight)));
            }
            else if (Hides(shape))
            {
                covers.Add(new(z, id, shape.Name, rect));
            }

            if (Ppt.IsTrue(shape.HasChart))
            {
                labelBands.AddRange(ChartLabelBands.Of(shape).Select(band => (shape, band.Axis, band.Rect)));
            }

            var isLine = shape.Type == MsoShapeType.msoLine || Ppt.IsTrue(shape.Connector) || rect.Width < 1 || rect.Height < 1;
            var isBackground = rect.Width * rect.Height >= 0.9f * slideWidth * slideHeight;
            if (!isLine && !isBackground)
            {
                boxes.Add(new Box(id, shape.Name, rect, hasText));
            }
        }

        // 有动画时只检查真正同时出现的元素：先退场再进场的替换不算重叠，路径动画移动后的位置也算在内
        using var charts = new ChartXmlReader(p, slide);
        var timeline = slide.TimeLine.MainSequence.Count > 0 ? AnimationTimeline.Compile(slide, slideWidth, slideHeight, charts) : null;
        CheckOverlaps(boxes, issues, timeline?.Frames);
        CheckAxisLabels(boxes, labelBands, issues);
        CheckMasterRules(slide, texts, issues);
        CheckCovered(texts, covers, issues);
        foreach (var warning in timeline?.Warnings ?? [])
        {
            issues.Add(new("motion", [], warning));
        }

        return issues;
    }

    // 母版、版式上的细线（底部细线、刊头线）只是点缀，页上的文字压在线上就是撞了。色带这类色面上本来就可以放字，不查
    private static void CheckMasterRules(Slide slide, List<Layer> texts, List<Issue> issues)
    {
        if (texts.Count == 0 || !Ppt.IsTrue(slide.DisplayMasterShapes))
        {
            return;
        }

        var layout = slide.CustomLayout;
        var rules = Rules(layout.Shapes).Concat(Ppt.IsTrue(layout.DisplayMasterShapes) ? Rules(slide.Master.Shapes) : []);
        foreach (var (name, rect) in rules)
        {
            foreach (var text in texts.Where(t => t.Bounds.IntersectsWith(rect)))
            {
                issues.Add(new("warning", [text.Id],
                    $"Text of '{text.Name}' runs into the line '{name}' on the slide master or layout (at x {rect.Left:0}, y {rect.Top:0}); keep content clear of it, e.g. end it above y {rect.Top - 16:0}."));
            }
        }
    }

    // 图片或不透明的色块叠在文字上面（z 序更靠上）时，文字被挡住了：常见于后加的半页图片盖住了母版标题
    private static void CheckCovered(List<Layer> texts, List<Layer> covers, List<Issue> issues)
    {
        foreach (var text in texts)
        {
            foreach (var cover in covers.Where(c => c.Z > text.Z))
            {
                var hidden = RectangleF.Intersect(text.Bounds, cover.Bounds);
                if (hidden.Width > Tolerance && hidden.Height > Tolerance)
                {
                    issues.Add(new("warning", [text.Id, cover.Id],
                        $"Text of '{text.Name}' is hidden under '{cover.Name}', which is stacked above it: move or narrow the text so it clears '{cover.Name}', " +
                        "or send that shape to the back (update_shape zOrder=back)."));
                }
            }
        }
    }

    private static bool Hides(Shape shape) =>
        shape.Type is MsoShapeType.msoPicture or MsoShapeType.msoLinkedPicture ||
        shape.Type is MsoShapeType.msoAutoShape or MsoShapeType.msoFreeform && Ppt.IsTrue(shape.Fill.Visible) && shape.Fill.Transparency < 0.5f;

    private static List<(string Name, RectangleF Rect)> Rules(Shapes shapes)
    {
        var rules = new List<(string, RectangleF)>();
        foreach (Shape shape in shapes)
        {
            var isLine = shape.Type == MsoShapeType.msoLine || Ppt.IsTrue(shape.Connector) || shape.Width < 2 || shape.Height < 2;
            if (shape.Type != MsoShapeType.msoPlaceholder && Ppt.IsTrue(shape.Visible) && isLine)
            {
                rules.Add((shape.Name, new RectangleF(shape.Left, shape.Top, shape.Width, shape.Height)));
            }
        }

        return rules;
    }

    private static void CheckText(Shape shape, float slideWidth, float slideHeight, List<Issue> issues)
    {
        var frame = shape.TextFrame2;
        var range = frame.TextRange;
        var id = shape.Id;

        var available = shape.Height - frame.MarginTop - frame.MarginBottom;
        if (frame.AutoSize != MsoAutoSize.msoAutoSizeShapeToFitText && range.BoundHeight > available + Tolerance * 2)
        {
            issues.Add(new("warning", [id],
                $"Text in '{shape.Name}' overflows its shape by {range.BoundHeight - available:0} pt. Shorten it, reduce the font size, enlarge the shape, or set autoFit=shrink."));
        }

        if (!Ppt.IsTrue(frame.WordWrap) && range.BoundWidth > shape.Width - frame.MarginLeft - frame.MarginRight + Tolerance * 2)
        {
            issues.Add(new("warning", [id], $"Text in '{shape.Name}' is wider than its shape (word wrap is off)."));
        }

        if (range.BoundLeft < -Tolerance || range.BoundTop < -Tolerance ||
            range.BoundLeft + range.BoundWidth > slideWidth + Tolerance || range.BoundTop + range.BoundHeight > slideHeight + Tolerance)
        {
            issues.Add(new("warning", [id], $"Text of '{shape.Name}' runs past the slide edge."));
        }

        CheckOrphans(shape, range, issues);

        var minSize = float.MaxValue;
        var runs = range.Runs.Count;
        for (var i = 1; i <= runs; i++)
        {
            var run = range.Runs[i, 1];
            if (!string.IsNullOrWhiteSpace(run.Text))
            {
                minSize = Math.Min(minSize, run.Font.Size);
            }
        }

        if (minSize < MinReadableFontSize)
        {
            issues.Add(new("info", [id], $"'{shape.Name}' uses a {minSize:0.#} pt font, which is hard to read when presented."));
        }
    }

    /// <summary>折行后最后一行只剩一两个字的段落：中文排版里很显眼，改写句子或调整文字框宽度就能消除。</summary>
    private static void CheckOrphans(Shape shape, TextRange2 range, List<Issue> issues)
    {
        var paragraphs = range.Paragraphs.Count;
        for (var i = 1; i <= paragraphs; i++)
        {
            var paragraph = range.Paragraphs[i, 1];
            var count = paragraph.Lines.Count;
            var last = count >= 2 ? paragraph.Lines[count, 1].Text.Trim() : "";
            var visible = last.Count(c => !char.IsWhiteSpace(c));
            if (visible is > 0 and <= OrphanChars)
            {
                issues.Add(new("warning", [shape.Id],
                    $"Paragraph {i} of '{shape.Name}' wraps so its last line is only '{last}'. Reword it a little or change the box width so the last line holds more."));
            }
        }
    }

    private static void CheckOverlaps(List<Box> boxes, List<Issue> issues, List<AnimFrame>? frames)
    {
        // 没有动画时只有一帧：静态版面
        IReadOnlyList<AnimFrame> moments = frames is { Count: > 1 } ? frames : [new AnimFrame("", 0, 0, true, new Dictionary<int, ShapeState>())];
        var last = moments[^1];
        for (var i = 0; i < boxes.Count; i++)
        {
            for (var j = i + 1; j < boxes.Count; j++)
            {
                var a = boxes[i];
                var b = boxes[j];

                // 找第一个两者同时可见且重叠的时刻；停在最终画面上的重叠不注明时刻
                AnimFrame? when = null;
                RectangleF ra = default, rb = default, overlap = default;
                foreach (var frame in moments.Where(f => f != last).Prepend(last))
                {
                    if (At(a, frame) is not { } rectA || At(b, frame) is not { } rectB)
                    {
                        continue;
                    }

                    var o = RectangleF.Intersect(rectA, rectB);
                    if (o.Width > Tolerance && o.Height > Tolerance)
                    {
                        (when, ra, rb, overlap) = (frame, rectA, rectB, o);
                        break;
                    }
                }

                if (when == null)
                {
                    continue;
                }

                var smaller = Math.Min(Area(ra), Area(rb));
                var ratio = smaller > 0 ? Area(overlap) / smaller : 0;
                var moment = when == last ? "" : $" at {when.Label}";

                if (a.HasText && b.HasText)
                {
                    issues.Add(new("warning", [a.Id, b.Id],
                        $"Text shapes '{a.Name}' and '{b.Name}' overlap ({ratio:P0} of the smaller one){moment}."));
                }
                else if (!ra.Contains(rb) && !rb.Contains(ra))
                {
                    // 完全包含通常是有意的叠放（如文字压在色块上），只报告部分重叠
                    issues.Add(new("info", [a.Id, b.Id],
                        $"'{a.Name}' and '{b.Name}' partially overlap ({ratio:P0} of the smaller one){moment}; fine if intentional."));
                }
            }
        }
    }

    /// <summary>压在图表坐标轴刻度文字上的文字框（通常是位置没算准的标注）。</summary>
    private static void CheckAxisLabels(List<Box> boxes, List<(Shape Chart, string Axis, RectangleF Rect)> bands, List<Issue> issues)
    {
        foreach (var box in boxes.Where(b => b.HasText))
        {
            foreach (var (chart, axis, rect) in bands)
            {
                var o = RectangleF.Intersect(box.Rect, rect);
                if (o.Width > Tolerance && o.Height > Tolerance)
                {
                    issues.Add(new("warning", [box.Id, chart.Id],
                        $"'{box.Name}' sits on the {axis} axis labels of chart '{chart.Name}'. Move it into the plot area or outside the chart."));
                }
            }
        }
    }

    /// <summary>形状在某一帧的位置；该帧不可见时返回 null。没有动画的形状始终在原位。</summary>
    private static RectangleF? At(Box box, AnimFrame frame)
    {
        if (!frame.States.TryGetValue(box.Id, out var state))
        {
            return box.Rect;
        }

        if (!state.Visible)
        {
            return null;
        }

        var width = box.Rect.Width * state.ScaleX;
        var height = box.Rect.Height * state.ScaleY;
        return new RectangleF(box.Rect.X + (box.Rect.Width - width) / 2 + state.Dx, box.Rect.Y + (box.Rect.Height - height) / 2 + state.Dy, width, height);
    }

    private static float Area(RectangleF rect) => rect.Width * rect.Height;

    /// <param name="Severity">warning：版面错误，要改；motion：动画播放时的问题，用 preview_animation 看；info：值得看一眼。</param>
    internal sealed record Issue(string Severity, int[] Shapes, string Message);

    private sealed record Box(int Id, string Name, RectangleF Rect, bool HasText);

    /// <summary>按 z 序（从下往上数）记下的一个形状：文字记实际排出的文字范围，遮挡物记形状本身。</summary>
    private sealed record Layer(int Z, int Id, string Name, RectangleF Bounds);
}
