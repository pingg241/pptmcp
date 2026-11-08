using PptMcp.Gvml;

namespace PptMcp.Builders;

internal static class AnimationBuilder
{
    public static Effect Add(Slide slide, Shape shape, AnimationSpec spec)
    {
        var effectType = Parse<MsoAnimEffect>(spec.Effect, "msoAnimEffect", "effect");
        var trigger = (spec.Trigger ?? "onClick").ToLowerInvariant() switch
        {
            "onclick" => MsoAnimTriggerType.msoAnimTriggerOnPageClick,
            "withprevious" => MsoAnimTriggerType.msoAnimTriggerWithPrevious,
            "afterprevious" => MsoAnimTriggerType.msoAnimTriggerAfterPrevious,
            _ => throw new McpException($"Invalid trigger '{spec.Trigger}'. Use onClick, withPrevious or afterPrevious."),
        };
        var animateBy = spec.AnimateBy ?? "all";
        if (ChartBuild.TryNormalize(animateBy, out var mode))
        {
            return AddChartBuild(slide, shape, effectType, trigger, mode, spec);
        }

        var level = animateBy.ToLowerInvariant() switch
        {
            "all" => MsoAnimateByLevel.msoAnimateLevelNone,
            "paragraph" => MsoAnimateByLevel.msoAnimateTextByFirstLevel,
            _ => throw new McpException($"Invalid animateBy '{spec.AnimateBy}'. Use all, paragraph, or for charts {string.Join(", ", ChartBuild.ModeNames)}."),
        };

        var sequence = slide.TimeLine.MainSequence;
        var first = sequence.AddEffect(shape, effectType, level, trigger);

        // 按段落动画时会一次生成多个效果，时间设置要应用到全部。PowerPoint 默认把第二段起设为"单击时"，
        // 第一段自动播放时后面几段就会停下来等单击；改成与图表逐步动画一致：单击模式每段一次单击，否则一段接一段。
        // 带填充的形状还会先多出一个形状本身（背景框）的效果，第一段与它同时出现，免得第一次单击只出现一个空框
        var next = NextStepTrigger(trigger);
        var effects = EffectsOf(sequence, shape.Id, first.Index);
        var hasBox = level != MsoAnimateByLevel.msoAnimateLevelNone && effects.Count > 1 && Ppt.Try(() => effects[0].Paragraph) is not > 0;
        for (var i = 0; i < effects.Count; i++)
        {
            if (i > 0)
            {
                effects[i].Timing.TriggerType = i == 1 && hasBox ? MsoAnimTriggerType.msoAnimTriggerWithPrevious : next;
            }

            Configure(effects[i], spec);
        }

        return first;
    }

    /// <summary>
    /// 图表逐步出现：先由 ChartBuild 刷上按所选方式展开的动画（每步都是"出现"），再逐步改成要求的效果。
    /// 第一步用指定的触发方式；之后单击模式每步一次单击，其他模式一步接一步自动播放。
    /// </summary>
    private static Effect AddChartBuild(Slide slide, Shape shape, MsoAnimEffect effectType, MsoAnimTriggerType trigger, string mode, AnimationSpec spec)
    {
        if (!Ppt.IsTrue(shape.HasChart))
        {
            throw new McpException($"animateBy '{mode}' only applies to charts; shape {shape.Id} is not a chart.");
        }

        var chart = shape.Chart;
        var typeName = ChartTypes.Name(chart.ChartType);
        if (ChartBuild.SupportedModes(chart.ChartType) is { } supported && !supported.Contains(mode))
        {
            throw new McpException($"PowerPoint can only build a {typeName} chart by {string.Join(" or ", supported)}.");
        }

        // 动画刷会替换图表原有的动画、把新动画追加到序列末尾；记下原来的位置，刷完挪回去
        var background = spec.AnimateBackground ?? true;
        var position = EffectsOf(slide.TimeLine.MainSequence, shape.Id, 1).FirstOrDefault()?.Index;
        ChartBuild.Apply(shape, mode, background);

        var effects = EffectsOf(slide.TimeLine.MainSequence, shape.Id, 1);
        if (effects.Count == 0)
        {
            throw new McpException("PowerPoint did not apply the chart animation.");
        }

        // 图表类型不支持该方式时 PowerPoint 会悄悄退化成一步；撤掉并说明，而不是留下一个名不副实的动画
        if (effects.Count == 1 && ChartBuild.ExpectedSteps(chart, mode, background) > 1)
        {
            effects[0].Delete();
            throw new McpException($"PowerPoint does not support building this {typeName} chart by {mode}; it was not animated.");
        }

        var next = NextStepTrigger(trigger);
        for (var i = 0; i < effects.Count; i++)
        {
            var effect = effects[i];
            effect.EffectType = effectType;
            effect.Timing.TriggerType = i == 0 ? trigger : next;
            Configure(effect, spec);
            if (position is { } start)
            {
                effect.MoveTo(start + i);
            }
        }

        return effects[0];
    }

