using PptMcp.Text;

namespace PptMcp.Builders;

/// <summary>根据 ElementSpec 在幻灯片上创建元素。</summary>
internal static class ElementBuilder
{
    // 常用形状的友好名称；其余可直接写 MsoAutoShapeType 名称（去掉 msoShape 前缀，如 'Can'、'Cloud'）
    private static readonly Dictionary<string, MsoAutoShapeType> ShapeAliases = new(StringComparer.OrdinalIgnoreCase)
    {
        ["rectangle"] = MsoAutoShapeType.msoShapeRectangle,
        ["roundedRectangle"] = MsoAutoShapeType.msoShapeRoundedRectangle,
        ["ellipse"] = MsoAutoShapeType.msoShapeOval,
        ["circle"] = MsoAutoShapeType.msoShapeOval,
        ["triangle"] = MsoAutoShapeType.msoShapeIsoscelesTriangle,
        ["diamond"] = MsoAutoShapeType.msoShapeDiamond,
        ["hexagon"] = MsoAutoShapeType.msoShapeHexagon,
        ["pentagonArrow"] = MsoAutoShapeType.msoShapePentagon,
        ["chevron"] = MsoAutoShapeType.msoShapeChevron,
        ["rightArrow"] = MsoAutoShapeType.msoShapeRightArrow,
        ["leftArrow"] = MsoAutoShapeType.msoShapeLeftArrow,
        ["upArrow"] = MsoAutoShapeType.msoShapeUpArrow,
        ["downArrow"] = MsoAutoShapeType.msoShapeDownArrow,
        ["star"] = MsoAutoShapeType.msoShape5pointStar,
        ["callout"] = MsoAutoShapeType.msoShapeRectangularCallout,
    };

    public static Shape Add(Slide slide, ElementSpec e)
    {
        var shape = e.Type.ToLowerInvariant() switch
        {
            "table" => AddTable(slide, e),
            "chart" => ChartBuilder.Add(slide, e),
            "smartart" => SmartArtBuilder.Add(slide, e),
            "media" or "video" or "audio" => AddMedia(slide, e),
            _ => AddBasic(slide.Shapes, e)
                ?? throw new McpException($"Unknown element type '{e.Type}'. Use text, shape, line, arrow, image, table, chart, smartart or media."),
        };

        if (e.Name != null)
        {
            shape.Name = e.Name;
        }

        if (e.Animation != null)
        {
            AnimationBuilder.Add(slide, shape, e.Animation);
        }

        return shape;
    }

    /// <summary>母版、版式上的点缀：只能是文字、形状、线条、图片，不带动画。</summary>
    public static Shape AddDecoration(Shapes shapes, ElementSpec e) =>
        AddBasic(shapes, e) ?? throw new McpException($"Decoration elements can be text, shape, line, arrow or image, not '{e.Type}'.");

    // 不依赖幻灯片的几类元素，母版和版式上也能放；类型不属于这几类时返回 null
    private static Shape? AddBasic(Shapes shapes, ElementSpec e) => e.Type.ToLowerInvariant() switch
    {
        "text" or "textbox" => AddText(shapes, e),
        "shape" => AddAutoShape(shapes, e),
        "line" or "arrow" => AddLine(shapes, e),
        "image" or "picture" => AddImage(shapes, e),
        _ => null,
    };

    public static float Required(float? value, string field, ElementSpec e) =>
        value ?? throw new McpException($"A {e.Type} element needs '{field}'.");

    private static Shape AddText(Shapes shapes, ElementSpec e)
    {
        var height = Required(e.Height, "height", e);
        var shape = shapes.AddTextbox(MsoTextOrientation.msoTextOrientationHorizontal,
            Required(e.Left, "left", e), Required(e.Top, "top", e), Required(e.Width, "width", e), height);

        // 新文本框默认"根据文字调整形状大小"，必须在写入文字前切换，并恢复调用方给的高度
        if (e.AutoFit != null)
        {
            new TextFormatting(AutoFit: e.AutoFit).ApplyTo(shape);
            shape.Height = height;
        }

        RichText.Apply(shape, e.Text ?? throw new McpException("A text element needs 'text'."), TextStyle(e, includeAutoFit: false));
        ShapePaint.Of(e).ApplyTo(shape);

        return shape;
    }

    private static Shape AddAutoShape(Shapes shapes, ElementSpec e)
    {
        var shape = shapes.AddShape(ResolveShapeType(e.ShapeType ?? "rectangle"),
            Required(e.Left, "left", e), Required(e.Top, "top", e), Required(e.Width, "width", e), Required(e.Height, "height", e));
        ShapePaint.Of(e).ApplyTo(shape);

        if (e.Text != null)
        {
            RichText.Apply(shape, e.Text, TextStyle(e, includeAutoFit: true));
        }

        return shape;
    }

