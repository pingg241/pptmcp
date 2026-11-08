using ModelContextProtocol.Server;
using PptMcp.Builders;
using PptMcp.Text;

namespace PptMcp.Tools;

[McpServerToolType]
public sealed class TextTools(PowerPointSession ppt)
{
    [McpServerTool(Name = "set_text")]
    [Description("Replace and/or restyle the text of a shape, placeholder or table cell. Style parameters apply to all of the shape's text; omit text to restyle only.")]
    public Task<string> SetText(
        [Description(Params.Slide)] int slide,
        [Description(Params.ShapeId)] int shapeId,
        [Description(ElementSpec.MarkdownDescription)] string? text = null,
        [Description("For tables: 1-based row of the cell.")] int? row = null,
        [Description("For tables: 1-based column of the cell.")] int? column = null,
        [Description(TextFormatting.FontNameDescription)] string? fontName = null,
        float? fontSize = null,
        [Description(ColorValue.Description)] string? color = null,
        bool? bold = null,
        bool? italic = null,
        bool? underline = null,
        [Description(TextFormatting.AlignDescription)] string? align = null,
        [Description(TextFormatting.VerticalAnchorDescription)] string? verticalAnchor = null,
        [Description(TextFormatting.AutoFitDescription)] string? autoFit = null,
        [Description("Line spacing as a multiple, e.g. 1.2.")] float? lineSpacing = null,
        [Description("Space before each paragraph, points.")] float? spaceBefore = null,
        [Description("Space after each paragraph, points.")] float? spaceAfter = null,
        [Description(TextFormatting.MarginsDescription)] string? margins = null,
        [Description("Vertical (East Asian top-to-bottom) text.")] bool? vertical = null,
        [Description("Number of text columns.")] int? columns = null,
        [Description(Params.Presentation)] string? presentation = null,
        CancellationToken cancellationToken = default) =>
        ppt.RunAsync(presentation, p =>
        {
            var target = Ppt.GetSlide(p, slide);
            var shape = Ppt.GetShape(target, shapeId);
            var textShape = shape;

            if (row != null || column != null)
            {
                if (!Ppt.IsTrue(shape.HasTable))
                {
                    throw new McpException($"Shape {shapeId} is not a table; omit row/column.");
                }

                var table = shape.Table;
                if (row is not { } r || column is not { } c || r < 1 || r > table.Rows.Count || c < 1 || c > table.Columns.Count)
                {
                    throw new McpException($"Give both row (1..{table.Rows.Count}) and column (1..{table.Columns.Count}).");
                }

                textShape = table.Cell(r, c).Shape;
            }
            else if (Ppt.IsTrue(shape.HasSmartArt))
            {
                if (text == null)
                {
                    throw new McpException("For SmartArt pass text: one node per line, two-space indent for child nodes.");
                }

                SmartArtBuilder.SetNodes(shape.SmartArt, text);
                return ShapeResult.Of(p, target, shape);
            }
            else if (!Ppt.IsTrue(shape.HasTextFrame))
            {
                throw new McpException($"Shape {shapeId} ({Ppt.ShapeTypeName(shape)}) cannot hold text.");
            }

            var style = new TextFormatting(fontName, fontSize, color, bold, italic, align, verticalAnchor, autoFit, underline,
                lineSpacing, spaceBefore, spaceAfter, margins, vertical, columns);
            if (text != null)
            {
                RichText.Apply(textShape, text, style);
            }
            else
            {
                style.ApplyTo(textShape);
            }
            return ShapeResult.Of(p, target, shape);
        }, cancellationToken);

    [McpServerTool(Name = "find_replace")]
    [Description("Find (and optionally replace) text across slides: text boxes, placeholders, tables, groups, SmartArt and speaker notes. Without replace it only lists matches. Replacement keeps the formatting of the first replaced character.")]
    public Task<string> FindReplace(
        [Description("Text to find.")] string find,
        [Description("Replacement text; omit to only search.")] string? replace = null,
        bool matchCase = false,
        [Description("Match whole words only (Latin word boundaries).")] bool wholeWord = false,
        bool includeNotes = true,
        [Description("Slides to search: '3', '1,3-5' or 'all'.")] string slides = "all",
        [Description(Params.Presentation)] string? presentation = null,
        CancellationToken cancellationToken = default)
    {
        if (find.Length == 0)
        {
            throw new McpException("find must not be empty.");
        }

        return ppt.RunAsync(presentation, p =>
        {
            var comparison = matchCase ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;
            var matches = new List<object>();
            var total = 0;

            foreach (var index in Ppt.ParseSlideSet(slides, p.Slides.Count))
            {
                foreach (var (range, owner, where) in TextSearch.Containers(p.Slides[index], includeNotes))
                {
                    var text = range.Text;
                    var hits = TextSearch.Find(text, find, comparison, wholeWord);
                    if (hits.Count == 0)
                    {
                        continue;
                    }

                    total += hits.Count;
                    foreach (var hit in hits.Take(Math.Max(0, 50 - matches.Count)))
                    {
                        matches.Add(new { slide = index, shapeId = owner, where, context = TextSearch.Context(text, hit, find.Length) });
                    }

                    if (replace != null)
                    {
                        // 从后往前替换，前面的位置不受影响
                        foreach (var hit in Enumerable.Reverse(hits))
                        {
                            range.Characters[hit + 1, find.Length].Text = replace;
                        }
                    }
                }
            }

            return Json.Serialize(new { matches = total, replaced = replace != null ? total : (int?)null, locations = matches });
        }, cancellationToken);
    }
}
