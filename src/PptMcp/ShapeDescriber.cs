using PptMcp.Builders;
using PptMcp.Com;
using PptMcp.Gvml;
using PptMcp.Text;

namespace PptMcp;

/// <summary>形状的描述（get_slide 等返回给模型的内容）：位置、填充、动作、链接的源文件、文字、表格、图表、SmartArt 和组合里的子形状。</summary>
internal static class ShapeDescriber
{
    private const int MaxTableRows = 10;

    /// <param name="charts">读新式图表数据用的 XML 读取器（会另存文稿副本）；不给时新式图表只列类型和系列名。</param>
    public static ShapeInfo Describe(Shape shape, bool includeTextLinks = false, ChartXmlReader? charts = null)
    {
        var type = shape.Type;
        var hasTable = Ppt.IsTrue(shape.HasTable);
        var hasChart = Ppt.IsTrue(shape.HasChart);
        var hasSmartArt = Ppt.IsTrue(shape.HasSmartArt);
        var source = LinkedSource.Of(shape);
        var info = new ShapeInfo
        {
            Id = shape.Id,
            Name = shape.Name,
            Type = Ppt.ShapeTypeName(shape),
            Placeholder = Ppt.PlaceholderTypeName(shape),
            Left = Ppt.Round(shape.Left),
            Top = Ppt.Round(shape.Top),
            Width = Ppt.Round(shape.Width),
            Height = Ppt.Round(shape.Height),
            Rotation = shape.Rotation != 0 ? Ppt.Round(shape.Rotation) : null,
            Hidden = Ppt.IsTrue(shape.Visible) ? null : true,
            // 表格、图表、组合的 Fill 不代表实际外观（表格会报黑色），不输出
            Fill = hasTable || hasChart || hasSmartArt || type == MsoShapeType.msoGroup ? null : Fills.Describe(shape.Fill),
            Link = ClickActions.Describe(shape),
            HoverLink = ClickActions.Describe(shape, PpMouseActivation.ppMouseOver),
            Source = source,
            SourceMissing = source != null && LinkedSource.IsMissing(source) ? true : null,
            AltText = Ppt.Truncate(Ppt.Try(() => shape.AlternativeText) is { Length: > 0 } alt ? alt : null),
            // Decorative 是 2019 之后加的成员，旧版互操作程序集里没有，按名字取
            Decorative = Ppt.Try(() => (int)Late.Get(shape, "Decorative")) == (int)MsoTriState.msoTrue ? true : null,
        };

        if (hasSmartArt)
        {
            info.SmartArt = SmartArtBuilder.Describe(shape.SmartArt);
        }
        else if (Ppt.HasText(shape))
        {
            var range = shape.TextFrame2.TextRange;
            var text = RichText.ToMarkdown(range, Ppt.IsPlaceholder(shape), includeTextLinks ? shape.TextFrame.TextRange : null);
            info.Text = Ppt.Truncate(text.Markdown);
            info.Font = DescribeFont(range, text);
        }

        if (hasTable)
        {
            info.Table = DescribeTable(shape.Table);
        }

        if (hasChart)
        {
            info.Chart = ChartReader.Describe(shape, charts);
        }

        if (type == MsoShapeType.msoGroup)
        {
            info.Items = [];
            foreach (Shape child in shape.GroupItems)
            {
                info.Items.Add(Describe(child, includeTextLinks, charts));
            }
        }

        return info;
    }

    /// <summary>字体名、粗体取首字符；字号和颜色取 markdown 的基准：markdown 里没标的文字就是这个字号和颜色，写法和参数一样。</summary>
    private static FontInfo DescribeFont(TextRange2 range, RichText.ReadText text)
    {
        var font = range.Characters[1, 1].Font;
        return new FontInfo
        {
            Name = font.Name,
            NameFarEast = font.NameFarEast != font.Name ? font.NameFarEast : null,
            Size = Ppt.Round(text.BaseSize ?? font.Size),
            Bold = Ppt.IsTrue(font.Bold) ? true : null,
            Color = text.BaseColor?.ToString() ?? Ppt.Try(() => Colors.Format(font.Fill.ForeColor.RGB)),
        };
    }

    private static TableInfo DescribeTable(Table table)
    {
        var rows = table.Rows.Count;
        var columns = table.Columns.Count;
        var cells = new List<string[]>();
        for (var r = 1; r <= Math.Min(rows, MaxTableRows); r++)
        {
            var row = new string[columns];
            for (var c = 1; c <= columns; c++)
            {
                var cellShape = table.Cell(r, c).Shape;
                row[c - 1] = Ppt.HasText(cellShape) ? Ppt.Truncate(Ppt.GetText(cellShape.TextFrame2.TextRange), 80)! : "";
            }

            cells.Add(row);
        }

        var widths = new List<float>();
        for (var c = 1; c <= columns; c++)
        {
            widths.Add(Ppt.Round(table.Columns[c].Width));
        }

        return new TableInfo { Rows = rows, Columns = columns, ColumnWidths = widths, Cells = cells };
    }
}