    private static Shape AddLine(Shapes shapes, ElementSpec e)
    {
        var left = Required(e.Left, "left", e);
        var top = Required(e.Top, "top", e);
        var shape = shapes.AddLine(left, top, left + (e.Width ?? 0), top + (e.Height ?? 0));
        if (e.Type.Equals("arrow", StringComparison.OrdinalIgnoreCase))
        {
            shape.Line.EndArrowheadStyle = MsoArrowheadStyle.msoArrowheadTriangle;
        }

        (ShapePaint.Of(e) with { Fill = null, Transparency = null }).ApplyTo(shape);
        return shape;
    }

    private static Shape AddImage(Shapes shapes, ElementSpec e)
    {
        var path = Ppt.FullPath(e.Path ?? throw new McpException("An image element needs 'path'."), "Image");
        var shape = shapes.AddPicture(path, MsoTriState.msoFalse, MsoTriState.msoTrue, Required(e.Left, "left", e), Required(e.Top, "top", e));
        Resize(shape, e.Width, e.Height);
        return shape;
    }

    private static Shape AddMedia(Slide slide, ElementSpec e)
    {
        var path = Ppt.FullPath(e.Path ?? throw new McpException("A media element needs 'path'."), "Media file");
        var shape = slide.Shapes.AddMediaObject2(path, MsoTriState.msoFalse, MsoTriState.msoTrue, Required(e.Left, "left", e), Required(e.Top, "top", e));
        Resize(shape, e.Width, e.Height);

        if (e.AutoPlay == true)
        {
            // 不能用 AnimationSettings.PlaySettings.PlayOnEntry：它会把整页动画改写成旧格式，强调、路径、退出效果全部丢失。
            // 改为加一个"播放"效果，放在序列最前面与页面一起开始
            var play = slide.TimeLine.MainSequence.AddEffect(shape, MsoAnimEffect.msoAnimEffectMediaPlay,
                MsoAnimateByLevel.msoAnimateLevelNone, MsoAnimTriggerType.msoAnimTriggerWithPrevious);
            play.MoveTo(1);
        }

        if (e.Loop == true)
        {
            // 实测只有这一项设置不会改写动画
            shape.AnimationSettings.PlaySettings.LoopUntilStopped = MsoTriState.msoTrue;
        }

        return shape;
    }

    private static Shape AddTable(Slide slide, ElementSpec e)
    {
        var rows = e.Rows ?? throw new McpException("A table element needs 'rows'.");
        var columns = rows.Length == 0 ? 0 : rows.Max(r => r.Length);
        if (columns == 0)
        {
            throw new McpException("Table rows must contain at least one cell.");
        }

        var shape = slide.Shapes.AddTable(rows.Length, columns,
            Required(e.Left, "left", e), Required(e.Top, "top", e), Required(e.Width, "width", e), e.Height ?? rows.Length * 30f);
        var table = shape.Table;
        var style = new TextFormatting(e.FontName, e.FontSize, e.Color, Align: e.Align);

        for (var r = 0; r < rows.Length; r++)
        {
            for (var c = 0; c < columns; c++)
            {
                var cell = table.Cell(r + 1, c + 1).Shape;
                RichText.Apply(cell, c < rows[r].Length ? rows[r][c] : "", style);
            }
        }

        return shape;
    }

    /// <summary>给了宽或高之一时等比缩放；都给时拉伸；都不给保持原始大小。</summary>
    public static void Resize(Shape shape, float? width, float? height)
    {
        if (width != null && height != null)
        {
            shape.LockAspectRatio = MsoTriState.msoFalse;
            shape.Width = width.Value;
            shape.Height = height.Value;
        }
        else if (width != null || height != null)
        {
            shape.LockAspectRatio = MsoTriState.msoTrue;
            if (width != null)
            {
                shape.Width = width.Value;
            }
            else
            {
                shape.Height = height!.Value;
            }
        }
    }

    private static TextFormatting TextStyle(ElementSpec e, bool includeAutoFit) =>
        new(e.FontName, e.FontSize, e.Color, e.Bold, e.Italic, e.Align, e.VerticalAnchor, includeAutoFit ? e.AutoFit : null,
            LineSpacing: e.LineSpacing, SpaceAfter: e.SpaceAfter, Margins: e.Margins, Vertical: e.Vertical);

    public static MsoAutoShapeType ResolveShapeType(string name)
    {
        if (ShapeAliases.TryGetValue(name, out var alias))
        {
            return alias;
        }

        if (Enum.TryParse<MsoAutoShapeType>("msoShape" + name, ignoreCase: true, out var parsed) ||
            Enum.TryParse(name, ignoreCase: true, out parsed))
        {
            return parsed;
        }

        throw new McpException($"Unknown shapeType '{name}'. Use one of: {string.Join(", ", ShapeAliases.Keys)}, or an MsoAutoShapeType name.");
    }
}
