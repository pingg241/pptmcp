using ModelContextProtocol.Server;

namespace PptMcp.Tools;

[McpServerToolType]
public sealed class SlideshowTools(PowerPointSession ppt)
{
    [McpServerTool(Name = "slideshow")]
    [Description("Control the slide show: start (optionally from a slide), next, previous, goto, end, or status.")]
    public Task<string> Slideshow(
        [Description("start | next | previous | goto | end | status")] string action,
        [Description("start: first slide; goto: target slide.")] int? slide = null,
        [Description(Params.Presentation)] string? presentation = null,
        CancellationToken cancellationToken = default) =>
        ppt.RunAsync(presentation, p =>
        {
            var key = action.ToLowerInvariant();
            if (key == "start")
            {
                var settings = p.SlideShowSettings;
                settings.RangeType = slide == null ? PpSlideShowRangeType.ppShowAll : PpSlideShowRangeType.ppShowSlideRange;
                if (slide is { } first)
                {
                    settings.StartingSlide = Ppt.GetSlide(p, first).SlideIndex;
                    settings.EndingSlide = p.Slides.Count;
                }

                var show = settings.Run();

                // 等放映窗口就绪、开场切换播完，否则紧接着的 next 会被忽略
                var expected = slide ?? 1;
                for (var waited = 0; waited < 3000 && Ppt.Try(() => show.View.Slide.SlideIndex) != expected; waited += 100)
                {
                    Thread.Sleep(100);
                }

                var transition = Ppt.Try(() => p.Slides[expected].SlideShowTransition.Duration);
                Thread.Sleep((int)Math.Clamp(transition * 1000, 0, 2000) + 200);
                return $"Slide show started at slide {expected}.";
            }

            var window = Ppt.Try(() => p.SlideShowWindow);
            if (window == null)
            {
                return key == "status" ? "No slide show is running." : throw new McpException("No slide show is running; use action=start.");
            }

            var view = window.View;
            var before = Ppt.Try(() => view.Slide.SlideIndex);
            switch (key)
            {
                case "next":
                    view.Next();
                    WaitForSlideChange(view, before);
                    break;
                case "previous":
                    view.Previous();
                    WaitForSlideChange(view, before);
                    break;
                case "goto":
                    view.GotoSlide(slide ?? throw new McpException("goto needs slide."));
                    WaitForSlideChange(view, before);
                    break;
                case "end":
                    view.Exit();
                    return "Slide show ended.";
                case "status":
                    break;
                default:
                    throw new McpException($"Unknown action '{action}'. Use start, next, previous, goto, end or status.");
            }

            return Json.Serialize(new
            {
                running = true,
                slide = Ppt.Try(() => view.Slide.SlideIndex),
                state = Ppt.TrimPrefix(view.State.ToString(), "ppSlideShow"),
            });
        }, cancellationToken);

    // 切换动画播放期间 View.Slide 仍是旧页；稍等页码变化再报告。若这一步只是播放页内动画，页码不变，等满即返回
    private static void WaitForSlideChange(SlideShowView view, int before)
    {
        for (var waited = 0; waited < 1500 && Ppt.Try(() => view.Slide.SlideIndex) == before; waited += 100)
        {
            Thread.Sleep(100);
        }
    }
}
