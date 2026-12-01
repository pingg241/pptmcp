namespace PptMcp;

/// <summary>形状的描述，见 <see cref="ShapeDescriber"/>。没有的项为 null，序列化时省略。</summary>
internal sealed class ShapeInfo
{
    public int Id { get; init; }
    public required string Name { get; init; }
    public required string Type { get; init; }
    public string? Placeholder { get; init; }
    public float Left { get; init; }
    public float Top { get; init; }
    public float Width { get; init; }
    public float Height { get; init; }
    public float? Rotation { get; init; }
    public bool? Hidden { get; init; }
    public string? Fill { get; init; }
    public string? Link { get; init; }
    public string? HoverLink { get; init; }
    public string? Source { get; init; }
    public bool? SourceMissing { get; init; }
    public string? AltText { get; init; }
    public bool? Decorative { get; init; }
    public string? Text { get; set; }
    public FontInfo? Font { get; set; }
    public TableInfo? Table { get; set; }
    public object? Chart { get; set; }
    public object? SmartArt { get; set; }
    public List<ShapeInfo>? Items { get; set; }
}

internal sealed class FontInfo
{
    public string? Name { get; init; }
    public string? NameFarEast { get; init; }
    public float Size { get; init; }
    public bool? Bold { get; init; }
    public string? Color { get; init; }
}

internal sealed class TableInfo
{
    public int Rows { get; init; }
    public int Columns { get; init; }
    public required List<float> ColumnWidths { get; init; }
    public required List<string[]> Cells { get; init; }
}
