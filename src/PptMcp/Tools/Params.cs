namespace PptMcp.Tools;

/// <summary>各工具共用的参数说明。</summary>
internal static class Params
{
    public const string Presentation = "Presentation name, path or index; defaults to the current one.";
    public const string Slide = "1-based slide index.";
    public const string ShapeId = "Shape id from get_slide (shapes inside groups work too).";
    public const string Color = ColorValue.Description + ", or 'none'.";
}
