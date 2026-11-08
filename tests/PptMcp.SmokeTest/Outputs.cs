using System.Text.Json;

/// <summary>从工具输出（JSON）里取 id、名称、动画步骤等，供断言使用；以及把参数对象转成 JSON。</summary>
internal static class Outputs
{
    // get_slide / add_animation 输出里某个形状的动画步数
    public static int StepsOf(string json, int shapeId)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        var animations = root.ValueKind == JsonValueKind.Array ? root : root.TryGetProperty("animations", out var a) ? a : default;
        return animations.ValueKind == JsonValueKind.Array
            ? animations.EnumerateArray().Count(e => e.TryGetProperty("shapeId", out var id) && id.GetInt32() == shapeId)
            : 0;
    }

    public static JsonElement J(object value) => JsonSerializer.SerializeToElement(value);

    public static int IdOf(string json) => JsonDocument.Parse(json).RootElement.GetProperty("id").GetInt32();

    public static string NameOf(string json) => JsonDocument.Parse(json).RootElement.GetProperty("name").GetString()!;

    // get_slide 输出里动画按播放顺序对应的形状 id
    public static int[] AnimatedShapes(string json) =>
        JsonDocument.Parse(json).RootElement.GetProperty("animations").EnumerateArray().Select(e => e.GetProperty("shapeId").GetInt32()).ToArray();

    // get_slide 输出里某个形状全部动画的 step（0 = 随幻灯片自动开始，n = 第 n 次点击）
    public static int[] StepNumbers(string json, int shapeId) =>
        JsonDocument.Parse(json).RootElement.GetProperty("animations").EnumerateArray()
            .Where(e => e.GetProperty("shapeId").GetInt32() == shapeId)
            .Select(e => e.GetProperty("step").GetInt32()).ToArray();

    // get_slide 输出里某个形状的文字（markdown）和 font 信息（原样 JSON）
    public static (string Text, string Font) TextAndFontOf(string json, int shapeId)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        var shapes = root.TryGetProperty("slide", out var slide) ? slide.GetProperty("shapes") : root.GetProperty("shapes");
        var shape = shapes.EnumerateArray().First(s => s.GetProperty("id").GetInt32() == shapeId);
        return (shape.GetProperty("text").GetString()!, shape.GetProperty("font").GetRawText());
    }

    // 文字里含有指定内容的形状 id（build_slide 生成的形状没有可预知的名字）
    public static int IdByText(string json, string text)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        var shapes = root.TryGetProperty("slide", out var slide) ? slide.GetProperty("shapes") : root.GetProperty("shapes");
        return shapes.EnumerateArray()
            .First(s => s.TryGetProperty("text", out var t) && t.ValueKind == JsonValueKind.String && t.GetString()!.Contains(text))
            .GetProperty("id").GetInt32();
    }
}
