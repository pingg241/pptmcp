using ModelContextProtocol.Server;
using PptMcp.Builders;
using PptMcp.Gvml;

namespace PptMcp.Tools;

[McpServerToolType]
public sealed class SlideTools(PowerPointSession ppt)
{
    [McpServerTool(Name = "list_layouts", ReadOnly = true)]
    [Description("List the slide layouts of the presentation's master with the placeholders each provides. Use the index or name with add_slide.")]
    public Task<string> ListLayouts(
        [Description(Params.Presentation)] string? presentation = null,
        CancellationToken cancellationToken = default) =>
        ppt.RunAsync(presentation, p =>
        {
            var layouts = new List<object>();
            var custom = p.SlideMaster.CustomLayouts;
            for (var i = 1; i <= custom.Count; i++)
            {
                var layout = custom[i];
                layouts.Add(new { index = i, name = layout.Name, placeholders = ContentPlaceholders(layout) });
            }

            return Json.Serialize(layouts);
        }, cancellationToken);

    [McpServerTool(Name = "add_slide")]
    [Description("Insert a slide with the given layout and optionally fill its title and body placeholders. Returns the new slide with its shapes. For a complete slide in one call use build_slide.")]
    public Task<string> AddSlide(
        [Description("Layout index or name from list_layouts. Default: the first layout with a title and a body placeholder.")] string? layout = null,
        [Description("1-based position for the new slide. Default: at the end.")] int? position = null,
        [Description("Title text.")] string? title = null,
        [Description("Body text in light markdown ('- ' bullets, two-space indent per level, **bold**). For title-slide layouts this fills the subtitle.")] string? body = null,
        [Description(Params.Presentation)] string? presentation = null,
        CancellationToken cancellationToken = default) =>
        ppt.RunAsync(presentation, p =>
        {
            var slide = SlideBuilder.Create(p, layout, position, title, body);
            Ppt.ShowSlide(p, slide.SlideIndex);
            return DescribeSlide(p, slide);
        }, cancellationToken);

    [McpServerTool(Name = "update_slide")]
    [Description("Change slide-level properties of one or more slides: layout, hidden, background, transition, footer / slide number / date.")]
    public Task<string> UpdateSlide(
        [Description("Slides to change: '3', '1,3-5' or 'all'.")] string slides,
        [Description("Layout index or name from list_layouts.")] string? layout = null,
        [Description("Hide the slide in slide shows.")] bool? hidden = null,
        [Description("Background: " + ElementSpec.FillDescription + " Or 'master' to follow the master again.")] string? background = null,
        [Description("Transition effect: " + Transitions.EffectDescription)] string? transition = null,
        [Description("Transition duration in seconds.")] float? transitionDuration = null,
        [Description("Advance on mouse click.")] bool? advanceOnClick = null,
        [Description("Advance automatically after this many seconds; negative turns it off.")] float? advanceAfter = null,
        [Description("Footer text; empty string hides the footer.")] string? footer = null,
        [Description("Show the slide number.")] bool? slideNumber = null,
        [Description("Show the date.")] bool? date = null,
        [Description(Params.Presentation)] string? presentation = null,
        CancellationToken cancellationToken = default) =>
        ppt.RunAsync(presentation, p =>
        {
            var indexes = Ppt.ParseSlideSet(slides, p.Slides.Count);
            var customLayout = layout == null ? null : SlideBuilder.ResolveLayout(p, layout);

            foreach (var index in indexes)
            {
                var slide = p.Slides[index];
                if (customLayout != null)
                {
                    slide.CustomLayout = customLayout;
                }

                if (hidden is { } hide)
                {
                    slide.SlideShowTransition.Hidden = Ppt.Tri(hide);
                }

                if (background != null)
                {
                    SlideBuilder.SetBackground(slide, background);
                }

                SlideBuilder.SetTransition(slide, transition, transitionDuration, advanceOnClick, advanceAfter);
                SlideBuilder.SetFooter(slide, footer, slideNumber, date);
            }

            if (indexes.Count == 1)
            {
                Ppt.ShowSlide(p, indexes[0]);
                return DescribeSlide(p, p.Slides[indexes[0]]);
            }

            return $"Updated {indexes.Count} slides: {slides}.";
        }, cancellationToken);

    [McpServerTool(Name = "get_slide", ReadOnly = true)]
    [Description("Details of one slide: every shape with id, type, placeholder kind, position/size in points, text (in the same light markdown set_text accepts), main font, fill, link, table cells, chart data, SmartArt nodes and group members; plus background, transition, animations and speaker notes.")]
    public Task<string> GetSlide(
        [Description(Params.Slide)] int slide,
        [Description(Params.Presentation)] string? presentation = null,
        CancellationToken cancellationToken = default) =>
        ppt.RunAsync(presentation, p => DescribeSlide(p, Ppt.GetSlide(p, slide)), cancellationToken);

