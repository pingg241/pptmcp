using ModelContextProtocol.Server;
using PptMcp.Builders;

namespace PptMcp.Tools;

[McpServerToolType]
public sealed class ChartTools(PowerPointSession ppt)
{
    [McpServerTool(Name = "add_chart")]
    [Description("Add a native, editable chart, including modern types (waterfall, funnel, treemap, sunburst, histogram, box & whisker, pareto). " +
        "Series can mix types and use a secondary axis for combo charts. No Excel window opens; the user can still Edit Data in PowerPoint.")]
    public Task<string> AddChart(
        [Description(Params.Slide)] int slide,
        [Description(ChartTypes.Description)] string chartType,
        [Description("Data series, e.g. [{\"name\":\"2025\",\"values\":[3,5,4]}].")] SeriesSpec[] series,
        float left,
        float top,
        float width,
        float height,
        [Description("Category labels (x values for scatter).")] string[]? categories = null,
        [Description("Chart title.")] string? chartTitle = null,
        [Description("bottom | right | top | left | none")] string? legend = null,
        [Description("Show value labels.")] bool? dataLabels = null,
        [Description(ChartOptions.LabelFormatDescription)] string? labelFormat = null,
        [Description(ChartOptions.GridlinesDescription)] bool? gridlines = null,
        [Description(ChartOptions.ValueAxisDescription)] bool? valueAxis = null,
        [Description(ChartOptions.GapWidthDescription)] int? gapWidth = null,
        string? xAxisTitle = null,
        string? yAxisTitle = null,
        [Description("Font size for all chart text.")] float? fontSize = null,
        [Description("Waterfall: categories drawn as totals (bars from zero).")] string[]? totals = null,
        [Description(Params.Presentation)] string? presentation = null,
        CancellationToken cancellationToken = default) =>
        ppt.RunAsync(presentation, p =>
        {
            var target = Ppt.GetSlide(p, slide);
            var shape = ElementBuilder.Add(target, new ElementSpec
            {
                Type = "chart", ChartType = chartType, Series = [.. series], Categories = categories,
                Left = left, Top = top, Width = width, Height = height, Totals = totals,
                ChartTitle = chartTitle, Legend = legend, DataLabels = dataLabels, XAxisTitle = xAxisTitle, YAxisTitle = yAxisTitle, FontSize = fontSize,
                LabelFormat = labelFormat, Gridlines = gridlines, ValueAxis = valueAxis, GapWidth = gapWidth,
            });
            return ShapeResult.Of(p, target, shape);
        }, cancellationToken);

    [McpServerTool(Name = "update_chart")]
    [Description("Change an existing chart's type, data, title, legend, labels, gridlines, value axis, axis titles or font size. Giving only categories or only series keeps the other part of the current data. " +
        "Changing data replaces the chart with a re-created one that keeps its formatting, name, position, animations and data workbook (other sheets, formulas) " +
        "but gets a new shape id (returned).")]
    public Task<string> UpdateChart(
        [Description(Params.Slide)] int slide,
        [Description("Shape id of the chart.")] int shapeId,
        [Description(ChartTypes.Description)] string? chartType = null,
        [Description("New data series (replaces all series).")] SeriesSpec[]? series = null,
        [Description("New category labels.")] string[]? categories = null,
        [Description("Chart title; empty string removes it.")] string? chartTitle = null,
        [Description("bottom | right | top | left | none")] string? legend = null,
        bool? dataLabels = null,
        [Description(ChartOptions.LabelFormatDescription)] string? labelFormat = null,
        [Description(ChartOptions.GridlinesDescription)] bool? gridlines = null,
        [Description(ChartOptions.ValueAxisDescription)] bool? valueAxis = null,
        [Description(ChartOptions.GapWidthDescription)] int? gapWidth = null,
        string? xAxisTitle = null,
        string? yAxisTitle = null,
        float? fontSize = null,
        [Description("Waterfall: categories drawn as totals (bars from zero).")] string[]? totals = null,
        [Description(Params.Presentation)] string? presentation = null,
        CancellationToken cancellationToken = default) =>
        ppt.RunAsync(presentation, p =>
        {
            var target = Ppt.GetSlide(p, slide);
            var shape = Ppt.GetShape(target, shapeId);
            if (!Ppt.IsTrue(shape.HasChart))
            {
                throw new McpException($"Shape {shapeId} is not a chart.");
            }

            var updated = ChartBuilder.Update(p, target, shape, new ElementSpec
            {
                Type = "chart", ChartType = chartType, Series = series?.ToList(), Categories = categories, Totals = totals,
                ChartTitle = chartTitle, Legend = legend, DataLabels = dataLabels, XAxisTitle = xAxisTitle, YAxisTitle = yAxisTitle, FontSize = fontSize,
                LabelFormat = labelFormat, Gridlines = gridlines, ValueAxis = valueAxis, GapWidth = gapWidth,
            });
            return ShapeResult.Of(p, target, updated);
        }, cancellationToken);
}
