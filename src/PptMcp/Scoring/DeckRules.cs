using System.Text.RegularExpressions;

namespace PptMcp.Scoring;

/// <summary>
/// 整篇观察：版式重复、标题位置、切换和字体是否统一、全篇配色、视觉元素的比例、大数字和母版横线用了多少页、背景是否全程素净、连续的平页和线条页，以及常见的 AI 模板痕迹。
/// 与单页一样按内容和用途判断，不累计审美分数。
/// </summary>
internal static partial class DeckRules
{
    public static Marks Evaluate(IReadOnlyList<SlideFacts> slides)
    {
        var marks = new Marks();
        if (slides.Count == 0)
        {
            return marks;
        }

        Repetition(slides, marks);
        Consistency(slides, marks);
        Variety(slides, marks);
        Flatness(slides, marks);
        Devices(slides, marks);
        TemplateTells(slides, marks);
        Pacing(slides, marks);
        return marks;
    }

    private static void Repetition(IReadOnlyList<SlideFacts> slides, Marks marks)
    {
        // 用平滑切换连起来的两页本来就该一样（同一个东西变了），不算重复
        var signatures = slides.Select(Signature).ToList();
        int pairs = 0, runs = 0, run = 1;
        for (var i = 1; i < signatures.Count; i++)
        {
            var morph = slides[i].Transition?.StartsWith("morph", StringComparison.OrdinalIgnoreCase) == true;
            run = signatures[i] == signatures[i - 1] && !morph ? run + 1 : 1;
            pairs += run >= 2 ? 1 : 0;
            runs += run == 3 ? 1 : 0;
        }

        marks.When((pairs) > 0, "adjacent slides with the same layout skeleton: keep it for related cases or comparisons; change it when the content relationship changes");
        marks.When((runs) > 0, "three or more slides in a row look the same: check whether the repetition supports comparison, sequence or navigation");
    }

    // 版式名 + 每个内容元素的类型和所在的大致格子
    private static string Signature(SlideFacts f) =>
        f.Layout + "|" + string.Join(",", f.Parts
            .Where(p => !p.IsTitle && p.Kind is not (PartKind.Other or PartKind.Furniture))
            .Select(p => $"{p.Kind}@{(int)(p.Rect.Left / 72)}:{(int)(p.Rect.Top / 90)}")
            .Order());

    private static void Consistency(IReadOnlyList<SlideFacts> slides, Marks marks)
    {
        var titles = slides.Where(f => f.Title != null).Select(f => (f.Index, f.Title!.Rect)).ToList();
        if (titles.Count >= 3)
        {
            var left = Median(titles.Select(t => t.Rect.Left));
            var top = Median(titles.Select(t => t.Rect.Top));
            var moved = titles.Count(t => Math.Abs(t.Rect.Left - left) > 6 || Math.Abs(t.Rect.Top - top) > 6);
            marks.When((moved) > 0, "slide titles in different positions: check whether positions follow page roles or image composition; align those serving the same role");
        }

        // 封面、大字页、整页或半页的画上，标题要写在画留出的空白里，本来就不在母版标题的位置
        var drawnTitles = slides.Count(f => f.Title == null && !f.IsStatement && !f.HasLargePicture &&
            f.Texts.Any(p => p.Rect.Top < 110 && p.Text!.MaxSize is >= 24 and < 60));
        marks.When((titles.Count > 0 ? drawnTitles : 0) > 0, "a title drawn as a text box on a blank layout: check its relationship to the page composition; use a master title when consistent navigation helps");

        // 平滑切换是给"同一个东西变了"用的，不算一种风格
        var transitions = slides.Select(f => f.Transition).OfType<string>().Where(t => !t.StartsWith("morph", StringComparison.OrdinalIgnoreCase))
            .Distinct(StringComparer.OrdinalIgnoreCase).Count();
        if (transitions > 2)
        {
            marks.Motion($"{transitions} different transitions: a change of transition reads as a change of meaning. Give each one a job (sections, continuity) or use one");
        }

        var fonts = slides.SelectMany(f => f.Texts).SelectMany(p => p.Text!.Fonts).Distinct(StringComparer.OrdinalIgnoreCase).Count();
        marks.When(fonts > 4, $"{fonts} font families: check whether they have distinct roles such as headings, body, code or language");

        var hues = slides.SelectMany(SlideRules.HueFamilies).Distinct().Count();
        marks.When(hues > 3, $"{hues} different vivid hues across the deck: keep category and brand meanings consistent; multiple colors can be appropriate");
    }

