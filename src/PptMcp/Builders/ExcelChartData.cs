using System.Globalization;
using PptMcp.Com;
using PptMcp.Gvml;
using CellRange = PptMcp.Gvml.CellRange;

namespace PptMcp.Builders;

/// <summary>
/// 经嵌入的 Excel 工作簿写图表数据，会短暂弹出 Excel 数据窗口。只用在合成不了的情况：没有模板的类型（曲面图、股价图）、
/// 组合里的图表，以及嵌入工作簿改不了时的退路。
/// </summary>
internal static class ExcelChartData
{
    private const int XlColumns = 2;

    public static Shape Add(Slide slide, ElementSpec e, XlChartType type, float left, float top, float width, float height)
    {
        var shape = slide.Shapes.AddChart2(-1, type, left, top, width, height);
        var chart = shape.Chart;
        try
        {
            Edit(chart, e.Series!, sheet =>
            {
                WriteData(chart, sheet, e.Categories, e.Series!, IsScatter(type));
                ChartOptions.Apply(chart, e);
            });
        }
        catch
        {
            shape.Delete();
            throw;
        }

        return shape;
    }

    /// <summary>原地修改。只给 categories 或只给 series 时，另一部分沿用图表现有数据。</summary>
    public static void Update(Chart chart, ElementSpec e)
    {
        var categories = e.Categories ?? ChartReader.Categories(chart);
        var series = e.Series ?? ChartReader.Series(chart);
        Edit(chart, series, sheet =>
        {
            if (e.ChartType != null)
            {
                chart.ChartType = ChartTypes.Resolve(e.ChartType);
            }

            WriteData(chart, sheet, categories, series, IsScatter(chart.ChartType));
            ChartOptions.Apply(chart, e);
        });
    }

    /// <summary>
    /// 打开图表的数据工作簿执行编辑，结束时刷新并关闭。后台 Excel 交给 PowerPoint 管理，不主动退出：
    /// 提前退出会让 PowerPoint 之后对该图表的操作报 RPC_E_SERVER_UNAVAILABLE。
    /// 数据在关闭工作簿时就已交回 PowerPoint（实测首次读取即生效）。读回不符多半是撞上了"图表数据网格已打开"，它会粘在整份文稿上；
    /// 冒烟测试里也见过一次偶发的（同一文稿之后的数据编辑都正常，单独复现不出来），所以报错时让调用方先重试一次。
    /// </summary>
    private static void Edit(Chart chart, List<SeriesSpec> expected, Action<object> edit)
    {
        var chartData = chart.ChartData;
        chartData.ActivateChartDataWindow();
        var workbook = chartData.Workbook ?? throw new McpException("This chart type does not expose its data to automation.");
        try
        {
            // 工作表、单元格等引用在关闭工作簿前全部释放
            using (new ComScope())
            {
                edit(Late.Get(Late.Get(workbook, "Worksheets"), "Item", 1));

                // 图表是惰性刷新的：不在关闭工作簿前刷新一次，新数据会丢失
                chart.Refresh();
            }
        }
        finally
        {
            Late.Call(workbook, "Close");
            DeferredRelease.Add(workbook);
        }

        var actual = ChartReader.Series(chart);
        if (!SeriesMatch(actual, expected))
        {
            var readBack = actual.Count == 0 ? "no series" : string.Join(", ", actual.Select(s => $"\"{s.Name}\" ({s.Values.Length} values)"));
            throw new McpException(
                $"PowerPoint did not take the chart data (it reads back {readBack}). This is sometimes a one-off: retry once. " +
                "If it fails again, the presentation's chart data grid is stuck open (a long-standing PowerPoint issue), " +
                "which blocks chart data edits in this presentation until it is closed and reopened.");
        }
    }

    // 全部系列名和数值都比对：只比系列数和第一个名称时，写入失败可能被当成成功
    private static bool SeriesMatch(List<SeriesSpec> actual, List<SeriesSpec> expected) =>
        actual.Count == expected.Count && actual.Zip(expected).All(pair =>
        {
            var (read, written) = pair;
            return string.Equals(read.Name, written.Name.Trim(), StringComparison.Ordinal) &&
                written.Values.Select((value, i) => i < read.Values.Length ? Same(read.Values[i], value) : value == null).All(ok => ok);
        });

    private static bool Same(double? a, double? b) =>
        a.HasValue == b.HasValue && (!a.HasValue || Math.Abs(a.Value - b!.Value) <= 1e-9 * Math.Max(1, Math.Abs(a.Value)));

    private static void WriteData(Chart chart, object sheet, string[]? categories, List<SeriesSpec> series, bool numericCategories)
    {
        var rowCount = Math.Max(categories?.Length ?? 0, series.Max(s => s.Values.Length));
        var data = new object?[rowCount + 1, series.Count + 1];
        data[0, 0] = "";
        for (var c = 0; c < series.Count; c++)
        {
            data[0, c + 1] = series[c].Name;
        }

        for (var r = 0; r < rowCount; r++)
        {
            var label = categories != null && r < categories.Length ? categories[r] : (r + 1).ToString(CultureInfo.InvariantCulture);
            // 散点图的第一列是 x 值，必须写成数字；其他图表写成文本，避免被当成一个数据系列
            data[r + 1, 0] = numericCategories && double.TryParse(label, CultureInfo.InvariantCulture, out var x) ? x : label;
            for (var c = 0; c < series.Count; c++)
            {
                var values = series[c].Values;
                data[r + 1, c + 1] = r < values.Length ? values[r] : null;
            }
        }

        // 清空默认示例数据；连带删除默认的数据表对象，之后直接指定数据源即可
        Late.Call(Late.Get(sheet, "UsedRange"), "ClearContents");
        var address = $"$A$1:${CellRange.ColumnName(series.Count + 1)}${rowCount + 1}";
        Late.Set(Late.Get(sheet, "Range", address), "Value2", data);
        chart.SetSourceData($"='{Late.Get(sheet, "Name")}'!{address}", XlColumns);
    }

    private static bool IsScatter(XlChartType type) => type.ToString().StartsWith("xlXYScatter", StringComparison.Ordinal);
}
