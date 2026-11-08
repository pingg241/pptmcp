using System.Globalization;
using PptMcp.Builders;

namespace PptMcp.Gvml;

/// <summary>图表数据：类别（散点图、气泡图里是 x 值）和系列。</summary>
internal sealed record ChartContent(string[] Categories, List<SeriesSpec> Series)
{
    public int PointCount => Math.Max(Categories.Length, Series.Count == 0 ? 0 : Series.Max(s => s.Values.Length));

    public string Category(int index) =>
        index < Categories.Length ? Categories[index] : (index + 1).ToString(CultureInfo.InvariantCulture);
}
