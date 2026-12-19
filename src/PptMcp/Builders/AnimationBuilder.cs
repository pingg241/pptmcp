using System.Globalization;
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
        Validate(spec, effectType);
        var animateBy = spec.AnimateBy ?? "all";
        if (ChartBuild.TryNormalize(animateBy, out var mode))
        {
            if (spec.TextUnit != null)
            {
                throw new McpException("textUnit applies to text, not to chart builds.");
            }

            if (spec.TriggerShapeId != null)
            {
                throw new McpException("Interactive chart builds are not supported. Use animateBy=all for a button-triggered chart, or omit triggerShapeId for a category/series build.");
            }

            return AddChartBuild(slide, shape, effectType, trigger, mode, spec);
        }

        var level = animateBy.ToLowerInvariant() switch
        {
            "all" => MsoAnimateByLevel.msoAnimateLevelNone,
            "paragraph" => MsoAnimateByLevel.msoAnimateTextByFirstLevel,
            _ => throw new McpException($"Invalid animateBy '{spec.AnimateBy}'. Use all, paragraph, or for charts {string.Join(", ", ChartBuild.ModeNames)}."),
        };

        if (spec.TriggerShapeId is { } triggerId)
        {
            return AddInteractive(slide, shape, Ppt.GetShape(slide, triggerId), effectType, level, trigger, spec);
        }

        var sequence = slide.TimeLine.MainSequence;
        var first = sequence.AddEffect(shape, effectType, level, trigger);

        var effects = EffectsOf(sequence, shape.Id, first.Index);
        ConfigureSteps(slide, sequence, effects, level, trigger, spec, interactive: false);

        // after / textUnit 会把效果换成新的对象，返回换过之后的第一步
        return effects[0];
    }

    private static Effect AddInteractive(
        Slide slide,
        Shape shape,
        Shape triggerShape,
        MsoAnimEffect effectType,
        MsoAnimateByLevel level,
        MsoAnimTriggerType trigger,
        AnimationSpec spec)
    {
        var sequences = slide.TimeLine.InteractiveSequences;
        Sequence? sequence = null;
        for (var i = 1; i <= sequences.Count; i++)
        {
            var candidate = sequences[i];
            if (candidate.Count > 0 && Ppt.Try(() => candidate[1].Timing.TriggerShape.Id) == triggerShape.Id)
            {
                sequence = candidate;
                break;
            }
        }

        var isContinuation = sequence != null && spec.Trigger != null &&
            trigger is MsoAnimTriggerType.msoAnimTriggerWithPrevious or MsoAnimTriggerType.msoAnimTriggerAfterPrevious;
        sequence ??= sequences.Add();
        var fromIndex = sequence.Count + 1;
        var first = sequence.AddTriggerEffect(shape, effectType, MsoAnimTriggerType.msoAnimTriggerOnShapeClick, triggerShape, "", level);
        var effects = EffectsOf(sequence, shape.Id, fromIndex);
        ConfigureSteps(slide, sequence, effects, level, trigger, spec, interactive: true, continuation: isContinuation);

        return effects[0];
    }

    // 主时间线和交互时间线共用分步配置；交互序列的单击必须是 OnShapeClick，不能是 OnPageClick。
    private static void ConfigureSteps(Slide slide, Sequence sequence, List<Effect> effects,
        MsoAnimateByLevel level, MsoAnimTriggerType trigger, AnimationSpec spec, bool interactive, bool continuation = false)
    {
        var stagger = spec.Stagger is > 0 ? spec.Stagger : null;
        var next = stagger != null ? MsoAnimTriggerType.msoAnimTriggerWithPrevious :
            interactive && trigger == MsoAnimTriggerType.msoAnimTriggerOnPageClick
                ? MsoAnimTriggerType.msoAnimTriggerOnShapeClick : NextStepTrigger(trigger);
        var hasBox = level != MsoAnimateByLevel.msoAnimateLevelNone && effects.Count > 1 && Ppt.Try(() => effects[0].Paragraph) is not > 0;
        try
        {
            for (var i = 0; i < effects.Count; i++)
            {
                if (i == 0 && continuation)
                {
                    effects[i].Timing.TriggerType = trigger;
                }
                else if (i > 0)
                {
                    effects[i].Timing.TriggerType = i == 1 && hasBox ? MsoAnimTriggerType.msoAnimTriggerWithPrevious : next;
                }

                // 段落动画的第一步可能是整个文本框（框的填充、边框）；它若变暗会把所有段落一起变暗，所以 after 只给段落本身
                effects[i] = Configure(sequence, effects[i], spec, slide, applyAfter: !(i == 0 && hasBox));
                if (stagger is { } delay)
                {
                    effects[i].Timing.TriggerDelayTime = (spec.Delay ?? 0f) + (hasBox ? Math.Max(0, i - 1) : i) * delay;
                }
            }

            ApplyMoveTo(sequence, effects, spec.MoveTo);
        }
        catch
        {
            // 只回滚这次新增的效果，保留此前动画；配置失败不留下不可见的半成品。
            for (var i = effects.Count - 1; i >= 0; i--)
            {
                effects[i].Delete();
            }

            throw;
        }
    }

    private static void Validate(AnimationSpec spec, MsoAnimEffect effect)
    {
        if (spec.Direction != null)
        {
            _ = Parse<MsoAnimDirection>(spec.Direction, "msoAnimDirection", "direction");
        }

        if (spec.Duration is { } duration && (!float.IsFinite(duration) || duration < 0) ||
            spec.Delay is { } delay && (!float.IsFinite(delay) || delay < 0) ||
            spec.Stagger is { } stagger && (!float.IsFinite(stagger) || stagger < 0))
        {
            throw new McpException("duration, delay and stagger must be finite, non-negative seconds.");
        }

        if (spec.MoveTo is < 1)
        {
            throw new McpException("moveTo must be a 1-based sequence index.");
        }

        if (spec.Scale is { } scale && (!float.IsFinite(scale) || scale <= 0 || effect != MsoAnimEffect.msoAnimEffectGrowShrink))
        {
            throw new McpException("scale must be a positive finite factor and requires effect=GrowShrink.");
        }

        if (spec.Dx is { } dx && !float.IsFinite(dx) || spec.Dy is { } dy && !float.IsFinite(dy))
        {
            throw new McpException("dx and dy must be finite distances in points.");
        }

        if (spec.After is { } after)
        {
            var (kind, color) = SplitAfter(after);
            if (color != null && kind != "dim")
            {
                throw new McpException("Only dim takes a color, e.g. dim:light2.");
            }

            if (color != null)
            {
                _ = ColorValue.Parse(color);
            }
        }

        if (spec.TextUnit is { } unit && unit.ToLowerInvariant() is not ("word" or "letter"))
        {
            throw new McpException($"Invalid textUnit '{unit}'. Use word or letter.");
        }

        if (spec.Ease is { } ease && ease.ToLowerInvariant() is not ("smooth" or "in" or "out" or "bounce" or "none"))
        {
            throw new McpException($"Invalid ease '{ease}'. Use smooth, in, out, bounce or none.");
        }

        if (spec.Repeat is < 1 or > 100)
        {
            throw new McpException("repeat must be between 1 and 100.");
        }
    }

    /// <summary>
    /// 图表逐步出现：先由 ChartBuild 刷上按所选方式展开的动画（每步都是"出现"），再逐步改成要求的效果。
    /// 第一步用指定的触发方式；之后单击模式每步一次单击，其他模式一步接一步自动播放（或按 stagger 错峰并发）。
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
        var position = spec.MoveTo ?? EffectsOf(slide.TimeLine.MainSequence, shape.Id, 1).FirstOrDefault()?.Index;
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

        var stagger = spec.Stagger is > 0 ? spec.Stagger.Value : (float?)null;
        var next = stagger != null ? MsoAnimTriggerType.msoAnimTriggerWithPrevious : NextStepTrigger(trigger);
        for (var i = 0; i < effects.Count; i++)
        {
            var effect = effects[i];
            effect.EffectType = effectType;
            effect.Timing.TriggerType = i == 0 ? trigger : next;
            effect = effects[i] = Configure(slide.TimeLine.MainSequence, effect, spec, slide);
            if (stagger is { } stepDelay)
            {
                effect.Timing.TriggerDelayTime = (spec.Delay ?? 0f) + i * stepDelay;
            }

            if (position is { } start)
            {
                effect.MoveTo(Math.Clamp(start + i, 1, slide.TimeLine.MainSequence.Count));
            }
        }

        return effects[0];
    }

    /// <summary>多步动画（段落、图表）第二步起的触发方式：单击模式每步一次单击，其他模式一步接一步自动播放。</summary>
    private static MsoAnimTriggerType NextStepTrigger(MsoAnimTriggerType trigger) =>
        trigger == MsoAnimTriggerType.msoAnimTriggerOnPageClick ? trigger : MsoAnimTriggerType.msoAnimTriggerAfterPrevious;

    /// <summary>设置一步动画的方向、时长、路径等；after / textUnit 由 PowerPoint 换成新的效果对象，所以返回最终的效果。</summary>
    private static Effect Configure(Sequence sequence, Effect effect, AnimationSpec spec, Slide slide, bool applyAfter = true)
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

        if (spec.Dx != null || spec.Dy != null)
        {
            var presentation = (Presentation)slide.Parent;
            var rx = (spec.Dx ?? 0f) / presentation.PageSetup.SlideWidth;
            var ry = (spec.Dy ?? 0f) / presentation.PageSetup.SlideHeight;
            var path = string.Create(CultureInfo.InvariantCulture, $"M 0 0 L {rx:0.#####} {ry:0.#####} E");
            var behaviors = effect.Behaviors;
            var applied = false;
            for (var b = 1; b <= behaviors.Count; b++)
            {
                if (behaviors[b].Type == MsoAnimType.msoAnimTypeMotion)
                {
                    behaviors[b].MotionEffect.Path = path;
                    applied = true;
                    break;
                }
            }

            if (!applied)
            {
                var motion = behaviors.Add(MsoAnimType.msoAnimTypeMotion);
                motion.MotionEffect.Path = path;
            }
        }

        if (spec.Scale is { } scale)
        {
            var behaviors = effect.Behaviors;
            for (var b = 1; b <= behaviors.Count; b++)
            {
                if (behaviors[b].Type == MsoAnimType.msoAnimTypeScale)
                {
                    behaviors[b].ScaleEffect.ByX = scale * 100f;
                    behaviors[b].ScaleEffect.ByY = scale * 100f;
                    break;
                }
            }
        }

        ApplyTiming(effect.Timing, spec);

        if (spec.TextUnit is { } unit)
        {
            effect = sequence.ConvertToTextUnitEffect(effect, unit.ToLowerInvariant() switch
            {
                "word" => MsoAnimTextUnitEffect.msoAnimTextUnitEffectByWord,
                _ => MsoAnimTextUnitEffect.msoAnimTextUnitEffectByCharacter,
            });
        }

        if (applyAfter && spec.After is { } after)
        {
            var (kind, color) = SplitAfter(after);
            effect = kind switch
            {
                "dim" => sequence.ConvertToAfterEffect(effect, MsoAnimAfterEffect.msoAnimAfterEffectDim, DimRgb(slide, color)),
                "hide" => sequence.ConvertToAfterEffect(effect, MsoAnimAfterEffect.msoAnimAfterEffectHide),
                _ => sequence.ConvertToAfterEffect(effect, MsoAnimAfterEffect.msoAnimAfterEffectHideOnNextClick),
            };
        }

        return effect;
    }

    private static void ApplyTiming(Timing timing, AnimationSpec spec)
    {
        switch (spec.Ease?.ToLowerInvariant())
        {
            case "smooth":
                timing.SmoothStart = MsoTriState.msoTrue;
                timing.SmoothEnd = MsoTriState.msoTrue;
                break;
            case "in":
                timing.SmoothStart = MsoTriState.msoTrue;
                timing.SmoothEnd = MsoTriState.msoFalse;
                break;
            case "out":
                timing.SmoothStart = MsoTriState.msoFalse;
                timing.SmoothEnd = MsoTriState.msoTrue;
                break;
            case "bounce":
                timing.BounceEnd = MsoTriState.msoTrue;
                break;
            case "none":
                timing.SmoothStart = MsoTriState.msoFalse;
                timing.SmoothEnd = MsoTriState.msoFalse;
                timing.Accelerate = 0;
                timing.Decelerate = 0;
                break;
        }

        if (spec.Repeat is { } repeat)
        {
            timing.RepeatCount = repeat;
        }

        if (spec.AutoReverse is { } autoReverse)
        {
            timing.AutoReverse = autoReverse ? MsoTriState.msoTrue : MsoTriState.msoFalse;
        }
    }

    private const int DefaultDimRgb = 0xA6A6A6; // 中灰，R=G=B，所以 RGB/BGR 顺序无关

    private static (string Kind, string? Color) SplitAfter(string after)
    {
        var colon = after.IndexOf(':');
        var kind = (colon < 0 ? after : after[..colon]).Trim();
        var color = colon < 0 ? null : after[(colon + 1)..].Trim();
        return (kind.ToLowerInvariant() switch
        {
            "dim" => "dim",
            "hide" => "hide",
            "hideonnextclick" => "hideOnNextClick",
            _ => throw new McpException($"Invalid after '{after}'. Use dim, dim:<color>, hide or hideOnNextClick."),
        }, string.IsNullOrEmpty(color) ? null : color);
    }

    /// <summary>变暗颜色要给 RGB；主题色按这一页的配色取值。</summary>
    private static int DimRgb(Slide slide, string? color)
    {
        if (color == null)
        {
            return DefaultDimRgb;
        }

        var value = ColorValue.Parse(color);
        if (value.Theme is not { } theme)
        {
            return value.Rgb;
        }

        var index = theme switch
        {
            Microsoft.Office.Core.MsoThemeColorIndex.msoThemeColorText1 => MsoThemeColorSchemeIndex.msoThemeDark1,
            Microsoft.Office.Core.MsoThemeColorIndex.msoThemeColorBackground1 => MsoThemeColorSchemeIndex.msoThemeLight1,
            Microsoft.Office.Core.MsoThemeColorIndex.msoThemeColorText2 => MsoThemeColorSchemeIndex.msoThemeDark2,
            Microsoft.Office.Core.MsoThemeColorIndex.msoThemeColorBackground2 => MsoThemeColorSchemeIndex.msoThemeLight2,
            Microsoft.Office.Core.MsoThemeColorIndex.msoThemeColorAccent1 => MsoThemeColorSchemeIndex.msoThemeAccent1,
            Microsoft.Office.Core.MsoThemeColorIndex.msoThemeColorAccent2 => MsoThemeColorSchemeIndex.msoThemeAccent2,
            Microsoft.Office.Core.MsoThemeColorIndex.msoThemeColorAccent3 => MsoThemeColorSchemeIndex.msoThemeAccent3,
            Microsoft.Office.Core.MsoThemeColorIndex.msoThemeColorAccent4 => MsoThemeColorSchemeIndex.msoThemeAccent4,
            Microsoft.Office.Core.MsoThemeColorIndex.msoThemeColorAccent5 => MsoThemeColorSchemeIndex.msoThemeAccent5,
            _ => MsoThemeColorSchemeIndex.msoThemeAccent6,
        };
        return slide.ThemeColorScheme.Colors(index).RGB;
    }

    private static void ApplyMoveTo(Sequence sequence, List<Effect> effects, int? moveTo)
    {
        if (moveTo is { } target)
        {
            for (var i = 0; i < effects.Count; i++)
            {
                effects[i].MoveTo(Math.Clamp(target + i, 1, sequence.Count));
            }
        }
    }

    private static List<Effect> EffectsOf(Sequence sequence, int shapeId, int from)
    {
        var list = new List<Effect>();
        var count = sequence.Count;
        for (var i = from; i <= count; i++)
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
        var xmlSequence = 0;
        foreach (var (sequence, interactiveIndex) in Sequences(slide))
        {
            var chartBuilds = new Dictionary<int, string?>();
            var step = 0;
            var count = sequence.Count;
            if (interactiveIndex != null && count > 0) xmlSequence++;
            for (var i = 1; i <= count; i++)
            {
                var effect = sequence[i];
                var shape = Ppt.Try(() => effect.Shape);
                var shapeId = shape == null ? (int?)null : shape.Id;
                var timing = effect.Timing;
                var trigger = interactiveIndex != null ? charts?.InteractiveTrigger(xmlSequence, i) ?? timing.TriggerType : timing.TriggerType;
                if (trigger is not (MsoAnimTriggerType.msoAnimTriggerWithPrevious or MsoAnimTriggerType.msoAnimTriggerAfterPrevious))
                {
                    step++;
                }

                var delay = timing.TriggerDelayTime;
                list.Add(new
                {
                    index = list.Count + 1,
                    shapeId,
                    interactiveSequence = interactiveIndex,
                    triggerShapeId = interactiveIndex != null ? Ppt.Try(() => (int?)timing.TriggerShape.Id) : null,
                    effect = Ppt.TrimPrefix(effect.EffectType.ToString(), "msoAnimEffect"),
                    exit = Ppt.IsTrue(effect.Exit) ? true : (bool?)null,
                    trigger = Ppt.TrimPrefix(trigger.ToString(), "msoAnimTrigger"),
                    bookmark = trigger == MsoAnimTriggerType.msoAnimTriggerOnMediaBookmark ? Ppt.Try(() => timing.TriggerBookmark) : null,
                    step,
                    duration = Ppt.Round(timing.Duration),
                    delay = delay > 0 ? Ppt.Round(delay) : (float?)null,
                    paragraph = Ppt.Try(() => effect.Paragraph) is > 0 and var paragraph ? paragraph : (int?)null,
                    animateBy = shape != null && shapeId is { } id ? ChartBuildOf(shape, id, sequence, chartBuilds, charts) : null,
                });
            }
        }

        return list;
    }

    // 全局索引顺序：主序列在前，其次各交互序列。描述和删除共用同一个顺序。
    private static IEnumerable<(Sequence Sequence, int? InteractiveIndex)> Sequences(Slide slide)
    {
        yield return (slide.TimeLine.MainSequence, null);
        var interactive = slide.TimeLine.InteractiveSequences;
        var count = interactive.Count;
        for (var i = 1; i <= count; i++)
        {
            yield return (interactive[i], i);
        }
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
        var sequences = Sequences(slide).Select(s => s.Sequence).ToList();
        if (index is { } requested)
        {
            var offset = requested;
            if (offset > 0)
            {
                foreach (var sequence in sequences)
                {
                    var count = sequence.Count;
                    if (offset <= count)
                    {
                        sequence[offset].Delete();
                        return 1;
                    }

                    offset -= count;
                }
            }

            throw new McpException($"Animation {requested} does not exist on slide {slide.SlideIndex}. Call get_slide to list animation indexes.");
        }

        var removed = 0;
        // 从后往前删：删空交互序列时 PowerPoint 可能移除该序列。
        for (var s = sequences.Count - 1; s >= 0; s--)
        {
            var sequence = sequences[s];
            for (var i = sequence.Count; i >= 1; i--)
            {
                if (shapeId == null || Ppt.Try(() => sequence[i].Shape.Id) == shapeId)
                {
                    sequence[i].Delete();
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
