using System.Drawing;
using PptMcp.Builders;

namespace PptMcp.Scoring;

/// <summary>
/// 单页评分，条目分三类（<see cref="MarkKind"/>）：
/// 错误是能验证的版面问题（溢出、遮挡、字太小、对比不够），必须改；动画问题要放一遍看；其余是需要结合用途和渲染图判断的观察。
/// 建议不计分，不预设某种风格更好；触发条件是查看提示，不能代替设计判断。阈值依据见 skills/ppt-design/references/scoring.md。
/// </summary>
internal static class SlideRules
{
    // 达到这个面积（pt²）的圆角矩形算"卡片"，更小的算标签
    private const float CardArea = 1500;
    private const float SmallMark = 100;

    // 背景大字和底色的对比度超过这个值就抢眼了（light2 在 light1 上约 1.3）
    private const double LoudBackgroundType = 1.6;

    // 数字尺度触发检查的阈值，不是字号上限
    public const float BigNumber = 54;
    private const float HugeNumber = 150;

    // 只起分隔作用的长线：比这短的是连接线、刻度、小色标
    private const float RuleLength = 120;

    // 淡色面：占页面这么大、叠在底色上对比不到 FaintField 的色块；内容离它的直边不到 HugGap 就像贴着一道缝
    private const float FieldShare = 0.06f;
    private const double FaintField = 1.5;
    private const float HugGap = 32;

    // 比这细的线条、轮廓在投影上就是"一笔细线"
    private const float ThinStroke = 2.5f;

    // 一页的主角：最大的色块、图片、图表或大字至少占页面这么多
    private const float HeroShare = 0.2f;

    private static readonly HashSet<string> CalmEffects = new(StringComparer.OrdinalIgnoreCase)
    {
        "Appear", "Fade", "FadedZoom", "Wipe", "Split", "Fly", "Float", "Ascend", "Descend", "Zoom", "Dissolve", "Peek", "RiseUp",
        "GrowShrink", "Transparency", "Darken", "Lighten", "Desaturate", "ChangeFillColor", "ChangeFontColor", "ChangeLineColor", "BrushOnColor",
    };

    private static readonly string[] CalmTransitions = ["fade", "cut", "push", "wipe", "split", "reveal", "uncover", "cover", "zoom", "morph", "pan"];

    public static Marks Evaluate(SlideFacts f)
    {
        var marks = new Marks();
        Errors(f, marks);
        Shapes(f, marks);
        Colors(f, marks);
        Text(f, marks);
        Numbers(f, marks);
        Lines(f, marks);
        Space(f, marks);
        Fields(f, marks);
        Depth(f, marks);
        Decorations(f, marks);
        Motion(f, marks);
        return marks;
    }

    public static bool IsCalmTransition(string name) => CalmTransitions.Any(t => name.StartsWith(t, StringComparison.OrdinalIgnoreCase));

    /// <summary>只起分隔作用的长横线、竖线（线条，或细得像线的色条）。表格、图表里的线不是单独的形状，不算。</summary>
    public static bool IsRule(Part p) =>
        (p.Kind == PartKind.Line || p.Kind == PartKind.Box && p.Text == null && p.FillRgb != null) &&
        Math.Min(p.Rect.Width, p.Rect.Height) < 2 && Math.Max(p.Rect.Width, p.Rect.Height) >= RuleLength;

    // 能验证的错误：check_slide 的警告、和底色对比不够的字、投影时读不清的小字
    private static void Errors(SlideFacts f, Marks marks)
    {
        foreach (var issue in f.Issues.Where(i => i.Severity == "warning"))
        {
            marks.Error(issue.Message, issue.Shapes);
        }

        // 对比度按文字底下实际垫着的颜色算：深色色面上的浅色字是对的，浅色色面上的灰字可能就太淡了
        foreach (var p in f.ReadableTexts.Where(p => f.Backdrop(p) is { } backdrop &&
            p.Text!.Runs.Any(r => r.Rgb is { } rgb && r.Units >= 3 && ColorTone.Contrast(rgb, backdrop) < 3)))
        {
            marks.Error($"low-contrast text in '{p.Name}' (below 3:1 against what is behind it): use dark1 / dark2 on light grounds, light1 on dark ones", [p.Id]);
        }

        var small = f.ReadableTexts.Where(p => p.Text!.MinSize < 12).ToList();
        if (small.Count > 0)
        {
            marks.Error($"{small.Min(p => p.Text!.MinSize):0.#} pt text is too small to read when projected (12 pt minimum, 16–18+ for body)", small.Select(p => p.Id));
        }
    }

