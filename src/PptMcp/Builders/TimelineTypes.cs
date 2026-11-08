namespace PptMcp.Builders;

internal enum AnimKind
{
    Enter,
    Exit,
    Emphasis,
    Motion,
    Media,
}

/// <summary>动画作用的元素：整个形状、其中一段文字（Paragraph &gt; 0），或图表逐步动画的一步（ChartStep ≥ 0）。</summary>
internal readonly record struct AnimTarget(int ShapeId, int Paragraph, int ChartStep);

/// <summary>主序列里的一个效果在时间线上的位置和作用。时间以秒计，相对所在步的开始（单击或进入页面）。</summary>
internal sealed class AnimEvent
{
    public int Index { get; init; }
    public int Step { get; init; }
    public int Beat { get; init; }
    public float Start { get; init; }
    public float End { get; init; }
    public AnimKind Kind { get; init; }
    public AnimTarget? Target { get; init; }
    public string TargetText { get; init; } = "";
    public string Action { get; init; } = "";
    public bool Rewind { get; init; }
    public bool AutoReverse { get; init; }
    public string? After { get; init; }
    public float Dx { get; init; }
    public float Dy { get; init; }
    public float ScaleX { get; init; } = 1;
    public float ScaleY { get; init; } = 1;
    public float Rotation { get; init; }
}

/// <summary>某一时刻一个形状的状态（相对静态版面）。</summary>
internal sealed class ShapeState
{
    public bool Visible { get; set; } = true;
    public HashSet<int> HiddenParagraphs { get; private init; } = [];

    /// <summary>图表逐步动画已出现的步数；-1 表示不是逐步动画的图表。</summary>
    public int ChartShown { get; set; } = -1;

    public float Dx { get; set; }
    public float Dy { get; set; }
    public float ScaleX { get; set; } = 1;
    public float ScaleY { get; set; } = 1;
    public float Rotation { get; set; }

    public bool Moved => MathF.Abs(Dx) > 0.5f || MathF.Abs(Dy) > 0.5f || MathF.Abs(ScaleX - 1) > 0.001f ||
        MathF.Abs(ScaleY - 1) > 0.001f || MathF.Abs(Rotation) > 0.1f;

    public ShapeState Clone() => new()
    {
        Visible = Visible, HiddenParagraphs = [.. HiddenParagraphs], ChartShown = ChartShown,
        Dx = Dx, Dy = Dy, ScaleX = ScaleX, ScaleY = ScaleY, Rotation = Rotation,
    };
}

/// <summary>关键帧：某个节拍结束时页面上所有带动画形状的状态。</summary>
internal sealed record AnimFrame(string Label, int Step, float Time, bool StepEnd, IReadOnlyDictionary<int, ShapeState> States);

/// <summary>图表逐步动画：构建方式（未知时为 null）、是否先出背景、共几步。</summary>
internal sealed record ChartSteps(string? Mode, bool Background, int Count);
