namespace PptMcp.Builders;

/// <summary>
/// 用新粘贴的形状替换旧形状（例如换了数据重新粘贴的图表）：位置大小、名称（平滑切换靠它配对）、替代文字、标签、
/// 点击动作、层次顺序和动画都搬过去。形状 id 会变，PowerPoint 不允许指定 id。
/// 删除旧形状是最后一步：之前任何一步失败都只删掉新形状，旧形状和它的动画原样保留。
/// </summary>
internal static class ShapeReplacer
{
    /// <param name="prepare">先对新形状做的设置（例如图表选项），失败同样回滚。</param>
    public static Shape Replace(Slide slide, Shape old, Shape created, Action<Shape>? prepare = null)
    {
        try
        {
            prepare?.Invoke(created);
            created.LockAspectRatio = MsoTriState.msoFalse;
            created.Left = old.Left;
            created.Top = old.Top;
            created.Width = old.Width;
            created.Height = old.Height;
            created.LockAspectRatio = old.LockAspectRatio;
            created.AlternativeText = old.AlternativeText;
            Ppt.Try(() => created.Title = old.Title);
            for (var i = 1; i <= old.Tags.Count; i++)
            {
                created.Tags.Add(old.Tags.Name(i), old.Tags.Value(i));
            }

            CopyActions(old, created);

            // 粘贴的形状在最上层，往下移到旧形状的正上方；旧形状删除后它就在原来的层次
            while (created.ZOrderPosition > old.ZOrderPosition + 1)
            {
                created.ZOrder(MsoZOrderCmd.msoSendBackward);
            }

            CopyAnimations(slide.TimeLine.MainSequence, old, created);
            created.Name = old.Name;
        }
        catch
        {
            Ppt.Try(() =>
            {
                created.Delete();
                return true;
            });
            throw;
        }

        old.Delete();
        return created;
    }

    /// <summary>
    /// 动画刷复制旧形状的全部动画（含图表的逐步方式）到序列末尾，再把第 n 个新效果挪到第 n 个旧效果前面。
    /// 旧效果还在，用它们当前的位置定位；删掉旧形状时旧效果随之消失，新效果正好留在原处。
    /// 图表换了系列数或类别数后逐步动画的步数会变：多出来的新效果接在最后一个对应的新效果后面，少了的旧效果随旧形状删除。
    /// </summary>
    private static void CopyAnimations(Sequence sequence, Shape old, Shape created)
    {
        var previous = Effects(sequence, old.Id);
        if (previous.Count == 0)
        {
            return;
        }

        old.PickupAnimation();
        created.ApplyAnimation();
        var added = Effects(sequence, created.Id);
        for (var i = 0; i < added.Count; i++)
        {
            added[i].MoveTo(previous[Math.Min(i, previous.Count - 1)].Index);
        }
    }

    private static List<Effect> Effects(Sequence sequence, int shapeId)
    {
        var effects = new List<Effect>();
        for (var i = 1; i <= sequence.Count; i++)
        {
            var effect = sequence[i];
            if (Ppt.Try(() => effect.Shape.Id) == shapeId)
            {
                effects.Add(effect);
            }
        }

        return effects;
    }

    private static void CopyActions(Shape old, Shape created)
    {
        foreach (var when in new[] { PpMouseActivation.ppMouseClick, PpMouseActivation.ppMouseOver })
        {
            var from = old.ActionSettings[when];
            if (from.Action == PpActionType.ppActionNone)
            {
                continue;
            }

            var to = created.ActionSettings[when];
            to.Action = from.Action;
            if (from.Action == PpActionType.ppActionHyperlink)
            {
                to.Hyperlink.Address = from.Hyperlink.Address;
                to.Hyperlink.SubAddress = from.Hyperlink.SubAddress;
            }
        }
    }
}
