namespace PptMcp.Text;

internal static class TextSearch
{
    private const int ContextChars = 20;

    /// <summary>幻灯片上所有可搜索的文本：文本框、占位符、表格单元格、组合成员、SmartArt 节点，以及备注。</summary>
    public static IEnumerable<(TextRange2 Range, int ShapeId, string Where)> Containers(Slide slide, bool includeNotes)
    {
        foreach (Shape shape in slide.Shapes)
        {
            foreach (var item in FromShape(shape))
            {
                yield return item;
            }
        }

        if (includeNotes && Ppt.GetNotesPlaceholder(slide) is { } notes && Ppt.HasText(notes))
        {
            yield return (notes.TextFrame2.TextRange, 0, "notes");
        }
    }

    private static IEnumerable<(TextRange2, int, string)> FromShape(Shape shape)
    {
        var id = shape.Id;
        if (shape.Type == MsoShapeType.msoGroup)
        {
            foreach (Shape child in shape.GroupItems)
            {
                foreach (var item in FromShape(child))
                {
                    yield return item;
                }
            }
        }
        else if (Ppt.IsTrue(shape.HasTable))
        {
            var table = shape.Table;
            for (var r = 1; r <= table.Rows.Count; r++)
            {
                for (var c = 1; c <= table.Columns.Count; c++)
                {
                    var cell = table.Cell(r, c).Shape;
                    if (Ppt.HasText(cell))
                    {
                        yield return (cell.TextFrame2.TextRange, id, $"cell {r},{c}");
                    }
                }
            }
        }
        else if (Ppt.IsTrue(shape.HasSmartArt))
        {
            foreach (SmartArtNode node in shape.SmartArt.AllNodes)
            {
                yield return (node.TextFrame2.TextRange, id, "smartart");
            }
        }
        else if (Ppt.HasText(shape))
        {
            yield return (shape.TextFrame2.TextRange, id, "text");
        }
    }

    public static List<int> Find(string text, string find, StringComparison comparison, bool wholeWord)
    {
        var hits = new List<int>();
        for (var i = text.IndexOf(find, comparison); i >= 0; i = text.IndexOf(find, i + find.Length, comparison))
        {
            if (!wholeWord || (IsBoundary(text, i - 1) && IsBoundary(text, i + find.Length)))
            {
                hits.Add(i);
            }
        }

        return hits;
    }

    public static string Context(string text, int index, int length)
    {
        var start = Math.Max(0, index - ContextChars);
        var end = Math.Min(text.Length, index + length + ContextChars);
        return (start > 0 ? "…" : "") + text[start..end].Replace('\r', ' ').Replace('\v', ' ') + (end < text.Length ? "…" : "");
    }

    private static bool IsBoundary(string text, int index) =>
        index < 0 || index >= text.Length || !(char.IsLetterOrDigit(text[index]) || text[index] == '_');
}
