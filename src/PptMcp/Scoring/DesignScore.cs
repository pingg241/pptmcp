namespace PptMcp.Scoring;

/// <summary>
/// 按错误、动画和设计观察汇总。审美建议不累计分数，不据此评价风格优劣。
/// 只评部分页时不做整篇检查；status 只表示是否检出错误。
/// </summary>
internal static class DesignScore
{
    public static object Run(Presentation presentation, IReadOnlyList<int>? indexes)
    {
        var wholeDeck = indexes == null;
        var facts = (indexes ?? Enumerable.Range(1, presentation.Slides.Count).ToList())
            .Select(i => SlideFacts.Read(presentation, presentation.Slides[i]))
            .ToList();

        var evaluated = facts.Select(f => (Slide: f.Index, Marks: SlideRules.Evaluate(f))).ToList();
        var deck = wholeDeck ? DeckRules.Evaluate(facts) : new Marks();

        var slides = evaluated.Select(e => new { slide = e.Slide, items = Suggestions(e.Marks) }).ToList();
        var errors = Listed(evaluated, deck, MarkKind.Error);
        var motion = Listed(evaluated, deck, MarkKind.Motion);
        return new
        {
            errors,
            motion,
            status = errors.Count > 0 ? "needs fixes" : "reviewed",
            note = "errors locate potential delivery problems: inspect them with render_slide and fix unintended defects. " +
                "motion lists animation steps to check with preview_animation. " +
                "deck and slides contain observations, not aesthetic grades. Keep or change a design according to the audience, content, brand and rendered result; " +
                "a reviewed status means no errors were detected, not that the design or content is approved.",
            deck = wholeDeck ? Suggestions(deck) : null,
            slides,
        };
    }

    // 保持检查顺序，不按某种审美的扣分权重排序
    private static List<object> Suggestions(Marks marks) =>
        marks.OfKind(MarkKind.Suggestion).Select(m => (object)new { why = m.Why, shapes = m.Shapes }).ToList();

    // 错误和动画问题按页列出；整篇的条目不带页号
    private static List<object> Listed(List<(int Slide, Marks Marks)> slides, Marks deck, MarkKind kind) =>
        slides.SelectMany(s => s.Marks.OfKind(kind).Select(m => (object)new { slide = (int?)s.Slide, why = m.Why, shapes = m.Shapes }))
            .Concat(deck.OfKind(kind).Select(m => (object)new { slide = (int?)null, why = m.Why, shapes = m.Shapes }))
            .ToList();
}
