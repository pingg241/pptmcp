using System.Globalization;
using PptMcp.Gvml;

namespace PptMcp.Builders;

/// <summary>
/// 把一页的主动画序列编排成时间线：按单击分步，步内按"上一动画之后"分拍，算出每个效果的起止时间、作用对象，
/// 并逐拍推演各元素的可见性和位置。模型看不了动画，preview_animation 用它生成逐步说明和关键帧，
/// check_slide 用它只检查真正同时出现的元素。
/// </summary>
internal sealed partial class AnimationTimeline
{
    private const int MaxSnippet = 30;

    private AnimationTimeline()
    {
    }

    public List<AnimEvent> Events { get; } = [];
    public List<AnimFrame> Frames { get; } = [];
    public List<string> Warnings { get; } = [];
    public Dictionary<int, ChartSteps> Charts { get; } = [];
    public int Clicks { get; private set; }
    public bool HasAutoStart => Events.Any(e => e.Step == 0);

    /// <summary>初始状态里被隐藏的元素（开场前看不到的）。</summary>
    public List<string> StartHidden { get; } = [];

    /// <param name="charts">从幻灯片 XML 读图表逐步方式的读取器（只在有图表逐步动画时才另存副本）；不给时不区分逐步方式。</param>
    public static AnimationTimeline Compile(Slide slide, float slideWidth, float slideHeight, ChartXmlReader? charts)
    {
        var timeline = new AnimationTimeline();
        var sequence = slide.TimeLine.MainSequence;
        var effects = new List<EffectInfo>();
        for (var i = 1; i <= sequence.Count; i++)
        {
            effects.Add(EffectInfo.Read(sequence[i], i, slideWidth, slideHeight));
        }

        var shapes = new Dictionary<int, Shape>();
        foreach (var effect in effects)
        {
            if (effect.Shape is { } shape && effect.ShapeId is { } id)
            {
                shapes.TryAdd(id, shape);
            }
        }

        timeline.AssignChartSteps(effects, shapes, charts);
        timeline.Schedule(effects, shapes);
        timeline.Simulate();
        return timeline;
    }

    /// <summary>触发器动画（单击某个形状才播放）：只列出内容，不进主时间线。</summary>
    public static List<object> DescribeTriggers(Slide slide, float slideWidth, float slideHeight)
    {
        var list = new List<object>();
        var sequences = slide.TimeLine.InteractiveSequences;
        for (var i = 1; i <= sequences.Count; i++)
        {
            var sequence = sequences[i];
            if (sequence.Count == 0)
            {
                continue;
            }

            var timing = sequence[1].Timing;
            var trigger = Ppt.Try(() => timing.TriggerShape);
            var source = trigger == null ? "(unknown shape)" : $"#{trigger.Id} '{trigger.Name}'";
            var bookmark = Ppt.Try(() => timing.TriggerType) == MsoAnimTriggerType.msoAnimTriggerOnMediaBookmark ? Ppt.Try(() => timing.TriggerBookmark) : null;
            var effects = new List<string>();
            for (var k = 1; k <= sequence.Count; k++)
            {
                var info = EffectInfo.Read(sequence[k], k, slideWidth, slideHeight);
                var target = info.Shape == null ? "(deleted shape)" : $"#{info.ShapeId} '{info.Shape.Name}'" + (info.Paragraph > 0 ? $" paragraph {info.Paragraph}" : "");
                effects.Add($"{target} {info.Describe()}");
            }

            // 媒体书签触发：播放到书签时自动开始，不是单击
            list.Add(bookmark != null ? new { whenBookmark = $"'{bookmark}' in {source}", effects } : (object)new { whenClicked = source, effects });
        }

        return list;
    }

