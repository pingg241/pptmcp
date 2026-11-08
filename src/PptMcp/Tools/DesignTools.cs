using ModelContextProtocol.Server;
using PptMcp.Scoring;

namespace PptMcp.Tools;

[McpServerToolType]
public sealed class DesignTools(PowerPointSession ppt)
{
    [McpServerTool(Name = "score_design", ReadOnly = true)]
    [Description(
        "Review the deck in three parts. errors: measurable layout problems to fix (check_slide warnings such as overflow, overlap and text hidden under a picture; " +
        "text below 3:1 contrast against whatever is behind it; text under 12 pt); status is 'needs fixes' when errors are detected, otherwise 'reviewed'. " +
        "motion: animation steps and transitions worth checking with preview_animation (odd timeline steps, effects that draw attention to themselves, many clicks, slow or looping effects). " +
        "Observations per slide and for the deck, each explained, without aesthetic scores or grades: rounded cards, effects, vivid colors, amount of text and font sizes, " +
        "oversized numbers, separator rules, empty bands, alignment, decoration (shapes named 'Decor …'), repeated layouts, title positions, fonts, share of visual slides, " +
        "repeated devices. These are context-dependent observations: keep or change them according to the audience, content, brand and render_slide. Reviewed status does not certify visual quality or factual accuracy.")]
    public Task<string> ScoreDesign(
        [Description("Slides to score, e.g. '3', '2-5' or '1,4'; default the whole deck (deck-level checks only run on the whole deck).")] string? slides = null,
        [Description(Params.Presentation)] string? presentation = null,
        CancellationToken cancellationToken = default) =>
        ppt.RunAsync(presentation, p =>
            Json.Serialize(DesignScore.Run(p, slides == null ? null : Ppt.ParseSlideSet(slides, p.Slides.Count))), cancellationToken);
}
