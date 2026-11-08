using System.Diagnostics;
using ModelContextProtocol.Server;
using PptMcp.Images;

namespace PptMcp.Tools;

[McpServerToolType]
public static class ImageTools
{
    private static readonly TimeSpan ProgressInterval = TimeSpan.FromSeconds(10);

    private const string NotInstalled =
        "generate_images needs the Codex CLI (OpenAI's codex), which is not on PATH. Install it with `npm install -g @openai/codex` and sign in with `codex login`. " +
        "Until then, build the visual from type, color fields and shapes, or use pictures the user provides.";

    [McpServerTool(Name = "generate_images", Destructive = false, OpenWorld = true)]
    [Description(
        "Generate pictures with the image model of the Codex CLI installed on this machine (OpenAI's codex, signed in): documentary photos, prints and " +
        "illustrations to place on slides; paper, cloth or material textures and pale versions of a picture to use as slide or master backgrounds " +
        "(background = the PNG path); transparent cutouts to scatter as decoration; or a transformed copy of an existing image (source). " +
        "The images of one call are made in parallel, usually 40–90 s in total; progress is reported meanwhile. " +
        "Returns the saved PNG paths: place each at the aspect it was made for, then render_slide to check it.")]
    public static async Task<string> GenerateImages(
        [Description("The pictures to generate, 1–8.")] ImageSpec[] images,
        [Description("Optional style line added to every prompt so the deck's pictures read as one series, e.g. 'two-color woodcut print, indigo ink on warm off-white paper'.")]
        string? style = null,
        IProgress<ProgressNotificationValue>? progress = null,
        CancellationToken cancellationToken = default)
    {
        var jobs = ImageJob.Plan(images, style);
        var codex = CodexCli.Find() ?? throw new McpException(NotInstalled);

        var watch = Stopwatch.StartNew();
        var tasks = jobs.Select(job => CodexImageGenerator.GenerateAsync(codex, job, cancellationToken)).ToList();
        var all = Task.WhenAll(tasks);

        // 生图要一两分钟：定时报进度，客户端（如 pi）收到进度会重新计时，不会中途超时
        while (await Task.WhenAny(all, Task.Delay(ProgressInterval, cancellationToken)) != all)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var done = tasks.Count(t => t.IsCompleted);
            progress?.Report(new() { Progress = done, Total = tasks.Count, Message = $"{done} of {tasks.Count} images ready after {watch.Elapsed.TotalSeconds:0} s" });
        }

        var results = await all;
        var made = results.Count(r => r.Error == null);
        var lines = results.Select(r => r.Error == null
            ? $"- {r.Job.Target} ({(r.Pixels is { } px ? $"{px.Width}x{px.Height} px, " : "")}{r.Job.Aspect})"
            : $"- {r.Job.Target}: failed. {r.Error}");
        var report = $"Generated {made} of {results.Length} images in {watch.Elapsed.TotalSeconds:0} s:\n{string.Join('\n', lines)}";
        if (made == 0)
        {
            throw new McpException(report);
        }

        return report + "\nUse each at the aspect it was made for: an image element with both width and height (full bleed or filling its box, no border or shadow), " +
            "a slide or master background (background = the path), or a 'Decor …' image with only width for cutouts; then render_slide to check that text on or beside it stays legible.";
    }
}
