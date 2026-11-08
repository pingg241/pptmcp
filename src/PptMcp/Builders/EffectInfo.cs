using System.Globalization;
using System.Text.RegularExpressions;

namespace PptMcp.Builders;

/// <summary>主序列或触发器序列里的一个效果：作用对象、类别、时间设置和运动变化，以及给模型看的一句话说明。</summary>
internal sealed partial class EffectInfo
{
    public int Index { get; private init; }
    public Shape? Shape { get; private init; }
    public int? ShapeId { get; private init; }
    public AnimKind Kind { get; private init; }
    public string Effect { get; private init; } = "";
    public string? Direction { get; private init; }
    public int Paragraph { get; private init; }
    public int ChartStep { get; set; } = -1;
    public MsoAnimTriggerType Trigger { get; private init; }
    public float Delay { get; private init; }
    public float Duration { get; private init; }
    public float Repeat { get; private init; } = 1;
    public bool RepeatUntilNext { get; private init; }
    public bool AutoReverse { get; private init; }
    public bool Rewind { get; private init; }
    public string? After { get; private init; }
    public float Dx { get; private init; }
    public float Dy { get; private init; }
    public float ScaleX { get; private init; } = 1;
    public float ScaleY { get; private init; } = 1;
    public float Rotation { get; private init; }

    /// <summary>一次播放的总时长：时长 × 重复次数，自动翻转再加倍；不含延迟。</summary>
    public float Length => Duration * (RepeatUntilNext ? 1 : Repeat) * (AutoReverse ? 2 : 1);

    public static EffectInfo Read(Effect effect, int index, float slideWidth, float slideHeight)
    {
        var shape = Ppt.Try(() => effect.Shape);
        var type = effect.EffectType;
        var timing = effect.Timing;
        var repeat = Ppt.Try(() => timing.RepeatCount);

        // 效果类别从行为判断：进入效果会把可见性设为显示，路径动画有运动行为，其余是强调
        bool setsVisible = false, hasMotion = false;
        float dx = 0, dy = 0, sx = 1, sy = 1, rotation = 0;
        var behaviors = effect.Behaviors;
        for (var b = 1; b <= behaviors.Count; b++)
        {
            var behavior = behaviors[b];
            switch (behavior.Type)
            {
                case MsoAnimType.msoAnimTypeSet when behavior.SetEffect.Property == MsoAnimProperty.msoAnimVisibility:
                    setsVisible |= Convert.ToString(behavior.SetEffect.To, CultureInfo.InvariantCulture) is "1" or "visible";
                    break;
                case MsoAnimType.msoAnimTypeMotion:
                    hasMotion = true;
                    var (x, y) = PathEnd(Ppt.Try(() => behavior.MotionEffect.Path) ?? "");
                    dx += x * slideWidth;
                    dy += y * slideHeight;
                    break;
                case MsoAnimType.msoAnimTypeScale:
                    var scale = behavior.ScaleEffect;
                    sx *= Factor(scale.ByX, scale.ToX);
                    sy *= Factor(scale.ByY, scale.ToY);
                    break;
                case MsoAnimType.msoAnimTypeRotation:
                    rotation += behavior.RotationEffect.By;
                    break;
            }
        }

        var kind = type is MsoAnimEffect.msoAnimEffectMediaPlay or MsoAnimEffect.msoAnimEffectMediaPause or MsoAnimEffect.msoAnimEffectMediaStop
            ? AnimKind.Media
            : Ppt.IsTrue(effect.Exit) ? AnimKind.Exit
            : setsVisible ? AnimKind.Enter
            : hasMotion ? AnimKind.Motion
            : AnimKind.Emphasis;

        return new EffectInfo
        {
            Index = index,
            Shape = shape,
            ShapeId = shape == null ? null : Ppt.Try(() => (int?)shape.Id),
            Kind = kind,
            Effect = Enum.IsDefined(type) ? Ppt.TrimPrefix(type.ToString(), "msoAnimEffect") : $"effect {(int)type}",
            Direction = Ppt.Try(() => effect.EffectParameters.Direction) is var d && d != MsoAnimDirection.msoAnimDirectionNone && Enum.IsDefined(d)
                ? Ppt.TrimPrefix(d.ToString(), "msoAnimDirection").ToLowerInvariant()
                : null,
            // 非文本对象读取 Paragraph 会报错
            Paragraph = Ppt.Try(() => (int?)effect.Paragraph) ?? 0,
            Trigger = timing.TriggerType,
            Delay = MathF.Max(0, timing.TriggerDelayTime),
            Duration = MathF.Max(0, timing.Duration),
            Repeat = repeat is >= 1 and <= 1000 ? repeat : 1,
            RepeatUntilNext = repeat is < 0 or > 1000,
            AutoReverse = Ppt.IsTrue(Ppt.Try(() => timing.AutoReverse)),
            Rewind = Ppt.IsTrue(Ppt.Try(() => timing.RewindAtEnd)),
            After = Ppt.Try(() => effect.EffectInformation.AfterEffect) switch
            {
                MsoAnimAfterEffect.msoAnimAfterEffectHide => "hide",
                MsoAnimAfterEffect.msoAnimAfterEffectHideOnNextClick => "hideOnNextClick",
                MsoAnimAfterEffect.msoAnimAfterEffectDim => "dim",
                _ => null,
            },
            Dx = dx,
            Dy = dy,
            ScaleX = sx,
            ScaleY = sy,
            Rotation = rotation,
        };
    }

