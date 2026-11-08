using System.Runtime.InteropServices;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using PptMcp.Builders;
using PptMcp.Gvml;

namespace PptMcp.Tools;

[McpServerToolType]
public sealed class VisualTools(PowerPointSession ppt)
{
    [McpServerTool(Name = "render_slide", ReadOnly = true)]
    [Description("Render a slide to a PNG image so you can see the actual result. At scale 1 one pixel equals one point, so image coordinates match shape coordinates.")]
    public async Task<CallToolResult> RenderSlide(
        [Description(Params.Slide)] int slide,
        [Description("Pixels per point, 0.25–3. Default 1 (960x540 for 16:9).")] float scale = 1f,
        [Description(Params.Presentation)] string? presentation = null,
        CancellationToken cancellationToken = default)
    {
        if (scale is < 0.25f or > 3f)
        {
            throw new McpException("scale must be between 0.25 and 3.");
        }

        var (bytes, width, height) = await ppt.RunAsync(presentation, p =>
        {
            var target = Ppt.GetSlide(p, slide);
            var w = (int)MathF.Round(p.PageSetup.SlideWidth * scale);
            var h = (int)MathF.Round(p.PageSetup.SlideHeight * scale);

            // Slide.Export 只能写文件：导出到临时文件、读回内存后立即删除
            var file = Path.Combine(Path.GetTempPath(), $"pptmcp-{Guid.NewGuid():N}.png");
            try
            {
                target.Export(file, "PNG", w, h);
                return (File.ReadAllBytes(file), w, h);
            }
            finally
            {
                File.Delete(file);
            }
        }, cancellationToken);

        return new CallToolResult
        {
            Content =
            [
                ImageContentBlock.FromBytes(bytes, "image/png"),
                new TextContentBlock { Text = $"Slide {slide} rendered at {width}x{height} px (scale {scale})." },
            ],
        };
    }

    [McpServerTool(Name = "check_slide", ReadOnly = true)]
    [Description("Lint a slide for layout problems: text overflowing its shape, shapes or text outside the slide, overlapping text, text boxes covering a chart's axis labels, paragraphs whose last line is only one or two characters, empty placeholders, tiny fonts. Decorations named 'Decor …' (e.g. a faint numeral bleeding off the slide) are skipped. " +
        "Severity: warning = a layout error to fix; motion = an animation step that plays oddly (check with preview_animation); info = worth a look. Run after editing; also look at render_slide.")]
    public Task<string> CheckSlide(
        [Description(Params.Slide)] int slide,
        [Description(Params.Presentation)] string? presentation = null,
        CancellationToken cancellationToken = default) =>
        ppt.RunAsync(presentation, p =>
        {
            var issues = SlideChecker.Check(p, Ppt.GetSlide(p, slide));
            return issues.Count == 0
                ? $"No layout issues found on slide {slide}."
                : Json.Serialize(new { slide, issues });
        }, cancellationToken);

    [McpServerTool(Name = "get_selection", ReadOnly = true)]
    [Description("What the user currently has selected in the PowerPoint window: slides, shapes (with ids) or a text range. Use it when the user says 'this', 'the selected box' etc. Also makes that presentation current.")]
    public Task<string> GetSelection(CancellationToken cancellationToken = default)
    {
        if (!PowerPointSession.IsPowerPointRunning())
        {
            return Task.FromResult("PowerPoint is not running.");
        }

        return ppt.RunAsync(app =>
        {
            DocumentWindow window;
            try
            {
                window = app.ActiveWindow;
            }
            catch (COMException)
            {
                return "No PowerPoint document window is active.";
            }

            var p = window.Presentation;
            ppt.SetCurrent(p);
            var selection = window.Selection;
            var slide = Ppt.Try(() => ((Slide)window.View.Slide).SlideIndex);
            var type = Ppt.TrimPrefix(selection.Type.ToString(), "ppSelection");

            List<int>? slides = null;
            List<ShapeInfo>? shapes = null;
            object? text = null;

            switch (selection.Type)
            {
                case PpSelectionType.ppSelectionSlides:
                    slides = [];
                    foreach (Slide s in selection.SlideRange)
                    {
                        slides.Add(s.SlideIndex);
                    }

                    break;
                case PpSelectionType.ppSelectionShapes:
                    // 选中组合内部的形状时，ChildShapeRange 才是实际选中的对象
                    var range = selection.HasChildShapeRange ? selection.ChildShapeRange : selection.ShapeRange;
                    shapes = [];
                    using (var charts = new ChartXmlReader(p, (Slide)window.View.Slide))
                    {
                        foreach (Shape shape in range)
                        {
                            shapes.Add(ShapeDescriber.Describe(shape, charts: charts));
                        }
                    }

                    break;
                case PpSelectionType.ppSelectionText:
                    var textRange = selection.TextRange2;
                    var owner = Ppt.Try(() => selection.ShapeRange[1]);
                    text = new
                    {
                        shapeId = owner?.Id,
                        shapeName = owner?.Name,
                        selected = Ppt.GetText(textRange),
                        start = textRange.Start,
                        length = textRange.Length,
                    };
                    break;
            }

            return Json.Serialize(new { presentation = p.Name, slide, type, slides, shapes, text });
        }, cancellationToken);
    }
}
