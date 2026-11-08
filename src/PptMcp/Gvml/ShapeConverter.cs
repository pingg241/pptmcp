using System.Xml.Linq;

namespace PptMcp.Gvml;

/// <summary>
/// 把文稿副本里的一个形状转换成 GVML 剪贴板包，粘贴后得到一模一样的形状，而不用 PowerPoint 的 Copy。
/// 幻灯片里的形状（p: 命名空间）换成 GVML 里的等价写法（a: 命名空间），规则都是对照 PowerPoint 自己复制出的 GVML 实测得出的：
/// <list type="bullet">
/// <item>p:sp、p:pic、p:grpSp、p:graphicFrame、p:cxnSp 及其属性元素改名为 a: 下的同名元素；</item>
/// <item>p:nvPr 丢弃（占位符随之变成普通形状，和跨页复制的界面行为一致）；</item>
/// <item>p:txBody 变成 a:txSp(a:txBody, a:useSpRect)，少了 useSpRect PowerPoint 拒绝粘贴；</item>
/// <item>a:graphicFrame 的子元素必须按 nvGraphicFramePr、graphic、xfrm 的顺序，按架构顺序反而被拒。</item>
/// </list>
/// 形状引用的部件（图片、图表及其工作簿和样式、SmartArt 各部件）连同它们自己引用的部件按原路径搬进包里，关系编号不变。
/// 视频音频、OLE 对象、墨迹、指向其他幻灯片的链接等搬不了的内容返回 null，由调用方改用 PowerPoint 的复制粘贴。
/// </summary>
internal sealed class ShapeConverter
{
    private static readonly XNamespace P = OpenXml.P;
    private static readonly XNamespace A = OpenXml.A;
    private static readonly XNamespace R = OpenXml.R;
    private static readonly XNamespace Mc = "http://schemas.openxmlformats.org/markup-compatibility/2006";
    private static readonly XNamespace P14 = "http://schemas.microsoft.com/office/powerpoint/2010/main";

    private static readonly HashSet<string> Renamed =
    [
        "sp", "pic", "grpSp", "graphicFrame", "cxnSp",
        "nvSpPr", "nvPicPr", "nvGrpSpPr", "nvGraphicFramePr", "nvCxnSpPr",
        "cNvPr", "cNvSpPr", "cNvPicPr", "cNvGrpSpPr", "cNvGraphicFramePr", "cNvCxnSpPr",
        "grpSpPr", "spPr", "style", "blipFill", "xfrm",
    ];

    // 能搬进 GVML 包的关系类型（按类型名结尾匹配）
    private static readonly string[] CarriedTypes =
    [
        "/image", "/chart", "/chartEx", "/diagramData", "/diagramLayout", "/diagramQuickStyle", "/diagramColors", "/diagramDrawing",
        "/hdphoto", "/package", "/chartStyle", "/chartColorStyle", "/chartUserShapes", "/themeOverride",
    ];

    private readonly SourcePackage _source;
    private readonly Func<string, byte[], byte[]> _rewrite;
    private readonly GvmlPackage _package = new();
    private readonly HashSet<string> _carried = [];
    private HashSet<string> _inside = [];
    private bool _unsupported;

    /// <param name="rewrite">搬运部件时改写其内容（例如换掉图表数据和它的工作簿）。</param>
    private ShapeConverter(SourcePackage source, Func<string, byte[], byte[]>? rewrite)
    {
        _source = source;
        _rewrite = rewrite ?? ((_, data) => data);
    }

    public static byte[]? Convert(SourcePackage source, int slideIndex, int shapeId, Func<string, byte[], byte[]>? rewrite = null) =>
        new ShapeConverter(source, rewrite).Run(slideIndex, shapeId);

    /// <summary>幻灯片上 id 为 <paramref name="shapeId"/> 的顶层形状元素（新式图表外面包着 mc:AlternateContent）。</summary>
    public static XElement? FindShape(XDocument slide, int shapeId) =>
        slide.Descendants(P + "spTree").First().Elements()
            .Select(e => e.Name == Mc + "AlternateContent" ? e.Element(Mc + "Choice")?.Elements().FirstOrDefault() : e)
            .FirstOrDefault(e => (int?)e?.Descendants(P + "cNvPr").FirstOrDefault()?.Attribute("id") == shapeId);

