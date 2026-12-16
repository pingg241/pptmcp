using System.Globalization;
using ModelContextProtocol.Server;
using PptMcp.Builders;
using PptMcp.Text;

namespace PptMcp.Tools;

[McpServerToolType]
public sealed class ShapeTools(PowerPointSession ppt)
{
    [McpServerTool(Name = "add_textbox")]
    [Description("Add a text box. Coordinates in points from the slide's top-left. By default the box grows in height to fit its text; pass autoFit=none or shrink to keep the given height.")]
    public Task<string> AddTextbox(
        [Description(Params.Slide)] int slide,
        float left,
        float top,
        float width,
        float height,
        [Description(ElementSpec.MarkdownDescription)] string text,
        [Description(TextFormatting.FontNameDescription)] string? fontName = null,
        float? fontSize = null,
        [Description(ColorValue.Description)] string? color = null,
        bool? bold = null,
        [Description(TextFormatting.AlignDescription)] string? align = null,
        [Description(TextFormatting.AutoFitDescription)] string? autoFit = null,
        [Description(ElementSpec.FillDescription)] string? fillColor = null,
        [Description(Params.Presentation)] string? presentation = null,
        CancellationToken cancellationToken = default) =>
        ShapeResult.AddElement(ppt, presentation, slide, new ElementSpec
        {
            Type = "text", Left = left, Top = top, Width = width, Height = height, Text = text,
            FontName = fontName, FontSize = fontSize, Color = color, Bold = bold, Align = align, AutoFit = autoFit, FillColor = fillColor,
        }, cancellationToken);

    [McpServerTool(Name = "add_shape")]
    [Description("Add an auto shape (optionally with text) or a line/arrow. For line/arrow the line runs from (left, top) to (left+width, top+height).")]
    public Task<string> AddShape(
        [Description(Params.Slide)] int slide,
        [Description("rectangle, roundedRectangle, ellipse, triangle, diamond, hexagon, pentagonArrow, chevron, rightArrow, leftArrow, upArrow, downArrow, star, callout, line, arrow; or any MsoAutoShapeType name without the msoShape prefix.")] string shapeType,
        float left,
        float top,
        float width,
        float height,
        [Description(ElementSpec.FillDescription)] string? fillColor = null,
        [Description(Params.Color)] string? lineColor = null,
        [Description("Outline width in points.")] float? lineWidth = null,
        [Description(ElementSpec.MarkdownDescription)] string? text = null,
        float? fontSize = null,
        [Description(ColorValue.Description)] string? fontColor = null,
        [Description(Params.Presentation)] string? presentation = null,
        CancellationToken cancellationToken = default)
    {
        var isLine = shapeType.Equals("line", StringComparison.OrdinalIgnoreCase) || shapeType.Equals("arrow", StringComparison.OrdinalIgnoreCase);
        if (isLine && text != null)
        {
            throw new McpException("Lines cannot hold text; add a text box instead.");
        }

        return ShapeResult.AddElement(ppt, presentation, slide, new ElementSpec
        {
            Type = isLine ? shapeType.ToLowerInvariant() : "shape", ShapeType = isLine ? null : shapeType,
            Left = left, Top = top, Width = width, Height = height,
            FillColor = fillColor, LineColor = lineColor, LineWidth = lineWidth, Text = text, FontSize = fontSize, Color = fontColor,
        }, cancellationToken);
    }

    [McpServerTool(Name = "add_image")]
    [Description("Insert a picture from a local file (png, jpg, gif, bmp, svg…), embedded in the presentation. Give width or height to scale proportionally; give both to stretch; give neither for the native size.")]
    public Task<string> AddImage(
        [Description(Params.Slide)] int slide,
        [Description("Absolute path of the image file.")] string path,
        float left,
        float top,
        float? width = null,
        float? height = null,
        [Description(Params.Presentation)] string? presentation = null,
        CancellationToken cancellationToken = default) =>
        ShapeResult.AddElement(ppt, presentation, slide, new ElementSpec { Type = "image", Path = path, Left = left, Top = top, Width = width, Height = height }, cancellationToken);

