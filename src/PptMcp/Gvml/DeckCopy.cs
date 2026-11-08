namespace PptMcp.Gvml;

/// <summary>
/// 文稿的临时副本（SaveCopyAs 到临时目录），用来读出 COM 拿不到的 XML。
/// 不改变文稿的路径和保存状态，也不进撤销记录；用完删除。
/// </summary>
internal sealed class DeckCopy : IDisposable
{
    public DeckCopy(Presentation presentation)
    {
        // 启用宏的文稿另存成同样的格式，免得转换格式时弹出"将丢失宏"的提示
        var macros = string.Equals(System.IO.Path.GetExtension(presentation.Name), ".pptm", StringComparison.OrdinalIgnoreCase);
        Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"pptmcp-copy-{Guid.NewGuid():N}{(macros ? ".pptm" : ".pptx")}");
        presentation.SaveCopyAs(Path, macros ? PpSaveAsFileType.ppSaveAsOpenXMLPresentationMacroEnabled : PpSaveAsFileType.ppSaveAsOpenXMLPresentation);
    }

    public string Path { get; }

    public SourcePackage Open() => new(Path);

    public void Dispose()
    {
        try
        {
            File.Delete(Path);
        }
        catch (IOException)
        {
            // 临时目录里的残留无害
        }
    }
}
