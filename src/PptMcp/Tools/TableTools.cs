using ModelContextProtocol.Server;
using PptMcp.Builders;
using PptMcp.Text;

namespace PptMcp.Tools;

[McpServerToolType]
public sealed class TableTools(PowerPointSession ppt)
{
    [McpServerTool(Name = "add_table")]
    [Description("Add a table filled with the given cell texts. The first row gets the table style's header formatting. Rows grow to fit their text. Use update_table for widths, merges and cell colors.")]
    public Task<string> AddTable(
        [Description(Params.Slide)] int slide,
        [Description("Cell texts, row by row, e.g. [[\"Name\",\"Score\"],[\"Alice\",\"90\"]]. Cells accept the light markdown.")] string[][] rows,
        float left,
        float top,
        float width,
        [Description("Total height; default 30 pt per row.")] float? height = null,
        [Description("Font size for all cells.")] float? fontSize = null,
        [Description("Table style: 'minimal' (clean 3-line style without banded fill) or a PowerPoint table style GUID.")] string? tableStyle = null,
        [Description("Style the first row as a header.")] bool? headerRow = null,
        [Description("Alternate row shading.")] bool? bandedRows = null,
        [Description("Width of each column in points.")] float[]? columnWidths = null,
        [Description(Params.Presentation)] string? presentation = null,
        CancellationToken cancellationToken = default) =>
        ShapeResult.AddElement(ppt, presentation, slide, new ElementSpec
        {
            Type = "table", Rows = rows, Left = left, Top = top, Width = width, Height = height, FontSize = fontSize,
            TableStyle = tableStyle, HeaderRow = headerRow, BandedRows = bandedRows, ColumnWidths = columnWidths,
        }, cancellationToken);

    [McpServerTool(Name = "update_table")]
    [Description("Edit a table: column widths, cell texts/colors in batch, merge cells, add or delete rows/columns, table style, header and banded-row styling.")]
    public Task<string> UpdateTable(
        [Description(Params.Slide)] int slide,
        [Description("Shape id of the table.")] int shapeId,
        [Description("Width of each column in points.")] float[]? columnWidths = null,
        [Description("Cells to change.")] TableCellSpec[]? cells = null,
        [Description("Merge a block: [firstRow, firstColumn, lastRow, lastColumn].")] int[]? merge = null,
        [Description("Append this many rows at the bottom.")] int? addRows = null,
        [Description("Append this many columns at the right.")] int? addColumns = null,
        [Description("1-based row to delete.")] int? deleteRow = null,
        [Description("1-based column to delete.")] int? deleteColumn = null,
        [Description("Table style: 'minimal' (clean 3-line style without banded fill) or a PowerPoint table style GUID.")] string? tableStyle = null,
        [Description("Style the first row as a header.")] bool? headerRow = null,
        [Description("Alternate row shading.")] bool? bandedRows = null,
        [Description(Params.Presentation)] string? presentation = null,
        CancellationToken cancellationToken = default) =>
        ppt.RunAsync(presentation, p =>
        {
            var target = Ppt.GetSlide(p, slide);
            var shape = Ppt.GetShape(target, shapeId);
            if (!Ppt.IsTrue(shape.HasTable))
            {
                throw new McpException($"Shape {shapeId} is not a table.");
            }

            _ = ElementBuilder.ResolveTableStyle(tableStyle);
            var table = shape.Table;
            for (var i = 0; i < (addRows ?? 0); i++)
            {
                table.Rows.Add();
            }

            for (var i = 0; i < (addColumns ?? 0); i++)
            {
                table.Columns.Add();
            }

            if (deleteRow is { } row)
            {
                table.Rows[row].Delete();
            }

            if (deleteColumn is { } column)
            {
                table.Columns[column].Delete();
            }

            ElementBuilder.ApplyTableOptions(table, tableStyle, headerRow, bandedRows, columnWidths);

            foreach (var spec in cells ?? [])
            {
                if (spec.Row < 1 || spec.Row > table.Rows.Count || spec.Column < 1 || spec.Column > table.Columns.Count)
                {
                    throw new McpException($"Cell ({spec.Row},{spec.Column}) is outside the {table.Rows.Count}x{table.Columns.Count} table.");
                }

                var cell = table.Cell(spec.Row, spec.Column);
                var cellStyle = new TextFormatting(FontSize: spec.FontSize, Color: spec.FontColor, Bold: spec.Bold, Align: spec.Align);
                if (spec.Text != null)
                {
                    RichText.Apply(cell.Shape, spec.Text, cellStyle);
                }
                else
                {
                    cellStyle.ApplyTo(cell.Shape);
                }

                if (spec.Fill != null)
                {
                    Fills.Apply(cell.Shape.Fill, spec.Fill);
                }
            }

            if (merge != null)
            {
                if (merge.Length != 4)
                {
                    throw new McpException("merge needs [firstRow, firstColumn, lastRow, lastColumn].");
                }

                table.Cell(merge[0], merge[1]).Merge(table.Cell(merge[2], merge[3]));
            }

            return ShapeResult.Of(p, target, shape);
        }, cancellationToken);
}

public sealed class TableCellSpec
{
    public required int Row { get; init; }

    public required int Column { get; init; }

    [Description(ElementSpec.MarkdownDescription)]
    public string? Text { get; init; }

    [Description(ElementSpec.FillDescription)]
    public string? Fill { get; init; }

    [Description(ColorValue.Description)]
    public string? FontColor { get; init; }

    public float? FontSize { get; init; }

    public bool? Bold { get; init; }

    [Description("left | center | right | justify")]
    public string? Align { get; init; }
}
