using PptMcp.Text;

namespace PptMcp.Builders;

internal static class SlideBuilder
{
    public static Slide Create(Presentation p, string? layout, int? position, string? title, string? body)
    {
        var customLayout = ResolveLayout(p, layout);
        var index = position ?? p.Slides.Count + 1;
        if (index < 1 || index > p.Slides.Count + 1)
        {
            throw new McpException($"position must be between 1 and {p.Slides.Count + 1}.");
        }

        // 先检查版式是否有对应占位符，避免插入了幻灯片却填不进内容
        CheckPlaceholders(customLayout, title, body);
        var slide = p.Slides.AddSlide(index, customLayout);
        FillPlaceholders(slide, title, body);
        ClickActions.ResolvePending(p);
        return slide;
    }

    public static void CheckPlaceholders(CustomLayout layout, string? title, string? body)
    {
        var placeholders = PlaceholderTypes(layout);
        if (title != null && !placeholders.Any(Ppt.IsTitleLike))
        {
            throw new McpException($"Layout '{layout.Name}' has no title placeholder. Pick another layout or add a text box.");
        }

        if (body != null && !placeholders.Any(Ppt.IsBodyLike))
        {
            throw new McpException($"Layout '{layout.Name}' has no body placeholder. Pick another layout or add a text box.");
        }
    }

    public static void FillPlaceholders(Slide slide, string? title, string? body)
    {
        if (title != null)
        {
            var titleShape = Ppt.IsTrue(slide.Shapes.HasTitle)
                ? slide.Shapes.Title
                : throw new McpException($"Slide {slide.SlideIndex} has no title placeholder.");
            RichText.Apply(titleShape, title);
        }

        if (body != null)
        {
            RichText.Apply(FindBodyPlaceholder(slide) ?? throw new McpException($"Slide {slide.SlideIndex} has no body placeholder."), body);
        }
    }

    /// <summary>
    /// 删除占位符以外的所有形状和整页动画，用于整页重建。换版式时 PowerPoint 会把新版式没有的、有内容的占位符留在页上，
    /// 这些也一并删掉，否则旧标题会孤零零地留在新版面里。
    /// </summary>
    public static void Clear(Slide slide)
    {
        var layoutTypes = PlaceholderTypes(slide.CustomLayout);
        bool InLayout(PpPlaceholderType type) => layoutTypes.Any(t =>
            t == type || (Ppt.IsTitleLike(t) && Ppt.IsTitleLike(type)) || (Ppt.IsBodyLike(t) && Ppt.IsBodyLike(type)));

        for (var i = slide.Shapes.Count; i >= 1; i--)
        {
            var shape = slide.Shapes[i];
            if (shape.Type != MsoShapeType.msoPlaceholder || !InLayout(shape.PlaceholderFormat.Type))
            {
                shape.Delete();
            }
        }

        AnimationBuilder.Remove(slide, null, null);
    }

    public static void SetBackground(Slide slide, string value)
    {
        if (value.Trim().Equals("master", StringComparison.OrdinalIgnoreCase))
        {
            slide.FollowMasterBackground = MsoTriState.msoTrue;
            return;
        }

        slide.FollowMasterBackground = MsoTriState.msoFalse;
        Fills.Apply(slide.Background.Fill, value);
    }

    public static void SetFooter(Slide slide, string? footer, bool? slideNumber, bool? date)
    {
        var headers = slide.HeadersFooters;
        try
        {
            if (footer != null)
            {
                headers.Footer.Visible = Ppt.Tri(footer.Length > 0);
                if (footer.Length > 0)
                {
                    headers.Footer.Text = footer;
                }
            }

            if (slideNumber is { } number)
            {
                headers.SlideNumber.Visible = Ppt.Tri(number);
            }

            if (date is { } showDate)
            {
                headers.DateAndTime.Visible = Ppt.Tri(showDate);
            }
        }
        catch (System.Runtime.InteropServices.COMException)
        {
            throw new McpException($"The layout of slide {slide.SlideIndex} ('{slide.CustomLayout.Name}') has no footer/number/date placeholders.");
        }
    }

    public static void SetTransition(Slide slide, string? effect, float? duration, bool? advanceOnClick, float? advanceAfter)
    {
        var transition = slide.SlideShowTransition;
        if (effect != null)
        {
            Transitions.SetEffect(transition, effect);
        }

        if (duration is { } seconds)
        {
            transition.Duration = seconds;
        }

        if (advanceOnClick is { } onClick)
        {
            transition.AdvanceOnClick = Ppt.Tri(onClick);
        }

        if (advanceAfter is { } after)
        {
            transition.AdvanceOnTime = Ppt.Tri(after >= 0);
            if (after >= 0)
            {
                transition.AdvanceTime = after;
            }
        }
    }

    public static CustomLayout ResolveLayout(Presentation p, string? layout)
    {
        var layouts = p.SlideMaster.CustomLayouts;

        if (layout == null)
        {
            for (var i = 1; i <= layouts.Count; i++)
            {
                var types = PlaceholderTypes(layouts[i]);
                if (types.Any(Ppt.IsTitleLike) && types.Any(t => t is PpPlaceholderType.ppPlaceholderBody or PpPlaceholderType.ppPlaceholderObject))
                {
                    return layouts[i];
                }
            }

            return layouts[1];
        }

        if (int.TryParse(layout, out var index))
        {
            if (index < 1 || index > layouts.Count)
            {
                throw new McpException($"Layout index {index} is out of range 1..{layouts.Count}. Call list_layouts.");
            }

            return layouts[index];
        }

        CustomLayout? partial = null;
        var names = new List<string>();
        for (var i = 1; i <= layouts.Count; i++)
        {
            var name = layouts[i].Name;
            names.Add(name);
            if (string.Equals(name, layout, StringComparison.OrdinalIgnoreCase))
            {
                return layouts[i];
            }

            if (partial == null && name.Contains(layout, StringComparison.OrdinalIgnoreCase))
            {
                partial = layouts[i];
            }
        }

        return partial ?? throw new McpException($"Layout '{layout}' not found. Available: {string.Join(", ", names)}");
    }

    public static List<PpPlaceholderType> PlaceholderTypes(CustomLayout layout)
    {
        var types = new List<PpPlaceholderType>();
        foreach (Shape shape in layout.Shapes.Placeholders)
        {
            types.Add(shape.PlaceholderFormat.Type);
        }

        return types;
    }

    private static Shape? FindBodyPlaceholder(Slide slide)
    {
        // 优先正文/内容占位符，其次副标题
        Shape? subtitle = null;
        foreach (Shape shape in slide.Shapes.Placeholders)
        {
            var type = shape.PlaceholderFormat.Type;
            if (type is PpPlaceholderType.ppPlaceholderBody or PpPlaceholderType.ppPlaceholderObject)
            {
                return shape;
            }

            if (type == PpPlaceholderType.ppPlaceholderSubtitle)
            {
                subtitle ??= shape;
            }
        }

        return subtitle;
    }
}
