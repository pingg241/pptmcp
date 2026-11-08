using System.Runtime.InteropServices;

namespace PptMcp;

/// <summary>PowerPoint COM 对象的通用辅助方法。都必须在 STA 线程上调用。</summary>
internal static class Ppt
{
    private const int MaxTextLength = 1000;

    public static MsoTriState Tri(bool value) => value ? MsoTriState.msoTrue : MsoTriState.msoFalse;

    public static bool IsTrue(MsoTriState value) => value == MsoTriState.msoTrue;

    public static float Round(float value) => MathF.Round(value, 1);

    /// <summary>
    /// 读取某些形状不支持的属性：COM 报错，像表格单元格那样返回 E_NOTIMPL，
    /// 或像图表、表格读发光、柔化边缘时返回 E_INVALIDARG（互操作层把它变成 ArgumentException）。
    /// </summary>
    public static T? Try<T>(Func<T> read)
    {
        try
        {
            return read();
        }
        catch (Exception ex) when (ex is COMException or NotImplementedException or InvalidCastException or ArgumentException)
        {
            return default;
        }
    }

    // 表格单元格的 Shape 不实现 Type，读取会抛 NotImplementedException
    public static bool IsPlaceholder(Shape shape) => Try(() => shape.Type) == MsoShapeType.msoPlaceholder;

    public static string FullPath(string path, string what = "File")
    {
        var full = System.IO.Path.GetFullPath(path);
        return File.Exists(full) ? full : throw new McpException($"{what} not found: {full}");
    }

    public static Slide GetSlide(Presentation presentation, int index)
    {
        var count = presentation.Slides.Count;
        if (index < 1 || index > count)
        {
            throw new McpException($"Slide {index} does not exist; the presentation has {count} slide(s).");
        }

        return presentation.Slides[index];
    }

    /// <summary>按 id 查找形状，包括组合内部的子形状。</summary>
    public static Shape GetShape(Slide slide, int shapeId)
    {
        foreach (Shape shape in slide.Shapes)
        {
            if (shape.Id == shapeId)
            {
                return shape;
            }

            if (shape.Type == MsoShapeType.msoGroup)
            {
                foreach (Shape child in shape.GroupItems)
                {
                    if (child.Id == shapeId)
                    {
                        return child;
                    }
                }
            }
        }

        throw new McpException($"Shape id {shapeId} not found on slide {slide.SlideIndex}. Call get_slide to list shape ids.");
    }

    /// <summary>"3"、"1,3-5"、"all" → 幻灯片序号列表。</summary>
    public static List<int> ParseSlideSet(string spec, int count)
    {
        if (spec.Trim().Equals("all", StringComparison.OrdinalIgnoreCase))
        {
            return Enumerable.Range(1, count).ToList();
        }

        var result = new SortedSet<int>();
        foreach (var part in spec.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var bounds = part.Split('-', 2, StringSplitOptions.TrimEntries);
            var to = 0;
            if (!int.TryParse(bounds[0], out var from) || (bounds.Length == 2 && !int.TryParse(bounds[1], out to)))
            {
                throw new McpException($"Invalid slide list '{spec}'. Use e.g. '3', '1,3-5' or 'all'.");
            }

            if (bounds.Length == 1)
            {
                to = from;
            }

            for (var i = from; i <= to; i++)
            {
                if (i < 1 || i > count)
                {
                    throw new McpException($"Slide {i} does not exist; the presentation has {count} slide(s).");
                }

                result.Add(i);
            }
        }

        return result.Count > 0 ? result.ToList() : throw new McpException("No slides selected.");
    }

    /// <summary>让 PowerPoint 窗口跳到正在编辑的幻灯片，方便用户实时观看。失败不影响操作本身。</summary>
    public static void ShowSlide(Presentation presentation, int slideIndex)
    {
        try
        {
            if (presentation.Windows.Count > 0)
            {
                presentation.Windows[1].View.GotoSlide(slideIndex);
            }
        }
        catch (COMException)
        {
        }
    }

    public static bool HasText(Shape shape) =>
        IsTrue(shape.HasTextFrame) && IsTrue(shape.TextFrame2.HasText);

    public static string GetText(TextRange2 range) => range.Text.Replace('\r', '\n').Replace('\v', '\n');

    public static string? Truncate(string? text, int max = MaxTextLength) =>
        text == null || text.Length <= max ? text : text[..max] + "…";

    public static string? GetTitle(Slide slide)
    {
        if (!IsTrue(slide.Shapes.HasTitle))
        {
            return null;
        }

        var title = slide.Shapes.Title;
        return HasText(title) ? GetText(title.TextFrame2.TextRange) : null;
    }

    public static Shape? GetNotesPlaceholder(Slide slide)
    {
        foreach (Shape shape in slide.NotesPage.Shapes.Placeholders)
        {
            if (shape.PlaceholderFormat.Type == PpPlaceholderType.ppPlaceholderBody)
            {
                return shape;
            }
        }

        return null;
    }

    public static string? GetNotes(Slide slide)
    {
        var notes = GetNotesPlaceholder(slide);
        return notes != null && HasText(notes) ? GetText(notes.TextFrame2.TextRange) : null;
    }

    public static string ShapeTypeName(Shape shape) => TrimPrefix(shape.Type.ToString(), "mso");

    public static string? PlaceholderTypeName(Shape shape) =>
        shape.Type == MsoShapeType.msoPlaceholder ? PlaceholderTypeName(shape.PlaceholderFormat.Type) : null;

    public static string PlaceholderTypeName(PpPlaceholderType type) => TrimPrefix(type.ToString(), "ppPlaceholder");

    public static bool IsBodyLike(PpPlaceholderType type) =>
        type is PpPlaceholderType.ppPlaceholderBody or PpPlaceholderType.ppPlaceholderObject or PpPlaceholderType.ppPlaceholderSubtitle;

    public static bool IsTitleLike(PpPlaceholderType type) =>
        type is PpPlaceholderType.ppPlaceholderTitle or PpPlaceholderType.ppPlaceholderCenterTitle or PpPlaceholderType.ppPlaceholderVerticalTitle;

    public static string TrimPrefix(string value, string prefix) =>
        value.StartsWith(prefix, StringComparison.Ordinal) ? value[prefix.Length..] : value;
}
