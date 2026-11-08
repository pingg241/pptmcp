using System.Collections.Concurrent;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;

namespace PptMcp.Builders;

/// <summary>
/// 图表按系列 / 类别逐步出现。COM 的 AddEffect、ConvertToBuildLevel 对图表的这类级别一律拒绝，
/// 但"动画刷"（PickupAnimation / ApplyAnimation）能原样复制，并按目标图表的系列数、类别数重新展开。
/// 所以内置一个只有柱形图的模板文稿：运行时写好所需模式的动画 XML，隐藏打开，把动画刷到目标图表上。
/// 不经过剪贴板，目标图表和页面上的其他动画都不受影响。
/// </summary>
internal static partial class ChartBuild
{
    private const string ResourceName = "chart-build-template.pptx";
    private const string SlidePart = "ppt/slides/slide1.xml";
    private const int TemplateShapeId = 2;
    private const int TemplateSeries = 3;
    private const int TemplateCategories = 4;

    // animateBy → (bldChart 的 bld 值, 每一步 a:chart 的 bldStep)
    private static readonly Dictionary<string, (string Build, string Step)> Modes = new(StringComparer.OrdinalIgnoreCase)
    {
        ["series"] = ("series", "series"),
        ["category"] = ("category", "category"),
        ["seriesElements"] = ("seriesEl", "ptInSeries"),
        ["categoryElements"] = ("categoryEl", "ptInCategory"),
    };

    // 每种组合的模板只生成一次
    private static readonly ConcurrentDictionary<(string Mode, bool Background), byte[]> Templates = new();

    public static IEnumerable<string> ModeNames => Modes.Keys;

    public static bool TryNormalize(string animateBy, out string mode)
    {
        mode = Modes.Keys.FirstOrDefault(k => k.Equals(animateBy, StringComparison.OrdinalIgnoreCase)) ?? "";
        return mode.Length > 0;
    }

    /// <summary>
    /// PowerPoint 按图表类型限制可用的逐步方式（与界面"效果选项"一致，已实测）；不支持的方式会被退化成一步。
    /// 返回 null 表示四种都支持（柱形、条形、圆环等）。
    /// </summary>
    public static string[]? SupportedModes(XlChartType type)
    {
        var name = type.ToString();
        if (name.Contains("Pie", StringComparison.Ordinal))
        {
            return ["category"];
        }

        if (name.StartsWith("xlArea", StringComparison.Ordinal) || name.StartsWith("xl3DArea", StringComparison.Ordinal) ||
            name.StartsWith("xlRadar", StringComparison.Ordinal))
        {
            return ["series"];
        }

        if (name.StartsWith("xlLine", StringComparison.Ordinal) || name.StartsWith("xl3DLine", StringComparison.Ordinal) ||
            name.StartsWith("xlXYScatter", StringComparison.Ordinal))
        {
            return ["series", "category"];
        }

        return null;
    }

    /// <summary>按图表当前的系列数、类别数，这种方式应展开成几步。</summary>
    public static int ExpectedSteps(Chart chart, string mode, bool animateBackground)
    {
        var series = ((SeriesCollection)chart.SeriesCollection()).Count;
        var categories = series == 0 ? 0 : ((Points)((Series)chart.SeriesCollection(1)).Points()).Count;
        var steps = mode switch
        {
            "series" => series,
            "category" => categories,
            _ => series * categories,
        };
        return steps + (animateBackground ? 1 : 0);
    }

    /// <summary>把逐步动画刷到图表上，替换该图表原有的动画。新效果排在动画序列末尾。</summary>
    public static void Apply(Shape chart, string mode, bool animateBackground)
    {
        var app = chart.Application;
        var path = Path.Combine(Path.GetTempPath(), $"pptmcp-chart-build-{Guid.NewGuid():N}.pptx");
        File.WriteAllBytes(path, Templates.GetOrAdd((mode, animateBackground), key => BuildTemplate(key.Mode, key.Background)));

        var alerts = app.DisplayAlerts;
        Presentation? template = null;
        try
        {
            app.DisplayAlerts = PpAlertLevel.ppAlertsNone;
            template = app.Presentations.Open(path, MsoTriState.msoTrue, MsoTriState.msoFalse, MsoTriState.msoFalse);
            template.Slides[1].Shapes[1].PickupAnimation();
            chart.ApplyAnimation();
        }
        finally
        {
            // 关闭模板失败也要恢复用户的提示设置
            try
            {
                template?.Close();
            }
            finally
            {
                app.DisplayAlerts = alerts;
                try
                {
                    File.Delete(path);
                }
                catch (IOException)
                {
                    // 临时目录里的残留无害，不影响结果
                }
            }
        }

    }

