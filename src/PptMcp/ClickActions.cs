namespace PptMcp;

/// <summary>放映时单击形状的动作：网址、"slide:N"、next/previous/first/last/end，或 none。</summary>
internal static class ClickActions
{
    public static void Set(Shape shape, Presentation presentation, string value)
    {
        var action = shape.ActionSettings[PpMouseActivation.ppMouseClick];
        var key = value.Trim().ToLowerInvariant();
        switch (key)
        {
            case "none":
                action.Action = PpActionType.ppActionNone;
                return;
            case "next":
                action.Action = PpActionType.ppActionNextSlide;
                return;
            case "previous":
                action.Action = PpActionType.ppActionPreviousSlide;
                return;
            case "first":
                action.Action = PpActionType.ppActionFirstSlide;
                return;
            case "last":
                action.Action = PpActionType.ppActionLastSlide;
                return;
            case "end":
                action.Action = PpActionType.ppActionEndShow;
                return;
        }

        action.Action = PpActionType.ppActionHyperlink;
        if (key.StartsWith("slide:") && int.TryParse(key[6..], out var index))
        {
            var target = Ppt.GetSlide(presentation, index);
            action.Hyperlink.Address = "";
            action.Hyperlink.SubAddress = $"{target.SlideID},{target.SlideIndex},{Ppt.GetTitle(target)}";
        }
        else
        {
            action.Hyperlink.Address = value.Trim();
        }
    }

    /// <summary>按同样的写法描述单击动作；没有动作时为 null。</summary>
    public static string? Describe(Shape shape) => Ppt.Try(() =>
    {
        var action = shape.ActionSettings[PpMouseActivation.ppMouseClick];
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