    [McpServerTool(Name = "add_media")]
    [Description("Embed a video or audio file (mp4, wmv, mp3, wav…). Give width or height to scale proportionally.")]
    public Task<string> AddMedia(
        [Description(Params.Slide)] int slide,
        [Description("Absolute path of the media file.")] string path,
        float left,
        float top,
        float? width = null,
        float? height = null,
        [Description("Start playing automatically when the slide appears.")] bool autoPlay = false,
        [Description("Loop until stopped.")] bool loop = false,
        [Description(Params.Presentation)] string? presentation = null,
        CancellationToken cancellationToken = default) =>
        ShapeResult.AddElement(ppt, presentation, slide, new ElementSpec
        {
            Type = "media", Path = path, Left = left, Top = top, Width = width, Height = height, AutoPlay = autoPlay, Loop = loop,
        }, cancellationToken);

    [McpServerTool(Name = "update_shape")]
    [Description("Change geometry, fill, outline, effects, click action or stacking order of a shape. Only the given properties change.")]
    public Task<string> UpdateShape(
        [Description(Params.Slide)] int slide,
        [Description(Params.ShapeId)] int shapeId,
        float? left = null,
        float? top = null,
        float? width = null,
        float? height = null,
        [Description("Rotation in degrees, clockwise.")] float? rotation = null,
        [Description(ElementSpec.FillDescription)] string? fillColor = null,
        [Description(ShapePaint.TransparencyDescription + ".")] float? transparency = null,
        [Description(Params.Color)] string? lineColor = null,
        [Description("Outline width in points.")] float? lineWidth = null,
        [Description(ShapePaint.LineDashDescription)] string? lineDash = null,
        [Description("Arrowheads on a line: none | start | end | both")] string? arrowheads = null,
        [Description("Soft drop shadow on or off (on = elevation 2).")] bool? shadow = null,
        [Description(Elevation.Description)] int? elevation = null,
        [Description("Soft edge blur radius in points (e.g. 20–50 for atmospheric ambient shapes or feathered overlays).")] float? softEdge = null,
        [Description("What clicking the shape does in a slide show: " + ClickActions.Description)] string? link = null,
        [Description("What hovering over the shape does in a slide show: " + ClickActions.Description)] string? hoverLink = null,
        [Description("Shape adjustment handles, e.g. corner radius of a rounded rectangle (0–0.5) or arrow head size.")] float[]? adjustments = null,
        [Description("horizontal | vertical")] string? flip = null,
        [Description("Pictures: crop 'left,top,right,bottom' in points.")] string? crop = null,
        bool? lockAspectRatio = null,
        bool? visible = null,
        [Description("Alternative text for accessibility.")] string? altText = null,
        string? name = null,
        [Description("front | back | forward | backward")] string? zOrder = null,
        [Description(Params.Presentation)] string? presentation = null,
        CancellationToken cancellationToken = default) =>
        ppt.RunAsync(presentation, p =>
        {
            var target = Ppt.GetSlide(p, slide);
            var shape = Ppt.GetShape(target, shapeId);

            if (lockAspectRatio is { } locked)
            {
                shape.LockAspectRatio = Ppt.Tri(locked);
            }
            else if (width != null && height != null)
            {
                // 同时给宽高时按给定值拉伸，否则锁定纵横比会让第二个值把第一个覆盖掉
                shape.LockAspectRatio = MsoTriState.msoFalse;
            }

            if (left is { } l)
            {
                shape.Left = l;
            }

            if (top is { } t)
            {
                shape.Top = t;
            }

            if (width is { } w)
            {
                shape.Width = w;
            }

            if (height is { } h)
            {
                shape.Height = h;
            }

            if (rotation is { } degrees)
            {
                shape.Rotation = degrees;
            }

            if (name != null)
            {
                shape.Name = name;
            }

            if (visible is { } isVisible)
            {
                shape.Visible = Ppt.Tri(isVisible);
            }

            if (altText != null)
            {
                shape.AlternativeText = altText;
            }

            new ShapePaint(fillColor, transparency, lineColor, lineWidth, lineDash, shadow, softEdge, elevation).ApplyTo(shape);

            if (arrowheads != null)
            {
                var (begin, end) = arrowheads.ToLowerInvariant() switch
                {
                    "none" => (false, false),
                    "start" => (true, false),
                    "end" => (false, true),
                    "both" => (true, true),
                    _ => throw new McpException($"Invalid arrowheads '{arrowheads}'. Use none, start, end or both."),
                };
                shape.Line.BeginArrowheadStyle = begin ? MsoArrowheadStyle.msoArrowheadTriangle : MsoArrowheadStyle.msoArrowheadNone;
                shape.Line.EndArrowheadStyle = end ? MsoArrowheadStyle.msoArrowheadTriangle : MsoArrowheadStyle.msoArrowheadNone;
            }

            if (link != null)
            {
                ClickActions.Set(shape, p, link, PpMouseActivation.ppMouseClick);
            }

            if (hoverLink != null)
            {
                ClickActions.Set(shape, p, hoverLink, PpMouseActivation.ppMouseOver);
            }

            if (adjustments != null)
            {
                var available = shape.Adjustments.Count;
                for (var i = 0; i < Math.Min(adjustments.Length, available); i++)
                {
                    shape.Adjustments[i + 1] = adjustments[i];
                }
            }

            if (flip != null)
            {
                shape.Flip(flip.ToLowerInvariant() switch
                {
                    "horizontal" => MsoFlipCmd.msoFlipHorizontal,
                    "vertical" => MsoFlipCmd.msoFlipVertical,
                    _ => throw new McpException($"Invalid flip '{flip}'. Use horizontal or vertical."),
                });
            }

            if (crop != null)
            {
                var values = crop.Split(',', StringSplitOptions.TrimEntries)
                    .Select(v => float.TryParse(v, CultureInfo.InvariantCulture, out var f) ? f : float.NaN).ToArray();
                if (values.Length != 4 || values.Any(float.IsNaN))
                {
                    throw new McpException("crop needs 'left,top,right,bottom' in points.");
                }

                var picture = shape.PictureFormat;
                picture.CropLeft = values[0];
                picture.CropTop = values[1];
                picture.CropRight = values[2];
                picture.CropBottom = values[3];
            }

            if (zOrder != null)
            {
                shape.ZOrder(zOrder.ToLowerInvariant() switch
                {
                    "front" => MsoZOrderCmd.msoBringToFront,
                    "back" => MsoZOrderCmd.msoSendToBack,
                    "forward" => MsoZOrderCmd.msoBringForward,
                    "backward" => MsoZOrderCmd.msoSendBackward,
                    _ => throw new McpException($"Invalid zOrder '{zOrder}'. Use front, back, forward or backward."),
                });
            }

            return ShapeResult.Of(p, target, shape);
        }, cancellationToken);

