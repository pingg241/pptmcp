using PptMcp.Text;

namespace PptMcp.Builders;

/// <summary>幻灯片上的一个元素。add_* 工具和 build_slide 共用这一份描述，由 ElementBuilder 统一创建。</summary>
public sealed class ElementSpec
{
    public const string MarkdownDescription =
        "Light markdown: one paragraph per line; '- ' or '1. ' bullets; two-space indent per level; **bold**, *italic*; " +
        "[link text](https://…); [styled text]{color=#C00000 size=24 u s sup sub} (color also takes theme colors like accent1); " +
        "spans nest, e.g. [10[15]{sup} eV]{size=14 color=dark2}.";

    public const string FillDescription =
        "a color (#RRGGBB or theme color like accent1, optionally with @transparency 0–1 like dark1@0.4) for a solid fill; " +
        "'color1[@t],color2[@t][,angle]' linear gradient (2+ stops, each with optional transparency, e.g. 'dark1@0.15,dark1@1,0' for a scrim); " +
        "'radial:color1[@t],color2[@t]' center radial gradient; " +
        "'pattern:Name,fore,back' native pattern texture, e.g. 'pattern:DottedGrid,light2,light1' (also 5Percent, 10Percent, SmallGrid, LargeGrid, " +
        "DottedDiamond, LightHorizontal, NarrowHorizontal, LightUpwardDiagonal…); absolute image path for a picture fill; or 'none'.";

    [Description("text | shape | line | arrow | image | table | chart | smartart | media")]
    public required string Type { get; init; }

    [Description("Optional shape name, handy for finding it later.")]
    public string? Name { get; init; }

    [Description("Points from the slide's left edge.")]
    public float? Left { get; init; }

    [Description("Points from the slide's top edge.")]
    public float? Top { get; init; }

    public float? Width { get; init; }

    public float? Height { get; init; }

    [Description("text/shape: the text. smartart: one node per line, two-space indent for child nodes. " + MarkdownDescription)]
    public string? Text { get; init; }

    [Description("Font for Latin and East Asian text; 'Latin|EastAsian' sets them separately, e.g. 'Arial|微软雅黑'.")]
    public string? FontName { get; init; }

    [Description("Font size in points (for charts: all chart text).")]
    public float? FontSize { get; init; }

    [Description("Text color: " + ColorValue.Description + ".")]
    public string? Color { get; init; }

    public bool? Bold { get; init; }

    public bool? Italic { get; init; }

    [Description("left | center | right | justify")]
    public string? Align { get; init; }

    [Description("top | middle | bottom")]
    public string? VerticalAnchor { get; init; }

    [Description("none | shrink | resize. Text boxes default to resize (grow with text).")]
    public string? AutoFit { get; init; }

    [Description("text/shape: line spacing as a multiple, e.g. 1.3.")]
    public float? LineSpacing { get; init; }

    [Description("text/shape: space after each paragraph, points.")]
    public float? SpaceAfter { get; init; }

    [Description("text/shape: " + TextFormatting.MarginsDescription + " 0 lines the text up exactly with the box edges.")]
    public string? Margins { get; init; }

    [Description("text/shape: vertical East Asian text, top to bottom, columns right to left (e.g. a vertical cover title).")]
    public bool? Vertical { get; init; }

    [Description("shape: rectangle, roundedRectangle, ellipse, triangle, diamond, hexagon, pentagonArrow, chevron, rightArrow, leftArrow, upArrow, downArrow, star, callout, or any MsoAutoShapeType name without the msoShape prefix.")]
    public string? ShapeType { get; init; }

    [Description(FillDescription)]
    public string? FillColor { get; init; }

    [Description("Outline / line color: " + ColorValue.Description + ", or 'none'. Shapes have no outline unless lineColor, lineWidth or lineDash is given; a filled shape rarely needs one.")]
    public string? LineColor { get; init; }

    [Description("Outline / line width in points.")]
    public float? LineWidth { get; init; }

    [Description(ShapePaint.TransparencyDescription + ", e.g. 0.6 for a soft tint of a theme color behind content.")]
    public float? Transparency { get; init; }

    [Description("Outline / line dash: " + ShapePaint.LineDashDescription + ", e.g. dot for a menu-style leader, dash for a receipt-style separator.")]
    public string? LineDash { get; init; }

    [Description("Soft drop shadow on or off (on = elevation 2). For other strengths use elevation.")]
    public bool? Shadow { get; init; }

    [Description(Builders.Elevation.Description)]
    public int? Elevation { get; init; }