    private static void Variety(IReadOnlyList<SlideFacts> slides, Marks marks)
    {
        var visual = slides.Count(f => f.HasVisual);
        if (slides.Count >= 4 && visual < 0.3 * slides.Count)
        {
            marks.Note($"only {visual} of {slides.Count} slides show a chart, table, picture or diagram: check whether visuals would explain relationships; text-led reading or speaking decks may be intentional");
        }

        bool Dressed(SlideFacts f) =>
            f.TexturedBackground || f.MasterDecor > 0 || f.Decor.Count > 0 ||
            f.Parts.Any(p => p.Kind == PartKind.Picture || (p.Kind == PartKind.Box && p.FillRgb != null && p.Area >= 0.25f * f.Area));
        var dressed = slides.Count(Dressed);
        var layered = slides.Count(f => f.HasBackgroundLayer);
        if (dressed == 0 && slides.Count >= 3)
        {
            marks.Note("every slide has a bare background: fine if that is the chosen style; otherwise consider a background treatment per kind of page (references/backgrounds.md)");
        }
        else if (slides.Count >= 5 && layered < 0.25 * slides.Count)
        {
            marks.Note($"only {layered} of {slides.Count} slides have anything on the background: if the pages blur into one another, " +
                "give statement pages a different ground from content pages (references/backgrounds.md)");
        }
    }

    // 连着几页都"平"或者"线条感"重：整份稿会被读成线框图、Markdown
    private static void Flatness(IReadOnlyList<SlideFacts> slides, Marks marks)
    {
        var run = 0;
        var longest = 0;
        foreach (var f in slides)
        {
            run = SlideRules.IsFlat(f) ? run + 1 : 0;
            longest = Math.Max(longest, run);
        }

        marks.When(longest >= 3, $"{longest} flat slides in a row (bare background, nothing covering a fifth of the page): " +
            "break the run with a color-field, full-picture or big-number page, or give content pages a background layer (references/visual-system.md)");

        var lined = slides.Count(f => SlideRules.Strokes(f).Count() >= 6);
        marks.When(slides.Count >= 3 && lined >= 0.4 * slides.Count,
            $"{lined} of {slides.Count} slides are drawn mostly with thin lines and outlines: the deck reads as a sketch. Use filled blocks and few thick connectors");
    }

    // 重复的手法可能承担叙事或导航：列出数量，交给设计者判断
    private static void Devices(IReadOnlyList<SlideFacts> slides, Marks marks)
    {
        var bigNumbers = slides.Count(f => f.Numbers(96).Any());
        marks.When(bigNumbers > 1,
            $"big numbers (96 pt and up) on {bigNumbers} slides: check whether each large number carries a distinct point or supports a consistent metric sequence; no fixed page limit applies");

        var ruled = slides.Count(f => f.MasterParts.Any(SlideRules.IsRule));
        marks.When(slides.Count >= 3 && ruled >= 0.6 * slides.Count,
            $"a rule from the master or layout runs across {ruled} of {slides.Count} slides (a base or head rule): check whether the repeated rule supports navigation or visual identity; remove it if it distracts");
    }

    private static void TemplateTells(IReadOnlyList<SlideFacts> slides, Marks marks)
    {
        var texts = slides.SelectMany(f => f.AllParts.Where(p => p.Text != null && p.Kind != PartKind.Furniture).Select(p => (Slide: f, Part: p, Text: p.Text!.Text.Trim()))).ToList();
        var cjk = texts.Sum(t => CjkPattern().Count(t.Text));
        var chinese = cjk > 0.5 * Math.Max(1, texts.Sum(t => t.Part.Text!.Units));

        var pageNumbers = texts.Where(t => PageNumberPattern().IsMatch(t.Text)).ToList();
        marks.When(pageNumbers.Count > 0, "hand-made page numbers like '03 / 10': use the slide number placeholder (update_slide slideNumber) or none",
            pageNumbers.Select(t => t.Part.Id));

        var eyebrows = chinese ? texts.Where(t => t.Part.Text!.MaxSize <= 20 && EyebrowPattern().IsMatch(t.Text)).ToList() : [];
        marks.When(eyebrows.Count > 0, "English decoration labels (PART 01, CONTENTS…) in a Chinese deck: check audience, navigation and brand needs before keeping or removing them", eyebrows.Select(t => t.Part.Id));

        var spaced = texts.Where(t => SpacedPattern().IsMatch(t.Text)).ToList();
        marks.When(spaced.Count > 0, "letters spread with spaces ('成 分 构 成'): remove the spaces; use Font.Spacing if needed", spaced.Select(t => t.Part.Id));

        var superscripts = texts.Where(t => SuperscriptPattern().IsMatch(t.Text)).ToList();
        marks.When(superscripts.Count > 0, "Unicode superscript digits (10¹⁵) mix fonts: write 10[15]{sup}", superscripts.Select(t => t.Part.Id));

        var titles = slides.Select(f => f.Title?.Text!.Text.Trim()).OfType<string>().ToList();
        if (titles.Count >= 4 && titles.Count(t => ColonTitlePattern().IsMatch(t)) > 0.5 * titles.Count)
        {
            marks.Note("most titles follow the 'X: Y' pattern: check whether it helps navigation or merely repeats a sentence template");
        }

        var closing = slides.Where(f => f.Texts.Sum(p => p.Text!.Units) <= 10 && f.Texts.Any(p => ClosingPattern().IsMatch(p.Text!.Text))).ToList();
        marks.When(closing.Count > 0, "a 'thank you' / Q&A slide: check whether discussion or acknowledgment is part of the event; a conclusion or discussion prompt is another option");
    }