    [McpServerTool(Name = "duplicate_shape")]
    [Description("Copy a shape, on the same slide or onto another slide (copying to another slide uses the clipboard briefly and restores it). The copy keeps the original position unless left/top are given — handy for Morph transitions.")]
    public Task<string> DuplicateShape(
        [Description(Params.Slide)] int slide,
        [Description(Params.ShapeId)] int shapeId,
        [Description("Target slide; default the same slide.")] int? toSlide = null,
        float? left = null,
        float? top = null,
        [Description(Params.Presentation)] string? presentation = null,
        CancellationToken cancellationToken = default) =>
        ppt.RunAsync(presentation, p =>
        {
            var source = Ppt.GetSlide(p, slide);
            var shape = Ppt.GetShape(source, shapeId);
            var target = toSlide is { } index ? Ppt.GetSlide(p, index) : source;

            Shape copy;
            if (target.SlideID == source.SlideID)
            {
                copy = shape.Duplicate()[1];
            }
            else
            {
                copy = ShapeCopier.CopyTo(p, source, shape, target);
            }

            copy.Left = left ?? shape.Left;
            copy.Top = top ?? shape.Top;
            return ShapeResult.Of(p, target, copy);
        }, cancellationToken);

    [McpServerTool(Name = "delete_shape", Destructive = true)]
    [Description("Delete a shape from a slide.")]
    public Task<string> DeleteShape(
        [Description(Params.Slide)] int slide,
        [Description(Params.ShapeId)] int shapeId,
        [Description(Params.Presentation)] string? presentation = null,
        CancellationToken cancellationToken = default) =>
        ppt.RunAsync(presentation, p =>
        {
            var shape = Ppt.GetShape(Ppt.GetSlide(p, slide), shapeId);
            var name = shape.Name;
            shape.Delete();
            return $"Deleted shape {shapeId} ({name}) from slide {slide}.";
        }, cancellationToken);
}
