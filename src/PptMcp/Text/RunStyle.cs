namespace PptMcp.Text;

/// <summary>一段文字的局部样式（markdown 里的 **粗体**、*斜体*、[文字]{color=… size=… u s sup sub}、[文字](链接)）。</summary>
internal sealed record RunStyle(
    bool Bold = false,
    bool Italic = false,
    ColorValue? Color = null,
    float? Size = null,
    bool Underline = false,
    bool Strike = false,
    bool Superscript = false,
    bool Subscript = false,
    string? Link = null)
{
    public static readonly RunStyle Plain = new();

    public bool IsPlain => this == Plain;
}
