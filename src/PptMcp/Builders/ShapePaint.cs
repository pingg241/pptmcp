namespace PptMcp.Builders;

/// <summary>形状的填充、填充透明度、轮廓线、阴影（海拔）与柔化边缘；为 null 的项保持不变。build_slide 等的元素和 update_shape 共用。</summary>
internal sealed record ShapePaint(
    string? Fill = null,
    float? Transparency = null,
    string? LineColor = null,
    float? LineWidth = null,
    string? LineDash = null,
    bool? Shadow = null,
    float? SoftEdge = null,
    int? Elevation = null)
{
    public const string LineDashDescription = "solid | dash | dot | dashDot | longDash";

    public const string TransparencyDescription = "Fill transparency 0 (opaque) – 1 (invisible)";

    public static ShapePaint Of(ElementSpec e) =>
        new(e.FillColor, e.Transparency, e.LineColor, e.LineWidth, e.LineDash, e.Shadow, e.SoftEdge, e.Elevation);

    public void ApplyTo(Shape shape)
    {
        if (Fill != null)
        {
            Fills.Apply(shape.Fill, Fill);
        }

        if (Transparency is { } alpha)
        {
            shape.Fill.Transparency = Math.Clamp(alpha, 0f, 1f);
        }

        if (LineColor != null)
        {
            if (Fills.IsNone(LineColor))
            {
                shape.Line.Visible = MsoTriState.msoFalse;
            }
            else
            {
                shape.Line.Visible = MsoTriState.msoTrue;
                ColorValue.Parse(LineColor).ApplyTo(shape.Line.ForeColor);
            }
        }

        if (LineWidth is { } weight)
        {
            shape.Line.Visible = MsoTriState.msoTrue;
            shape.Line.Weight = weight;
        }

        if (LineDash != null)
        {
            shape.Line.DashStyle = DashStyle(LineDash);
        }

        if (Elevation is { } level)
        {
            Builders.Elevation.Apply(shape.Shadow, level);
        }
        else if (Shadow is { } hasShadow)
        {
            // 只开 Visible 是模糊为 0 的硬阴影；shadow=true 按第 2 档（卡片）的柔和阴影处理
            Builders.Elevation.Apply(shape.Shadow, hasShadow ? 2 : 0);
        }

        if (SoftEdge is { } radius)
        {
            shape.SoftEdge.Radius = Math.Max(0f, radius);
        }
    }

    private static MsoLineDashStyle DashStyle(string name) => name.ToLowerInvariant() switch
    {
        "solid" => MsoLineDashStyle.msoLineSolid,
        "dash" => MsoLineDashStyle.msoLineDash,
        "dot" => MsoLineDashStyle.msoLineRoundDot,
        "dashdot" => MsoLineDashStyle.msoLineDashDot,
        "longdash" => MsoLineDashStyle.msoLineLongDash,
        _ => throw new McpException($"Invalid lineDash '{name}'. Use {LineDashDescription}."),
    };
}