    [Description("Soft edge blur radius in points (e.g. 20–50 for atmospheric ambient shapes or feathered overlays).")]
    public float? SoftEdge { get; init; }

    [Description("Rotation in degrees, clockwise.")]
    public float? Rotation { get; init; }

    [Description("Shape adjustment handles, e.g. corner radius of a rounded rectangle [0.06] (0–0.5).")]
    public float[]? Adjustments { get; init; }

    [Description("Click action in a slide show: " + ClickActions.Description)]
    public string? Link { get; init; }

    [Description("Mouse-over (hover) action in a slide show: " + ClickActions.Description)]
    public string? HoverLink { get; init; }

    [Description("image/media: absolute file path.")]
    public string? Path { get; init; }

    [Description("media: start playing when the slide appears.")]
    public bool? AutoPlay { get; init; }

    [Description("media: loop until stopped.")]
    public bool? Loop { get; init; }

    [Description("table: cell texts row by row; the first row is the header.")]
    public string[][]? Rows { get; init; }

    [Description("table: width of each column in points.")]
    public float[]? ColumnWidths { get; init; }

    [Description("table: alignment of each column ('left', 'center', 'right'), e.g. ['left', 'left', 'right'].")]
    public string[]? ColumnAligns { get; init; }

    [Description("table: 'minimal' (clean 3-line style without banded fill) or a PowerPoint table style GUID.")]
    public string? TableStyle { get; init; }

    [Description("table: style the first row as a header.")]
    public bool? HeaderRow { get; init; }

    [Description("table: alternate row shading.")]
    public bool? BandedRows { get; init; }

    [Description("chart: " + Builders.ChartTypes.Description)]
    public string? ChartType { get; init; }

    [Description("chart: category labels (x values for scatter).")]
    public string[]? Categories { get; init; }

    [Description("chart: data series.")]
    public List<SeriesSpec>? Series { get; init; }

    [Description("chart: title; empty string removes it.")]
    public string? ChartTitle { get; init; }

    [Description("chart: bottom | right | top | left | none")]
    public string? Legend { get; init; }

    [Description("chart: show value labels.")]
    public bool? DataLabels { get; init; }

    [Description("chart: " + ChartOptions.LabelFormatDescription)]
    public string? LabelFormat { get; init; }

    [Description("chart: " + ChartOptions.GridlinesDescription)]
    public bool? Gridlines { get; init; }

    [Description("chart: " + ChartOptions.ValueAxisDescription)]
    public bool? ValueAxis { get; init; }

    [Description("chart: " + ChartOptions.GapWidthDescription)]
    public int? GapWidth { get; init; }

    [Description("chart: category axis title.")]
    public string? XAxisTitle { get; init; }

    [Description("chart: value axis title.")]
    public string? YAxisTitle { get; init; }

    [Description("waterfall chart: categories drawn as totals (bars from zero), e.g. [\"Start\", \"End\"].")]
    public string[]? Totals { get; init; }

    [Description("smartart: layout id suffix (e.g. 'default', 'process1', 'cycle2', 'hierarchy1'), full id, or name from list_smartart_layouts.")]
    public string? SmartArtLayout { get; init; }

    [Description("When this element appears or changes during the talk. Examples: {effect:'Fade', animateBy:'paragraph'} list items one per click; " +
        "{effect:'Wipe', direction:'bottom', animateBy:'category', animateBackground:false} a column chart bar by bar; " +
        "{effect:'Fade', trigger:'afterPrevious'} a caption right after the previous step; {effect:'Zoom', trigger:'withPrevious'} a big number as the slide opens. " +
        "Elements animate in array order, so list them in speaking order. Omit for what is visible when the slide opens.")]
    public AnimationSpec? Animation { get; init; }

    [Description("Several animations for this element, played in order (e.g. an entrance, then a GrowShrink emphasis on a later click, a motion path, or an exit).")]
    public AnimationSpec[]? Animations { get; init; }
}

public sealed class SeriesSpec
{
    public required string Name { get; init; }

    [Description("One value per category; null for a gap.")]
    public required double?[] Values { get; init; }

    [Description("Chart type for this series only (combo charts), e.g. 'line'.")]
    public string? Type { get; init; }

    [Description("Plot on a secondary value axis.")]
    public bool? SecondaryAxis { get; init; }

    [Description("Series color: " + ColorValue.Description + ".")]
    public string? Color { get; init; }