    /// <summary>挑选关键帧：总是保留开场和每一步的结束，多出的名额按时间均匀补上步内节拍。</summary>
    public List<AnimFrame> SelectFrames(int max)
    {
        if (Frames.Count <= max)
        {
            return Frames;
        }

        var keep = new SortedSet<int> { 0 };
        for (var i = 1; i < Frames.Count; i++)
        {
            if (Frames[i].StepEnd)
            {
                keep.Add(i);
            }
        }

        if (keep.Count > max)
        {
            // 步数本身就超了：均匀抽，保留首尾
            var all = keep.ToList();
            keep = [.. Enumerable.Range(0, max).Select(k => all[(int)Math.Round(k * (all.Count - 1) / (double)(max - 1))])];
        }
        else
        {
            var rest = Enumerable.Range(1, Frames.Count - 1).Where(i => !keep.Contains(i)).ToList();
            var slots = max - keep.Count;
            for (var k = 0; k < slots && rest.Count > 0; k++)
            {
                keep.Add(rest[(int)Math.Round((k + 0.5) * rest.Count / slots - 0.5)]);
            }
        }

        return keep.Select(i => Frames[i]).ToList();
    }

    /// <summary>给模型看的逐步说明。</summary>
    public object DescribeSteps() => Events
        .GroupBy(e => e.Step)
        .Select(g => new
        {
            step = g.Key == 0 ? "automatic (starts with the slide)" : $"click {g.Key}",
            duration = MathF.Round(g.Max(e => e.End), 2),
            events = g.Select(e => new
            {
                animation = e.Index,
                at = $"{Seconds(e.Start)}–{Seconds(e.End)}s",
                target = e.TargetText,
                action = e.Action,
            }),
        })
        .ToList();

    private static string Seconds(float value) => value.ToString("0.##", CultureInfo.InvariantCulture);

    // ---------------- 图表逐步动画 ----------------

    private void AssignChartSteps(List<EffectInfo> effects, Dictionary<int, Shape> shapes, ChartXmlReader? charts)
    {
        foreach (var group in effects.Where(r => r.ShapeId != null && r.Kind == AnimKind.Enter).GroupBy(r => r.ShapeId!.Value))
        {
            var shape = shapes[group.Key];
            if (!Ppt.IsTrue(shape.HasChart))
            {
                continue;
            }

            // 只有一个效果的是整体动画；多个效果才是逐步出现，方式以幻灯片 XML 为准
            var steps = group.ToList();
            if (steps.Count < 2)
            {
                continue;
            }

            string? mode = null;
            var background = false;
            if (charts != null && !Ppt.IsTrue(shape.Child) && charts.ChartBuilds.TryGetValue(group.Key, out var build))
            {
                (mode, background) = build;
            }

            Charts[group.Key] = new ChartSteps(mode, background, steps.Count);
            for (var i = 0; i < steps.Count; i++)
            {
                steps[i].ChartStep = i;
            }
        }
    }

    // ---------------- 时间编排 ----------------

    private void Schedule(List<EffectInfo> effects, Dictionary<int, Shape> shapes)
    {
        int step = 0, beat = 0;
        float beatStart = 0, beatEnd = 0;
        var stepHasEffects = false;
        foreach (var effect in effects)
        {
            switch (effect.Trigger)
            {
                case MsoAnimTriggerType.msoAnimTriggerWithPrevious:
                    break;
                case MsoAnimTriggerType.msoAnimTriggerAfterPrevious:
                    if (stepHasEffects)
                    {
                        beat++;
                        beatStart = beatEnd;
                    }

                    break;
                default:
                    step++;
                    beat = 0;
                    beatStart = beatEnd = 0;
                    stepHasEffects = false;
                    break;
            }

            var start = beatStart + effect.Delay;
            var end = start + effect.Length;
            beatEnd = MathF.Max(beatEnd, end);
            stepHasEffects = true;

            AnimTarget? target = effect.ShapeId is { } id ? new AnimTarget(id, effect.Paragraph, effect.ChartStep) : null;
            Events.Add(new AnimEvent
            {
                Index = effect.Index, Step = step, Beat = beat, Start = start, End = end, Kind = effect.Kind, Target = target,
                TargetText = target == null ? "(deleted shape)" : TargetText(shapes[target.Value.ShapeId], target.Value),
                Action = effect.Describe(), Rewind = effect.Rewind, AutoReverse = effect.AutoReverse, After = effect.After,
                Dx = effect.Dx, Dy = effect.Dy, ScaleX = effect.ScaleX, ScaleY = effect.ScaleY, Rotation = effect.Rotation,
            });

            if (target == null)
            {
                Warnings.Add($"Animation {effect.Index} targets a shape that no longer exists.");
            }
        }

        Clicks = step;
    }

