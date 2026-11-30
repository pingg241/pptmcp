namespace PptMcp.Builders;

/// <summary>
/// 点缀形状的命名约定：名字以 "Decor " 或 "!!Decor " 开头（如章节页出血的大号淡字 "Decor numeral"，需平滑切换强制配对时写 "!!Decor numeral"）。
/// 版面检查不查它们（出血、压在文字下面都是有意的），评分把它们算作点缀而不是内容，decorate_master 清除时只删它们。
/// </summary>
internal static class Decoration
{
    public const string Prefix = "Decor ";
    public const string MorphPrefix = "!!Decor ";

    public static bool Is(Shape shape) => IsName(shape.Name);

    public static bool IsName(string? name) =>
        name != null && (name.StartsWith(Prefix, StringComparison.Ordinal) || name.StartsWith(MorphPrefix, StringComparison.Ordinal));
}
