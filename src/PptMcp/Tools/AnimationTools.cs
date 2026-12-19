using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using PptMcp.Builders;
using PptMcp.Gvml;

namespace PptMcp.Tools;

[McpServerToolType]
public sealed class AnimationTools(PowerPointSession ppt)
{
    [McpServerTool(Name = "add_animation")]
    [Description("Add an entrance, emphasis, exit or motion-path animation to a shape on an existing slide (new slides: put animations in build_slide elements). " +
        "Animations run in the order added, one presenter click per onClick step; get_slide lists them and preview_animation reads back the click-by-click timeline. " +
        "For slide transitions, including Morph between a slide and its duplicate, use update_slide.")]
    public Task<string> AddAnimation(
        [Description(Params.Slide)] int slide,
        [Description("Shape id from get_slide.")] int shapeId,
        [Description(AnimationSpec.EffectDescription)] string effect,
        [Description("onClick (default) | withPrevious | afterPrevious")] string? trigger = null,
        [Description("left, right, up, down, top, bottom, in, out, horizontal, vertical…")] string? direction = null,
        [Description("Seconds.")] float? duration = null,
        [Description("Seconds after the trigger.")] float? delay = null,
        [Description("Make it an exit animation.")] bool exit = false,
        [Description(AnimationSpec.AnimateByDescription)] string? animateBy = null,
        [Description(AnimationSpec.AnimateBackgroundDescription)] bool? animateBackground = null,
        [Description("Stagger interval in seconds between consecutive paragraphs or chart steps.")] float? stagger = null,
        [Description("Motion path horizontal offset in points from the shape's center.")] float? dx = null,
        [Description("Motion path vertical offset in points from the shape's center.")] float? dy = null,
        [Description("Scale factor for GrowShrink emphasis (e.g. 1.15 for 115%).")] float? scale = null,
        [Description("Interactive trigger shape id. Supports whole-shape and paragraph animation; category/series chart builds are not supported.")] int? triggerShapeId = null,
        [Description("1-based sequence index to move this animation to.")] int? moveTo = null,
        [Description(AnimationSpec.AfterDescription)] string? after = null,
        [Description(AnimationSpec.TextUnitDescription)] string? textUnit = null,
        [Description(AnimationSpec.EaseDescription)] string? ease = null,
        [Description(AnimationSpec.RepeatDescription)] int? repeat = null,
        [Description(AnimationSpec.AutoReverseDescription)] bool? autoReverse = null,
        [Description(Params.Presentation)] string? presentation = null,
        CancellationToken cancellationToken = default) =>
        ppt.RunAsync(presentation, p =>
        {
            var target = Ppt.GetSlide(p, slide);
            AnimationBuilder.Add(target, Ppt.GetShape(target, shapeId), new AnimationSpec
            {
                Effect = effect, Trigger = trigger, Direction = direction, Duration = duration, Delay = delay, Exit = exit,
                AnimateBy = animateBy, AnimateBackground = animateBackground, Stagger = stagger, Dx = dx, Dy = dy, Scale = scale,
                TriggerShapeId = triggerShapeId, MoveTo = moveTo,
                After = after, TextUnit = textUnit, Ease = ease, Repeat = repeat, AutoReverse = autoReverse,
            });
            using var charts = new ChartXmlReader(p, target);
            return Json.Serialize(AnimationBuilder.Describe(target, charts));
        }, cancellationToken);

