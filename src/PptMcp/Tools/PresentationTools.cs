using ModelContextProtocol.Server;
using PptMcp.Builders;

namespace PptMcp.Tools;

[McpServerToolType]
public sealed class PresentationTools(PowerPointSession ppt)
{
    [McpServerTool(Name = "list_presentations", ReadOnly = true)]
    [Description("List presentations open in PowerPoint. The one marked current is the default target of every other tool.")]
    public async Task<string> ListPresentations(CancellationToken cancellationToken)
    {
        if (!PowerPointSession.IsPowerPointRunning())
        {
            return "PowerPoint is not running; no presentations are open.";
        }

        return await ppt.RunAsync(app =>
        {
            var list = new List<object>();
            var index = 1;
            foreach (Presentation p in app.Presentations)
            {
                list.Add(Summary(p, index++));
            }

            return list.Count == 0 ? "No presentations are open." : Json.Serialize(list);
        }, cancellationToken);
    }

    [McpServerTool(Name = "open_presentation")]
    [Description("Open a .pptx/.ppt file in PowerPoint (visible window) and make it current. If it is already open, it just becomes current.")]
    public Task<string> OpenPresentation(
        [Description("Absolute path of the file.")] string path,
        [Description("Open read-only.")] bool readOnly = false,
        CancellationToken cancellationToken = default)
    {
        var fullPath = Path.GetFullPath(path);
        if (!File.Exists(fullPath))
        {
            throw new McpException($"File not found: {fullPath}");
        }

        return ppt.RunAsync(app =>
        {
            foreach (Presentation p in app.Presentations)
            {
                if (string.Equals(p.FullName, fullPath, StringComparison.OrdinalIgnoreCase))
                {
                    ppt.SetCurrent(p);
                    return Json.Serialize(Summary(p));
                }
            }

            var opened = app.Presentations.Open(fullPath, ReadOnly: Ppt.Tri(readOnly), Untitled: MsoTriState.msoFalse, WithWindow: MsoTriState.msoTrue);
            if (!readOnly) ClickActions.ResolvePending(opened);
            ppt.SetCurrent(opened);
            return Json.Serialize(Summary(opened));
        }, cancellationToken);
    }

    [McpServerTool(Name = "create_presentation")]
    [Description("Create a new presentation in a visible window and make it current. Starts with no slides unless a template that contains slides is used.")]
    public Task<string> CreatePresentation(
        [Description("Optional absolute path of a .potx/.pptx to base the new presentation on (theme, layouts and any slides it contains).")] string? templatePath = null,
        [Description("Slide aspect ratio when no template is given: 16:9 (960x540 pt), 4:3 (720x540) or 16:10 (864x540).")] string aspectRatio = "16:9",
        CancellationToken cancellationToken = default)
    {
        var fullTemplate = templatePath == null ? null : Path.GetFullPath(templatePath);
        if (fullTemplate != null && !File.Exists(fullTemplate))
        {
            throw new McpException($"Template not found: {fullTemplate}");
        }

        var width = aspectRatio switch
        {
            "16:9" => 960f,
            "4:3" => 720f,
            "16:10" => 864f,
            _ => throw new McpException($"Unsupported aspectRatio '{aspectRatio}'. Use 16:9, 4:3 or 16:10."),
        };

        return ppt.RunAsync(app =>
        {
            Presentation created;
            if (fullTemplate != null)
            {
                // Untitled: 以模板为基础新建一个未命名副本，不会改动模板文件本身
                created = app.Presentations.Open(fullTemplate, ReadOnly: MsoTriState.msoFalse, Untitled: MsoTriState.msoTrue, WithWindow: MsoTriState.msoTrue);
            }
            else
            {
                created = app.Presentations.Add(MsoTriState.msoTrue);
                created.PageSetup.SlideWidth = width;
                created.PageSetup.SlideHeight = 540f;
            }

            if (fullTemplate != null) ClickActions.ResolvePending(created);
            ppt.SetCurrent(created);
            return Json.Serialize(Summary(created));
        }, cancellationToken);
    }

    [McpServerTool(Name = "save_presentation")]
    [Description("Save the presentation. Without path it saves in place (fails for never-saved presentations). With path it does Save As (.pptx/.pptm/.ppt/.potx). For PDF or images use export_presentation.")]
    public Task<string> SavePresentation(
        [Description("Absolute target path for Save As.")] string? path = null,
        [Description("Allow replacing an existing file at path.")] bool overwrite = false,
        [Description("Embed the fonts in the file so it looks the same on computers without them. Only TrueType fonts (.ttf/.ttc) embed; " +
            "PowerPoint skips .otf fonts such as the usual 思源 / Source Han builds, and variable fonts (e.g. Noto *-VF.ttf) go in whole, several MB per style. " +
            "The result lists the fonts that were actually embedded and the ones that were not.")] bool embedFonts = false,
        [Description(Params.Presentation)] string? presentation = null,
        CancellationToken cancellationToken = default)
    {
        var fullPath = path == null ? null : Path.GetFullPath(path);
        var format = fullPath == null ? default : SaveFormat(fullPath);

        return ppt.RunAsync(presentation, p =>
        {
            if (fullPath == null)
            {
                if (string.IsNullOrEmpty(p.Path))
                {
                    throw new McpException($"'{p.Name}' has never been saved; pass an absolute path.");
                }

                if (Ppt.IsTrue(p.ReadOnly))
                {
                    throw new McpException($"'{p.Name}' is open read-only; save it under another path.");
                }

                // 嵌入字体只有 SaveAs 能指定；另存到自己当前的路径等同于保存（路径必须和 FullName 完全一致，写法不同会被当成别的文件而报"正在使用"）
                if (!embedFonts)
                {
                    p.Save();
                    return $"Saved {p.FullName}";
                }

                p.SaveAs(p.FullName, SaveFormat(p.FullName), MsoTriState.msoTrue);
                return $"Saved {p.FullName}." + EmbeddedFonts.Report(p, p.FullName);
            }

            var isSelf = string.Equals(p.FullName, fullPath, StringComparison.OrdinalIgnoreCase);
            if (File.Exists(fullPath) && !isSelf && !overwrite)
            {
                throw new McpException($"{fullPath} already exists. Pass overwrite=true to replace it.");
            }

            if (!isSelf)
            {
                EnsureWritable(fullPath);
            }

            Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
            if (!embedFonts)
            {
                p.SaveAs(fullPath, format);
                return $"Saved as {p.FullName}";
            }

            p.SaveAs(fullPath, format, MsoTriState.msoTrue);
            return $"Saved as {p.FullName}." + EmbeddedFonts.Report(p, p.FullName);
        }, cancellationToken);
    }

