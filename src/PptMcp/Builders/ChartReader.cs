using System.Globalization;
using PptMcp.Gvml;

namespace PptMcp.Builders;

/// <summary>读图表的类型、标题和数据，给模型看。普通图表经 COM 读；新式图表的数据 COM 读不到，从幻灯片 XML 读。</summary>
internal static class ChartReader
{
    private const int MaxSeries = 10;
    private const int MaxPoints = 30;

    /// <summary>图表的类型、标题和数据。新式图表的数据从 <paramref name="charts"/> 读 XML；没给时只列系列名。</summary>
    public static object Describe(Shape shape, ChartXmlReader? charts)
    {
        var chart = shape.Chart;
        var title = chart.HasTitle ? chart.ChartTitle.Text : null;
        if (ChartTypes.IsModern(chart.ChartType))
        {
            var xml = Ppt.IsTrue(shape.Child) ? null : charts?.Find(shape.Id)?.Xml;
            var content = xml == null ? null : ChartexXml.ReadData(xml);
            return new
            {
                type = ChartTypes.Name(chart.ChartType),
                title,
                categories = content?.Categories.Take(MaxPoints),
                series = content?.Series.Take(MaxSeries).Select(s => new { name = s.Name, values = s.Values.Take(MaxPoints) })
                    ?? Series(chart).Select(s => new { name = s.Name, values = (IEnumerable<double?>)[] }),
                totals = xml != null && ChartexXml.Kind(xml) == "waterfall" ? ChartexXml.Totals(xml) : null,
            };
        }

        return new
        {
            type = ChartTypes.Name(chart.ChartType),
            title,
            categories = Categories(chart)?.Take(MaxPoints),
            series = Series(chart).Take(MaxSeries).Select(s => new { name = s.Name, values = s.Values.Take(MaxPoints) }),
            totals = (string[]?)null,
        };
    }

    /// <summary>第一个系列的类别（散点图里是 x 值）；没有系列时为 null。</summary>
    public static string[]? Categories(Chart chart)
    {
        if (((SeriesCollection)chart.SeriesCollection()).Count == 0)
        {
            return null;
        }

        var values = Ppt.Try(() => ((Series)chart.SeriesCollection(1)).XValues as Array);
        return values?.Cast<object?>().Select(v => Convert.ToString(v, CultureInfo.InvariantCulture) ?? "").ToArray();
    }

    // Series.Values 经 IDispatch 返回的是下标不从 0 开始的数组，按枚举顺序读
    public static List<SeriesSpec> Series(Chart chart)
    {
        var result = new List<SeriesSpec>();
        var count = ((SeriesCollection)chart.SeriesCollection()).Count;
        for (var i = 1; i <= count; i++)
        {
            var series = (Series)chart.SeriesCollection(i);
            var values = Ppt.Try(() => series.Values as Array)?.Cast<object?>()
                .Select(v => v is IConvertible ? Convert.ToDouble(v, CultureInfo.InvariantCulture) : (double?)null)
                .ToArray() ?? [];
            result.Add(new SeriesSpec { Name = series.Name, Values = values });
        }

        return result;
    }
}
