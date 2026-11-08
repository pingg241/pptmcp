using System.Xml.Linq;
using PptMcp.Com;
using PptMcp.Gvml;

namespace PptMcp.Builders;

/// <summary>
/// 图表。新建和改数据都不经过 Excel：按 PowerPoint 原生图表的模板合成图表 XML（数据写在缓存里），经剪贴板粘贴到幻灯片上。
/// 这样不会闪出 Excel 窗口，也避开了 PowerPoint 图表数据窗口"网格已打开"后整份文稿都写不进数据的老毛病。
/// 改数据时读出图表现有的 XML、只换数据后粘贴一个新图表替换原来的，格式、名称、动画都保留，但形状 id 会变。
/// 只有没有模板的类型（曲面图、股价图）和组合里的图表仍通过嵌入的 Excel 工作簿写数据（<see cref="ExcelChartData"/>）。
/// </summary>
internal static class ChartBuilder
{
    public static Shape Add(Slide slide, ElementSpec e)
    {
        if (e.Series is not { Count: > 0 })
        {
            throw new McpException("A chart element needs at least one entry in 'series'.");
        }

        float left = ElementBuilder.Required(e.Left, "left", e), top = ElementBuilder.Required(e.Top, "top", e);
        float width = ElementBuilder.Required(e.Width, "width", e), height = ElementBuilder.Required(e.Height, "height", e);
        var template = ChartTypes.Template(e.ChartType ?? "column", out var convertTo);
        if (template == null)
        {
            return ExcelChartData.Add(slide, e, convertTo!.Value, left, top, width, height);
        }

        var data = new ChartContent(e.Categories ?? [], e.Series);
        var xml = ChartTemplates.IsModern(template) ? ChartexXml.Create(template, data, e.Totals) : ChartXml.Create(template, data);
        var shape = ClipboardGate.Paste(slide, ClipboardGate.GvmlFormat, ChartPackage.Build(template, xml, left, top, width, height))[1];
        try
        {
            // 和 PowerPoint 自己插入的图表一样命名
            shape.Name = $"Chart {shape.Id - 1}";
            shape.Left = left;
            shape.Top = top;
            shape.Width = width;
            shape.Height = height;
            if (convertTo is { } type)
            {
                shape.Chart.ChartType = type;
            }

            ChartOptions.Apply(shape.Chart, e);
        }
        catch
        {
            // 不留下半成品图表
            shape.Delete();
            throw;
        }

        return shape;
    }

    /// <summary>
    /// 修改已有图表，返回修改后的形状。只改类型、标题等选项时原地修改；改数据（或换成 / 换掉新式图表）时重新粘贴，形状 id 会变。
    /// 只给 categories 或只给 series 时，另一部分沿用图表现有数据。
    /// </summary>
    public static Shape Update(Presentation presentation, Slide slide, Shape shape, ElementSpec e)
    {
        var chart = shape.Chart;
        var modernNow = ChartTypes.IsModern(chart.ChartType);
        var newTemplate = e.ChartType == null ? null : ChartTypes.Template(e.ChartType, out _);
        var modernNew = newTemplate != null && ChartTemplates.IsModern(newTemplate);

        // 新式图表不能通过 ChartType 互转，换类型要按新类型重新生成
        var rebuild = e.ChartType != null && (modernNow || modernNew) && !string.Equals(newTemplate, ChartTypes.Name(chart.ChartType), StringComparison.OrdinalIgnoreCase);
        if (e.Categories == null && e.Series == null && e.Totals == null && !rebuild)
        {
            if (e.ChartType != null && !modernNow)
            {
                chart.ChartType = ChartTypes.Resolve(e.ChartType);
            }

            ChartOptions.Apply(chart, e);
            return shape;
        }

        if (Ppt.IsTrue(shape.Child))
        {
            if (modernNow || modernNew)
            {
                throw new McpException("This chart is inside a group; ungroup it first.");
            }

            ExcelChartData.Update(chart, e);
            return shape;
        }

        return Replace(presentation, slide, shape, e, newTemplate);
    }

    /// <summary>
    /// 读出图表现有的 XML，按新数据生成新图表，粘贴后替换原来的。新图表先配置好，再接替旧图表；任何一步失败都只删掉新图表。
    /// </summary>
    private static Shape Replace(Presentation presentation, Slide slide, Shape shape, ElementSpec e, string? newTemplate)
    {
        using var charts = new ChartXmlReader(presentation, slide);
        var (chartPart, xml) = charts.Find(shape.Id) ?? throw new McpException($"Could not find chart {shape.Id} in the saved copy of the slide.");
        var source = charts.Source;
        var workbook = ChartWorkbook.Find(source, chartPart, xml);
        var modern = xml.Root!.Name.Namespace == ChartexXml.Cx;
        var sameKind = newTemplate == null || (modern ? ChartTemplates.IsModern(newTemplate) && ChartexXml.Kind(xml) == newTemplate : !ChartTemplates.IsModern(newTemplate));
        var replacement = sameKind
            ? Rewrite(source, slide, shape, chartPart, xml, workbook, e)
            : Rebuild(shape, xml, workbook, e, newTemplate!);
        if (replacement == null)
        {
            return shape;
        }

        var pasted = ClipboardGate.Paste(slide, ClipboardGate.GvmlFormat, replacement.Gvml)[1];
        return ShapeReplacer.Replace(slide, shape, pasted, prepare: created =>
        {
            if (replacement.ConvertTo is { } type)
            {
                created.Chart.ChartType = type;
            }

            if (replacement.Title != null)
            {
                ChartOptions.SetTitle(created.Chart, replacement.Title);
            }

            ChartOptions.Apply(created.Chart, e);
        });
    }

