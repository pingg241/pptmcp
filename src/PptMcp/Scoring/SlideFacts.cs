using PptMcp.Builders;

namespace PptMcp.Scoring;

/// <summary>一页幻灯片在评分里用到的全部事实：内容形状、页上和母版上的点缀、背景、动画、切换，以及 check_slide 的警告数。</summary>
internal sealed class SlideFacts
{
    // 占页面这么大比例以上的色面、照片算"背景层"
    private const float LayerShare = 0.06f;
    private const float PictureShare = 0.2f;

    // 这么大的点缀文字是背景上的大号淡字
    private const float BackgroundTypeSize = 120;

    private const int White = 0xFFFFFF;

    public required int Index { get; init; }

    public required float Width { get; init; }

    public required float Height { get; init; }

    public required string Layout { get; init; }

    /// <summary>页面内容（不含点缀）。</summary>
    public required List<Part> Parts { get; init; }

    /// <summary>页上名字以 "Decor " 开头的点缀（<see cref="Decoration"/>）。</summary>
    public required List<Part> Decor { get; init; }

    /// <summary>页上的全部形状（内容和点缀），从最底层到最上层。</summary>
    public required List<Part> Stack { get; init; }

    /// <summary>母版和版式上显示到这一页的非占位符形状（全篇统一的点缀），从最底层到最上层。</summary>
    public required List<Part> MasterParts { get; init; }

    /// <summary>实际显示的背景是图案、渐变或图片。</summary>
    public required bool TexturedBackground { get; init; }

    /// <summary>这一页（或它的版式）换了和母版不一样的背景，比如深色的封面、满版强调色的大数字页。</summary>
    public required bool OwnBackground { get; init; }

    /// <summary>实际显示的背景是纯色时的颜色。</summary>
    public required int? BackgroundRgb { get; init; }

    /// <summary>实际显示的背景是渐变时的两个颜色。</summary>
    public required (int Fore, int Back)? BackgroundGradient { get; init; }

    public required List<EffectInfo> Effects { get; init; }

    public required string? Transition { get; init; }

    /// <summary>check_slide 对这一页报的问题。</summary>
    public required List<SlideChecker.Issue> Issues { get; init; }

    public float Area => Width * Height;

    public int MasterDecor => MasterParts.Count;

    public IEnumerable<Part> AllParts => Parts.Concat(Decor);

    public IEnumerable<Part> ReadableTexts => Parts.Where(p => p.Text != null);

    public IEnumerable<Part> Texts => ReadableTexts.Where(p => p.Kind != PartKind.Furniture);

    public Part? Title => Parts.FirstOrDefault(p => p.IsTitle && p.Text != null);

    /// <summary>
    /// 有图表、表格、图片、SmartArt、媒体这类视觉主体。以 Decor 命名的整页、半页的画也算：它是这页的画面，只是不让 check_slide 查出血。
    /// 字号大不算：把字放大不会让一页更有内容。
    /// </summary>
    public bool HasVisual =>
        Parts.Any(p => p.Kind is PartKind.Chart or PartKind.Table or PartKind.Picture or PartKind.Diagram or PartKind.Media) || HasLargePicture;

    /// <summary>页上有一张占了相当面积的图（内容或点缀）：整页、半页的照片和画。</summary>
    public bool HasLargePicture => Stack.Any(p => p.Kind == PartKind.Picture && p.Area >= PictureShare * Area);

    /// <summary>封面、大数字、引言这类只有几句话的页：不要求填满内容区。按字数和有没有列表、图表判断，不看字号。</summary>
    public bool IsStatement =>
        Texts.Count() <= 4 && Texts.Sum(p => p.Text!.Units) <= 60 && Texts.All(p => p.Text!.Bullets < 2) &&
        !Parts.Any(p => p.Kind is PartKind.Chart or PartKind.Table or PartKind.Diagram);

    /// <summary>字号不小于 <paramref name="minSize"/> 的数字（文字框里主要是数字，如 "8.6%"、"1249头"、"4万"）。</summary>
    public IEnumerable<Part> Numbers(float minSize) => Texts.Where(p => p.Text!.MaxSize >= minSize && IsNumber(p.Text.Text));

    /// <summary>
    /// 背景上有成片的东西：页面或母版有纹理/渐变/背景图、页面换了底色，或者有大块的色面、照片、大号淡字（页上的点缀、母版和版式上的形状都算）。
    /// </summary>
    public bool HasBackgroundLayer =>
        OwnBackground ||
        TexturedBackground ||
        MasterParts.Concat(Decor).Concat(Parts.Where(p => p.Kind == PartKind.Box && p.Text == null))
            .Any(p => p.FillRgb != null && p.Area >= LayerShare * Area) ||
        HasLargePicture || MasterParts.Any(p => p.Kind == PartKind.Picture && p.Area >= PictureShare * Area) ||
        Decor.Any(p => p.Text is { } text && text.MaxSize >= BackgroundTypeSize);

    /// <summary>半透明的填充叠在页面背景上看到的颜色（背景不是纯色时按白底算）。</summary>
    public int? SeenFill(Part part) =>
        part.FillRgb is { } fill ? ColorTone.Blend(fill, BackgroundRgb ?? White, part.Opacity) : null;

