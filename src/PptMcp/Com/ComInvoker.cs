using System.Globalization;
using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using System.Text.Json;

namespace PptMcp.Com;

/// <summary>
/// 按路径后期绑定访问 PowerPoint 对象模型，作为专用工具之外的兜底通道。
/// 路径形如 Slides(2).Shapes("Title 1").TextFrame2.TextRange.Font.Size，括号内参数为 JSON 字面量；
/// 以 Application 开头时从应用对象出发，否则从当前演示文稿出发。
/// </summary>
internal sealed partial class ComInvoker(Application app, Func<Presentation> presentation)
{
    private const int DispEBadParamCount = unchecked((int)0x8002000E);
    private const int DispEMemberNotFound = unchecked((int)0x80020003);
    private const int DispEUnknownName = unchecked((int)0x80020006);
    private const int MaxArrayItems = 200;

    private const BindingFlags GetOrCall = BindingFlags.GetProperty | BindingFlags.InvokeMethod;

    // 能执行宏/代码、打开外部程序或直接退出 PowerPoint 的成员，默认禁止
    private static readonly HashSet<string> Blocked = new(StringComparer.OrdinalIgnoreCase)
    {
        "Run", "VBE", "VBProject", "Quit", "Follow", "FollowHyperlink", "COMAddIns", "AddIns",
    };

    // 给 AnimationSettings 的属性赋值会把整页动画改写成旧格式，强调、路径、退出效果全部丢失（已实测）；
    // 只有 LoopUntilStopped 实测不会
    private static readonly HashSet<string> SafeAnimationSettings = new(StringComparer.OrdinalIgnoreCase) { "LoopUntilStopped" };

    public static bool AllowUnsafe => Environment.GetEnvironmentVariable("PPTMCP_ALLOW_UNSAFE_COM") == "1";

    /// <summary>求值路径；路径中出现的方法会被调用（如 Slides(1).Duplicate()）。</summary>
    public object? Get(string path) => Describe(Evaluate(path));

    public object? Set(string path, JsonElement value)
    {
        var (root, segments) = Parse(path);
        if (segments.Count == 0)
        {
            throw new McpException("set needs a property path, e.g. Slides(1).Shapes(2).Left.");
        }

        var target = Walk(root, segments.Take(segments.Count - 1))
            ?? throw new McpException($"The object holding '{segments[^1].Name}' is null.");
        var last = segments[^1];
        CheckAllowed(last.Name);
        if (segments.Any(s => s.Name.Equals("AnimationSettings", StringComparison.OrdinalIgnoreCase)) &&
            !SafeAnimationSettings.Contains(last.Name) && !AllowUnsafe)
        {
            throw new McpException(
                "Setting AnimationSettings properties rewrites every animation on the slide into the legacy format; " +
                "emphasis, motion-path and exit effects are deleted. Use add_animation, or edit the effects under " +
                "Slides(n).TimeLine.MainSequence instead.");
        }

        var converted = Convert(value);
        object?[] args = [.. last.Args.Select(Convert), converted];

        try
        {
            Invoke(target, last.Name, BindingFlags.SetProperty, args);
        }
        catch (COMException) when (converted != null && Marshal.IsComObject(converted))
        {
            // 对象类型的属性（如 CustomLayout）需要按引用赋值
            Invoke(target, last.Name, BindingFlags.PutRefDispProperty, args);
        }

        // 只读回刚设置的属性：重走整条路径会把路径里的方法（如 Shapes.AddShape(...)、PictureEffects.Insert(...)）再调用一次
        return Describe(Ppt.Try(() => GetMember(target, last)));
    }

    public object Members(string path)
    {
        var target = Evaluate(path) ?? throw new McpException($"'{path}' is null.");
        if (!Marshal.IsComObject(target))
        {
            throw new McpException($"'{path}' is a plain value ({Describe(target)}), not an object.");
        }