    /// <summary>多步动画（段落、图表）第二步起的触发方式：单击模式每步一次单击，其他模式一步接一步自动播放。</summary>
    private static MsoAnimTriggerType NextStepTrigger(MsoAnimTriggerType trigger) =>
        trigger == MsoAnimTriggerType.msoAnimTriggerOnPageClick ? trigger : MsoAnimTriggerType.msoAnimTriggerAfterPrevious;

    private static void Configure(Effect effect, AnimationSpec spec)
    {
        if (spec.Exit == true)
        {
            effect.Exit = MsoTriState.msoTrue;
        }

        if (spec.Direction != null)
        {
            effect.EffectParameters.Direction = Parse<MsoAnimDirection>(spec.Direction, "msoAnimDirection", "direction");
        }

        if (spec.Duration is { } duration)
        {
            effect.Timing.Duration = duration;
        }

        if (spec.Delay is { } delay)
        {
            effect.Timing.TriggerDelayTime = delay;
        }
    }

    private static List<Effect> EffectsOf(Sequence sequence, int shapeId, int from)
    {
        var list = new List<Effect>();
        for (var i = from; i <= sequence.Count; i++)
        {
            var effect = sequence[i];
            if (Ppt.Try(() => effect.Shape.Id) == shapeId)
            {
                list.Add(effect);
            }
        }

        return list;
    }

    /// <param name="charts">从幻灯片 XML 读图表逐步方式的读取器；不给时不报告逐步方式。</param>
    public static List<object> Describe(Slide slide, ChartXmlReader? charts = null)
    {
        var list = new List<object>();
        var sequence = slide.TimeLine.MainSequence;
        var chartBuilds = new Dictionary<int, string?>();
        var step = 0;
        for (var i = 1; i <= sequence.Count; i++)
        {
            var effect = sequence[i];
            var shape = Ppt.Try(() => effect.Shape);
            var shapeId = shape == null ? (int?)null : Ppt.Try(() => shape.Id);
            var trigger = effect.Timing.TriggerType;
            if (trigger is not (MsoAnimTriggerType.msoAnimTriggerWithPrevious or MsoAnimTriggerType.msoAnimTriggerAfterPrevious))
            {
                step++;
            }

            list.Add(new
            {
                index = i,
                shapeId,
                effect = Ppt.TrimPrefix(effect.EffectType.ToString(), "msoAnimEffect"),
                exit = Ppt.IsTrue(effect.Exit) ? true : (bool?)null,
                trigger = Ppt.TrimPrefix(trigger.ToString(), "msoAnimTrigger"),
                // 0 = 进入页面后自动播放，n = 第 n 次单击
                step,
                duration = Ppt.Round(effect.Timing.Duration),
                delay = effect.Timing.TriggerDelayTime > 0 ? Ppt.Round(effect.Timing.TriggerDelayTime) : (float?)null,
                // 非文本对象（图表等）读取 Paragraph 会报错
                paragraph = Ppt.Try(() => effect.Paragraph) is > 0 and var paragraph ? paragraph : (int?)null,
                animateBy = shape != null && shapeId is { } id ? ChartBuildOf(shape, id, sequence, chartBuilds, charts) : null,
            });
        }

        return list;
    }

    /// <summary>
    /// 图表的逐步方式，以幻灯片 XML（a:bldChart）为准：那是 PowerPoint 实际保存的设置，用户在界面里改过也准。
    /// 只有一个效果的图表是整体动画，不必读副本。
    /// </summary>
    private static string? ChartBuildOf(Shape shape, int shapeId, Sequence sequence, Dictionary<int, string?> cache, ChartXmlReader? charts)
    {
        if (cache.TryGetValue(shapeId, out var mode))
        {
            return mode;
        }

        mode = charts != null && Ppt.IsTrue(shape.HasChart) && !Ppt.IsTrue(shape.Child) && EffectsOf(sequence, shapeId, 1).Count > 1 &&
            charts.ChartBuilds.TryGetValue(shapeId, out var build) ? build.Mode : null;
        cache[shapeId] = mode;
        return mode;
    }

    /// <summary>删除动画：指定序号、指定形状的全部动画，或整页全部动画。返回删除数量。</summary>
    public static int Remove(Slide slide, int? index, int? shapeId)
    {
        var sequence = slide.TimeLine.MainSequence;
        int removed;
        if (index is { } i)
        {
            if (i < 1 || i > sequence.Count)
            {
                throw new McpException($"Animation {i} does not exist; slide {slide.SlideIndex} has {sequence.Count}.");
            }

            sequence[i].Delete();
            removed = 1;
        }
        else
        {
            removed = 0;
            for (var k = sequence.Count; k >= 1; k--)
            {
                if (shapeId == null || Ppt.Try(() => sequence[k].Shape.Id) == shapeId)
                {
                    sequence[k].Delete();
                    removed++;
                }
            }
        }

        return removed;
    }

    private static T Parse<T>(string name, string prefix, string what) where T : struct, Enum =>
        Enum.TryParse<T>(prefix + name, ignoreCase: true, out var value) || Enum.TryParse(name, ignoreCase: true, out value)
            ? value
            : throw new McpException($"Unknown animation {what} '{name}'.");
}