    // 形状和颜色的比例连点缀一起算：点缀做成圆角卡片、发光、鲜艳大色块一样提示
    private static void Shapes(SlideFacts f, Marks marks)
    {
        var all = f.AllParts.ToList();
        var cards = all.Where(p => p.Rounded && p.Area >= CardArea).ToList();
        if (cards.Count >= 3)
        {
            marks.Note(
                $"{cards.Count} rounded-corner boxes: check whether the containers group related items and fit their content; spacing and alignment are alternatives",
                cards.Select(p => p.Id));
        }

        var pills = all.Where(p => p.Rounded && p.Area < CardArea).ToList();
        if (pills.Count >= 4)
        {
            marks.Note($"{pills.Count} rounded tags/pills: check whether the containers help identify categories or states", pills.Select(p => p.Id));
        }

        // 一排同样大小、有底色或边框的方块：卡片网格。有连接线的是流程图、示意图，不算
        var diagram = all.Any(p => p.Kind == PartKind.Line && !IsRule(p));
        var grid = diagram ? null : all
            .Where(p => p.Kind == PartKind.Box && p.Area >= 6000 && (p.FillRgb != null || p.LineRgb != null))
            .GroupBy(p => (MathF.Round(p.Rect.Width / 8), MathF.Round(p.Rect.Height / 8)))
            .FirstOrDefault(g => g.Count() >= 3);
        if (grid != null)
        {
            marks.Note($"{grid.Count()} same-size boxes in a grid: useful for comparable items; check whether unequal content needs different sizing or another representation",
                grid.Select(p => p.Id));
        }

        var bars = all.Where(bar => IsSideBar(bar, all)).ToList();
        marks.When(bars.Count >= 2, "colored bar on the left edge of a card or text block: check whether it provides a useful category, state or brand cue", bars.Select(p => p.Id));

        var effects = all.Where(p => p.Effects > 0).ToList();
        marks.When((effects.Sum(p => p.Effects)) > 0, "shadow / glow / soft edge / reflection / bevel: check whether the effects express depth or style without competing with the subject", effects.Select(p => p.Id));

        var gradients = all.Where(p => p.Gradient && p.Area < 0.6f * f.Area).ToList();
        marks.When(gradients.Count > 0, "gradient fill on a shape: check contrast and whether the gradient supports the intended material, depth or mood", gradients.Select(p => p.Id));
    }

    // 细长的竖条（宽 ≤ 8，高 ≥ 24），紧贴在一个卡片或文字块的左边
    private static bool IsSideBar(Part bar, List<Part> parts) =>
        bar.Kind == PartKind.Box && bar.Text == null && bar.FillRgb != null &&
        bar.Rect.Width <= 8 && bar.Rect.Height >= 24 &&
        parts.Any(o => o != bar && o.Kind is PartKind.Box or PartKind.Text &&
            o.Rect.Left >= bar.Rect.Left - 2 && o.Rect.Left <= bar.Rect.Right + 12 &&
            Overlap(o.Rect.Top, o.Rect.Bottom, bar.Rect.Top, bar.Rect.Bottom) >= 0.6f * bar.Rect.Height);

    private static float Overlap(float a1, float a2, float b1, float b2) => Math.Max(0, Math.Min(a2, b2) - Math.Max(a1, b1));