        var members = ComTypeInfo.Members(target);
        var type = ComTypeInfo.TypeName(target);
        var properties = members.Where(m => m.CanGet || m.CanSet).Select(m => new
        {
            name = m.Name,
            settable = m.CanSet ? true : (bool?)null,
            parameters = m.GetParams > 0 ? m.GetParams : (int?)null,
            // 系列的公式要先加载数据工作簿才能安全读取，列成员时不读，需要时单独 get
            value = m.CanGet && m.GetParams == 0 && !IsSeriesFormula(type, m.Name) ? TryValue(target, m.Name) : null,
        });
        var methods = members.Where(m => m.IsMethod).Select(m => new { name = m.Name, parameters = m.MethodParams });
        return new { type, properties, methods };
    }

    /// <summary>列成员时读取属性值；对当前对象不适用的属性（如饼图系列的误差线）会报各种错误，一律跳过。</summary>
    private static object? TryValue(object target, string name)
    {
        try
        {
            return Summarize(Invoke(target, name, BindingFlags.GetProperty, []));
        }
        catch (Exception ex) when (ex is COMException or ArgumentException or NotImplementedException or InvalidCastException or
            McpException or TargetParameterCountException or MissingMethodException)
        {
            return null;
        }
    }

    private object? Evaluate(string path)
    {
        var (root, segments) = Parse(path);
        return Walk(root, segments);
    }

    private (object Root, List<PathSegment> Segments) Parse(string path)
    {
        var segments = PathSegment.Parse(path);
        if (segments.Count > 0 && segments[0].Name.Equals("Application", StringComparison.OrdinalIgnoreCase) && segments[0].Args.Length == 0)
        {
            return (app, segments.Skip(1).ToList());
        }

        return (presentation(), segments);
    }

    private object? Walk(object root, IEnumerable<PathSegment> segments)
    {
        object? current = root;
        var walked = new List<string>();
        foreach (var segment in segments)
        {
            if (current == null)
            {
                throw new McpException($"'{string.Join('.', walked)}' is null, cannot read '{segment.Name}'.");
            }

            current = GetMember(current, segment);
            walked.Add(segment.Name);
        }

        return current;
    }

    private object? GetMember(object target, PathSegment segment)
    {
        CheckAllowed(segment.Name);
        var args = segment.Args.Select(Convert).ToArray();
        if (IsSeriesFormula(ComTypeInfo.TypeName(target), segment.Name))
        {
            return ReadSeriesFormula(target, segment.Name, args);
        }

        try
        {
            return Invoke(target, segment.Name, GetOrCall, args);
        }
        catch (Exception ex) when (args.Length > 0 && IsArgumentMismatch(ex))
        {
            // VBA 风格的 Slides(2)：先取集合，再用参数调用其默认成员 Item
            var collection = Invoke(target, segment.Name, GetOrCall, [])
                ?? throw new McpException($"'{segment.Name}' is null.");
            return Invoke(collection, "Item", GetOrCall, args);
        }
    }

    private static object? Invoke(object target, string name, BindingFlags flags, object?[] args)
    {
        try
        {
            return InvokeRaw(target, name, flags, args);
        }
        catch (COMException ex) when (ex.HResult is DispEUnknownName or DispEMemberNotFound && args.Length == 0)
        {
            throw new McpException($"'{name}' is not a member of {ComTypeInfo.TypeName(target)}. Use action=members to list its members.");
        }
    }

    // InvokeMember 会把 COM 错误包进 TargetInvocationException，解包后再抛
    private static object? InvokeRaw(object target, string name, BindingFlags flags, object?[] args)
    {
        try
        {
            return target.GetType().InvokeMember(name, flags, null, target, args, Late.DispatchCulture);
        }
        catch (TargetInvocationException ex) when (ex.InnerException != null)
        {
            ExceptionDispatchInfo.Capture(ex.InnerException).Throw();
            throw;
        }
    }

    private static bool IsArgumentMismatch(Exception ex) =>
        ex is TargetParameterCountException or MissingMethodException ||
        ex is COMException { HResult: DispEBadParamCount or DispEMemberNotFound or DispEUnknownName };

