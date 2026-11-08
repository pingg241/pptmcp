using System.Drawing;

namespace PptMcp.Builders;

/// <summary>
/// 平滑切换（Morph）的配对说明：本页每个形状和上一页的哪个形状配对、过渡中怎么变化，哪些淡出、哪些淡入。
/// 配对规则近似 PowerPoint：名称以 !! 开头的同名形状一定配对；其余先按同名、再按同类型同文字配对。
/// </summary>
internal static class MorphAnalysis
{
    private const int MorphObjects = 3953;
    private const int MorphWords = 3954;
    private const int MorphCharacters = 3955;
    private const int MaxSnippet = 30;

    public static bool IsMorph(SlideShowTransition transition) =>
        (int)transition.EntryEffect is MorphObjects or MorphWords or MorphCharacters;

    public static object Describe(Presentation presentation, Slide slide)
    {
        var mode = (int)slide.SlideShowTransition.EntryEffect switch
        {
            MorphWords => "words (text morphs word by word)",
            MorphCharacters => "characters (text morphs letter by letter)",
            _ => "objects",
        };

        if (slide.SlideIndex == 1)
        {
            return new { mode, note = "This is the first slide, so there is nothing to morph from; it plays as a fade." };
        }

        var previous = presentation.Slides[slide.SlideIndex - 1];
        var before = Collect(previous);
        var after = Collect(slide);
        var warnings = new List<string>();
        WarnDuplicates(before, previous.SlideIndex, warnings);
        WarnDuplicates(after, slide.SlideIndex, warnings);

        var pairs = new List<(Item From, Item To, string How)>();
        Match(before, after, pairs, "!!name", (a, b) => a.Name.StartsWith("!!", StringComparison.Ordinal) && a.Name == b.Name);
        Match(before, after, pairs, "same name", (a, b) => a.Name == b.Name);
        Match(before, after, pairs, "same type and text", (a, b) => a.Text is { Length: > 0 } && a.Text == b.Text && a.Type == b.Type);

        if (pairs.Count == 0)
        {
            warnings.Add("No shape pairs with the previous slide, so Morph plays as a plain fade. Give shapes on both slides the same name (prefix it with !! to force the pairing), or create this slide with duplicate_slide.");
        }

        return new
        {
            mode,
            from = previous.SlideIndex,
            duration = Ppt.Try(() => Ppt.Round(slide.SlideShowTransition.Duration)),
            morphs = pairs.Select(p => new
            {
                shape = p.To.Label,
                from = p.From.Label == p.To.Label ? null : p.From.Label,
                match = p.How,
                change = Changes(p.From, p.To),
            }),
            fadesOut = Labels(before.Where(b => pairs.All(p => p.From != b))),
            fadesIn = Labels(after.Where(a => pairs.All(p => p.To != a))),
            warnings = warnings.Count > 0 ? warnings : null,
        };
    }

    private static List<string>? Labels(IEnumerable<Item> items)
    {
        var list = items.Select(i => i.Label).ToList();
        return list.Count > 0 ? list : null;
    }

    private static void Match(List<Item> before, List<Item> after, List<(Item, Item, string)> pairs, string how, Func<Item, Item, bool> rule)
    {
        foreach (var to in after.Where(a => pairs.All(p => p.Item2 != a)))
        {
            var from = before.FirstOrDefault(b => pairs.All(p => p.Item1 != b) && rule(b, to));
            if (from != null)
            {
                pairs.Add((from, to, how));
            }
        }
    }

    private static void WarnDuplicates(List<Item> items, int slideIndex, List<string> warnings)
    {
        foreach (var group in items.GroupBy(i => i.Name).Where(g => g.Count() > 1 && g.Key.StartsWith("!!", StringComparison.Ordinal)))
        {
            warnings.Add($"Slide {slideIndex} has {group.Count()} shapes named '{group.Key}'; Morph may pair the wrong ones.");
        }
    }

    private static string Changes(Item from, Item to)
    {
        var changes = new List<string>();
        var dx = to.Rect.X + to.Rect.Width / 2 - (from.Rect.X + from.Rect.Width / 2);
        var dy = to.Rect.Y + to.Rect.Height / 2 - (from.Rect.Y + from.Rect.Height / 2);
        if (MathF.Abs(dx) > 0.5f || MathF.Abs(dy) > 0.5f)
        {
            changes.Add($"moves {Offset(dx, "right", "left")}, {Offset(dy, "down", "up")}");
        }

        if (MathF.Abs(from.Rect.Width - to.Rect.Width) > 0.5f || MathF.Abs(from.Rect.Height - to.Rect.Height) > 0.5f)
        {
            changes.Add($"resizes {from.Rect.Width:0}×{from.Rect.Height:0} → {to.Rect.Width:0}×{to.Rect.Height:0}");
        }

        if (MathF.Abs(from.Rotation - to.Rotation) > 0.1f)
        {
            changes.Add($"rotates {from.Rotation:0}° → {to.Rotation:0}°");
        }

        if (from.Fill != to.Fill)
        {
            changes.Add($"fill {from.Fill ?? "none"} → {to.Fill ?? "none"}");
        }

        if (from.Text != to.Text)
        {
            changes.Add(to.Text is { Length: > 0 } ? $"text becomes \"{to.Text}\"" : "text disappears");
        }

        return changes.Count > 0 ? string.Join("; ", changes) : "stays the same";
    }

    private static string Offset(float value, string positive, string negative) =>
        MathF.Abs(value) < 0.5f ? $"0 pt {positive}" : $"{MathF.Abs(value):0} pt {(value > 0 ? positive : negative)}";

    private static List<Item> Collect(Slide slide)
    {
        var items = new List<Item>();
        foreach (Shape shape in slide.Shapes)
        {
            if (!Ppt.IsTrue(shape.Visible))
            {
                continue;
            }

            var text = Ppt.HasText(shape) ? Ppt.GetText(shape.TextFrame2.TextRange).Replace('\n', ' ').Trim() : null;
            if (text is { Length: > MaxSnippet })
            {
                text = text[..MaxSnippet] + "…";
            }

            items.Add(new Item(
                $"#{shape.Id} '{shape.Name}'", shape.Name, Ppt.ShapeTypeName(shape), text,
                new RectangleF(shape.Left, shape.Top, shape.Width, shape.Height), shape.Rotation,
                Ppt.Try(() => Fills.Describe(shape.Fill))));
        }

        return items;
    }

    private sealed record Item(string Label, string Name, string Type, string? Text, RectangleF Rect, float Rotation, string? Fill);
}