    private static float Factor(float by, float to) => by != 0 ? by / 100f : to != 0 ? to / 100f : 1f;

    public string Describe()
    {
        var verb = Kind switch
        {
            AnimKind.Enter => "enters",
            AnimKind.Exit => "exits",
            AnimKind.Motion => "moves along a path",
            AnimKind.Media => "media",
            _ => "emphasis",
        };
        var text = $"{verb}: {Effect}" + (Direction != null ? $" ({Direction})" : "");
        if (Kind == AnimKind.Motion)
        {
            text += $", ends {Offset(Dx, "right", "left")}, {Offset(Dy, "down", "up")}";
        }

        if (MathF.Abs(ScaleX - 1) > 0.001f || MathF.Abs(ScaleY - 1) > 0.001f)
        {
            text += MathF.Abs(ScaleX - ScaleY) < 0.001f ? $", to {ScaleX * 100:0}%" : $", to {ScaleX * 100:0}% × {ScaleY * 100:0}%";
        }

        if (MathF.Abs(Rotation) > 0.1f)
        {
            text += $", turns {Rotation:0}°";
        }

        if (RepeatUntilNext)
        {
            text += ", repeats until the next click";
        }
        else if (Repeat > 1)
        {
            text += $", repeats {Repeat:0.#}×";
        }

        if (AutoReverse)
        {
            text += ", then plays backwards";
        }

        if (Rewind)
        {
            text += ", then rewinds to how it was";
        }

        text += After switch
        {
            "hide" => ", then hides",
            "hideOnNextClick" => ", hides on the next click",
            "dim" => ", then dims",
            _ => "",
        };
        return text;
    }

    private static string Offset(float value, string positive, string negative) =>
        MathF.Abs(value) < 0.5f ? $"0 pt {positive}" : $"{MathF.Abs(value):0} pt {(value > 0 ? positive : negative)}";

    /// <summary>
    /// 路径动画的终点（相对起点，单位是页面宽高的比例）。PowerPoint 的路径是 VML 写法，如 "M 0 0 L 0.25 0 E"；
    /// 取最后一个坐标，Z 闭合时回到子路径起点。
    /// </summary>
    public static (float X, float Y) PathEnd(string path)
    {
        float x = 0, y = 0, startX = 0, startY = 0;
        var command = 'M';
        var numbers = new List<float>();

        void Flush()
        {
            if (numbers.Count >= 2)
            {
                (x, y) = (numbers[^2], numbers[^1]);
                if (command == 'M')
                {
                    (startX, startY) = (numbers[0], numbers[1]);
                }
            }

            numbers.Clear();
        }

        foreach (Match token in PathToken().Matches(path))
        {
            if (char.IsLetter(token.Value[0]))
            {
                Flush();
                command = char.ToUpperInvariant(token.Value[0]);
                if (command == 'Z')
                {
                    (x, y) = (startX, startY);
                }
            }
            else
            {
                numbers.Add(float.Parse(token.Value, CultureInfo.InvariantCulture));
            }
        }

        Flush();
        return (x, y);
    }

    [GeneratedRegex(@"[A-Za-z]|-?(?:\d+\.?\d*|\.\d+)(?:[eE][-+]?\d+)?")]
    private static partial Regex PathToken();
}
