using PptMcp.Text;

namespace PptMcp.Builders;

internal static class SmartArtBuilder
{
    private const string IdPrefix = "urn:microsoft.com/office/officeart/";

    public static Shape Add(Slide slide, ElementSpec e)
    {
        var layout = ResolveLayout(slide.Application, e.SmartArtLayout ?? "default");
        var shape = slide.Shapes.AddSmartArt(layout,
            ElementBuilder.Required(e.Left, "left", e), ElementBuilder.Required(e.Top, "top", e),
            ElementBuilder.Required(e.Width, "width", e), ElementBuilder.Required(e.Height, "height", e));

        if (e.Text != null)
        {
            SetNodes(shape.SmartArt, e.Text);
        }

        return shape;
    }

    /// <summary>按缩进层级重建节点树。复用已有的顶层节点（保留版式自带的样式），多余的删除。</summary>
    public static void SetNodes(SmartArt smartArt, string markdown)
    {
        var doc = MarkdownDocument.Parse(markdown);
        var texts = doc.ParagraphTexts;
        var items = doc.Paragraphs
            .Select((p, i) => (p.Level, Text: texts[i]))
            .Where(item => item.Text.Trim().Length > 0)
            .ToList();
        if (items.Count == 0)
        {
            throw new McpException("SmartArt text needs at least one non-empty line.");
        }

        var roots = BuildTree(items);
        var top = smartArt.Nodes;
        var existing = top.Count;
        SmartArtNode? previous = null;

        for (var i = 0; i < roots.Count; i++)
        {
            var node = i < existing ? top[i + 1]
                : previous != null ? previous.AddNode(MsoSmartArtNodePosition.msoSmartArtNodeAfter)
                : top.Add();
            node.TextFrame2.TextRange.Text = roots[i].Text;

            while (node.Nodes.Count > 0)
            {
                node.Nodes[1].Delete();
            }

            AddChildren(node, roots[i].Children);
            previous = node;
        }

        for (var k = top.Count; k > roots.Count; k--)
        {
            top[k].Delete();
        }
    }

    public static object Describe(SmartArt smartArt)
    {
        var lines = new List<string>();
        foreach (SmartArtNode node in smartArt.AllNodes)
        {
            lines.Add(new string(' ', (node.Level - 1) * 2) + node.TextFrame2.TextRange.Text);
        }

        var layout = smartArt.Layout;
        return new { layout = ShortId(layout.Id), layoutName = layout.Name, text = string.Join("\n", lines) };
    }

    public static IEnumerable<SmartArtLayout> Layouts(Application app)
    {
        var layouts = app.SmartArtLayouts;
        for (var i = 1; i <= layouts.Count; i++)
        {
            yield return layouts[i];
        }
    }

    /// <summary>布局 id 的末段（如 "process1"）不随界面语言变化，是最稳定的标识。</summary>
    public static string ShortId(string id) => id.StartsWith(IdPrefix, StringComparison.Ordinal) ? id[(id.LastIndexOf('/') + 1)..] : id;

    private static SmartArtLayout ResolveLayout(Application app, string query)
    {
        var layouts = Layouts(app).ToList();
        if (int.TryParse(query, out var index) && index >= 1 && index <= layouts.Count)
        {
            return layouts[index - 1];
        }

        return layouts.FirstOrDefault(l => string.Equals(ShortId(l.Id), query, StringComparison.OrdinalIgnoreCase) || l.Id == query)
            ?? layouts.FirstOrDefault(l => string.Equals(l.Name, query, StringComparison.OrdinalIgnoreCase))
            ?? layouts.FirstOrDefault(l => l.Name.Contains(query, StringComparison.OrdinalIgnoreCase))
            ?? throw new McpException($"SmartArt layout '{query}' not found. Call list_smartart_layouts.");
    }

    private static void AddChildren(SmartArtNode parent, List<TreeNode> children)
    {
        // 第一个子节点挂到父节点下方，之后的依次接在前一个后面，保证顺序
        SmartArtNode? previous = null;
        foreach (var child in children)
        {
            var node = previous == null
                ? parent.AddNode(MsoSmartArtNodePosition.msoSmartArtNodeBelow)
                : previous.AddNode(MsoSmartArtNodePosition.msoSmartArtNodeAfter);
            node.TextFrame2.TextRange.Text = child.Text;
            AddChildren(node, child.Children);
            previous = node;
        }
    }

    private static List<TreeNode> BuildTree(List<(int Level, string Text)> items)
    {
        var roots = new List<TreeNode>();
        var stack = new List<TreeNode>();
        foreach (var (level, text) in items)
        {
            var node = new TreeNode(text, []);
            // 层级跳跃（如从 1 直接到 3）按"上一级的子节点"处理
            var depth = Math.Min(level - 1, stack.Count);
            stack.RemoveRange(depth, stack.Count - depth);
            (depth == 0 ? roots : stack[^1].Children).Add(node);
            stack.Add(node);
        }

        return roots;
    }

    private sealed record TreeNode(string Text, List<TreeNode> Children);
}