    private static byte[] BuildTemplate(string mode, bool animateBackground)
    {
        using var output = new MemoryStream();
        using (var source = typeof(ChartBuild).Assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException($"Embedded resource {ResourceName} is missing."))
        {
            source.CopyTo(output);
        }

        using (var zip = new ZipArchive(output, ZipArchiveMode.Update, leaveOpen: true))
        {
            var entry = zip.GetEntry(SlidePart) ?? throw new InvalidOperationException($"{ResourceName} has no {SlidePart}.");
            string xml;
            using (var reader = new StreamReader(entry.Open()))
            {
                xml = reader.ReadToEnd();
            }

            xml = TimingElement().Replace(xml, Timing(Modes[mode], animateBackground), 1);
            entry.Delete();
            using var writer = new StreamWriter(zip.CreateEntry(SlidePart).Open(), new UTF8Encoding(false));
            writer.Write(xml);
        }

        return output.ToArray();
    }

    /// <summary>
    /// 生成 PowerPoint 自己保存逐步动画时的结构：可选的背景一步（坐标轴、图例），之后每个系列 / 类别 / 数据点一步，
    /// 每步单击出现；bldLst 里用 bldChart 声明构建方式。效果类型、时长、触发方式刷过去之后再用 COM 调整。
    /// </summary>
    private static string Timing((string Build, string Step) mode, bool animateBackground)
    {
        var series = Enumerable.Range(0, TemplateSeries);
        var categories = Enumerable.Range(0, TemplateCategories);
        // seriesIdx / categoryIdx 的 -3 表示背景、-4 表示"该维度整体"，与 PowerPoint 保存的写法一致
        var targets = mode.Step switch
        {
            "series" => series.Select(s => (Series: s, Category: -4)),
            "category" => categories.Select(c => (Series: -4, Category: c)),
            "ptInSeries" => series.SelectMany(s => categories.Select(c => (Series: s, Category: c))),
            _ => categories.SelectMany(c => series.Select(s => (Series: s, Category: c))),
        };
        var steps = targets.Select(t => (t.Series, t.Category, mode.Step));
        if (animateBackground)
        {
            steps = steps.Prepend((-3, -3, "gridLegend"));
        }

        var xml = new StringBuilder(
            "<p:timing><p:tnLst><p:par><p:cTn id=\"1\" dur=\"indefinite\" restart=\"never\" nodeType=\"tmRoot\"><p:childTnLst>" +
            "<p:seq concurrent=\"1\" nextAc=\"seek\"><p:cTn id=\"2\" dur=\"indefinite\" nodeType=\"mainSeq\"><p:childTnLst>");
        var id = 3;
        foreach (var (s, c, step) in steps)
        {
            xml.Append(
                $"<p:par><p:cTn id=\"{id}\" fill=\"hold\"><p:stCondLst><p:cond delay=\"indefinite\"/></p:stCondLst><p:childTnLst>" +
                $"<p:par><p:cTn id=\"{id + 1}\" fill=\"hold\"><p:stCondLst><p:cond delay=\"0\"/></p:stCondLst><p:childTnLst>" +
                $"<p:par><p:cTn id=\"{id + 2}\" presetID=\"1\" presetClass=\"entr\" presetSubtype=\"0\" fill=\"hold\" grpId=\"0\" nodeType=\"clickEffect\">" +
                "<p:stCondLst><p:cond delay=\"0\"/></p:stCondLst><p:childTnLst><p:set><p:cBhvr>" +
                $"<p:cTn id=\"{id + 3}\" dur=\"1\" fill=\"hold\"><p:stCondLst><p:cond delay=\"0\"/></p:stCondLst></p:cTn>" +
                $"<p:tgtEl><p:spTgt spid=\"{TemplateShapeId}\"><p:graphicEl><a:chart seriesIdx=\"{s}\" categoryIdx=\"{c}\" bldStep=\"{step}\"/></p:graphicEl></p:spTgt></p:tgtEl>" +
                "<p:attrNameLst><p:attrName>style.visibility</p:attrName></p:attrNameLst></p:cBhvr><p:to><p:strVal val=\"visible\"/></p:to></p:set>" +
                "</p:childTnLst></p:cTn></p:par></p:childTnLst></p:cTn></p:par></p:childTnLst></p:cTn></p:par>");
            id += 4;
        }

        xml.Append(
            "</p:childTnLst></p:cTn>" +
            "<p:prevCondLst><p:cond evt=\"onPrev\" delay=\"0\"><p:tgtEl><p:sldTgt/></p:tgtEl></p:cond></p:prevCondLst>" +
            "<p:nextCondLst><p:cond evt=\"onNext\" delay=\"0\"><p:tgtEl><p:sldTgt/></p:tgtEl></p:cond></p:nextCondLst>" +
            "</p:seq></p:childTnLst></p:cTn></p:par></p:tnLst>" +
            $"<p:bldLst><p:bldGraphic spid=\"{TemplateShapeId}\" grpId=\"0\"><p:bldSub>" +
            $"<a:bldChart bld=\"{mode.Build}\"{(animateBackground ? "" : " animBg=\"0\"")}/></p:bldSub></p:bldGraphic></p:bldLst></p:timing>");
        return xml.ToString();
    }

    [GeneratedRegex("<p:timing>.*</p:timing>", RegexOptions.Singleline)]
    private static partial Regex TimingElement();
}