    private static void Colors(SlideFacts f, Marks marks)
    {
        var families = HueFamilies(f);
        if (families.Count > 3)
        {
            marks.Note(
                $"{families.Count} different vivid hues on one slide: check that colors have stable roles in categories, hierarchy or brand expression");
        }

        var vividArea = f.AllParts.Concat(f.MasterParts)
            .Where(p => f.SeenFill(p) is { } rgb && ColorTone.HueFamily(rgb) != null && p.Kind is PartKind.Box or PartKind.Text)
            .Sum(p => Math.Min(p.Area, f.Area));
        if (vividArea > 0.3f * f.Area && !f.IsStatement)
        {
            marks.Note($"vivid color fills cover {vividArea / f.Area:P0} of the slide: check that the intended focal point and text remain clear; vivid brand layouts can be appropriate");
        }

        if (f.BackgroundGradient is var (fore, back) && (ColorTone.HueFamily(fore) != null || ColorTone.HueFamily(back) != null || ColorTone.Contrast(fore, back) > 1.3))
        {
            marks.Note("strong or colored gradient background: inspect text contrast across the gradient and whether it supports the intended visual direction");
        }
    }

    /// <summary>页面上用到的鲜艳色相：底色、线条、文字（至少几个字）都算。</summary>
    public static HashSet<int> HueFamilies(SlideFacts f)
    {
        var families = new HashSet<int>();
        foreach (var part in f.AllParts)
        {
            AddHue(families, part.Area >= SmallMark ? f.SeenFill(part) : null);
            AddHue(families, part.LineRgb);
            foreach (var run in part.Text?.Runs ?? [])
            {
                AddHue(families, run.Units >= 2 ? run.Rgb : null);
            }
        }

        return families;
    }

    private static void AddHue(HashSet<int> families, int? rgb)
    {
        if (rgb is { } value && ColorTone.HueFamily(value) is { } family)
        {
            families.Add(family);
        }
    }

    private static void Text(SlideFacts f, Marks marks)
    {
        var body = f.Texts.Where(p => !p.IsTitle).ToList();
        var units = body.Sum(p => p.Text!.Units);
        marks.When(units > 120, $"{units} words/characters besides the title: check the reading load for this delivery mode; " +
            "spoken slides may move detail to notes, while reading documents need enough context on the page");

        var sizes = f.Texts.SelectMany(p => p.Text!.Runs).Select(r => MathF.Round(r.Size)).Distinct().Count();
        marks.When(sizes > 4, $"{sizes} different font sizes: check that sizes correspond to recognizable hierarchy levels");

        var longest = body.Select(p => p.Text!.Bullets).DefaultIfEmpty(0).Max();
        marks.When(longest > 5, $"a list of {longest} bullets: check reading load; group, use a table or split only if it helps the task");
        marks.When((body.Sum(p => p.Text!.LongBullets)) > 0, "bullets longer than about two lines: check whether the context is necessary for independent reading");
    }

    // 列出多个放大的数字，由设计者判断它们是否支持指标比较或叙事
    private static void Numbers(SlideFacts f, Marks marks)
    {
        var big = f.Numbers(BigNumber).ToList();
        if (big.Count >= 2)
        {
            marks.Note($"{big.Count} oversized numbers on one slide: check whether they are comparable metrics with clear labels and units, " +
                "or whether one should lead; a chart is another way to show differences", big.Select(p => p.Id));
        }

        var huge = big.Where(p => p.Text!.MaxSize > HugeNumber).ToList();
        marks.When(huge.Count > 0, "a number over 150 pt: check whether this scale fits the intended emphasis and leaves its meaning clear", huge.Select(p => p.Id));
    }

    // 列出重复的分隔线；它们可能用于分组、导航或品牌。母版上显示到这页的也算
    private static void Lines(SlideFacts f, Marks marks)
    {
        var rules = f.AllParts.Concat(f.MasterParts).Where(IsRule).ToList();
        var count = Enumerable.Range(0, rules.Count).Count(i => !rules.Take(i).Any(earlier => Paired(earlier, rules[i])));
        marks.When(count > 1,
            $"{count} long rules on this slide (the master's included): check whether the lines support grouping, navigation or visual identity. " +
            "Spacing and alignment are alternatives if the lines fragment the page",
            rules.Where(r => f.AllParts.Contains(r)).Select(p => p.Id));
    }