    /// <summary>
    /// 形状中心底下实际看到的颜色：页面背景，依次叠上母版、版式和页上压在它下面的色面，最后是它自己的填充。
    /// 背景是图案、图片，或者底下有照片时看不出来，返回 null。
    /// </summary>
    public int? Backdrop(Part part)
    {
        if (BackgroundRgb is not { } color)
        {
            return null;
        }

        var index = Stack.IndexOf(part);
        var layers = MasterParts.Concat(index < 0 ? [part] : Stack.Take(index + 1));
        var (x, y) = (part.Rect.Left + part.Rect.Width / 2, part.Rect.Top + part.Rect.Height / 2);
        foreach (var layer in layers.Where(l => l.Rect.Contains(x, y)))
        {
            if (layer.Kind == PartKind.Picture)
            {
                return null;
            }

            if (layer.Kind is PartKind.Box or PartKind.Text or PartKind.Furniture && layer.FillRgb is { } fill)
            {
                color = ColorTone.Blend(fill, color, layer.Opacity);
            }
        }

        return color;
    }

    // 主要是数字：正负号、百分号、小数点这些数字自带的符号不算（"+3%" 是数字），剩下的一半以上是数字（"1249头"、"4万"）
    private static bool IsNumber(string text)
    {
        var chars = text.Where(c => !char.IsWhiteSpace(c)).ToList();
        var rest = chars.Where(c => !NumberSigns.Contains(c)).ToList();
        return chars.Count <= 12 && rest.Count > 0 && 2 * rest.Count(char.IsAsciiDigit) >= rest.Count;
    }

    private const string NumberSigns = "+-−–~.,%‰×";

    public static SlideFacts Read(Presentation presentation, Slide slide)
    {
        var width = presentation.PageSetup.SlideWidth;
        var height = presentation.PageSetup.SlideHeight;
        List<Part> parts = [], decor = [], stack = [];
        foreach (Shape shape in slide.Shapes)
        {
            var read = PartReader.Read(shape).ToList();
            (Decoration.Is(shape) ? decor : parts).AddRange(read);
            stack.AddRange(read);
        }

        var effects = new List<EffectInfo>();
        var sequence = slide.TimeLine.MainSequence;
        for (var i = 1; i <= sequence.Count; i++)
        {
            var effect = EffectInfo.Read(sequence[i], i, width, height);
            if (effect.Kind != AnimKind.Media)
            {
                effects.Add(effect);
            }
        }

        var (textured, backgroundRgb, gradient, own) = Background(slide);
        return new SlideFacts
        {
            Index = slide.SlideIndex,
            Width = width,
            Height = height,
            Layout = slide.CustomLayout.Name,
            Parts = parts,
            Decor = decor,
            Stack = stack,
            MasterParts = ReadMasterParts(slide),
            TexturedBackground = textured,
            OwnBackground = own,
            BackgroundRgb = backgroundRgb,
            BackgroundGradient = gradient,
            Effects = effects,
            Transition = Transitions.Name(slide.SlideShowTransition),
            Issues = SlideChecker.Check(presentation, slide),
        };
    }

    // 页面隐藏背景图形时母版、版式上的形状都不显示；版式隐藏时只是母版上的不显示。母版的在最底层
    private static List<Part> ReadMasterParts(Slide slide)
    {
        if (!Ppt.IsTrue(slide.DisplayMasterShapes))
        {
            return [];
        }

        var layout = slide.CustomLayout;
        return (Ppt.IsTrue(layout.DisplayMasterShapes) ? NonPlaceholders(slide.Master.Shapes) : []).Concat(NonPlaceholders(layout.Shapes)).ToList();
    }

    private static IEnumerable<Part> NonPlaceholders(Shapes shapes)
    {
        var parts = new List<Part>();
        foreach (Shape shape in shapes)
        {
            if (shape.Type != MsoShapeType.msoPlaceholder)
            {
                parts.AddRange(PartReader.Read(shape));
            }
        }

        return parts;
    }

    /// <summary>
    /// 实际显示的背景（页自己的、版式的或母版的）：是否有纹理，纯色时的颜色，渐变时的两个颜色，以及是不是和母版不一样。
    /// </summary>
    private static (bool Textured, int? Rgb, (int, int)? Gradient, bool Own) Background(Slide slide)
    {
        var master = slide.Master.Background.Fill;
        var fill = !Ppt.IsTrue(slide.FollowMasterBackground) ? slide.Background.Fill
            : !Ppt.IsTrue(slide.CustomLayout.FollowMasterBackground) ? slide.CustomLayout.Background.Fill
            : master;
        var type = Ppt.Try(() => (MsoFillType?)fill.Type);
        var textured = type is MsoFillType.msoFillGradient or MsoFillType.msoFillPatterned or MsoFillType.msoFillPicture or MsoFillType.msoFillTextured;
        var gradient = type == MsoFillType.msoFillGradient ? Ppt.Try(() => ((int, int)?)(fill.ForeColor.RGB, fill.BackColor.RGB)) : null;
        var rgb = type == MsoFillType.msoFillSolid ? Ppt.Try(() => (int?)fill.ForeColor.RGB) : null;
        var own = fill != master && (type != Ppt.Try(() => (MsoFillType?)master.Type) || rgb != Ppt.Try(() => (int?)master.ForeColor.RGB));
        return (textured, rgb, gradient, own);
    }
}