    // 每个形状的称呼："#id '名称'"，整体动画的形状再带上文字开头
    private readonly Dictionary<int, string> _labels = [];

    private string TargetText(Shape shape, AnimTarget target)
    {
        if (!_labels.TryGetValue(target.ShapeId, out var label))
        {
            label = $"#{target.ShapeId} '{shape.Name}'";
            if (target.Paragraph == 0 && target.ChartStep < 0 && Ppt.HasText(shape))
            {
                label += $" \"{Snippet(Ppt.GetText(shape.TextFrame2.TextRange))}\"";
            }

            _labels[target.ShapeId] = label;
        }

        if (target.Paragraph > 0)
        {
            var text = Ppt.Try(() => Ppt.GetText(shape.TextFrame2.TextRange.Paragraphs[target.Paragraph, 1]));
            return $"#{target.ShapeId} '{shape.Name}' paragraph {target.Paragraph}" + (text is { Length: > 0 } ? $" \"{Snippet(text)}\"" : "");
        }

        if (target.ChartStep >= 0)
        {
            return $"#{target.ShapeId} '{shape.Name}' {ChartElement(shape, Charts[target.ShapeId], target.ChartStep)}";
        }

        return label;
    }

    private readonly Dictionary<int, (string[] Series, string[] Categories)> _chartNames = [];

    private string ChartElement(Shape shape, ChartSteps steps, int step)
    {
        if (steps.Background)
        {
            if (step == 0)
            {
                return "background (axes, gridlines, legend)";
            }

            step--;
        }

        if (steps.Mode == null)
        {
            return $"build step {step + 1}";
        }

        if (!_chartNames.TryGetValue(shape.Id, out var names))
        {
            // 系列名和类别值在数据工作簿未加载时也能安全读取（公式不行）
            var chart = shape.Chart;
            var count = ((SeriesCollection)chart.SeriesCollection()).Count;
            names = (
                Enumerable.Range(1, count).Select(i => ((Series)chart.SeriesCollection(i)).Name).ToArray(),
                count == 0 ? [] : Ppt.Try(() => ((Series)chart.SeriesCollection(1)).XValues as Array)?.Cast<object?>()
                    .Select(v => Convert.ToString(v, CultureInfo.InvariantCulture) ?? "").ToArray() ?? []);
            _chartNames[shape.Id] = names;
        }

        var (seriesNames, categories) = names;
        var seriesCount = Math.Max(seriesNames.Length, 1);
        var pointCount = Math.Max(categories.Length, 1);
        string Series(int i) => i < seriesNames.Length ? $"series '{seriesNames[i]}'" : $"series {i + 1}";
        string Category(int i) => i < categories.Length ? $"category '{categories[i]}'" : $"category {i + 1}";

        return steps.Mode switch
        {
            "series" => Series(step),
            "category" => Category(step),
            "seriesElements" => $"{Series(step / pointCount)}, {Category(step % pointCount)}",
            _ => $"{Category(step / seriesCount)}, {Series(step % seriesCount)}",
        };
    }

    private static string Snippet(string text)
    {
        text = text.Replace('\n', ' ').Trim();
        return text.Length <= MaxSnippet ? text : text[..MaxSnippet] + "…";
    }
}