    private static float Median(IEnumerable<float> values)
    {
        var sorted = values.Order().ToList();
        return sorted[sorted.Count / 2];
    }

    [GeneratedRegex(@"[\p{IsCJKUnifiedIdeographs}]")]
    private static partial Regex CjkPattern();

    [GeneratedRegex(@"^\s*\d{1,3}\s*[/／|]\s*\d{1,3}\s*$")]
    private static partial Regex PageNumberPattern();

    [GeneratedRegex(@"^(?=.*[A-Z]{3})[A-Z0-9 ./·&|—-]{4,}$")]
    private static partial Regex EyebrowPattern();

    [GeneratedRegex(@"(\p{IsCJKUnifiedIdeographs} ){3,}\p{IsCJKUnifiedIdeographs}")]
    private static partial Regex SpacedPattern();

    [GeneratedRegex(@"[\p{IsSuperscriptsandSubscripts}¹²³]")]
    private static partial Regex SuperscriptPattern();

    [GeneratedRegex(@"^[^：:]{1,12}[：:]")]
    private static partial Regex ColonTitlePattern();

    [GeneratedRegex(@"谢谢|感谢|致谢|thank|Q\s*&\s*A|问答", RegexOptions.IgnoreCase)]
    private static partial Regex ClosingPattern();

    // 现场讲的稿子一次全出，放映起来和翻 PDF 一样。阅读稿不加逐步动画是对的，所以只列为待核对的 motion 条目
    private static void Pacing(IReadOnlyList<SlideFacts> slides, Marks marks)
    {
        if (slides.Count < 4)
        {
            return;
        }

        static bool Morph(SlideFacts f) => f.Transition?.StartsWith("morph", StringComparison.OrdinalIgnoreCase) == true;
        static int Lines(Part p) => p.Text!.Text.Split(new[] { '\r', '\n', '\v' }, StringSplitOptions.RemoveEmptyEntries).Count(l => l.Trim().Length > 0);

        // 逐项讲的页：一段多行的文字、图表，或四块以上并列的内容
        static bool Stepwise(SlideFacts f) => !f.IsStatement &&
            (f.Parts.Any(p => p.Kind == PartKind.Chart) ||
             f.Texts.Any(p => !p.IsTitle && Lines(p) >= 3) ||
             f.Parts.Count(p => !p.IsTitle && p.Kind is not (PartKind.Other or PartKind.Furniture or PartKind.Line)) >= 4);

        if (!slides.Any(f => f.Effects.Count > 0 || Morph(f)))
        {
            marks.Motion("no slide has a build or a Morph transition: presented live, every slide appears all at once, like paging through a PDF. " +
                "For a talk, plan what appears on each click (ppt-motion skill) and add element animations; for a reading deck this is fine");
            return;
        }

        var still = slides.Where(f => Stepwise(f) && f.Effects.Count == 0).Select(f => f.Index).ToList();
        var stepwise = slides.Count(Stepwise);
        if (still.Count >= 2 && still.Count * 2 >= stepwise)
        {
            marks.Motion($"slides {string.Join(", ", still)} hold lists, charts or several blocks but show everything at once: " +
                "if they are presented, build them in speaking order (paragraph / category builds, one block per click)");
        }
    }
}
