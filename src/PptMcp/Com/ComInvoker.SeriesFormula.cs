using System.Reflection;
using System.Runtime.InteropServices;

namespace PptMcp.Com;

// com_invoke 读系列公式（Series.Formula 等）时的特殊处理
internal sealed partial class ComInvoker
{
    // 图表的数据工作簿没加载时（从文件打开的文稿里的图表都是这样）读这几个属性会让 PowerPoint 崩溃（chart.dll，已实测），
    // 读之前先在后台加载工作簿
    private static readonly HashSet<string> SeriesFormulas = new(StringComparer.OrdinalIgnoreCase)
    {
        "Formula", "FormulaLocal", "FormulaR1C1", "FormulaR1C1Local",
    };

    private static bool IsSeriesFormula(string typeName, string member) =>
        typeName == "Series" && SeriesFormulas.Contains(member);

    /// <summary>
    /// 在后台加载图表的数据工作簿后再读系列公式，读完关闭。直接访问 ChartData.Workbook（不调用 Activate）
    /// 不会显示 Excel 窗口；工作簿关闭后 Excel 还要停留几秒才退出，引用延后释放。
    /// </summary>
    private object? ReadSeriesFormula(object series, string name, object?[] args)
    {
        // Series 的上一级是 ChartGroup，再上一级才是 Chart
        var chart = series;
        for (var i = 0; i < 3 && ComTypeInfo.TypeName(chart) != "Chart"; i++)
        {
            chart = InvokeRaw(chart, "Parent", BindingFlags.GetProperty, [])
                ?? throw new McpException("Could not find the chart this series belongs to.");
        }

        // 加载、关闭数据工作簿会把图表所在的文稿标成"已修改"，但内容并没有变；读完恢复它原来的保存状态，免得关闭时被问是否保存。
        // 只管这一份文稿：别的文稿这期间要是被用户改了，不能替用户标回"已保存"
        var owner = chart;
        for (var i = 0; i < 6 && owner != null && ComTypeInfo.TypeName(owner) is not ("Presentation" or "_Presentation"); i++)
        {
            owner = Ppt.Try(() => InvokeRaw(owner, "Parent", BindingFlags.GetProperty, []));
        }

        var saved = owner is Presentation p && Ppt.IsTrue(p.Saved) ? p : null;

        object workbook;
        try
        {
            workbook = Late.Get(Late.Get(chart, "ChartData"), "Workbook");
        }
        catch (COMException)
        {
            throw new McpException(
                $"Series.{name} needs the chart's data workbook, and this chart has none (it shows cached data only). " +
                "Read Name, Values and XValues instead.");
        }

        // 用户正在"编辑数据"时工作簿开在可见的 Excel 窗口里：读完保持原样，不替用户关掉
        // （实测关掉这样的工作簿偶尔会让 PowerPoint 在 chart.dll 里崩溃）
        var editing = Ppt.Try(() => (bool)Late.Get(Late.Get(Late.Get(workbook, "Windows"), "Item", 1), "Visible"));
        try
        {
            return InvokeRaw(series, name, GetOrCall, args);
        }
        finally
        {
            if (!editing)
            {
                Late.Call(workbook, "Close");
            }

            DeferredRelease.Add(workbook);
            if (saved != null)
            {
                saved.Saved = MsoTriState.msoTrue;
            }
        }
    }
}