    // 报纸刊头那种一粗一细、紧挨着的两条平行线是一个整体，算一条
    private static bool Paired(Part a, Part b)
    {
        var horizontal = a.Rect.Width >= a.Rect.Height;
        if (horizontal != b.Rect.Width >= b.Rect.Height)
        {
            return false;
        }

        return horizontal
            ? Math.Abs(a.Rect.Top - b.Rect.Top) <= 12 && a.Rect.Left < b.Rect.Right && b.Rect.Left < a.Rect.Right
            : Math.Abs(a.Rect.Left - b.Rect.Left) <= 12 && a.Rect.Top < b.Rect.Bottom && b.Rect.Top < a.Rect.Bottom;
    }

    private static void Space(SlideFacts f, Marks marks)
    {
        var content = f.Parts
            .Where(p => !p.IsTitle && p.Kind is not (PartKind.Other or PartKind.Furniture) && p.Area < 0.6f * f.Area && p.Rect.Top < f.Height - 40)
            .ToList();
        if (!f.IsStatement && content.Count > 0)
        {
            var gap = f.Height - 50 - content.Max(p => p.Rect.Bottom);
            marks.When(gap > 90,
                $"content stops {gap:0} pt above the bottom margin, leaving an empty band: lay it out wider, add the evidence the slide is missing, " +
                "or merge the slide with a neighbor; on a side-title page or a short list the space can stay. Don't inflate type or numbers to fill it");
        }

        var drifting = f.Texts.Where(p => p.Text!.MaxSize >= 60)
            .Select(big => (Big: big, Caption: CaptionBelow(big, f)))
            .Where(g => g.Caption is { } caption && caption.Text!.BoundTop - GlyphBottom(g.Big) > 90)
            .ToList();
        marks.When(drifting.Count > 0,
            "a big number or title sits more than 90 pt above the line that explains it, so they read as two separate things: move the line up to about 30–64 pt below the glyphs",
            drifting.SelectMany(g => new[] { g.Big.Id, g.Caption!.Id }));

        // 只数成段的文字和图片、图表、表格；按数据摆放的示意图形状和短标签本来就不在栏线上
        var edges = Cluster(f.Parts
            .Where(p => p.Rect.Left > 1 && !IsChartAnnotation(p, f.Parts) &&
                (p.Kind is PartKind.Picture or PartKind.Chart or PartKind.Table or PartKind.Diagram or PartKind.Media || p.Text is { Units: >= 6 }))
            .Select(p => p.VisualLeft));
        marks.When(edges > 4, $"text blocks and visuals start at {edges} different left edges: check whether these edges express intentional groups; align related elements where it improves reading");

        var offCenter = OffCenterRows(f).ToList();
        marks.When(offCenter.Count > 0,
            "row text sits off-center between the rules above and below it (stuck to the top of its row): compute the row height and use verticalAnchor middle (layout.md)",
            offCenter.SelectMany(row => row));

        var halfEmpty = f.Parts.Where(p => p.Kind == PartKind.Box && (p.FillRgb != null || p.LineRgb != null) && p.Text is { AnchoredTop: true } t &&
            p.Rect.Height >= 60 && t.BoundBottom - t.BoundTop < 0.5f * p.Rect.Height).ToList();
        marks.When(halfEmpty.Count > 0, "text fills only the top of its box, the bottom half is empty: size the box to the content",
            halfEmpty.Select(p => p.Id));

        var crowded = f.Parts.Where(p => p.Kind is not (PartKind.Other or PartKind.Furniture) && CrowdsEdge(p, f)).ToList();
        marks.When(crowded.Count > 0, "element closer than 24 pt to the slide edge without bleeding off it: keep the 60 pt margin or let it bleed",
            crowded.Select(p => p.Id));
    }