    /// <summary>替换用的新图表：GVML 包、粘贴后要改成的类型、要设回的标题（null 表示不用管）。</summary>
    private sealed record Replacement(byte[] Gvml, XlChartType? ConvertTo, string? Title);

    /// <summary>
    /// 同类图表：在原来的 XML 上只换数据，格式全部保留。带嵌入工作簿时同时改好工作簿里对应的单元格；
    /// 工作簿改不了时（共享公式等）普通图表退回经 Excel 原地修改（返回 null），新式图表报错，都不丢掉工作簿。
    /// </summary>
    private static Replacement? Rewrite(SourcePackage source, Slide slide, Shape shape, string chartPart, XDocument xml, string? workbook, ElementSpec e)
    {
        var modern = xml.Root!.Name.Namespace == ChartexXml.Cx;
        var before = new XDocument(xml);
        XlChartType? convertTo = null;
        if (modern)
        {
            var current = ChartexXml.ReadData(xml);
            ChartexXml.SetData(xml, new ChartContent(e.Categories ?? current.Categories, e.Series ?? current.Series), e.Totals, workbook != null);
        }
        else
        {
            ChartXml.SetData(xml, e.Categories, e.Series, PaletteOf(source, chartPart), workbook != null);
            convertTo = e.ChartType == null ? null : ChartTypes.Resolve(e.ChartType);
        }

        byte[]? patched = null;
        if (workbook != null)
        {
            patched = ChartWorkbook.Patch(source.Read(workbook), before, xml, out var problem);
            if (patched == null)
            {
                if (modern)
                {
                    throw new McpException($"Cannot update this chart's data workbook without breaking it: {problem}. Change the data in PowerPoint (Edit Data).");
                }

                CallNotes.Add($"The data was written through Excel because the chart's workbook could not be updated directly: {problem}.");
                ExcelChartData.Update(shape.Chart, e);
                return null;
            }
        }

        var bytes = OpenXml.ToBytes(xml);
        var gvml = ShapeConverter.Convert(source, slide.SlideIndex, shape.Id,
            rewrite: (part, original) => part == chartPart ? bytes : part == workbook ? patched! : original)
            ?? throw new McpException("This chart contains content that cannot be re-created; change its data in PowerPoint (Edit Data).");
        return new Replacement(gvml, convertTo, Title: null);
    }

    /// <summary>
    /// 普通图表和新式图表之间、或不同的新式图表之间不能互转：按新类型的模板重新生成。原来的格式和工作簿沿用不了，
    /// 只带上数据和标题（没有标题时也保持没有，免得模板按系列名自动加一个）。
    /// </summary>
    private static Replacement Rebuild(Shape shape, XDocument xml, string? workbook, ElementSpec e, string template)
    {
        var modern = xml.Root!.Name.Namespace == ChartexXml.Cx;
        var current = modern ? ChartexXml.ReadData(xml) : ChartXml.ReadData(xml);
        var data = new ChartContent(e.Categories ?? current.Categories, e.Series ?? current.Series);
        var totals = e.Totals ?? (modern && ChartexXml.Kind(xml) == "waterfall" ? ChartexXml.Totals(xml) : null);
        var created = ChartTemplates.IsModern(template) ? ChartexXml.Create(template, data, totals) : ChartXml.Create(template, data);
        ChartTypes.Template(e.ChartType!, out var convertTo);
        if (workbook != null)
        {
            CallNotes.Add("The chart was re-created for the new type; its data workbook (other sheets, formulas) was not carried over.");
        }

        return new Replacement(ChartPackage.Build(template, created, shape.Left, shape.Top, shape.Width, shape.Height), convertTo,
            e.ChartTitle ?? (shape.Chart.HasTitle ? shape.Chart.ChartTitle.Text : ""));
    }

    private static Palette PaletteOf(SourcePackage source, string chartPart) =>
        source.Relations(chartPart).FirstOrDefault(r => r.Type.EndsWith("/chartColorStyle", StringComparison.Ordinal)) is { } colors
            ? Palette.Parse(source.Read(OpenXml.Resolve(chartPart, colors.Target)))
            : Palette.Parse(ChartTemplates.Colors("column"));
}