    private static void CheckAllowed(string name)
    {
        if (Blocked.Contains(name) && !AllowUnsafe)
        {
            throw new McpException(
                $"'{name}' is blocked because it can run macros/external programs or quit PowerPoint. " +
                "Set environment variable PPTMCP_ALLOW_UNSAFE_COM=1 for the server to allow it.");
        }
    }

    /// <summary>JSON 参数 → COM 参数。null 表示跳过该可选参数；以 "=" 开头的字符串是指向对象的路径（"==" 转义为字面 "="）。</summary>
    private object? Convert(JsonElement element) => element.ValueKind switch
    {
        JsonValueKind.String => element.GetString() is var s && s!.StartsWith("==", StringComparison.Ordinal) ? s[1..]
            : s.StartsWith('=') ? Evaluate(s[1..])
            : s,
        JsonValueKind.Number => element.TryGetInt32(out var i) ? i : element.GetDouble(),
        JsonValueKind.True => true,
        JsonValueKind.False => false,
        JsonValueKind.Null => Missing.Value,
        JsonValueKind.Array => ToPointArray(element) ?? (object)element.EnumerateArray().Select(Convert).ToArray(),
        _ => throw new McpException($"Unsupported argument {element.GetRawText()}; use numbers, strings, booleans, null or arrays."),
    };

    /// <summary>
    /// 等长数字数组组成的数组（如 [[0,0],[100,0],[50,80]]）转成二维 float 数组，
    /// 对应 Shapes.AddPolyline / AddCurve 的 SafeArrayOfPoints；其余数组仍按一维对象数组传。
    /// </summary>
    private static float[,]? ToPointArray(JsonElement element)
    {
        var rows = element.EnumerateArray().ToList();
        if (rows.Count == 0 || rows.Any(r => r.ValueKind != JsonValueKind.Array))
        {
            return null;
        }

        var width = rows[0].GetArrayLength();
        if (width == 0 || rows.Any(r => r.GetArrayLength() != width || r.EnumerateArray().Any(c => c.ValueKind != JsonValueKind.Number)))
        {
            return null;
        }

        var points = new float[rows.Count, width];
        for (var i = 0; i < rows.Count; i++)
        {
            var j = 0;
            foreach (var cell in rows[i].EnumerateArray())
            {
                points[i, j++] = cell.GetSingle();
            }
        }

        return points;
    }

    private static object? Describe(object? value) => value switch
    {
        null => null,
        Missing => null,
        string or bool or int or short or long or float or double or decimal or byte => value,
        Enum e => System.Convert.ToInt64(e, CultureInfo.InvariantCulture),
        DateTime d => d.ToString("o", CultureInfo.InvariantCulture),
        Array array => array.Cast<object?>().Take(MaxArrayItems).Select(Describe).ToList(),
        _ when Marshal.IsComObject(value) => DescribeObject(value),
        _ => value.ToString(),
    };

    /// <summary>COM 对象只给类型名和几个常用的标识属性，避免把整棵对象树倒出来。</summary>
    private static Dictionary<string, object?> DescribeObject(object obj)
    {
        var result = new Dictionary<string, object?> { ["$type"] = ComTypeInfo.TypeName(obj) };
        var names = Ppt.Try(() => ComTypeInfo.Members(obj).Where(m => m.CanGet && m.GetParams == 0).Select(m => m.Name).ToHashSet()) ?? [];
        foreach (var name in new[] { "Name", "Id", "SlideIndex", "Index", "Count", "Text" })
        {
            if (names.Contains(name) && Ppt.Try(() => Invoke(obj, name, BindingFlags.GetProperty, [])) is { } v && v is string or int or float or double or bool)
            {
                result[char.ToLowerInvariant(name[0]) + name[1..]] = v is string text ? Ppt.Truncate(text, 200) : v;
            }
        }

        return result;
    }

    private static object? Summarize(object? value) =>
        value != null && Marshal.IsComObject(value) ? $"({ComTypeInfo.TypeName(value)})" : Describe(value);
}
