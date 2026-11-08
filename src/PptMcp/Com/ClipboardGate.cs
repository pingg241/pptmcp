using System.Runtime.InteropServices;

namespace PptMcp.Com;

/// <summary>
/// 把我们合成的剪贴板数据粘进幻灯片。往正在编辑的页面里放一个由 XML 描述的形状，PowerPoint 只开放了粘贴这一条路，
/// 所以借用剪贴板：先备份用户剪贴板上的全部内容，放上我们的数据，粘贴后原样恢复。
/// 写入和恢复的内容都不进 Win+V 剪贴板历史（已人工确认）。粘贴期间用户若又复制了别的东西，保留用户的新内容，不用旧备份覆盖。
/// 剪贴板只由我们写；PowerPoint 的 Copy 是异步写剪贴板的，而且会进历史，只在合成不了时才用。
/// </summary>
internal static class ClipboardGate
{
    public const string GvmlFormat = "Art::GVML ClipFormat";

    private const int PasteAttempts = 3;

    /// <summary>
    /// 把一份数据放上剪贴板粘到幻灯片上，结束后恢复用户的剪贴板。
    /// PowerPoint 偶尔报"剪贴板为空"（刚写上的数据它还没认出来，或者别的程序恰好动了剪贴板），这时恢复、稍等，再重新放上去粘一次。
    /// </summary>
    public static ShapeRange Paste(Slide slide, string format, byte[] data)
    {
        for (var attempt = 1; ; attempt++)
        {
            var (backup, ours) = Put(format, data);
            try
            {
                return slide.Shapes.Paste();
            }
            catch (COMException) when (attempt < PasteAttempts)
            {
                Thread.Sleep(200 * attempt);
            }
            finally
            {
                Restore(backup, ours);
            }
        }
    }

    /// <summary>PowerPoint 自己复制粘贴（合成不了的形状）。用户的剪贴板同样会恢复，但这次复制会进剪贴板历史。</summary>
    public static ShapeRange CopyPaste(Shape shape, Slide target)
    {
        ClipboardContents backup;
        using (ClipboardSession.Open())
        {
            backup = ClipboardContents.Read();
        }

        uint? ours = null;
        try
        {
            shape.Copy();
            var pasted = target.Shapes.Paste();

            // PowerPoint 的 Copy 是异步写剪贴板的，粘贴完成后剪贴板上才确定是它的内容
            ours = ClipboardSession.SequenceNumber;
            return pasted;
        }
        finally
        {
            Restore(backup, ours);
        }
    }

    /// <summary>备份用户的剪贴板并写入我们的数据，在同一次打开里完成，中间不留空档。返回备份和写入后的剪贴板序号。</summary>
    private static (ClipboardContents Backup, uint Ours) Put(string format, byte[] data)
    {
        using (ClipboardSession.Open())
        {
            var backup = ClipboardContents.Read();
            try
            {
                ClipboardContents.Of(format, data).Write();
            }
            catch (McpException)
            {
                // 剪贴板已经清空了：先把用户的内容放回去再报错
                try
                {
                    backup.Write();
                }
                catch (McpException)
                {
                }

                throw;
            }

            return (backup, ClipboardSession.SequenceNumber);
        }
    }

    /// <summary>
    /// 恢复备份。剪贴板的序号变了说明这期间别的程序放了新内容（用户又复制了东西），那是更新的内容，保留它不恢复。
    /// <paramref name="ours"/> 为 null 时无条件恢复。粘贴已经完成，这里失败不抛出，在工具结果里注明。
    /// </summary>
    private static void Restore(ClipboardContents backup, uint? ours)
    {
        try
        {
            using (ClipboardSession.Open())
            {
                if (ours is { } sequence && ClipboardSession.SequenceNumber != sequence)
                {
                    return;
                }

                backup.Write();
            }
        }
        catch (McpException ex)
        {
            CallNotes.Add($"The paste went through, but the user's clipboard could not be restored ({ex.Message}); it now holds the pasted data.");
        }
    }
}