    [Description("Colors of single points (bars, slices…), one color per value (#RRGGBB or theme color); null keeps the series color. E.g. highlight one bar and gray the rest.")]
    public string?[]? PointColors { get; init; }

    [Description("bubble: bubble sizes, one per point (default 1).")]
    public double?[]? Sizes { get; init; }
}

public sealed class AnimationSpec
{
    public const string EffectDescription =
        "MsoAnimEffect name. Entrance/exit: Appear, Fade, Fly, Wipe, Split, Zoom, Float, Wheel, Bounce, GrowAndTurn, Swivel, RandomBars, Dissolve. " +
        "Emphasis: GrowShrink, Spin, Teeter, Transparency, BoldFlash, Wave, Darken, Lighten, Desaturate. Motion paths: PathDown, PathRight, PathCircle, PathArcUp…";

    [Description(EffectDescription)]
    public required string Effect { get; init; }

    [Description("onClick (default: one presenter click per step) | withPrevious (together with the previous step; on the first step, as soon as the slide opens) | afterPrevious (automatically when the previous step ends)")]
    public string? Trigger { get; init; }

    [Description("Direction for directional effects: left, right, up, down, top, bottom, in, out, horizontal, vertical…")]
    public string? Direction { get; init; }

    [Description("Seconds.")]
    public float? Duration { get; init; }

    [Description("Seconds to wait after the trigger.")]
    public float? Delay { get; init; }

    [Description("true makes it an exit animation.")]
    public bool? Exit { get; init; }

    [Description(AnimateByDescription)]
    public string? AnimateBy { get; init; }

    [Description(AnimateBackgroundDescription)]
    public bool? AnimateBackground { get; init; }

    [Description("Stagger interval in seconds between consecutive paragraphs or chart steps (plays steps withPrevious at incremental delays instead of requiring separate clicks or waiting for full completion).")]
    public float? Stagger { get; init; }

    [Description("Motion path horizontal offset in points from the shape's center (positive = right, negative = left).")]
    public float? Dx { get; init; }

    [Description("Motion path vertical offset in points from the shape's center (positive = down, negative = up).")]
    public float? Dy { get; init; }

    [Description("Scale factor for GrowShrink emphasis (e.g. 1.15 for 115%, 0.85 for 85%).")]
    public float? Scale { get; init; }

    [Description("Interactive trigger shape id. Supports all/paragraph; cannot be combined with category/series chart builds.")]
    public int? TriggerShapeId { get; init; }

    [Description("1-based sequence index to move this animation to (useful when inserting an emphasis/exit step into an existing timeline).")]
    public int? MoveTo { get; init; }

    [Description(AfterDescription)]
    public string? After { get; init; }

    [Description(TextUnitDescription)]
    public string? TextUnit { get; init; }

    [Description(EaseDescription)]
    public string? Ease { get; init; }

    [Description(RepeatDescription)]
    public int? Repeat { get; init; }

    [Description(AutoReverseDescription)]
    public bool? AutoReverse { get; init; }

    public const string AnimateByDescription =
        "all (default) | paragraph (text one paragraph at a time) | for charts: series | category | seriesElements | categoryElements " +
        "(the chart builds up step by step: one step per click with onClick, otherwise automatically; replaces the chart's existing animations).";

    public const string AfterDescription =
        "What happens after the step: 'dim' (turns gray when the next step starts, so the audience follows the current point; " +
        "'dim:<color>' picks the color, e.g. 'dim:light2' or 'dim:#B0B0B0'), 'hide' (disappears as soon as it ends), " +
        "'hideOnNextClick' (stays until the next click, then disappears, e.g. to replace one picture with the next).";

    public const string TextUnitDescription =
        "Text: 'word' or 'letter' plays the effect word by word or letter by letter (kinetic text for one short punchline, not for body text).";

    public const string EaseDescription =
        "Speed curve: 'smooth' (eases in and out; use for motion paths, Fly and GrowShrink so movement looks natural), " +
        "'out' (fast start, gentle stop), 'in' (gentle start), 'bounce' (overshoots and settles at the end), 'none' (constant speed).";

    public const string RepeatDescription =
        "Play the effect this many times (2–100), e.g. a slow GrowShrink pulse on the item being discussed.";

    public const string AutoReverseDescription =
        "Play forward, then backward to where it started, e.g. GrowShrink 1.1 with autoReverse for a quick 'pop' on a number.";

    public const string AnimateBackgroundDescription =
        "Charts built by series/category: animate the axes and legend as the first step (default true); false shows them from the start.";
}
