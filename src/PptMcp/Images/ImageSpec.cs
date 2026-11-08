namespace PptMcp.Images;

/// <summary>generate_images 要生成的一张图：画什么（或怎么改一张现有的图）、存到哪、什么比例、要不要透明底。</summary>
public sealed class ImageSpec
{
    [Description("What to draw: subject and scene, medium (documentary photo, woodcut print, ink wash, paper texture…), palette, light, " +
        "composition, and where to leave calm empty space for the slide's text. With source: what to change, e.g. 'the same print, " +
        "but the ink so faint it is barely darker than the paper, as a background'. Text inside the image is always suppressed; put words on the slide.")]
    public required string Prompt { get; init; }

    [Description("Absolute path of the .png to write, e.g. next to the deck in an images folder. An existing file is kept; the new image then gets a -2, -3… suffix.")]
    public required string Path { get; init; }

    [Description("Width:height of the box the picture will fill, e.g. 16:9 full bleed, 480:540 left half, 1:1. Between 1:3 and 3:1. Default 16:9.")]
    public string? Aspect { get; init; }

    [Description("Absolute path of an existing image (png, jpg, webp) to transform instead of drawing from scratch: " +
        "a pale background version of a picture, a recolor in the deck's two colors, extending it to another aspect, cutting out the subject.")]
    public string? Source { get; init; }

    [Description("Isolated subject on a truly transparent background (PNG alpha), e.g. a sprig, a stone, a tool, for scattering as decoration over the slide's own background.")]
    public bool? Transparent { get; init; }
}