    /// <summary>
    /// 分行版式里文字贴在行顶的行：相邻两条横线之间的所有文字合在一起看，上面空隙和下面空隙差得多。
    /// 按行合起来看，编号和主句顶端对齐这类排法不算。返回每个这样的行里的文字形状。
    /// </summary>
    private static IEnumerable<List<int>> OffCenterRows(SlideFacts f)
    {
        var rules = f.Parts.Where(p => p.Kind == PartKind.Line && p.Rect.Height < 1 && p.Rect.Width >= 200).OrderBy(p => p.Rect.Top).ToList();
        for (var i = 0; i + 1 < rules.Count; i++)
        {
            var (upper, lower) = (rules[i], rules[i + 1]);
            var texts = f.Texts.Where(p => !p.IsTitle && p.FillRgb == null && p.Text!.BoundBottom > p.Text.BoundTop &&
                p.Text.BoundTop >= upper.Rect.Top - 1 && p.Text.BoundBottom <= lower.Rect.Top + 1 &&
                Overlap(p.Rect.Left, p.Rect.Right, upper.Rect.Left, upper.Rect.Right) > 0).ToList();
            if (texts.Count == 0)
            {
                continue;
            }

            var gapAbove = texts.Min(p => p.Text!.BoundTop) - upper.Rect.Top;
            var gapBelow = lower.Rect.Top - texts.Max(p => p.Text!.BoundBottom);
            if (Math.Abs(gapAbove - gapBelow) > 16 && Math.Max(gapAbove, gapBelow) > 2 * Math.Max(1, Math.Min(gapAbove, gapBelow)))
            {
                yield return texts.Select(p => p.Id).ToList();
            }
        }
    }

    /// <summary>大字正下方、和它左右有重叠的第一段正文（说明它的那句话）；更小的注释、出处不算。</summary>
    private static Part? CaptionBelow(Part big, SlideFacts f) =>
        f.Texts
            .Where(p => p.Text!.MaxSize is > 14 and < 60 && p.Text.BoundTop >= big.Text!.BoundBottom - 1 &&
                Overlap(p.Rect.Left, p.Rect.Right, big.Rect.Left, big.Rect.Right) > 0)
            .MinBy(p => p.Text!.BoundTop);

    // 数字没有下伸部分，字形底部大约在文字边界底部往上 0.22 个字号的地方
    private static float GlyphBottom(Part big) => big.Text!.BoundBottom - 0.22f * big.Text.MaxSize;

    // 图表上的短标注不算独立的对齐线
    private static bool IsChartAnnotation(Part part, List<Part> parts) =>
        part.Text is { Units: <= 20 } &&
        parts.Any(c => c.Kind == PartKind.Chart && c.Rect.Contains(part.Rect.Left + part.Rect.Width / 2, part.Rect.Top + part.Rect.Height / 2));

    private static bool CrowdsEdge(Part p, SlideFacts f)
    {
        static bool Near(float distance, float limit) => distance is > 1 and < 24 && distance < limit;
        var r = p.Rect;
        return Near(r.Left, 24) || Near(f.Width - r.Right, 24) || Near(r.Top, 16) || Near(f.Height - r.Bottom, 16);
    }

    private static int Cluster(IEnumerable<float> values)
    {
        var clusters = 0;
        var last = float.NegativeInfinity;
        foreach (var value in values.Order())
        {
            if (value - last > 4)
            {
                clusters++;
            }

            last = value;
        }

        return clusters;
    }

