using System.Runtime.InteropServices;

namespace PptMcp.Com;

/// <summary>
/// 延后释放的 COM 引用。图表数据工作簿关闭时数据已经交回 PowerPoint，但嵌入的 Excel 还要停留 2–3 秒才退出
/// （实测 2.2–2.8 秒，期间仍能应答调用）。历史上当场释放偶尔拖慢 4–15 秒，更像是撞上 Excel 退出的时机，
/// 所以保守地等它退出之后再释放：在 STA 线程上每次任务结束和空闲时检查到期的引用，不占用工具调用的时间。只在 STA 线程上使用。
/// </summary>
internal static class DeferredRelease
{
    private static readonly TimeSpan Delay = TimeSpan.FromSeconds(3.5);
    private static readonly List<(object Com, long DueTick)> Pending = [];

    /// <summary>刚关闭的数据工作簿：等嵌入的 Excel 退出之后再释放。</summary>
    public static void Add(object workbook) => Pending.Add((workbook, Environment.TickCount64 + (long)Delay.TotalMilliseconds));

    /// <summary>释放已到期的引用；<paramref name="all"/> 为 true 时全部释放（线程退出前）。</summary>
    public static void ReleaseDue(bool all = false)
    {
        var now = Environment.TickCount64;
        for (var i = Pending.Count - 1; i >= 0; i--)
        {
            if (!all && Pending[i].DueTick > now)
            {
                continue;
            }

            var com = Pending[i].Com;
            Pending.RemoveAt(i);
            try
            {
                Marshal.FinalReleaseComObject(com);
            }
            catch (Exception ex) when (ex is COMException or InvalidComObjectException)
            {
                // Excel 已经退出时引用本来就失效了
            }
        }
    }
}