    [McpServerTool(Name = "delete_slide", Destructive = true)]
    [Description("Delete a slide. Later slides shift down by one.")]
    public Task<string> DeleteSlide(
        [Description(Params.Slide)] int slide,
        [Description(Params.Presentation)] string? presentation = null,
        CancellationToken cancellationToken = default) =>
        ppt.RunAsync(presentation, p =>
        {
            Ppt.GetSlide(p, slide).Delete();
            return $"Deleted slide {slide}; {p.Slides.Count} slide(s) remain.";
        }, cancellationToken);

    [McpServerTool(Name = "duplicate_slide")]
    [Description("Duplicate a slide. The copy is placed right after the original unless position is given. Duplicate, move shapes, then set transition 'morph' for smooth animations.")]
    public Task<string> DuplicateSlide(
        [Description("1-based index of the slide to copy.")] int slide,
        [Description("1-based position for the copy.")] int? position = null,
        [Description(Params.Presentation)] string? presentation = null,
        CancellationToken cancellationToken = default) =>
        ppt.RunAsync(presentation, p =>
        {
            var copy = Ppt.GetSlide(p, slide).Duplicate()[1];
            if (position is { } target)
            {
                copy.MoveTo(Math.Clamp(target, 1, p.Slides.Count));
            }

            ClickActions.ResolvePending(p);
            Ppt.ShowSlide(p, copy.SlideIndex);
            return $"Created slide {copy.SlideIndex} as a copy of slide {slide}.";
        }, cancellationToken);

    [McpServerTool(Name = "move_slide")]
    [Description("Move a slide to another position.")]
    public Task<string> MoveSlide(
        [Description("1-based index of the slide to move.")] int slide,
        [Description("1-based target position.")] int toPosition,
        [Description(Params.Presentation)] string? presentation = null,
        CancellationToken cancellationToken = default) =>
        ppt.RunAsync(presentation, p =>
        {
            var target = Ppt.GetSlide(p, slide);
            if (toPosition < 1 || toPosition > p.Slides.Count)
            {
                throw new McpException($"toPosition must be between 1 and {p.Slides.Count}.");
            }

            target.MoveTo(toPosition);
            return $"Moved slide {slide} to position {toPosition}.";
        }, cancellationToken);

    [McpServerTool(Name = "set_notes")]
    [Description("Replace the speaker notes of a slide (plain text, one paragraph per line).")]
    public Task<string> SetNotes(
        [Description(Params.Slide)] int slide,
        [Description("Notes text; empty string clears them.")] string notes,
        [Description(Params.Presentation)] string? presentation = null,
        CancellationToken cancellationToken = default) =>
        ppt.RunAsync(presentation, p =>
        {
            SetNotes(Ppt.GetSlide(p, slide), notes);
            return $"Updated notes of slide {slide}.";
        }, cancellationToken);

    internal static void SetNotes(Slide slide, string notes)
    {
        var placeholder = Ppt.GetNotesPlaceholder(slide)
            ?? throw new McpException($"Slide {slide.SlideIndex} has no notes placeholder.");
        placeholder.TextFrame2.TextRange.Text = notes.Replace("\r\n", "\r").Replace('\n', '\r');
    }

    internal static string DescribeSlide(Presentation p, Slide slide) => Json.Serialize(SlideDetails(p, slide));

    internal static object SlideDetails(Presentation p, Slide slide)
    {
        // 只在幻灯片含超链接时才逐段读取文字链接，读取较慢
        var hasLinks = slide.Hyperlinks.Count > 0;
        var shapes = new List<ShapeInfo>();
        using var charts = new ChartXmlReader(p, slide);
        foreach (Shape shape in slide.Shapes)
        {
            shapes.Add(ShapeDescriber.Describe(shape, hasLinks, charts));
        }

        var animations = AnimationBuilder.Describe(slide, charts);
        return new
        {
            index = slide.SlideIndex,
            id = slide.SlideID,
            layout = slide.CustomLayout.Name,
            slideWidth = Ppt.Round(p.PageSetup.SlideWidth),
            slideHeight = Ppt.Round(p.PageSetup.SlideHeight),
            hidden = Ppt.IsTrue(slide.SlideShowTransition.Hidden) ? true : (bool?)null,
            background = Ppt.IsTrue(slide.FollowMasterBackground) ? null : Fills.Describe(slide.Background.Fill),
            transition = Transitions.Describe(slide.SlideShowTransition),
            shapes,
            animations = animations.Count > 0 ? animations : null,
            notes = Ppt.GetNotes(slide),
        };
    }

    // 页脚、日期、页码这类占位符对选版式没有帮助，列出来只是噪音
    private static List<string> ContentPlaceholders(CustomLayout layout) =>
        SlideBuilder.PlaceholderTypes(layout)
            .Where(t => t is not (PpPlaceholderType.ppPlaceholderDate or PpPlaceholderType.ppPlaceholderFooter or PpPlaceholderType.ppPlaceholderSlideNumber))
            .Select(Ppt.PlaceholderTypeName)
            .ToList();
}