    // 和底色只差一点的色面，直边贴着内容时像一道缝、一张没对齐的纸（侧栏淡色面边上 12 pt 就是年份）。深色块、强调色块的边是有意的，不查
    private static void Fields(SlideFacts f, Marks marks)
    {
        var paper = f.BackgroundRgb ?? 0xFFFFFF;
        var faint = f.MasterParts.Concat(f.AllParts)
            .Where(p => p.Kind == PartKind.Box && p.Text == null && p.Effects == 0 && p.Area >= FieldShare * f.Area && p.Area < 0.9f * f.Area &&
                f.SeenFill(p) is { } seen && ColorTone.Contrast(seen, paper) < FaintField)
            .ToList();
        var content = f.Parts.Where(p => p.Kind is PartKind.Text or PartKind.Chart or PartKind.Table or PartKind.Picture or PartKind.Diagram).ToList();

        static bool Inside(float edge, float size) => edge > 2 && edge < size - 2;
        static bool Hugs(float gap) => gap is >= -1 and < HugGap;
        bool Near(Part c, RectangleF r) =>
            Overlap(c.Rect.Top, c.Rect.Bottom, r.Top, r.Bottom) > 0 &&
                (Inside(r.Right, f.Width) && Hugs(c.VisualLeft - r.Right) || Inside(r.Left, f.Width) && Hugs(r.Left - c.Rect.Right)) ||
            Overlap(c.Rect.Left, c.Rect.Right, r.Left, r.Right) > 0 && Inside(r.Bottom, f.Height) && Hugs((c.Text?.BoundTop ?? c.Rect.Top) - r.Bottom);

        var hugging = faint.SelectMany(field => content.Where(c => Near(c, field.Rect)).Select(c => (Field: field, Content: c))).ToList();
        var names = string.Join(", ", hugging.Select(h => $"'{h.Field.Name}'").Distinct());
        marks.When(hugging.Count > 0,
            $"content runs within 32 pt of the straight edge of the faint color field {names} (on the slide or its layout): an edge barely darker than the paper " +
            "reads as a stray line or a misaligned sheet. Keep content 40+ pt from the edge, make the field a clear block, or drop it",
            hugging.SelectMany(h => f.AllParts.Contains(h.Field) ? new[] { h.Field.Id, h.Content.Id } : [h.Content.Id]).Distinct());
    }

    /// <summary>
    /// 线条感：空心描边框、带一圈细边的色块和细连线占了画面的主要部分，填充的面却很少。PowerPoint 默认给新形状描一圈细边，
    /// 不去掉时每个色块都带着它。整页读起来像线框图、手绘草稿。
    /// </summary>
    public static IEnumerable<Part> Strokes(SlideFacts f) =>
        f.AllParts.Where(p =>
            p.Kind == PartKind.Line && !IsRule(p) && p.LineWidth < ThinStroke ||
            p.Kind is PartKind.Box or PartKind.Text && p.LineRgb != null && p.LineWidth < ThinStroke && p.Area >= SmallMark && !IsRule(p));

    /// <summary>页上最大的"面"：有填充的色块、图片、图表、表格、图示、大字（96pt 以上按文字框算）占页面的比例。</summary>
    public static float HeroShareOf(SlideFacts f) =>
        f.AllParts.Where(p =>
                p.Kind is PartKind.Picture or PartKind.Chart or PartKind.Table or PartKind.Diagram or PartKind.Media ||
                p.Kind is PartKind.Box or PartKind.Text && p.FillRgb != null && p.Opacity >= 0.3f ||
                p.Text is { } t && t.MaxSize >= 96)
            .Select(p => Math.Min(p.Area, f.Area) / f.Area)
            .DefaultIfEmpty(0)
            .Max();

    /// <summary>平：背景素面，也没有一个占到五分之一页面的面。</summary>
    public static bool IsFlat(SlideFacts f) => !f.HasBackgroundLayer && HeroShareOf(f) < HeroShare;

