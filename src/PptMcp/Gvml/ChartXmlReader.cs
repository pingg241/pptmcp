using System.Xml.Linq;

namespace PptMcp.Gvml;

/// <summary>
/// 按需从文稿副本读出幻灯片 XML 里 COM 读不到的内容：新式图表的数据、图表的逐步动画方式、交互序列的实际触发方式。
/// 第一次用到时把文稿另存一份副本，同一次工具调用里共用，用完删除；不跨调用缓存，免得用户在界面里改过之后读到旧的。
/// </summary>
internal sealed class ChartXmlReader(Presentation presentation, Slide slide) : IDisposable
{
    private static readonly Dictionary<string, string> BuildModes = new()
    {
        ["series"] = "series",
        ["category"] = "category",
        ["seriesEl"] = "seriesElements",
        ["categoryEl"] = "categoryElements",
    };

    private DeckCopy? _copy;
    private SourcePackage? _source;
    private string? _slidePath;
    private XDocument? _slide;
    private Dictionary<int, (string Mode, bool Background)>? _builds;
    private List<List<MsoAnimTriggerType>>? _interactiveTriggers;

    public SourcePackage Source => Open()._source!;

    public string SlidePath => Open()._slidePath!;

    /// <summary>副本文件的路径（动画关键帧在副本上渲染）。</summary>
    public string CopyPath => Open()._copy!.Path;

    public int SlideIndex => slide.SlideIndex;

    /// <summary>
    /// 图表的逐步动画方式（a:bldChart：形状 id → 方式、是否有背景步）。这是 PowerPoint 实际保存的设置，
    /// 用户在界面里改过动画也准；COM 读不到它，按效果个数也分不出按系列和按类别。
    /// </summary>
    public IReadOnlyDictionary<int, (string Mode, bool Background)> ChartBuilds
    {
        get
        {
            if (_builds == null)
            {
                Open();
                _builds = [];
                foreach (var graphic in _slide!.Descendants(OpenXml.P + "bldGraphic"))
                {
                    var chart = graphic.Descendants(OpenXml.A + "bldChart").FirstOrDefault();
                    if (chart != null && int.TryParse((string?)graphic.Attribute("spid"), out var id) &&
                        BuildModes.TryGetValue((string?)chart.Attribute("bld") ?? "", out var mode))
                    {
                        _builds[id] = (mode, (string?)chart.Attribute("animBg") != "0");
                    }
                }
            }

            return _builds;
        }
    }

    /// <summary>
    /// COM 把交互序列里的 WithPrevious / AfterPrevious 也读成 OnShapeClick；以保存的 nodeType 为准。
    /// 单击的效果 nodeType 都是 clickEffect，序列由媒体书签触发（cond evt="onMediaBookmark"）时是书签触发。
    /// 按非空交互序列、序列内效果顺序排列。与图表和预览共用同一次副本，不额外保存。
    /// </summary>
    public MsoAnimTriggerType? InteractiveTrigger(int sequence, int effect)
    {
        if (_interactiveTriggers == null)
        {
            Open();
            _interactiveTriggers = _slide!.Descendants(OpenXml.P + "cTn")
                .Where(n => (string?)n.Attribute("nodeType") == "interactiveSeq")
                .Select(n =>
                {
                    var click = n.Elements(OpenXml.P + "stCondLst").Elements(OpenXml.P + "cond").Any(c => (string?)c.Attribute("evt") == "onMediaBookmark")
                        ? MsoAnimTriggerType.msoAnimTriggerOnMediaBookmark
                        : MsoAnimTriggerType.msoAnimTriggerOnShapeClick;
                    return n.Descendants(OpenXml.P + "cTn")
                        .Where(e => e.Attribute("presetClass") != null)
                        .Select(e => (string?)e.Attribute("nodeType") switch
                        {
                            "withEffect" => MsoAnimTriggerType.msoAnimTriggerWithPrevious,
                            "afterEffect" => MsoAnimTriggerType.msoAnimTriggerAfterPrevious,
                            _ => click,
                        }).ToList();
                })
                .Where(e => e.Count > 0).ToList();
        }

        return sequence >= 1 && sequence <= _interactiveTriggers.Count && effect >= 1 && effect <= _interactiveTriggers[sequence - 1].Count
            ? _interactiveTriggers[sequence - 1][effect - 1] : null;
    }

    /// <summary>顶层形状 <paramref name="shapeId"/> 的图表部件路径和 XML；不是图表或在组合里时为 null。</summary>
    public (string Part, XDocument Xml)? Find(int shapeId)
    {
        Open();
        var relationId = ShapeConverter.FindShape(_slide!, shapeId)?.Descendants()
            .Where(e => e.Name.LocalName == "chart").Select(e => (string?)e.Attribute(OpenXml.R + "id")).FirstOrDefault(id => id != null);
        var relation = relationId == null ? null : _source!.Relations(_slidePath!).FirstOrDefault(r => r.Id == relationId);
        if (relation == null)
        {
            return null;
        }

        var part = OpenXml.Resolve(_slidePath!, relation.Target);
        return (part, _source!.LoadXml(part));
    }

    private ChartXmlReader Open()
    {
        if (_source == null)
        {
            _copy = new DeckCopy(presentation);
            _source = _copy.Open();
            _slidePath = _source.SlidePath(slide.SlideIndex) ?? throw new McpException($"Slide {slide.SlideIndex} is missing from the saved copy.");
            _slide = _source.LoadXml(_slidePath);
        }

        return this;
    }

    public void Dispose()
    {
        _source?.Dispose();
        _copy?.Dispose();
    }
}
