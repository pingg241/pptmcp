namespace PptMcp.Builders;

/// <summary>幻灯片切换效果：工具参数里的名称和 PpEntryEffect 之间的换算，以及切换设置的描述。</summary>
internal static class Transitions
{
    public const string EffectDescription =
        "none, fade, cut, push, wipe, split, reveal, randomBars, circle, uncover, cover, zoom, morph, morphWords, morphChars, dissolve, " +
        "curtains, wind, prestige, fracture, crush, peelOff, pageCurl, airplane, origami, vortex, ripple, honeycomb, glitter, shred, " +
        "switch, flip, gallery, cube, doors, box, rotate, orbit, flyThrough, ferrisWheel, conveyor, pan, fallOver, drape; " +
        "or any PpEntryEffect name such as PushLeft, WipeDown, CoverRight.";

    // 来自 Office 16 MSPPT.OLB 的 PpEntryEffect；PIA 15 不含 Morph。3953 是 OrigamiRight。
    public const int MorphObjects = 3954;
    public const int MorphWords = 3955;
    public const int MorphCharacters = 3956;

    // 映射与 MorphAnalysis 共用常量，避免写入和检查一起误认其他转场。
    private static readonly Dictionary<string, int> Aliases = new(StringComparer.OrdinalIgnoreCase)
    {
        ["none"] = (int)PpEntryEffect.ppEffectNone,
        ["fade"] = (int)PpEntryEffect.ppEffectFadeSmoothly,
        ["cut"] = (int)PpEntryEffect.ppEffectCut,
        ["push"] = (int)PpEntryEffect.ppEffectPushUp,
        ["wipe"] = (int)PpEntryEffect.ppEffectWipeLeft,
        ["split"] = (int)PpEntryEffect.ppEffectSplitVerticalOut,
        ["reveal"] = (int)PpEntryEffect.ppEffectRevealSmoothLeft,
        ["randomBars"] = (int)PpEntryEffect.ppEffectRandomBarsHorizontal,
        ["circle"] = (int)PpEntryEffect.ppEffectCircleOut,
        ["uncover"] = (int)PpEntryEffect.ppEffectUncoverLeft,
        ["cover"] = (int)PpEntryEffect.ppEffectCoverLeft,
        ["zoom"] = (int)PpEntryEffect.ppEffectZoomIn,
        ["morph"] = MorphObjects,
        ["morphWords"] = MorphWords,
        ["morphChars"] = MorphCharacters,
        ["dissolve"] = (int)PpEntryEffect.ppEffectDissolve,
        ["curtains"] = (int)PpEntryEffect.ppEffectCurtains,
        ["wind"] = (int)PpEntryEffect.ppEffectWindLeft,
        ["prestige"] = (int)PpEntryEffect.ppEffectPrestige,
        ["fracture"] = (int)PpEntryEffect.ppEffectFracture,
        ["crush"] = (int)PpEntryEffect.ppEffectCrush,
        ["peelOff"] = (int)PpEntryEffect.ppEffectPeelOffLeft,
        ["pageCurl"] = (int)PpEntryEffect.ppEffectPageCurlDoubleLeft,
        ["airplane"] = (int)PpEntryEffect.ppEffectAirplaneLeft,
        ["origami"] = (int)PpEntryEffect.ppEffectOrigamiLeft,
        ["vortex"] = (int)PpEntryEffect.ppEffectVortexLeft,
        ["ripple"] = (int)PpEntryEffect.ppEffectRippleCenter,
        ["honeycomb"] = (int)PpEntryEffect.ppEffectHoneycomb,
        ["glitter"] = (int)PpEntryEffect.ppEffectGlitterDiamondLeft,
        ["shred"] = (int)PpEntryEffect.ppEffectShredStripsIn,
        ["switch"] = (int)PpEntryEffect.ppEffectSwitchLeft,
        ["flip"] = (int)PpEntryEffect.ppEffectFlipLeft,
        ["gallery"] = (int)PpEntryEffect.ppEffectGalleryLeft,
        ["cube"] = (int)PpEntryEffect.ppEffectCubeLeft,
        ["doors"] = (int)PpEntryEffect.ppEffectDoorsVertical,
        ["box"] = (int)PpEntryEffect.ppEffectBoxLeft,
        ["rotate"] = (int)PpEntryEffect.ppEffectRotateLeft,
        ["orbit"] = (int)PpEntryEffect.ppEffectOrbitLeft,
        ["flyThrough"] = (int)PpEntryEffect.ppEffectFlyThroughIn,
        ["ferrisWheel"] = (int)PpEntryEffect.ppEffectFerrisWheelLeft,
        ["conveyor"] = (int)PpEntryEffect.ppEffectConveyorLeft,
        ["pan"] = (int)PpEntryEffect.ppEffectPanLeft,
        ["fallOver"] = (int)PpEntryEffect.ppEffectFallOverLeft,
        ["drape"] = (int)PpEntryEffect.ppEffectDrapeLeft,
    };

    public static void SetEffect(SlideShowTransition transition, string name)
    {
        if (Aliases.TryGetValue(name, out var value))
        {
            transition.EntryEffect = (PpEntryEffect)value;
        }
        else if (Enum.TryParse<PpEntryEffect>("ppEffect" + name, ignoreCase: true, out var parsed) || Enum.TryParse(name, ignoreCase: true, out parsed))
        {
            transition.EntryEffect = parsed;
        }
        else
        {
            throw new McpException($"Unknown transition '{name}'. Use: {EffectDescription}");
        }
    }

    /// <summary>切换效果的名字（参数里的写法）；没有切换效果时为 null。</summary>
    public static string? Name(SlideShowTransition transition)
    {
        var effect = (int)transition.EntryEffect;
        return effect == (int)PpEntryEffect.ppEffectNone
            ? null
            : Aliases.FirstOrDefault(kv => kv.Value == effect).Key
                ?? (Enum.IsDefined(typeof(PpEntryEffect), effect) ? Ppt.TrimPrefix(((PpEntryEffect)effect).ToString(), "ppEffect") : effect.ToString());
    }

    public static object? Describe(SlideShowTransition transition)
    {
        var name = Name(transition);
        var advanceOnTime = Ppt.IsTrue(transition.AdvanceOnTime);
        if (name == null && !advanceOnTime)
        {
            return null;
        }

        return new
        {
            effect = name ?? "none",
            duration = Ppt.Try(() => Ppt.Round(transition.Duration)),
            advanceOnClick = Ppt.IsTrue(transition.AdvanceOnClick),
            advanceAfter = advanceOnTime ? Ppt.Round(transition.AdvanceTime) : (float?)null,
        };
    }
}