    private byte[]? Run(int slideIndex, int shapeId)
    {
        var slidePath = _source.SlidePath(slideIndex);
        var shape = slidePath == null ? null : FindShape(_source.LoadXml(slidePath), shapeId);
        if (slidePath == null || shape == null || !IsSupported(shape))
        {
            return null;
        }

        _inside = shape.DescendantsAndSelf(P + "cNvPr").Select(e => (string?)e.Attribute("id") ?? "").ToHashSet();
        var converted = ConvertElement(shape);
        if (converted.DescendantsAndSelf().Any(e => e.Name.Namespace == P))
        {
            return null;
        }

        var relations = _source.Relations(slidePath).ToDictionary(r => r.Id);
        // 空的 r:id 出现在"下一张"这类动作链接上，不指向任何关系
        var used = converted.DescendantsAndSelf().SelectMany(e => e.Attributes())
            .Where(a => a.Name.Namespace == R && a.Value.Length > 0).Select(a => a.Value).ToHashSet();
        foreach (var id in used)
        {
            if (!relations.TryGetValue(id, out var relation) || !Carry(slidePath, relation, relations))
            {
                return null;
            }
        }

        if (_unsupported)
        {
            return null;
        }

        var xfrm = converted.Descendants(A + "xfrm").First();
        long Attribute(string element, string name) => (long?)xfrm.Element(A + element)?.Attribute(name) ?? 0;
        return _package.Build(converted, Attribute("off", "x"), Attribute("off", "y"), Attribute("ext", "cx"), Attribute("ext", "cy"));
    }

    private static bool IsSupported(XElement shape)
    {
        if (shape.Name.Namespace != P || shape.Name.LocalName is not ("sp" or "pic" or "grpSp" or "graphicFrame" or "cxnSp"))
        {
            return false;
        }

        // 视频音频、OLE 对象、墨迹、嵌套的兼容性块
        return !shape.Descendants().Any(e =>
            e.Name == P + "oleObj" || e.Name == P + "contentPart" || e.Name == P14 + "media" || e.Name == Mc + "AlternateContent" ||
            e.Name.LocalName is "videoFile" or "audioFile" or "wavAudioFile" or "quickTimeFile" or "audioCd");
    }

    private XElement ConvertElement(XElement element)
    {
        if (element.Name == P + "txBody")
        {
            return new XElement(A + "txSp", new XElement(A + "txBody", Children(element)), new XElement(A + "useSpRect"));
        }

        var name = element.Name.Namespace == P && Renamed.Contains(element.Name.LocalName) ? A + element.Name.LocalName : element.Name;
        var converted = new XElement(name, element.Attributes().Where(a => !a.IsNamespaceDeclaration), Children(element));
        if (name == A + "graphicFrame")
        {
            converted.ReplaceNodes(converted.Element(A + "nvGraphicFramePr"), converted.Element(A + "graphic"), converted.Element(A + "xfrm"));
        }

        // 连接线只保留连到包里形状（同一组合内）的连接；PowerPoint 粘贴时会把 id 一起重新编号
        converted.Elements().Where(e => (e.Name == A + "stCxn" || e.Name == A + "endCxn") && !_inside.Contains((string?)e.Attribute("id") ?? "")).Remove();
        return converted;
    }

    private IEnumerable<object> Children(XElement element) =>
        element.Nodes().Where(n => n is not XElement e || e.Name != P + "nvPr")
            .Select(n => n is XElement e ? ConvertElement(e) : n);

    /// <summary>把幻灯片的一条关系带进包里：外部链接原样保留，内部部件连同它引用的部件一起搬。</summary>
    private bool Carry(string slidePath, Relationship relation, Dictionary<string, Relationship> slideRelations)
    {
        if (!_carried.Add(relation.Id))
        {
            return true;
        }

        if (relation.External)
        {
            _package.AddDrawingRelation(relation);
            return true;
        }

        if (!IsCarried(relation))
        {
            return false;
        }

        var part = OpenXml.Resolve(slidePath, relation.Target);
        _package.AddDrawingRelation(relation);
        CopyPart(part);

        // SmartArt 的数据部件用 dataModelExt 的 relId 指向幻灯片上另一条关系（预先排好的图形），也要带上
        if (relation.Type.EndsWith("/diagramData", StringComparison.Ordinal) &&
            _source.LoadXml(part).Descendants().FirstOrDefault(e => e.Name.LocalName == "dataModelExt")?.Attribute("relId")?.Value is { } drawingId &&
            slideRelations.TryGetValue(drawingId, out var drawing))
        {
            return Carry(slidePath, drawing, slideRelations);
        }

        return true;
    }

    private void CopyPart(string part)
    {
        var target = Target(part);
        if (target == null)
        {
            _unsupported = true;
            return;
        }

        if (_package.HasPart(target))
        {
            return;
        }

        _package.AddPart(target, _rewrite(part, _source.Read(part)), _source.ContentType(part));
        var relations = new List<Relationship>();
        foreach (var relation in _source.Relations(part))
        {
            if (!relation.External)
            {
                if (!IsCarried(relation))
                {
                    _unsupported = true;
                    return;
                }

                CopyPart(OpenXml.Resolve(part, relation.Target));
            }

            relations.Add(relation);
        }

        if (relations.Count > 0)
        {
            _package.AddRelations(target, relations);
        }
    }

    private static bool IsCarried(Relationship relation) => CarriedTypes.Any(t => relation.Type.EndsWith(t, StringComparison.Ordinal));

    // ppt/charts/chart3.xml → clipboard/charts/chart3.xml；ppt 以外的部件（customXml 等）不搬
    private static string? Target(string part) => part.StartsWith("ppt/", StringComparison.Ordinal) ? "clipboard/" + part[4..] : null;
}
