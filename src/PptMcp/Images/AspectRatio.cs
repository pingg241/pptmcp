using System.Globalization;

namespace PptMcp.Images;

/// <summary>图片的宽高比，写作 "16:9" 或版位的点数 "480:540"。</summary>
internal readonly record struct AspectRatio(float Width, float Height)
{
    private const float MaxRatio = 3;

    public float Value => Width / Height;

    public static AspectRatio Parse(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return new(16, 9);
        }

        var parts = text.Split(':', 'x', '×');
        if (parts.Length != 2 || !TryNumber(parts[0], out var width) || !TryNumber(parts[1], out var height))
        {
            throw new McpException($"aspect '{text}' is not width:height, e.g. 16:9 or 480:540.");
        }

        var ratio = new AspectRatio(width, height);
        if (ratio.Value is > MaxRatio or < 1 / MaxRatio)
        {
            throw new McpException($"aspect '{text}' is too stretched: keep it between 1:3 and 3:1 and crop the picture on the slide if needed.");
        }

        return ratio;
    }

    /// <summary>给生图提示词用：约成最简整数比并注明横竖，如 "8:9 portrait"。</summary>
    public override string ToString()
    {
        var (w, h) = (Width, Height);
        if (w == MathF.Round(w) && h == MathF.Round(h) && Math.Max(w, h) < 100_000)
        {
            var d = Gcd((int)w, (int)h);
            (w, h) = (w / d, h / d);
        }

        var orientation = Value switch { > 1.05f => "landscape", < 0.95f => "portrait", _ => "square" };
        return string.Create(CultureInfo.InvariantCulture, $"{w:0.##}:{h:0.##} {orientation}");
    }

    private static bool TryNumber(string text, out float value) =>
        float.TryParse(text.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out value) && value > 0;

    private static int Gcd(int a, int b) => b == 0 ? a : Gcd(b, a % b);
}
