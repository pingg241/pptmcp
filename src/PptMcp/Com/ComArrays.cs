using System.Text.Json;

namespace PptMcp.Com;

/// <summary>
/// JSON 数组 → 对象模型要求的强类型安全数组。后期绑定默认传 VARIANT 数组，
/// 有些方法只认 Long 数组或二维 Single 数组，会报"expected 1D array of Integers, or Longs"一类的错误。
/// </summary>
internal static class ComArrays
{
    /// <summary>能对应强类型数组时返回它，否则返回 null，由调用方按一维对象数组传。</summary>
    public static Array? Typed(JsonElement element) => (Array?)ToPointArray(element) ?? ToIntArray(element);

    /// <summary>
    /// 等长数字数组组成的数组（如 [[0,0],[100,0],[50,80]]）转成二维 float 数组，
    /// 对应 Shapes.AddPolyline / AddCurve 的 SafeArrayOfPoints。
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

    /// <summary>全是整数的一维数组转成 int 数组：NamedSlideShows.Add 的 SlideID 列表只接受 Long 数组。</summary>
    private static int[]? ToIntArray(JsonElement element)
    {
        var items = element.EnumerateArray().ToList();
        if (items.Count == 0 || items.Any(e => e.ValueKind != JsonValueKind.Number || !e.TryGetInt32(out _)))
        {
            return null;
        }

        return items.Select(e => e.GetInt32()).ToArray();
    }
}
