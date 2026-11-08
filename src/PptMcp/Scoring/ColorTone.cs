namespace PptMcp.Scoring;

/// <summary>评分用的颜色计算：是不是鲜艳色、属于哪个色相、文字和背景的对比度。颜色是 PowerPoint 的 BGR 整数。</summary>
internal static class ColorTone
{
    private const float MinSaturation = 0.4f;
    private const float MinValue = 0.3f;
    private const int HueBins = 12;

    /// <summary>鲜艳色的色相分组（每 30° 一组）；灰、近黑、近白返回 null。</summary>
    public static int? HueFamily(int bgr)
    {
        var (r, g, b) = Channels(bgr);
        var max = Math.Max(r, Math.Max(g, b));
        var min = Math.Min(r, Math.Min(g, b));
        if (max < MinValue || max == 0 || (max - min) / max < MinSaturation)
        {
            return null;
        }

        var delta = max - min;
        var hue = max == r ? 60 * (((g - b) / delta) % 6)
            : max == g ? 60 * ((b - r) / delta + 2)
            : 60 * ((r - g) / delta + 4);
        return (int)((hue + 360) % 360 / (360 / HueBins));
    }

    /// <summary>半透明的颜色叠在底色上看到的颜色。</summary>
    public static int Blend(int fore, int back, float opacity)
    {
        var (fr, fg, fb) = Channels(fore);
        var (br, bg, bb) = Channels(back);
        int Mix(float f, float b) => (int)MathF.Round((f * opacity + b * (1 - opacity)) * 255);
        return Mix(fr, br) | (Mix(fg, bg) << 8) | (Mix(fb, bb) << 16);
    }

    /// <summary>WCAG 对比度（1–21）。</summary>
    public static double Contrast(int bgr1, int bgr2)
    {
        var (l1, l2) = (Luminance(bgr1), Luminance(bgr2));
        return (Math.Max(l1, l2) + 0.05) / (Math.Min(l1, l2) + 0.05);
    }

    private static double Luminance(int bgr)
    {
        var (r, g, b) = Channels(bgr);
        static double Linear(float c) => c <= 0.03928 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
        return 0.2126 * Linear(r) + 0.7152 * Linear(g) + 0.0722 * Linear(b);
    }

    private static (float R, float G, float B) Channels(int bgr) =>
        ((bgr & 0xFF) / 255f, ((bgr >> 8) & 0xFF) / 255f, ((bgr >> 16) & 0xFF) / 255f);
}