    [McpServerTool(Name = "preview_animation", ReadOnly = true)]
    [Description("See how a slide plays, since you cannot watch animations: the transition (for Morph: which shapes pair with the previous slide and how each changes), " +
        "what is hidden when the slide opens, a click-by-click timeline of every animation in plain words with start/end seconds, trigger animations, warnings, " +
        "and keyframe images of the main timeline after each step. Interactive sequences are listed as trigger summaries, not simulated keyframes; test button and hover actions in a slide show. " +
        "Keyframes come from a hidden copy, so the presentation is not touched. " +
        "Use it after adding animations or a Morph transition; render_slide only shows the final static layout.")]
    public async Task<CallToolResult> PreviewAnimation(
        [Description(Params.Slide)] int slide,
        [Description("Include keyframe images (default true).")] bool images = true,
        [Description("Keyframe size in pixels per point, 0.25–1. Default 0.5 (480x270 for 16:9).")] float scale = 0.5f,
        [Description("Most keyframes to return, 2–20 (default 10). The start and the end of every click are kept first.")] int maxFrames = 10,
        [Description(Params.Presentation)] string? presentation = null,
        CancellationToken cancellationToken = default)
    {
        if (scale is < 0.25f or > 1f)
        {
            throw new McpException("scale must be between 0.25 and 1.");
        }

        if (maxFrames is < 2 or > 20)
        {
            throw new McpException("maxFrames must be between 2 and 20.");
        }

        var (summary, frames) = await ppt.RunAsync(presentation, p =>
        {
            var target = Ppt.GetSlide(p, slide);
            var slideWidth = p.PageSetup.SlideWidth;
            var slideHeight = p.PageSetup.SlideHeight;
            // 同一份副本既用来从 XML 读图表的逐步方式，也用来渲染关键帧；要不要图片不影响读到的事实
            using var charts = new ChartXmlReader(p, target);
            var timeline = AnimationTimeline.Compile(target, slideWidth, slideHeight, charts);
            var transition = target.SlideShowTransition;
            var warnings = new List<string>(timeline.Warnings);
            var autoLength = timeline.Events.Where(e => e.Step == 0).Select(e => e.End).DefaultIfEmpty(0).Max();
            if (Ppt.IsTrue(transition.AdvanceOnTime) && timeline.Clicks == 0 && autoLength > transition.AdvanceTime + 0.05f)
            {
                warnings.Add($"The slide advances after {transition.AdvanceTime:0.##}s but its automatic animations run {autoLength:0.##}s, so they get cut off.");
            }

            var rendered = images && target.TimeLine.MainSequence.Count > 0
                ? AnimationPreview.Render(p.Application, charts.CopyPath, slide, timeline, timeline.SelectFrames(maxFrames),
                    (int)MathF.Round(slideWidth * scale), (int)MathF.Round(slideHeight * scale))
                : [];
            var triggers = AnimationTimeline.DescribeTriggers(target, slideWidth, slideHeight);
            var json = Json.Serialize(new
            {
                slide,
                transition = Transitions.Describe(transition),
                morph = MorphAnalysis.IsMorph(transition) ? MorphAnalysis.Describe(p, target) : null,
                clicks = timeline.Clicks,
                startHidden = timeline.StartHidden.Count > 0 ? timeline.StartHidden : null,
                steps = timeline.Events.Count > 0 ? timeline.DescribeSteps() : null,
                triggers = triggers.Count > 0 ? triggers : null,
                note = timeline.Events.Count == 0 && triggers.Count == 0 ? "No animations on this slide." : null,
                frames = rendered.Count > 0 ? rendered.Select((f, i) => $"{i + 1}: {f.Frame.Label}") : null,
                warnings = warnings.Count > 0 ? warnings : null,
            });
            return (json, rendered);
        }, cancellationToken);

        var content = new List<ContentBlock> { new TextContentBlock { Text = summary } };
        for (var i = 0; i < frames.Count; i++)
        {
            content.Add(new TextContentBlock { Text = $"Frame {i + 1}: {frames[i].Frame.Label}" });
            content.Add(ImageContentBlock.FromBytes(frames[i].Png, "image/png"));
        }

        return new CallToolResult { Content = content };
    }

    [McpServerTool(Name = "remove_animation", Destructive = true)]
    [Description("Remove main or interactive animations: one by its global index from get_slide, all animations of a shape, or (with neither) every animation on the slide.")]
    public Task<string> RemoveAnimation(
        [Description(Params.Slide)] int slide,
        [Description("Global animation index from get_slide (main sequence first, then interactive sequences).")] int? index = null,
        [Description("Remove all animations of this shape.")] int? shapeId = null,
        [Description(Params.Presentation)] string? presentation = null,
        CancellationToken cancellationToken = default) =>
        ppt.RunAsync(presentation, p =>
        {
            var removed = AnimationBuilder.Remove(Ppt.GetSlide(p, slide), index, shapeId);
            return $"Removed {removed} animation(s) from slide {slide}.";
        }, cancellationToken);
}
