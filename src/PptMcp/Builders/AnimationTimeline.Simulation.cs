namespace PptMcp.Builders;

// 时间线的状态推演：逐拍算出各元素的可见性和位置，生成关键帧，并找出看起来不对劲的动画
internal sealed partial class AnimationTimeline
{
    private void Simulate()
    {
        var states = new Dictionary<int, ShapeState>();
        ShapeState StateOf(int id) => states.TryGetValue(id, out var s) ? s : states[id] = new ShapeState();

        // 初始状态：一个元素的第一个效果是进入效果，开场时它就是隐藏的
        var seen = new HashSet<AnimTarget>();
        foreach (var e in Events)
        {
            if (e.Target is not { } target)
            {
                continue;
            }

            var state = StateOf(target.ShapeId);
            if (target.ChartStep >= 0)
            {
                if (target.ChartStep == 0)
                {
                    state.ChartShown = e.Kind == AnimKind.Enter ? 0 : Charts[target.ShapeId].Count;
                    state.Visible = e.Kind != AnimKind.Enter;
                }

                continue;
            }

            if (seen.Add(target) && e.Kind == AnimKind.Enter)
            {
                if (target.Paragraph > 0)
                {
                    state.HiddenParagraphs.Add(target.Paragraph);
                }
                else
                {
                    state.Visible = false;
                }
            }
        }

        foreach (var (id, state) in states)
        {
            var name = _labels[id];
            if (state.ChartShown == 0)
            {
                var mode = Charts[id].Mode;
                StartHidden.Add(name + (mode == null ? "" : $" (chart built by {mode})"));
            }
            else if (!state.Visible)
            {
                StartHidden.Add(name);
            }
            else if (state.HiddenParagraphs.Count > 0)
            {
                StartHidden.Add($"{name} paragraphs {Ranges(state.HiddenParagraphs)}");
            }
        }

        Frames.Add(new AnimFrame(HasAutoStart ? "start (before the automatic animations)" : "start (before the first click)",
            0, 0, true, Snapshot(states)));

        var hideOnNextClick = new List<AnimTarget>();
        foreach (var stepGroup in Events.GroupBy(e => e.Step))
        {
            if (stepGroup.Key > 0)
            {
                foreach (var target in hideOnNextClick)
                {
                    Hide(StateOf(target.ShapeId), target);
                }

                hideOnNextClick.Clear();
            }

            var beats = stepGroup.GroupBy(e => e.Beat).ToList();
            for (var b = 0; b < beats.Count; b++)
            {
                foreach (var e in beats[b])
                {
                    if (e.Target is not { } target)
                    {
                        continue;
                    }

                    var state = StateOf(target.ShapeId);
                    Check(e, state, target);
                    Apply(e, state, target);
                    if (e.After == "hide")
                    {
                        Hide(state, target);
                    }
                    else if (e.After == "hideOnNextClick")
                    {
                        hideOnNextClick.Add(target);
                    }
                }

                var time = beats[b].Max(e => e.End);
                var label = stepGroup.Key == 0 ? $"automatic, {Seconds(time)}s" : beats.Count == 1 ? $"click {stepGroup.Key}" : $"click {stepGroup.Key}, {Seconds(time)}s";
                Frames.Add(new AnimFrame(label, stepGroup.Key, time, b == beats.Count - 1, Snapshot(states)));
            }
        }

        WarnParagraphTriggers();
    }

    private static Dictionary<int, ShapeState> Snapshot(Dictionary<int, ShapeState> states) =>
        states.ToDictionary(kv => kv.Key, kv => kv.Value.Clone());

    private void Check(AnimEvent e, ShapeState state, AnimTarget target)
    {
        var visible = IsVisible(state, target);
        if (e.Kind == AnimKind.Enter && visible && target.ChartStep < 0 && Events.First(x => x.Target == target) != e)
        {
            Warnings.Add($"Animation {e.Index}: {e.TargetText} enters while it is already visible, so it seems to jump.");
        }
        else if (e.Kind == AnimKind.Exit && !visible)
        {
            Warnings.Add($"Animation {e.Index}: {e.TargetText} exits while it is already hidden; nothing visible happens.");
        }
        else if (e.Kind is AnimKind.Emphasis or AnimKind.Motion && !visible)
        {
            Warnings.Add($"Animation {e.Index}: {e.TargetText} plays while hidden; nothing visible happens.");
        }
    }

