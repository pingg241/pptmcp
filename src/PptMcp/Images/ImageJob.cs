namespace PptMcp.Images;

/// <summary>一张待生成的图：校验过的目标路径、比例、要改的原图，以及交给 codex 的完整提示词。</summary>
internal sealed record ImageJob(string Target, AspectRatio Aspect, string? Source, string Prompt)
{
    public const int MaxImages = 8;

    private static readonly string[] SourceTypes = [".png", ".jpg", ".jpeg", ".webp"];

    /// <summary>先把整批参数校验完再动手；目标文件已存在（或同一批里重名）时改用 -2、-3… 后缀，不覆盖。</summary>
    public static List<ImageJob> Plan(IReadOnlyList<ImageSpec>? specs, string? style)
    {
        if (specs is not { Count: > 0 and <= MaxImages })
        {
            throw new McpException($"Give 1–{MaxImages} images per call.");
        }

        var reserved = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        return specs.Select(spec =>
        {
            if (string.IsNullOrWhiteSpace(spec.Prompt))
            {
                throw new McpException("Every image needs a prompt.");
            }

            if (!Path.IsPathFullyQualified(spec.Path) || !Path.GetExtension(spec.Path).Equals(".png", StringComparison.OrdinalIgnoreCase))
            {
                throw new McpException($"path '{spec.Path}' must be an absolute path ending in .png.");
            }

            var source = spec.Source is { Length: > 0 } s ? CheckSource(s) : null;
            var aspect = AspectRatio.Parse(spec.Aspect);
            var target = Free(Path.GetFullPath(spec.Path), reserved);
            reserved.Add(target);
            return new ImageJob(target, aspect, source, Compose(spec, style?.Trim(), aspect, source != null));
        }).ToList();
    }

    private static string CheckSource(string source)
    {
        if (!Path.IsPathFullyQualified(source) || !File.Exists(source) ||
            !SourceTypes.Contains(Path.GetExtension(source), StringComparer.OrdinalIgnoreCase))
        {
            throw new McpException($"source '{source}' must be the absolute path of an existing png, jpg or webp image.");
        }

        return Path.GetFullPath(source);
    }

    // codex 是会执行命令的智能体：只让它调一次内置的 image_gen，不碰文件；画面里的字一律不要，字放在幻灯片上
    private static string Compose(ImageSpec spec, string? style, AspectRatio aspect, bool edit)
    {
        var lines = new List<string>
        {
            $"Call your built-in image_gen tool exactly once to {(edit ? "edit the attached image as described below" : "create the image below")}, then reply \"done\". " +
            "Do not run shell commands, read or write files, or use skills.",
            "",
            $"{(edit ? "Edit" : "Image")}: {spec.Prompt.Trim()}",
        };
        if (!string.IsNullOrEmpty(style))
        {
            lines.Add($"Style: {style}");
        }

        lines.Add(spec.Transparent == true
            ? $"Aspect ratio: {aspect}. The background must be genuinely transparent (real alpha channel): an isolated cutout, no paper, ground, frame or shadow."
            : $"Aspect ratio: {aspect}, the picture filling the whole frame edge to edge (no border, frame or mockup).");
        lines.Add("No text, letters, numbers, captions, logos, signatures or watermarks anywhere in the image.");
        return string.Join('\n', lines);
    }

    private static string Free(string path, HashSet<string> reserved)
    {
        var folder = Path.GetDirectoryName(path)!;
        var name = Path.GetFileNameWithoutExtension(path);
        var candidate = path;
        for (var n = 2; File.Exists(candidate) || reserved.Contains(candidate); n++)
        {
            candidate = Path.Combine(folder, $"{name}-{n}.png");
        }

        return candidate;
    }
}
