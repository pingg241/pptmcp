using System.IO.Compression;
using System.Xml.Linq;

namespace PptMcp.Gvml;

/// <summary>
/// 组装 GVML 剪贴板包（"Art::GVML ClipFormat"，PowerPoint 复制形状时放上剪贴板的格式）：一个 Open XML 风格的 zip，
/// clipboard/drawings/drawing1.xml 是一块 lockedCanvas，里面是要粘贴的形状；形状引用的部件放在 clipboard/ 下。
/// 部件沿用文稿里的相对位置（ppt/charts/chart3.xml → clipboard/charts/chart3.xml），
/// 绘图和幻灯片都在根目录下一层，所以原来的关系目标和编号都不用改。
/// </summary>
internal sealed class GvmlPackage
{
    public const string DrawingPath = "clipboard/drawings/drawing1.xml";

    private static readonly XNamespace LockedCanvas = "http://schemas.openxmlformats.org/drawingml/2006/lockedCanvas";
    private static readonly XNamespace A = OpenXml.A;
    private static readonly XNamespace Types = OpenXml.Types;
    private const string ThemeType = "http://schemas.openxmlformats.org/officeDocument/2006/relationships/theme";
    private const string ThemeContentType = "application/vnd.openxmlformats-officedocument.theme+xml";

    private readonly Dictionary<string, (byte[] Data, string ContentType)> _parts = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<Relationship> _drawingRelations = [];

    public bool HasPart(string path) => _parts.ContainsKey(path);

    public void AddPart(string path, byte[] data, string contentType) => _parts[path] = (data, contentType);

    public void AddPart(string path, XDocument xml, string contentType) => AddPart(path, OpenXml.ToBytes(xml), contentType);

    public void AddRelations(string part, IEnumerable<Relationship> relations) =>
        AddPart(OpenXml.RelsPath(part), OpenXml.RelationsXml(relations), OpenXml.RelsContentType);

    public void AddDrawingRelation(Relationship relation) => _drawingRelations.Add(relation);

    /// <summary>打包。<paramref name="shape"/> 是 a: 命名空间下的形状，坐标单位 EMU。</summary>
    public byte[] Build(XElement shape, long x, long y, long width, long height)
    {
        // 粘贴时 PowerPoint 按目标文稿的主题重新映射主题色，这里放哪个主题都一样
        AddPart("clipboard/theme/theme1.xml", ChartTemplates.Theme, ThemeContentType);
        _drawingRelations.Add(new Relationship("rIdPptMcpTheme", ThemeType, "../theme/theme1.xml", false));

        var drawing = new XElement(A + "graphic",
            new XElement(A + "graphicData", new XAttribute("uri", LockedCanvas.NamespaceName),
                new XElement(LockedCanvas + "lockedCanvas",
                    new XElement(A + "nvGrpSpPr", new XElement(A + "cNvPr", new XAttribute("id", 0), new XAttribute("name", "")), new XElement(A + "cNvGrpSpPr")),
                    new XElement(A + "grpSpPr",
                        new XElement(A + "xfrm",
                            new XElement(A + "off", new XAttribute("x", 0), new XAttribute("y", 0)),
                            new XElement(A + "ext", new XAttribute("cx", width), new XAttribute("cy", height)),
                            new XElement(A + "chOff", new XAttribute("x", x), new XAttribute("y", y)),
                            new XElement(A + "chExt", new XAttribute("cx", width), new XAttribute("cy", height)))),
                    shape)));

        using var memory = new MemoryStream();
        using (var zip = new ZipArchive(memory, ZipArchiveMode.Create, leaveOpen: true))
        {
            void Add(string path, byte[] data)
            {
                using var stream = zip.CreateEntry(path, CompressionLevel.Fastest).Open();
                stream.Write(data);
            }

            Add("[Content_Types].xml", OpenXml.ToBytes(ContentTypes()));
            Add("_rels/.rels", OpenXml.ToBytes(OpenXml.RelationsXml([new Relationship("rId1",
                "http://schemas.openxmlformats.org/officeDocument/2006/relationships/drawing", DrawingPath, false)])));
            Add(DrawingPath, OpenXml.ToBytes(new XDocument(drawing)));
            Add(OpenXml.RelsPath(DrawingPath), OpenXml.ToBytes(OpenXml.RelationsXml(_drawingRelations)));
            foreach (var (path, part) in _parts)
            {
                Add(path, part.Data);
            }
        }

        return memory.ToArray();
    }

    // xml 部件逐个声明；其他部件（图片、嵌入的工作簿）按扩展名声明，同一扩展名类型不一致时再逐个声明
    private XDocument ContentTypes()
    {
        var types = new XElement(Types + "Types",
            new XElement(Types + "Default", new XAttribute("Extension", "rels"), new XAttribute("ContentType", OpenXml.RelsContentType)),
            new XElement(Types + "Default", new XAttribute("Extension", "xml"), new XAttribute("ContentType", "application/xml")),
            new XElement(Types + "Override", new XAttribute("PartName", "/" + DrawingPath), new XAttribute("ContentType", "application/vnd.openxmlformats-officedocument.drawing+xml")));
        var defaults = new Dictionary<string, string>();
        foreach (var (path, (_, contentType)) in _parts)
        {
            var extension = OpenXml.Extension(path);
            if (extension == "rels")
            {
                continue;
            }

            if (extension != "xml" && (defaults.TryAdd(extension, contentType) || defaults[extension] == contentType))
            {
                continue;
            }

            types.Add(new XElement(Types + "Override", new XAttribute("PartName", "/" + path), new XAttribute("ContentType", contentType)));
        }

        foreach (var (extension, contentType) in defaults)
        {
            types.AddFirst(new XElement(Types + "Default", new XAttribute("Extension", extension), new XAttribute("ContentType", contentType)));
        }

        return new XDocument(types);
    }
}
