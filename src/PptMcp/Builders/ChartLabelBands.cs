using System.Drawing;
using System.Runtime.InteropServices;

namespace PptMcp.Builders;

/// <summary>
/// 图表里坐标轴刻度文字所在的条带（页面坐标）：绘图区内框和图表外框之间、显示着刻度文字的那一侧。
/// 刻度文字不是独立的形状，普通的重叠检查看不到；标注文字框压上去时靠它发现。
/// </summary>
internal static class ChartLabelBands
{
    private const float MinSize = 1f;

    public static List<(string Axis, RectangleF Rect)> Of(Shape shape)
    {
        var chart = shape.Chart;
        var plot = chart.PlotArea;
        var plotLeft = shape.Left + (float)plot.InsideLeft;
        var plotTop = shape.Top + (float)plot.InsideTop;
        var plotRight = plotLeft + (float)plot.InsideWidth;
        var plotBottom = plotTop + (float)plot.InsideHeight;
        var below = RectangleF.FromLTRB(plotLeft, plotBottom, plotRight, shape.Top + shape.Height);
        var beside = RectangleF.FromLTRB(shape.Left, plotTop, plotLeft, plotBottom);

        // 条形图（横向）的类别轴在左、数值轴在下；柱形、折线、散点图相反
        var horizontal = chart.ChartType.ToString().Contains("Bar", StringComparison.Ordinal);
        var bands = new List<(string, RectangleF)>();
        Add(bands, chart, XlAxisType.xlCategory, "category", horizontal ? beside : below);
        Add(bands, chart, XlAxisType.xlValue, "value", horizontal ? below : beside);
        return bands;
    }

    private static void Add(List<(string, RectangleF)> bands, Chart chart, XlAxisType type, string name, RectangleF band)
    {
        if (band.Width < MinSize || band.Height < MinSize)
        {
            return;
        }

        try
        {
            var axis = (Axis)chart.Axes(type);
            if (axis.TickLabelPosition != XlTickLabelPosition.xlTickLabelPositionNone)
            {
                bands.Add((name, band));
            }
        }
        catch (COMException)
        {
            // 没有这根轴（饼图等）
        }
    }
}
