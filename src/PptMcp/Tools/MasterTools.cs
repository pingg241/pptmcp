using ModelContextProtocol.Server;
using PptMcp.Builders;

namespace PptMcp.Tools;

[McpServerToolType]
public sealed class MasterTools(PowerPointSession ppt)
{
    [McpServerTool(Name = "decorate_master")]
    [Description(
        "Add restrained decoration behind all slide content, once for the whole deck: on the slide master (every slide) or on one layout (slides using it). " +
        "Typical: a small corner mark or running head, a tinted title band on the content layout, a color field on the cover layout, " +
        "a paper texture or image as background. A long rule repeated on every slide reads as a template footer; leave it out unless the style needs it. " +
        "Elements use the build_slide element format (text, shape, line, arrow, image only) and are named 'Decor …'; clear=true removes the target's earlier " +
        "'Decor' shapes first (a template's own shapes stay). render_slide shows the result. To hide the decoration on a single slide, " +
        "set com_invoke 'Slides(n).DisplayMasterShapes' to 0.")]
    public Task<string> DecorateMaster(
        [Description("Decoration elements, in z-order (all stay behind slide content).")] ElementSpec[]? elements = null,
        [Description("Layout index or name from list_layouts; default the slide master (all slides).")] string? layout = null,
        [Description("Background of the master or layout: " + ElementSpec.FillDescription + " On a layout, 'master' follows the master's background again.")]
        string? background = null,
        [Description("Remove this target's earlier 'Decor' shapes first.")] bool clear = false,
        [Description("Layout only: show (true) or hide (false) the master's decoration on slides that use this layout, e.g. hide it on the cover.")]
        bool? showMasterDecor = null,
        [Description(Params.Presentation)] string? presentation = null,
        CancellationToken cancellationToken = default) =>
        ppt.RunAsync(presentation, p =>
        {
            var target = MasterDecor.Resolve(p, layout);
            if (showMasterDecor != null && target.Layout == null)
            {
                throw new McpException("showMasterDecor applies to a layout; pass layout.");
            }

            if (clear)
            {
                MasterDecor.Clear(target);
            }

            if (background != null)
            {
                MasterDecor.SetBackground(target, background);
            }

            if (showMasterDecor is { } show)
            {
                target.Layout!.DisplayMasterShapes = Ppt.Tri(show);
            }

            var list = elements ?? [];
            for (var i = 0; i < list.Length; i++)
            {
                try
                {
                    MasterDecor.Add(target, list[i], i + 1);
                }
                catch (McpException ex)
                {
                    throw new McpException($"elements[{i}] ({list[i].Type}): {ex.Message} The elements before it were added; call again with clear=true.", ex);
                }
            }

            return Json.Serialize(MasterDecor.Describe(target));
        }, cancellationToken);
}
