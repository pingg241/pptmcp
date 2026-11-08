using System.Runtime.InteropServices;

namespace PptMcp.Com;

/// <summary>
/// 收集一段操作中经 <see cref="Late"/> 拿到的 COM 对象，结束时立即按相反顺序释放。
/// 指向图表数据 Excel 的引用必须在关闭工作簿、Excel 退出之前释放：留给 GC 的话，
/// 释放时 Excel 已经退出，每个引用都要等 RPC 超时（实测单次调用多出十几秒），还会让正在退出的 Excel 崩溃。
/// </summary>
internal sealed class ComScope : IDisposable
{
    [ThreadStatic]
    private static ComScope? s_current;

    private readonly ComScope? _parent;
    private readonly List<object> _objects = [];

    public ComScope()
    {
        _parent = s_current;
        s_current = this;
    }

    public static T Track<T>(T value)
    {
        if (value is not null && s_current != null && Marshal.IsComObject(value))
        {
            s_current._objects.Add(value);
        }

        return value;
    }

    public void Dispose()
    {
        s_current = _parent;
        for (var i = _objects.Count - 1; i >= 0; i--)
        {
            Marshal.FinalReleaseComObject(_objects[i]);
        }

        _objects.Clear();
    }
}