    [McpServerTool(Name = "export_presentation")]
    [Description("Export a copy without changing the presentation: 'pdf' writes one PDF file (slides, notes pages, handouts or outline); " +
        "'png' writes slide01.png, slide02.png… into the target folder.")]
    public Task<string> ExportPresentation(
        [Description("Absolute path: the .pdf file for pdf, or a folder for png.")] string path,
        [Description("pdf | png")] string format = "pdf",
        [Description("PNG scale; 1 = one pixel per point (960x540 for 16:9).")] float scale = 2f,
        [Description("PDF content: " + PdfContent.Values + " (handoutsN = N slides per page).")] string content = "slides",
        [Description("PDF: include hidden slides.")] bool includeHidden = false,
        [Description(Params.Presentation)] string? presentation = null,
        CancellationToken cancellationToken = default)
    {
        var fullPath = Path.GetFullPath(path);
        return ppt.RunAsync(presentation, p =>
        {
            switch (format.ToLowerInvariant())
            {
                case "pdf":
                    var output = PdfContent.Parse(content);
                    EnsureWritable(fullPath);
                    Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
                    PdfContent.Export(p, fullPath, output, includeHidden);
                    return $"Exported PDF ({content}) to {fullPath}";

                case "png":
                    Directory.CreateDirectory(fullPath);
                    var width = (int)(p.PageSetup.SlideWidth * scale);
                    var height = (int)(p.PageSetup.SlideHeight * scale);
                    foreach (Slide slide in p.Slides)
                    {
                        slide.Export(Path.Combine(fullPath, $"slide{slide.SlideIndex:D2}.png"), "PNG", width, height);
                    }

                    return $"Exported {p.Slides.Count} PNG file(s) ({width}x{height}) to {fullPath}";

                default:
                    throw new McpException($"Unsupported format '{format}'. Use pdf or png.");
            }
        }, cancellationToken);
    }

    [McpServerTool(Name = "close_presentation", Destructive = true)]
    [Description("Close a presentation. save=false discards unsaved changes.")]
    public Task<string> ClosePresentation(
        [Description("Save before closing (the presentation must have been saved to a path before).")] bool save,
        [Description(Params.Presentation)] string? presentation = null,
        CancellationToken cancellationToken = default) =>
        ppt.RunAsync(presentation, p =>
        {
            var name = p.Name;
            var dirty = !Ppt.IsTrue(p.Saved);
            if (save)
            {
                if (string.IsNullOrEmpty(p.Path))
                {
                    throw new McpException($"'{name}' has never been saved; call save_presentation with a path first.");
                }

                p.Save();
            }
            else
            {
                // 标记为已保存，避免 PowerPoint 弹出"是否保存"对话框
                p.Saved = MsoTriState.msoTrue;
            }

            p.Close();
            return $"Closed {name}" + (save ? " (saved)" : dirty ? " (unsaved changes discarded)" : "");
        }, cancellationToken);

    private object Summary(Presentation p, int? index = null) => new
    {
        index,
        name = p.Name,
        path = string.IsNullOrEmpty(p.Path) ? null : p.FullName,
        slides = p.Slides.Count,
        slideWidth = Ppt.Round(p.PageSetup.SlideWidth),
        slideHeight = Ppt.Round(p.PageSetup.SlideHeight),
        saved = Ppt.IsTrue(p.Saved),
        readOnly = Ppt.IsTrue(p.ReadOnly) ? true : (bool?)null,
        current = ppt.IsCurrent(p),
    };

    /// <summary>
    /// 目标文件只读或被别的程序占用时，PowerPoint 会弹出报错对话框把调用卡住，所以先检查，直接返回错误。
    /// </summary>
    private static void EnsureWritable(string path)
    {
        if (!File.Exists(path))
        {
            return;
        }

        if (File.GetAttributes(path).HasFlag(FileAttributes.ReadOnly))
        {
            throw new McpException($"{path} is read-only.");
        }

        try
        {
            using var _ = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        }
        catch (IOException)
        {
            throw new McpException($"{path} is open in another program; close it there first.");
        }
        catch (UnauthorizedAccessException)
        {
            throw new McpException($"No permission to write {path}.");
        }
    }

    private static PpSaveAsFileType SaveFormat(string path) => Path.GetExtension(path).ToLowerInvariant() switch
    {
        ".pptx" => PpSaveAsFileType.ppSaveAsOpenXMLPresentation,
        ".pptm" => PpSaveAsFileType.ppSaveAsOpenXMLPresentationMacroEnabled,
        ".ppt" => PpSaveAsFileType.ppSaveAsPresentation,
        ".potx" => PpSaveAsFileType.ppSaveAsOpenXMLTemplate,
        var ext => throw new McpException($"Cannot save as '{ext}'. Use .pptx/.pptm/.ppt/.potx, or export_presentation for pdf/png."),
    };
}