    // 线条感和平：都不是错误，但用户最常抱怨"扁、像线框、像 Markdown"的就是这两种页
    private static void Depth(SlideFacts f, Marks marks)
    {
        var strokes = Strokes(f).ToList();
        var hollow = strokes.Where(p => p.Kind == PartKind.Box && p.FillRgb == null && p.Area >= CardArea).ToList();
        var ringed = strokes.Where(p => p.Kind is PartKind.Box or PartKind.Text && p.FillRgb != null).ToList();
        var filled = f.AllParts.Count(p => p.Kind is PartKind.Box or PartKind.Text && p.FillRgb != null && p.LineRgb == null && p.Area >= CardArea ||
            p.Kind is PartKind.Picture or PartKind.Chart or PartKind.Table);

        marks.When(ringed.Count >= 2,
            $"{ringed.Count} filled shapes also carry a thin outline: a fill plus a hairline ring reads as an old-Office or wireframe drawing. " +
            "Drop the outline (lineColor none) and separate shapes by fill, tone and elevation",
            ringed.Select(p => p.Id));
        marks.When(strokes.Count >= 6 && strokes.Count > 2 * filled,
            $"{strokes.Count} thin lines and outlined boxes against {filled} filled areas: the page reads as a line drawing. " +
            "Turn boxes into filled blocks, make connectors few and thick (3pt+, accent) or replace them with chevrons and adjacency (references/visual-system.md)",
            strokes.Select(p => p.Id));
        marks.When(hollow.Count >= 2 && strokes.Count < 6,
            $"{hollow.Count} empty outlined boxes: outline-only containers read as a wireframe. Fill them (light2, a tint, or white on a tinted ground with elevation)",
            hollow.Select(p => p.Id));

        if (f.AllParts.Any())
        {
            var share = HeroShareOf(f);
            marks.When(!f.HasBackgroundLayer && share < HeroShare,
                $"bare background and the largest shape, picture or chart covers only {share:P0} of the slide: nothing leads and the page reads flat. " +
                "Give it one hero (a color field, a large picture or chart, oversized type) covering about a third of the page, or a background layer");
        }
    }

    private static void Decorations(SlideFacts f, Marks marks)
    {
        var decor = f.Parts.Count(p => p.Kind == PartKind.Box && p.Text == null && p.Area >= SmallMark && p.Area < 0.6f * f.Area) + f.Decor.Count + f.MasterDecor;
        marks.When(decor > 6, $"{decor} decorative shapes: decoration should stay a quiet accent, not compete with the content");

        // 背景上的大号淡字要淡：和底色几乎分不出来，只在第二眼看到
        var loud = f.Decor.Where(p => p.Text is { } text && text.MaxSize >= 120 && f.Backdrop(p) is { } backdrop &&
            text.Runs.Any(r => r.Rgb is { } rgb && ColorTone.Contrast(rgb, backdrop) > LoudBackgroundType)).ToList();
        marks.When(loud.Count > 0, "oversized background type is too dark for a subtle backdrop: check whether it should lead or recede; reduce contrast if it competes with essential text", loud.Select(p => p.Id));
    }

    // 动画问题不计分：效果合不合适、顺序对不对要放一遍才知道，这里只列出值得用 preview_animation 核对的地方
    private static void Motion(SlideFacts f, Marks marks)
    {
        foreach (var issue in f.Issues.Where(i => i.Severity == "motion"))
        {
            marks.Motion(issue.Message, issue.Shapes);
        }

        var flashy = f.Effects.Where(e => e.Kind != AnimKind.Motion && !CalmEffects.Contains(e.Effect)).ToList();
        if (flashy.Count > 0)
        {
            marks.Motion($"effects that draw attention to themselves ({string.Join(", ", flashy.Select(e => e.Effect).Distinct())}): " +
                "keep them only if the movement itself explains something", flashy.Select(e => e.ShapeId).OfType<int>());
        }

        var clicks = f.Effects.Count(e => e.Trigger == MsoAnimTriggerType.msoAnimTriggerOnPageClick);
        if (clicks > 8)
        {
            marks.Motion($"{clicks} clicks to get through one slide: chain steps that belong together with withPrevious / afterPrevious, and show chart axes from the start (animateBackground false)");
        }

        if (f.Effects.Count(e => e.Kind is AnimKind.Enter or AnimKind.Exit && e.Duration > 1.5f) is > 0 and var slow)
        {
            marks.Motion($"{slow} entrance/exit effects slower than 1.5 s: 0.3–0.8 s keeps the talk moving");
        }

        if (f.Effects.Count(e => e.RepeatUntilNext || e.Repeat > 1) > 0)
        {
            marks.Motion("repeating animation keeps pulling attention away from the speaker");
        }

        if (f.Transition is { } transition && !IsCalmTransition(transition))
        {
            marks.Motion($"transition '{transition}' calls attention to itself: keep it only where the change of slide means something");
        }
    }
}
