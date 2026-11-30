using System.Globalization;

namespace PptMcp;

/// <summary>放映时单击或悬停形状的动作。尚不存在的目标页用标签保存，目标页出现后再绑定。</summary>
internal static class ClickActions
{
    public const string Description =
        "What the shape does in a slide show: a URL, 'slide:N', next, previous, first, last, lastViewed (or back), end, or none.";

    // 持久化最早待解析的目标页；普通加页只读这个标签，不遍历形状，也不跨调用保留 COM 引用。
    private const string PendingTarget = "PPTMCP_PENDING_LINK_TARGET";

    public static void Set(Shape shape, Presentation presentation, string value, PpMouseActivation activation = PpMouseActivation.ppMouseClick)
    {
        var key = value.Trim().ToLowerInvariant();
        int? targetIndex = null;
        if (key.StartsWith("slide:"))
        {
            if (!int.TryParse(key[6..].Trim(), out var index) || index < 1)
            {
                throw new McpException($"Invalid slide link '{value}'. Use slide:N with N >= 1.");
            }

            targetIndex = index;
        }

        var tags = shape.Tags;
        var tagName = TagName(activation);
        if (!string.IsNullOrEmpty(tags[tagName]))
        {
            tags.Delete(tagName);
        }

        var action = shape.ActionSettings[activation];
        if (action.Action == PpActionType.ppActionHyperlink)
        {
            action.Hyperlink.Address = "";
            action.Hyperlink.SubAddress = "";
        }

        if (targetIndex is { } target)
        {
            if (target <= presentation.Slides.Count)
            {
                Bind(action, presentation.Slides[target]);
            }
            else
            {
                action.Action = PpActionType.ppActionNone;
                tags.Add(tagName, target.ToString(CultureInfo.InvariantCulture));
                var pending = presentation.Tags;
                var earliest = ReadTarget(pending[PendingTarget]);
                if (earliest == null || target < earliest)
                {
                    pending.Add(PendingTarget, target.ToString(CultureInfo.InvariantCulture));
                }
            }

            return;
        }

        var actionType = key switch
        {
            "none" => PpActionType.ppActionNone,
            "next" => PpActionType.ppActionNextSlide,
            "previous" => PpActionType.ppActionPreviousSlide,
            "first" => PpActionType.ppActionFirstSlide,
            "last" => PpActionType.ppActionLastSlide,
            "lastviewed" or "previousviewed" or "back" => PpActionType.ppActionLastSlideViewed,
            "end" => PpActionType.ppActionEndShow,
            _ => PpActionType.ppActionHyperlink,
        };
        action.Action = actionType;
        if (actionType == PpActionType.ppActionHyperlink)
        {
            action.Hyperlink.Address = value.Trim();
        }
    }

    public static void ResolvePending(Presentation presentation, bool force = false)
    {
        var tags = presentation.Tags;
        var earliest = ReadTarget(tags[PendingTarget]);
        var slides = presentation.Slides;
        var count = slides.Count;
        if (!force && (earliest == null || earliest > count))
        {
            return;
        }

        int? next = null;
        for (var s = 1; s <= count; s++)
        {
            foreach (var shape in Shapes(slides[s].Shapes))
            {
                foreach (var activation in new[] { PpMouseActivation.ppMouseClick, PpMouseActivation.ppMouseOver })
                {
                    var shapeTags = shape.Tags;
                    var name = TagName(activation);
                    if (ReadTarget(shapeTags[name]) is not { } target)
                    {
                        continue;
                    }

                    if (target <= count)
                    {
                        Bind(shape.ActionSettings[activation], slides[target]);
                        shapeTags.Delete(name);
                    }
                    else
                    {
                        next = next == null ? target : Math.Min(next.Value, target);
                    }
                }
            }
        }

        if (next is { } remaining)
        {
            tags.Add(PendingTarget, remaining.ToString(CultureInfo.InvariantCulture));
        }
        else if (!string.IsNullOrEmpty(tags[PendingTarget]))
        {
            tags.Delete(PendingTarget);
        }
    }

    private static IEnumerable<Shape> Shapes(Shapes shapes)
    {
        var count = shapes.Count;
        for (var i = 1; i <= count; i++)
        {
            foreach (var shape in Descendants(shapes[i]))
            {
                yield return shape;
            }
        }
    }

    private static IEnumerable<Shape> Descendants(Shape shape)
    {
        yield return shape;
        if (shape.Type == MsoShapeType.msoGroup)
        {
            var children = shape.GroupItems;
            var count = children.Count;
            for (var i = 1; i <= count; i++)
            {
                foreach (var child in Descendants(children[i]))
                {
                    yield return child;
                }
            }
        }
    }

    private static void Bind(ActionSetting action, Slide target)
    {
        action.Action = PpActionType.ppActionHyperlink;
        action.Hyperlink.Address = "";
        action.Hyperlink.SubAddress = $"{target.SlideID},{target.SlideIndex},{Ppt.GetTitle(target)}";
    }

    private static int? ReadTarget(string value) => int.TryParse(value, out var target) && target >= 1 ? target : null;

    private static string TagName(PpMouseActivation activation) =>
        activation == PpMouseActivation.ppMouseOver ? "PPTMCP_DEFERRED_HOVER_LINK" : "PPTMCP_DEFERRED_CLICK_LINK";

    /// <summary>按同样的写法描述单击或悬停动作；没有动作时为 null。</summary>
    public static string? Describe(Shape shape, PpMouseActivation activation = PpMouseActivation.ppMouseClick) => Ppt.Try(() =>
    {
        var deferred = Ppt.Try(() => shape.Tags[TagName(activation)]);
        if (!string.IsNullOrEmpty(deferred))
        {
            return $"slide:{deferred}";
        }

        var action = shape.ActionSettings[activation];
        switch (action.Action)
        {
            case PpActionType.ppActionNone:
                return null;
            case PpActionType.ppActionHyperlink:
                var link = action.Hyperlink;
                if (!string.IsNullOrEmpty(link.Address))
                {
                    return link.Address;
                }

                // SubAddress 形如 "slideId,slideIndex,title"；序号可能已过期，按 id 重新定位
                var id = link.SubAddress.Split(',')[0];
                var slide = int.TryParse(id, out var slideId)
                    ? Ppt.Try(() => ((Presentation)((Slide)shape.Parent).Parent).Slides.FindBySlideID(slideId).SlideIndex)
                    : 0;
                return slide > 0 ? $"slide:{slide}" : link.SubAddress;
            default:
                return Ppt.TrimPrefix(action.Action.ToString(), "ppAction");
        }
    });
}
