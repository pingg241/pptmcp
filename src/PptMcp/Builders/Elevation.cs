namespace PptMcp.Builders;

/// <summary>
/// 卡片海拔：按档位设一组柔和的正下方外阴影。只打开 Shadow.Visible 会得到模糊为 0 的硬阴影，
/// 看起来像旧版 Office 的默认投影，所以 build_slide 的 shadow=true 也走这里的第 2 档。
/// 档位数值见 skills/ppt-design/references/effects.md 的"海拔档位"。
/// 第 5 档是有意的硬投影：向右下错开、模糊为 0、不透明，像贴纸、色纸垫底、海报风的卡片（skills/ppt-design/references/human-touch.md）。
/// </summary>
internal static class Elevation
{
    public const string Description =
        "Soft card shadow straight down, by elevation: 1 hugs the surface (tags, buttons), 2 card, 3 floating (highlighted card, picture), " +
        "4 popover (at most one per slide); 0 removes the shadow. Shows on light backgrounds; on dark ones use a 1pt light outline instead. " +
        "5 is a deliberate hard offset shadow (6pt down-right, no blur, solid dark) for sticker, cut-paper and poster styles.";

    private static readonly (float OffsetY, float Blur, float Size, float Transparency)[] Levels =
    [
        (0f, 0f, 100f, 1f),
        (1f, 3f, 100f, 0.80f),
        (4f, 10f, 100f, 0.82f),
        (10f, 24f, 96f, 0.85f),
        (20f, 40f, 92f, 0.86f),
    ];

    // 硬投影：右下各错开这么多磅
    private const float HardOffset = 6f;

    public static void Apply(ShadowFormat shadow, int level)
    {
        if (level is < 0 or > 5)
        {
            throw new McpException($"Invalid elevation {level}. Use 0–4, or 5 for a hard offset shadow.");
        }

        if (level == 0)
        {
            shadow.Visible = MsoTriState.msoFalse;
            return;
        }

        if (level == 5)
        {
            shadow.Visible = MsoTriState.msoTrue;
            shadow.Style = Microsoft.Office.Core.MsoShadowStyle.msoShadowStyleOuterShadow;
            shadow.ForeColor.RGB = 0;
            shadow.OffsetX = HardOffset;
            shadow.OffsetY = HardOffset;
            shadow.Blur = 0f;
            shadow.Size = 100f;
            shadow.Transparency = 0.1f;
            return;
        }

        var (offsetY, blur, size, transparency) = Levels[level];
        shadow.Visible = MsoTriState.msoTrue;
        shadow.Style = Microsoft.Office.Core.MsoShadowStyle.msoShadowStyleOuterShadow;
        shadow.ForeColor.RGB = 0;
        shadow.OffsetX = 0f;
        shadow.OffsetY = offsetY;
        shadow.Blur = blur;
        shadow.Size = size;
        shadow.Transparency = transparency;
    }
}
