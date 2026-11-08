using ModelContextProtocol.Server;
using PptMcp.Builders;

namespace PptMcp.Tools;

[McpServerToolType]
public sealed class SmartArtTools(PowerPointSession ppt)
{
    [McpServerTool(Name = "add_smartart")]
    [Description("Add a SmartArt diagram (process, cycle, hierarchy, list, matrix, pyramid…). Nodes come from text: one per line, two-space indent for child nodes. Edit nodes later with set_text.")]
    public Task<string> AddSmartArt(
        [Description(Params.Slide)] int slide,
        [Description("Layout id suffix ('default', 'process1', 'cycle2', 'hierarchy1', 'matrix1', 'pyramid1'…), full id, or name from list_smartart_layouts.")] string layout,
        [Description("Nodes, one per line; indent child nodes by two spaces.")] string text,
        float left,
        float top,
        float width,
        float height,
        [Description(Params.Presentation)] string? presentation = null,
        CancellationToken cancellationToken = default) =>
        ppt.RunAsync(presentation, p =>
        {
            var target = Ppt.GetSlide(p, slide);
            var shape = ElementBuilder.Add(target, new ElementSpec
            {
                Type = "smartart", SmartArtLayout = layout, Text = text, Left = left, Top = top, Width = width, Height = height,
            });
            return ShapeResult.Of(p, target, shape);
        }, cancellationToken);

    [McpServerTool(Name = "list_smartart_layouts", ReadOnly = true)]
    [Description("List available SmartArt layouts (id suffix and localized name), grouped by category: list, process, cycle, hierarchy, relationship, matrix, pyramid, picture, other.")]
    public Task<string> ListSmartArtLayouts(
        [Description("Only this category.")] string? category = null,
        CancellationToken cancellationToken = default) =>
        ppt.RunAsync(app =>
        {
            var groups = SmartArtBuilder.Layouts(app)
                .Select(l => (l.Category, Id: SmartArtBuilder.ShortId(l.Id), l.Name))
                .Where(l => category == null || string.Equals(l.Category, category, StringComparison.OrdinalIgnoreCase))
                .GroupBy(l => l.Category)
                .ToDictionary(g => g.Key, g => g.Select(l => $"{l.Id} ({l.Name})").ToList());
            return groups.Count == 0 ? $"No SmartArt layouts in category '{category}'." : Json.Serialize(groups);
        }, cancellationToken);
}
