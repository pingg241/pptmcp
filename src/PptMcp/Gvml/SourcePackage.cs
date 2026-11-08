using System.IO.Compression;
using System.Xml.Linq;

namespace PptMcp.Gvml;

/// <summary>只读打开的 Open XML 包（文稿副本或内置模板）：除了部件和关系，还能查内容类型和幻灯片的部件路径。</summary>
internal sealed class SourcePackage : OpenXmlPackage
{
    private XDocument? _contentTypes;

    public SourcePackage(string path)
        : base(ZipFile.OpenRead(path))
    {
    }

    public SourcePackage(Stream stream)
        : base(new ZipArchive(stream, ZipArchiveMode.Read))
    {
    }

    public string ContentType(string part)
    {
        _contentTypes ??= LoadXml("[Content_Types].xml");
        var root = _contentTypes.Root!;
        return root.Elements(OpenXml.Types + "Override").FirstOrDefault(e => string.Equals((string?)e.Attribute("PartName"), "/" + part, StringComparison.OrdinalIgnoreCase))
                ?.Attribute("ContentType")?.Value
            ?? root.Elements(OpenXml.Types + "Default").FirstOrDefault(e => string.Equals((string?)e.Attribute("Extension"), OpenXml.Extension(part), StringComparison.OrdinalIgnoreCase))
                ?.Attribute("ContentType")?.Value
            ?? "application/octet-stream";
    }

    /// <summary>第 <paramref name="index"/> 张幻灯片（从 1 开始）的部件路径。</summary>
    public string? SlidePath(int index)
    {
        var ids = LoadXml("ppt/presentation.xml").Descendants(OpenXml.P + "sldId").ToList();
        if (index < 1 || index > ids.Count)
        {
            return null;
        }

        var id = (string?)ids[index - 1].Attribute(OpenXml.R + "id");
        return Relations("ppt/presentation.xml").FirstOrDefault(r => r.Id == id) is { } rel ? OpenXml.Resolve("ppt/presentation.xml", rel.Target) : null;
    }
}