    private static bool IsVisible(ShapeState state, AnimTarget target) =>
        state.Visible && (target.Paragraph == 0 || !state.HiddenParagraphs.Contains(target.Paragraph));

    private void Apply(AnimEvent e, ShapeState state, AnimTarget target)
    {
        // 播完复原（倒回）的效果没有净变化
        if (e.Rewind)
        {
            return;
        }

        switch (e.Kind)
        {
            case AnimKind.Enter when target.ChartStep >= 0:
                state.ChartShown = Math.Max(state.ChartShown, target.ChartStep + 1);
                state.Visible = true;
                break;
            case AnimKind.Enter when target.Paragraph > 0:
                state.HiddenParagraphs.Remove(target.Paragraph);
                break;
            case AnimKind.Enter:
                state.Visible = true;
                break;
            case AnimKind.Exit:
                Hide(state, target);
                break;
            case AnimKind.Motion when !e.AutoReverse:
                state.Dx += e.Dx;
                state.Dy += e.Dy;
                break;
            case AnimKind.Emphasis when !e.AutoReverse:
                state.ScaleX *= e.ScaleX;
                state.ScaleY *= e.ScaleY;
                state.Rotation += e.Rotation;
                break;
        }
    }

    private static void Hide(ShapeState state, AnimTarget target)
    {
        if (target.Paragraph > 0)
        {
            state.HiddenParagraphs.Add(target.Paragraph);
        }
        else
        {
            state.Visible = false;
        }
    }

    /// <summary>段落动画第一段自动播放、后面几段却要单击，通常不是本意。</summary>
    private void WarnParagraphTriggers()
    {
        foreach (var group in Events.Where(e => e.Target is { Paragraph: > 0 }).GroupBy(e => e.Target!.Value.ShapeId))
        {
            var list = group.ToList();
            var first = list[0];
            var shape = first.TargetText[..first.TargetText.IndexOf(" paragraph ", StringComparison.Ordinal)];

            // 带填充的形状按段落动画时，PowerPoint 先给形状本身（背景框）加一个进入效果
            var box = Events.FirstOrDefault(e => e.Kind == AnimKind.Enter && e.Index < first.Index &&
                e.Target is { Paragraph: 0, ChartStep: < 0 } t && t.ShapeId == group.Key);
            if (box != null && box.Step < first.Step)
            {
                Warnings.Add($"{shape}: {(box.Step == 0 ? "the automatic start" : $"click {box.Step}")} only brings in the empty shape; " +
                    $"paragraph {first.Target!.Value.Paragraph} waits for click {first.Step}.");
            }

            // 这一步由形状自己的效果开启（背景框与第一段同时出现也算），才是单击开始的
            var lead = box != null && box.Step == first.Step ? box : first;
            var waiting = list.Skip(1).Where(e => e.Step != first.Step).Select(e => e.Target!.Value.Paragraph).ToList();
            var firstIsAuto = lead.Step == 0 || Events.Any(x => x.Step == lead.Step && x.Index < lead.Index);
            if (firstIsAuto && waiting.Count > 0)
            {
                Warnings.Add($"{shape}: paragraph {first.Target!.Value.Paragraph} plays automatically but paragraphs {Ranges(waiting)} each wait for a click.");
            }
        }
    }

    private static string Ranges(IEnumerable<int> numbers)
    {
        var sorted = numbers.Order().ToList();
        var parts = new List<string>();
        for (var i = 0; i < sorted.Count;)
        {
            var j = i;
            while (j + 1 < sorted.Count && sorted[j + 1] == sorted[j] + 1)
            {
                j++;
            }

            parts.Add(i == j ? $"{sorted[i]}" : $"{sorted[i]}–{sorted[j]}");
            i = j + 1;
        }

        return string.Join(", ", parts);
    }
}
