namespace PptMcp.Builders;

/// <summary>
/// 母版和版式上的点缀：放在母版上的每页都有，放在版式上的只出现在用这个版式的页，都在页面内容的下面。
/// 点缀按 <see cref="Decoration"/> 的约定命名，清除时只删这些，模板自带的 logo 等形状不动。
/// </summary>
internal static class MasterDecor
{
    /// <summary>母版或版式上的形状集合、背景和说明用的名字。</summary>
    public sealed record Target(string Name, Shapes Shapes, Func<FillFormat> Background, CustomLayout? Layout);

    public static Target Resolve(Presentation p, string? layout)
    {
        if (layout == null)
        {
            var master = p.SlideMaster;
            return new("slide master (all slides)", master.Shapes, () => master.Background.Fill, null);
        }

        var custom = SlideBuilder.ResolveLayout(p, layout);
        return new($"layout '{custom.Name}'", custom.Shapes, () => custom.Background.Fill, custom);
    }

    public static int Clear(Target target)
    {
        var removed = 0;
        for (var i = target.Shapes.Count; i >= 1; i--)
        {
            if (Decoration.Is(target.Shapes[i]))
            {
                target.Shapes[i].Delete();
                removed++;
            }
        }

        return removed;
    }

    public static void Add(Target target, ElementSpec e, int number)
    {
        var shape = ElementBuilder.AddDecoration(target.Shapes, e);
        var name = e.Name ?? number.ToString(System.Globalization.CultureInfo.InvariantCulture);
        shape.Name = name.StartsWith(Decoration.Prefix, StringComparison.Ordinal) ? name : Decoration.Prefix + name;
        shape.ZOrder(MsoZOrderCmd.msoSendToBack);
    }

    /// <summary>设置背景；版式上写 "master" 表示重新跟随母版的背景。</summary>
    public static void SetBackground(Target target, string value)
    {
        if (target.Layout is { } layout)
        {
            var followMaster = value.Trim().Equals("master", StringComparison.OrdinalIgnoreCase);
            layout.FollowMasterBackground = Ppt.Tri(followMaster);
            if (followMaster)
            {
                return;
            }
        }

        Fills.Apply(target.Background(), value);
    }

    public static object Describe(Target target)
    {
        var decorations = new List<object>();
        foreach (Shape shape in target.Shapes)
        {
            if (Decoration.Is(shape))
            {
                decorations.Add(new
                {
                    name = shape.Name,
                    type = Ppt.ShapeTypeName(shape),
                    left = Ppt.Round(shape.Left),
                    top = Ppt.Round(shape.Top),
                    width = Ppt.Round(shape.Width),
                    height = Ppt.Round(shape.Height),
                });
            }
        }

        return new
        {
            target = target.Name,
            background = target.Layout is { } layout && Ppt.IsTrue(layout.FollowMasterBackground) ? "follows the master" : Fills.Describe(target.Background()),
            showsMasterDecor = target.Layout is { } l ? Ppt.IsTrue(l.DisplayMasterShapes) : (bool?)null,
            decorations,
        };
    }
}
