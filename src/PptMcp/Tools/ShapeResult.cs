using PptMcp.Builders;
using PptMcp.Gvml;

namespace PptMcp.Tools;

/// <summary>新建或改动形状的工具共用的返回值：形状的描述，同时让 PowerPoint 窗口跳到那一页，用户能看到变化。</summary>
internal static class ShapeResult
{
    public static string Of(Presentation p, Slide slide, Shape shape)
    {
        Ppt.ShowSlide(p, slide.SlideIndex);
        using var charts = new ChartXmlReader(p, slide);
        return Json.Serialize(ShapeDescriber.Describe(shape, charts: charts));
    }

    /// <summary>在一页上新建一个元素（文本框、形状、图片、媒体、表格），返回它的描述。</summary>
    public static Task<string> AddElement(PowerPointSession ppt, string? presentation, int slide, ElementSpec spec, CancellationToken cancellationToken) =>
        ppt.RunAsync(presentation, p =>
        {
            var target = Ppt.GetSlide(p, slide);
            return Of(p, target, ElementBuilder.Add(target, spec));
        }, cancellationToken);
}
