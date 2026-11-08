using System.Globalization;
using System.Reflection;
using System.Runtime.ExceptionServices;

namespace PptMcp.Com;

/// <summary>
/// 通过 IDispatch 后期绑定访问未引用 PIA 的对象（如图表数据所在的 Excel）。
/// 不用 C# dynamic：它对 Excel 的 Range[...] 这类带参数属性的赋值不可靠。
/// </summary>
internal static class Late
{
    // IDispatch 调用携带的 LCID。Excel 不接受不变区域（LCID 127），会报 TYPE_E_INVDATAREAD；en-US 在任何语言版本下都可用
    public static readonly CultureInfo DispatchCulture = CultureInfo.GetCultureInfo("en-US");

    public static object Get(object target, string name, params object?[] args) =>
        Invoke(target, name, BindingFlags.GetProperty, args) ?? throw new McpException($"{name} returned nothing.");

    public static void Set(object target, string name, object? value) =>
        Invoke(target, name, BindingFlags.SetProperty, [value]);

    public static object? Call(object target, string name, params object?[] args) =>
        Invoke(target, name, BindingFlags.InvokeMethod, args);

    private static object? Invoke(object target, string name, BindingFlags flags, object?[] args)
    {
        try
        {
            return ComScope.Track(target.GetType().InvokeMember(name, flags, null, target, args, DispatchCulture));
        }
        catch (TargetInvocationException ex) when (ex.InnerException != null)
        {
            ExceptionDispatchInfo.Capture(ex.InnerException).Throw();
            throw;
        }
    }
}
