namespace PptMcp.Builders;

/// <summary>图表的标题、图例、数据标签、网格线、数值轴、系列的类型 / 坐标轴 / 颜色、坐标轴标题和字号：给了哪项改哪项。</summary>
internal static class ChartOptions
{
    public const string LabelFormatDescription = "number format of the value labels, e.g. '0\"%\"' (89 → 89%), '0.0', '#,##0'.";

    public const string GridlinesDescription = "gridlines on or off (off also removes the vertical gridlines of scatter charts).";

    public const string ValueAxisDescription = "show or hide the value axis; hide it when value labels carry the numbers.";

    public const string GapWidthDescription = "bar/column charts: gap between bars as % of the bar width (default about 180); 40–80 gives solid bars.";

    private const int XlSecondary = 2;

    public static void Apply(Chart chart, ElementSpec e)
    {
        if (e.ChartTitle != null)
        {
            SetTitle(chart, e.ChartTitle);
        }

        if (e.Legend != null)
        {
            var position = e.Legend.ToLowerInvariant() switch
            {
                "none" => (XlLegendPosition?)null,
                "bottom" => XlLegendPosition.xlLegendPositionBottom,
                "right" => XlLegendPosition.xlLegendPositionRight,
                "top" => XlLegendPosition.xlLegendPositionTop,
                "left" => XlLegendPosition.xlLegendPositionLeft,
                _ => throw new McpException($"Invalid legend '{e.Legend}'. Use bottom, right, top, left or none."),
            };
            chart.HasLegend = position != null;
            if (position != null)
            {
                chart.Legend.Position = position.Value;
            }
        }

        var count = ((SeriesCollection)chart.SeriesCollection()).Count;
        for (var i = 1; i <= count; i++)
        {
            var series = (Series)chart.SeriesCollection(i);
            var spec = e.Series != null && i <= e.Series.Count ? e.Series[i - 1] : null;

            if (e.DataLabels is { } labels)
            {
                series.HasDataLabels = labels;
            }

            if (e.LabelFormat != null && series.HasDataLabels)
            {
                ((DataLabels)series.DataLabels()).NumberFormat = e.LabelFormat;
            }

            if (spec?.Type != null)
            {
                series.ChartType = ChartTypes.Resolve(spec.Type);
            }

            if (spec?.SecondaryAxis == true)
            {
                series.AxisGroup = (XlAxisGroup)XlSecondary;
            }

            if (spec?.Color != null)
            {
                var color = ColorValue.Parse(spec.Color);
                if (IsLineLike(series.ChartType))
                {
                    color.ApplyTo(series.Format.Line.ForeColor);
                }
                else
                {
                    color.ApplyTo(series.Format.Fill.ForeColor);
                }
            }

            if (spec?.PointColors != null)
            {
                SetPointColors(series, spec.PointColors);
            }
        }

        SetAxisTitle(chart, XlAxisType.xlCategory, e.XAxisTitle);
        SetAxisTitle(chart, XlAxisType.xlValue, e.YAxisTitle);

        if (e.Gridlines is { } gridlines)
        {
            SetGridlines(chart, gridlines);
        }

        if (e.GapWidth is { } gap)
        {
            SetGapWidth(chart, gap);
        }

        if (e.ValueAxis is { } visible)
        {
            // 隐藏而不是删除：删除后再要显示得重建坐标轴，格式也会丢
            var axis = ValueAxis(chart);
            axis.TickLabelPosition = visible ? XlTickLabelPosition.xlTickLabelPositionNextToAxis : XlTickLabelPosition.xlTickLabelPositionNone;
            axis.Format.Line.Visible = Ppt.Tri(visible);
        }

        if (e.FontSize is { } size)
        {
            chart.ChartArea.Format.TextFrame2.TextRange.Font.Size = size;
        }
    }

    /// <summary>设置标题；空字符串去掉标题。</summary>
    public static void SetTitle(Chart chart, string title)
    {
        chart.HasTitle = title.Length > 0;
        if (title.Length > 0)
        {
            chart.ChartTitle.Text = title;
        }
    }

    private static void SetAxisTitle(Chart chart, XlAxisType type, string? title)
    {
        if (title == null)
        {
            return;
        }

        try
        {
            var axis = (Axis)chart.Axes(type);
            axis.HasTitle = title.Length > 0;
            if (axis.HasTitle)
            {
                axis.AxisTitle.Text = title;
            }
        }
        catch (System.Runtime.InteropServices.COMException)
        {
            throw new McpException("This chart type has no axes to title.");
        }
    }

    private static void SetPointColors(Series series, string?[] colors)
    {
        var points = (Points)series.Points();
        for (var i = 0; i < colors.Length && i < points.Count; i++)
        {
            if (colors[i] is { } color)
            {
                ColorValue.Parse(color).ApplyTo(points.Item(i + 1).Format.Fill.ForeColor);
            }
        }
    }

    private static void SetGapWidth(Chart chart, int gap)
    {
        var groups = (ChartGroups)chart.ChartGroups();
        var bars = 0;
        for (var i = 1; i <= groups.Count; i++)
        {
            var group = (ChartGroup)chart.ChartGroups(i);
            var type = group.SeriesCollection(1) is Series first ? first.ChartType.ToString() : "";
            if (type.StartsWith("xlBar", StringComparison.Ordinal) || type.StartsWith("xlColumn", StringComparison.Ordinal))
            {
                group.GapWidth = Math.Clamp(gap, 0, 500);
                bars++;
            }
        }

        if (bars == 0)
        {
            throw new McpException("gapWidth applies to bar and column charts only.");
        }
    }

    /// <summary>打开时只给数值轴加网格线；关闭时连散点图 X 轴（也是数值轴）的竖向网格线一起去掉。</summary>
    private static void SetGridlines(Chart chart, bool on)
    {
        ValueAxis(chart).HasMajorGridlines = on;
        if (!on)
        {
            try
            {
                ((Axis)chart.Axes(XlAxisType.xlCategory)).HasMajorGridlines = false;
            }
            catch (System.Runtime.InteropServices.COMException)
            {
                // 没有类别轴的图表（饼图等）不用管
            }
        }
    }

    private static Axis ValueAxis(Chart chart)
    {
        try
        {
            return (Axis)chart.Axes(XlAxisType.xlValue);
        }
        catch (System.Runtime.InteropServices.COMException)
        {
            throw new McpException("This chart type has no value axis.");
        }
    }

    // 折线、散点、雷达图的系列颜色在线条上，其余在填充上
    private static bool IsLineLike(XlChartType type)
    {
        var name = type.ToString();
        return name.StartsWith("xlLine", StringComparison.Ordinal) || name.StartsWith("xlXYScatter", StringComparison.Ordinal) ||
            type is XlChartType.xlRadar or XlChartType.xlRadarMarkers;
    }
}
