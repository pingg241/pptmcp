namespace PptMcp;

/// <summary>
/// 链接到外部文件的对象（链接的 Excel / Word 对象、链接图片、链接媒体）的源路径。
/// 源文件不在时 LinkFormat.Update() 不报错、画面停在旧数据（已实测），只能检查文件本身。
/// </summary>
internal static class LinkedSource
{
    public static string? Of(Shape shape)
    {
        // 插进空占位符的链接图片、对象，Type 是占位符，实际类型在 ContainedType
        var type = shape.Type == MsoShapeType.msoPlaceholder ? Ppt.Try(() => shape.PlaceholderFormat.ContainedType) : shape.Type;
        return type is MsoShapeType.msoLinkedOLEObject or MsoShapeType.msoLinkedPicture or MsoShapeType.msoMedia &&
            Ppt.Try(() => shape.LinkFormat.SourceFullName) is { Length: > 0 } source
                ? source
                : null;
    }

    /// <summary>
    /// 本地或网络路径的源文件不存在时为 true；网址（OneDrive、SharePoint）查不了，算存在。
    /// 链接到区域时路径后面带 "!Sheet1!R1C1:R5C2"，逐个去掉 "!" 后缀再查。
    /// </summary>
    public static bool IsMissing(string source)
    {
        if (source.Contains("://", StringComparison.Ordinal))
        {
            return false;
        }

        for (var end = source.Length; end > 0; end = source.LastIndexOf('!', end - 1))
        {
            if (File.Exists(source[..end]))
            {
                return false;
            }
        }

        return true;
    }
}
