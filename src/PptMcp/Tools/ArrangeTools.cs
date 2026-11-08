using ModelContextProtocol.Server;

namespace PptMcp.Tools;

[McpServerToolType]
public sealed class ArrangeTools(PowerPointSession ppt)
{
    [McpServerTool(Name = "arrange_shapes")]
    [Description("Align, distribute, group or ungroup shapes. Align/distribute act relative to each other, or to the slide when relativeToSlide is true (needed for a single shape).")]
    public Task<string> ArrangeShapes(
        [Description(Params.Slide)] int slide,
        [Description("Ids of top-level shapes (one group id for ungroup).")] int[] shapeIds,
        [Description("alignLeft | alignCenter | alignRight | alignTop | alignMiddle | alignBottom | distributeHorizontally | distributeVertically | group | ungroup")] string action,
        bool relativeToSlide = false,
        [Description("Name for the new group.")] string? groupName = null,
        [Description(Params.Presentation)] string? presentation = null,
        CancellationToken cancellationToken = default) =>
        ppt.RunAsync(presentation, p =>
        {
            var target = Ppt.GetSlide(p, slide);
            var key = action.ToLowerInvariant();

            if (key == "ungroup")
            {
                if (shapeIds.Length != 1)
                {
                    throw new McpException("ungroup takes exactly one group id.");
                }

                var group = Ppt.GetShape(target, shapeIds[0]);
                if (group.Type != MsoShapeType.msoGroup)
                {
                    throw new McpException($"Shape {shapeIds[0]} is not a group.");
                }

                var ids = new List<int>();
                foreach (Shape child in group.Ungroup())
                {
                    ids.Add(child.Id);
                }

                return $"Ungrouped into shapes {string.Join(", ", ids)}.";
            }

            var range = target.Shapes.Range(TopLevelIndexes(target, shapeIds));
            var relative = Ppt.Tri(relativeToSlide);
            switch (key)
            {
                case "group":
                    var grouped = range.Group();
                    if (groupName != null)
                    {
                        grouped.Name = groupName;
                    }

                    return ShapeResult.Of(p, target, grouped);
                case "distributehorizontally":
                    range.Distribute(MsoDistributeCmd.msoDistributeHorizontally, relative);
                    break;
                case "distributevertically":
                    range.Distribute(MsoDistributeCmd.msoDistributeVertically, relative);
                    break;
                default:
                    range.Align(key switch
                    {
                        "alignleft" => MsoAlignCmd.msoAlignLefts,
                        "aligncenter" => MsoAlignCmd.msoAlignCenters,
                        "alignright" => MsoAlignCmd.msoAlignRights,
                        "aligntop" => MsoAlignCmd.msoAlignTops,
                        "alignmiddle" => MsoAlignCmd.msoAlignMiddles,
                        "alignbottom" => MsoAlignCmd.msoAlignBottoms,
                        _ => throw new McpException($"Unknown action '{action}'."),
                    }, relative);
                    break;
            }

            Ppt.ShowSlide(p, target.SlideIndex);
            return Json.Serialize(shapeIds.Select(id => ShapeDescriber.Describe(Ppt.GetShape(target, id))).Select(s => new { s.Id, s.Name, s.Left, s.Top, s.Width, s.Height }));
        }, cancellationToken);

    // Shapes.Range 只接受顶层形状的序号（或名称，但名称可能重复）
    private static object[] TopLevelIndexes(Slide slide, int[] shapeIds)
    {
        var indexes = new List<object>();
        foreach (var id in shapeIds)
        {
            var found = false;
            for (var i = 1; i <= slide.Shapes.Count; i++)
            {
                if (slide.Shapes[i].Id == id)
                {
                    indexes.Add(i);
                    found = true;
                    break;
                }
            }

            if (!found)
            {
                throw new McpException($"Shape id {id} is not a top-level shape on slide {slide.SlideIndex}.");
            }
        }

        return indexes.Count > 0 ? indexes.ToArray() : throw new McpException("shapeIds is empty.");
    }
}
