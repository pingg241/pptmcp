using System.Text.Json;
using ModelContextProtocol.Server;
using PptMcp.Com;

namespace PptMcp.Tools;

[McpServerToolType]
public sealed class ComTools(PowerPointSession ppt)
{
    [McpServerTool(Name = "com_invoke", Destructive = true)]
    [Description(
        "Escape hatch to the full PowerPoint object model (same API as VBA) for anything the other tools don't cover. " +
        "Paths start from the current presentation, or from 'Application'; arguments are JSON literals, e.g. " +
        "'Slides(2).Shapes(\"Title 1\").TextFrame2.TextRange.Font.Glow.Radius', 'SlideMaster.CustomLayouts(2).Name', " +
        "'Application.ActiveWindow.ViewType', 'Slides(1).Shapes.AddShape(1, 10, 10, 50, 50)'. " +
        "action get evaluates the path (methods in it are called) and returns the value or a summary of the object; " +
        "set assigns value to the last property; members lists an object's properties (with current values) and methods. " +
        "A string argument or value starting with '=' is a path to an object, e.g. \"=SlideMaster.CustomLayouts(7)\". " +
        "null skips an optional argument. A JSON array is passed as an array, e.g. Shapes.Range([\"A\",\"B\"]); an array of equal-length number arrays " +
        "becomes a 2-D point array, e.g. Shapes.AddPolyline([[0,0],[120,0],[60,90],[0,0]]). Members that run macros or quit PowerPoint are blocked.")]
    public Task<string> ComInvoke(
        [Description("Object model path.")] string path,
        [Description("get | set | members")] string action = "get",
        [Description("For set: the new value (number, string, boolean, or \"=path\" to an object).")] JsonElement? value = null,
        [Description(Params.Presentation)] string? presentation = null,
        CancellationToken cancellationToken = default) =>
        ppt.RunAsync(app =>
        {
            var invoker = new ComInvoker(app, () => ppt.Resolve(app, presentation));
            object? result = action.ToLowerInvariant() switch
            {
                "get" or "call" => invoker.Get(path),
                "set" => invoker.Set(path, value ?? throw new McpException("set needs a value.")),
                "members" => invoker.Members(path),
                _ => throw new McpException($"Unknown action '{action}'. Use get, set or members."),
            };
            return Json.Serialize(new { path, result });
        }, cancellationToken);
}
