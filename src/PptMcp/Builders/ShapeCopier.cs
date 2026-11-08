using PptMcp.Com;
using PptMcp.Gvml;

namespace PptMcp.Builders;

/// <summary>
/// 跨页复制形状：把形状转换成 GVML 自己放上剪贴板再粘贴，PowerPoint 的 Copy 不发生，剪贴板历史里没有痕迹。
/// 转换不了的形状（视频音频、OLE 对象等）退回 PowerPoint 自己的复制粘贴。两种方式都会恢复用户原来的剪贴板。
/// </summary>
internal static class ShapeCopier
{
    public static Shape CopyTo(Presentation p, Slide source, Shape shape, Slide target)
    {
        byte[]? gvml = null;
        if (!Ppt.IsTrue(shape.Child))
        {
            using var copy = new DeckCopy(p);
            using var package = copy.Open();
            gvml = ShapeConverter.Convert(package, source.SlideIndex, shape.Id);
        }

        if (gvml == null)
        {
            var copied = ClipboardGate.CopyPaste(shape, target)[1];
            KeepNames(shape, copied);
            return copied;
        }

        // GVML 不带标签，另外搬
        var pasted = ClipboardGate.Paste(target, ClipboardGate.GvmlFormat, gvml)[1];
        for (var i = 1; i <= shape.Tags.Count; i++)
        {
            pasted.Tags.Add(shape.Tags.Name(i), shape.Tags.Value(i));
        }

        KeepNames(shape, pasted);
        return pasted;
    }

    /// <summary>粘贴时 PowerPoint 会把"Picture 4"这类默认样式的名称重新编号（甚至换成本地化名称），平滑切换却靠名称配对。</summary>
    private static void KeepNames(Shape original, Shape copy)
    {
        copy.Name = original.Name;
        if (original.Type == MsoShapeType.msoGroup && copy.Type == MsoShapeType.msoGroup && original.GroupItems.Count == copy.GroupItems.Count)
        {
            for (var i = 1; i <= original.GroupItems.Count; i++)
            {
                copy.GroupItems[i].Name = original.GroupItems[i].Name;
            }
        }
    }
}
