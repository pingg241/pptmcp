using ModelContextProtocol.Server;

namespace PptMcp.Tools;

[McpServerToolType]
public sealed class DeckTools(PowerPointSession ppt)
{
    [McpServerTool(Name = "get_deck_outline", ReadOnly = true)]
    [Description("Overview of the presentation: slide size in points and, per slide, index, section, layout, title, shape count and the start of the speaker notes.")]
    public Task<string> GetDeckOutline(
        [Description(Params.Presentation)] string? presentation = null,
        CancellationToken cancellationToken = default) =>
        ppt.RunAsync(presentation, p =>
        {
            var sections = p.SectionProperties;
            var hasSections = sections.Count > 0;
            var slides = new List<object>();
            foreach (Slide slide in p.Slides)
            {
                slides.Add(SlideSummary(slide, hasSections ? sections.Name(slide.sectionIndex) : null));
            }

            return Json.Serialize(new
            {
                name = p.Name,
                slideWidth = Ppt.Round(p.PageSetup.SlideWidth),
                slideHeight = Ppt.Round(p.PageSetup.SlideHeight),
                slides,
            });
        }, cancellationToken);

    [McpServerTool(Name = "manage_sections")]
    [Description("List, add, rename or delete slide sections. Results always include the section list.")]
    public Task<string> ManageSections(
        [Description("list | add | rename | delete")] string action = "list",
        [Description("Section name (add/rename).")] string? name = null,
        [Description("add: the new section starts at this slide.")] int? beforeSlide = null,
        [Description("rename/delete: 1-based section index.")] int? section = null,
        [Description("delete: also delete the section's slides.")] bool deleteSlides = false,
        [Description(Params.Presentation)] string? presentation = null,
        CancellationToken cancellationToken = default) =>
        ppt.RunAsync(presentation, p =>
        {
            var sections = p.SectionProperties;
            switch (action.ToLowerInvariant())
            {
                case "list":
                    break;
                case "add":
                    sections.AddBeforeSlide(beforeSlide ?? throw new McpException("add needs beforeSlide."), name ?? throw new McpException("add needs name."));
                    break;
                case "rename":
                    sections.Rename(SectionIndex(sections, section), name ?? throw new McpException("rename needs name."));
                    break;
                case "delete":
                    sections.Delete(SectionIndex(sections, section), deleteSlides);
                    break;
                default:
                    throw new McpException($"Unknown action '{action}'. Use list, add, rename or delete.");
            }

            var list = Enumerable.Range(1, sections.Count).Select(i => new
            {
                index = i,
                name = sections.Name(i),
                firstSlide = sections.FirstSlide(i),
                slides = sections.SlidesCount(i),
            });
            return Json.Serialize(list);
        }, cancellationToken);

    [McpServerTool(Name = "insert_slides_from_file")]
    [Description("Copy slides from another .pptx into this presentation. The inserted slides take on this presentation's theme.")]
    public Task<string> InsertSlidesFromFile(
        [Description("Absolute path of the source presentation.")] string path,
        [Description("1-based position of the first inserted slide; default at the end.")] int? position = null,
        [Description("First source slide to copy.")] int fromSlide = 1,
        [Description("Last source slide to copy; default the last one.")] int? toSlide = null,
        [Description(Params.Presentation)] string? presentation = null,
        CancellationToken cancellationToken = default)
    {
        var fullPath = Ppt.FullPath(path);
        return ppt.RunAsync(presentation, p =>
        {
            var before = p.Slides.Count;
            var at = position ?? before + 1;
            if (at < 1 || at > before + 1)
            {
                throw new McpException($"position must be between 1 and {before + 1}.");
            }

            // InsertFromFile 的 Index 是"插在这一页之后"
            var inserted = p.Slides.InsertFromFile(fullPath, at - 1, fromSlide, toSlide ?? -1);
            ClickActions.ResolvePending(p, force: true);
            Ppt.ShowSlide(p, at);
            return $"Inserted {inserted} slide(s) at positions {at}–{at + inserted - 1}; the presentation now has {p.Slides.Count}.";
        }, cancellationToken);
    }

    private static object SlideSummary(Slide slide, string? section)
    {
        var notes = Ppt.GetNotes(slide);
        return new
        {
            index = slide.SlideIndex,
            id = slide.SlideID,
            section,
            layout = slide.CustomLayout.Name,
            title = Ppt.Truncate(Ppt.GetTitle(slide), 120),
            shapes = slide.Shapes.Count,
            notes = Ppt.Truncate(notes, 60),
            hidden = Ppt.IsTrue(slide.SlideShowTransition.Hidden) ? true : (bool?)null,
        };
    }

    private static int SectionIndex(SectionProperties sections, int? section) =>
        section is { } i && i >= 1 && i <= sections.Count
            ? i
            : throw new McpException($"section must be between 1 and {sections.Count}.");
}
