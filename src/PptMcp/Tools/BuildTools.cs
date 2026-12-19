using System.Runtime.InteropServices;
using ModelContextProtocol.Server;
using PptMcp.Builders;

namespace PptMcp.Tools;

[McpServerToolType]
public sealed class BuildTools(PowerPointSession ppt)
{
    [McpServerTool(Name = "build_slide")]
    [Description(
        "Create (or rebuild) a complete slide in one call: layout placeholders, any number of elements (text, shapes, lines, images, tables, " +
        "charts, SmartArt, media) with per-element animations, notes, background and transition. " +
        "For a deck that will be presented, give the elements an animation so they appear in speaking order (list items one per click, " +
        "a chart category by category, a caption right after its chart) and list the elements in that order; without animations every slide " +
        "shows everything at once, like a PDF page. Leave what should be visible when the slide opens (title, axes, main picture) unanimated. " +
        "Returns the resulting slide plus layout issues found by check_slide, so you can fix them right away.")]
    public Task<string> BuildSlide(
        [Description("Elements to place, in z-order (later ones on top).")] ElementSpec[]? elements = null,
        [Description("Layout index or name from list_layouts (new slide default: title + content; for a free-form slide use the blank layout).")] string? layout = null,
        [Description("Title placeholder text.")] string? title = null,
        [Description("Body placeholder text (light markdown).")] string? body = null,
        [Description("Speaker notes.")] string? notes = null,
        [Description("Background: " + ElementSpec.FillDescription)] string? background = null,
        [Description("Transition effect: " + Transitions.EffectDescription)] string? transition = null,
        [Description("Rebuild this existing slide instead of adding a new one.")] int? slide = null,
        [Description("When rebuilding: first delete all non-placeholder shapes and animations.")] bool clear = false,
        [Description("1-based position for a new slide; default at the end.")] int? position = null,
        [Description(Params.Presentation)] string? presentation = null,
        CancellationToken cancellationToken = default) =>
        ppt.RunAsync(presentation, p =>
        {
            Slide target;
            if (slide is { } index)
            {
                target = Ppt.GetSlide(p, index);
                if (layout != null)
                {
                    var customLayout = SlideBuilder.ResolveLayout(p, layout);
                    SlideBuilder.CheckPlaceholders(customLayout, title, body);
                    target.CustomLayout = customLayout;
                }

                if (clear)
                {
                    SlideBuilder.Clear(target);
                }

                SlideBuilder.FillPlaceholders(target, title, body);
            }
            else
            {
                target = SlideBuilder.Create(p, layout, position, title, body);
            }

            Ppt.ShowSlide(p, target.SlideIndex);

            if (background != null)
            {
                SlideBuilder.SetBackground(target, background);
            }

            if (transition != null)
            {
                SlideBuilder.SetTransition(target, transition, null, null, null);
            }

            if (notes != null)
            {
                SlideTools.SetNotes(target, notes);
            }

            var list = elements ?? [];
            for (var i = 0; i < list.Length; i++)
            {
                try
                {
                    ElementBuilder.Add(target, list[i]);
                }
                catch (Exception ex) when (ex is McpException or COMException)
                {
                    var reason = ex is COMException com ? PowerPointSession.DescribeComError(com) : ex.Message;
                    throw new McpException(
                        $"elements[{i}] ({list[i].Type}): {reason} Slide {target.SlideIndex} keeps the elements before it; " +
                        $"fix the spec if needed and call build_slide again with slide={target.SlideIndex}, clear=true.", ex);
                }
            }

            var issues = SlideChecker.Check(p, target);
            return Json.Serialize(new { slide = SlideTools.SlideDetails(p, target), issues = issues.Count > 0 ? issues : null });
        }, cancellationToken);
}
