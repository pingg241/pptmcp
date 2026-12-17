using System.Drawing;

namespace PptMcp.Scoring;

internal enum PartKind
{
    Text,
    Box,
    Line,
    Picture,
    Chart,
    Table,
    Diagram,
    Media,
    Furniture, // 页眉、页脚、日期和页码：保留可读性检查，不参与正文统计
    Other,
}

/// <summary>评分用到的一个形状的事实（组合已展开）。颜色都是 PowerPoint 的 BGR 整数；Opacity 是填充的不透明度（1 是不透明）；LineWidth 是看得见的轮廓或线条的粗细（磅），没有轮廓时为 0。</summary>
internal sealed record Part(
    int Id,
    string Name,
    PartKind Kind,
    RectangleF Rect,
    bool IsTitle,
    bool Rounded,
    int Effects,
    bool Gradient,
    int? FillRgb,
    float Opacity,
    int? LineRgb,
    TextFacts? Text,
    float LineWidth = 0)
{
    public float Area => Rect.Width * Rect.Height;

    /// <summary>文字、图片、图表等看得到内容的左边缘：文本框加上左边距，图表、表格加上自带的内边距。</summary>
    public float VisualLeft => Rect.Left + Kind switch
    {
        PartKind.Chart => 8,
        PartKind.Table => 7.2f,
        _ => Text?.MarginLeft ?? 0,
    };
}

/// <summary>
/// 形状里文字的统计。Units 是阅读量：一个汉字算 1，一个西文单词或一串数字也算 1。
/// Runs 是每段同样式文字的（字号、颜色、字数），用于统计字号和颜色。BoundTop / BoundBottom 是文字实际占的上下边（页面坐标）。
/// </summary>
internal sealed record TextFacts(
    string Text,
    int Units,
    float MarginLeft,
    IReadOnlyList<(float Size, int? Rgb, int Units)> Runs,
    IReadOnlyList<string> Fonts,
    int Bullets,
    int LongBullets,
    float BoundTop,
    float BoundBottom,
    bool AnchoredTop)
{
    public float MaxSize => Runs.Count == 0 ? 0 : Runs.Max(r => r.Size);

    public float MinSize => Runs.Count == 0 ? 0 : Runs.Min(r => r.Size);
}
