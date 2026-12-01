namespace PptMcp.Builders;

/// <summary>
/// export_presentation 的 PDF 内容：幻灯片、备注页、讲义或大纲。
/// 经 com_invoke 后期绑定调 ExportAsFixedFormat 会报类型不匹配（已实测），所以由工具走强类型接口导出。
/// </summary>
internal static class PdfContent
{
    public const string Values = "slides | notes | outline | handouts1 | handouts2 | handouts3 | handouts4 | handouts6 | handouts9";

    public static PpPrintOutputType Parse(string content) => content.ToLowerInvariant() switch
    {
        "slides" => PpPrintOutputType.ppPrintOutputSlides,
        "notes" => PpPrintOutputType.ppPrintOutputNotesPages,
        "outline" => PpPrintOutputType.ppPrintOutputOutline,
        "handouts1" => PpPrintOutputType.ppPrintOutputOneSlideHandouts,
        "handouts2" => PpPrintOutputType.ppPrintOutputTwoSlideHandouts,
        "handouts3" => PpPrintOutputType.ppPrintOutputThreeSlideHandouts,
        "handouts4" => PpPrintOutputType.ppPrintOutputFourSlideHandouts,
        "handouts6" => PpPrintOutputType.ppPrintOutputSixSlideHandouts,
        "handouts9" => PpPrintOutputType.ppPrintOutputNineSlideHandouts,
        _ => throw new McpException($"Unsupported PDF content '{content}'. Use {Values}."),
    };

    /// <summary>
    /// ExportAsFixedFormat 的 PrintHiddenSlides 参数和 PrintOptions.PrintHiddenSlides 都不起作用（已实测），
    /// 所以要导出隐藏页时临时取消隐藏，导出后恢复，文稿的已保存状态也还原。
    /// </summary>
    public static void Export(Presentation p, string path, PpPrintOutputType output, bool includeHidden)
    {
        var hidden = includeHidden
            ? p.Slides.Cast<Slide>().Where(s => Ppt.IsTrue(s.SlideShowTransition.Hidden)).ToList()
            : [];
        var saved = p.Saved;
        hidden.ForEach(s => s.SlideShowTransition.Hidden = MsoTriState.msoFalse);
        try
        {
            p.ExportAsFixedFormat(path, PpFixedFormatType.ppFixedFormatTypePDF, PpFixedFormatIntent.ppFixedFormatIntentPrint, OutputType: output);
        }
        finally
        {
            hidden.ForEach(s => s.SlideShowTransition.Hidden = MsoTriState.msoTrue);
            p.Saved = saved;
        }
    }
}
