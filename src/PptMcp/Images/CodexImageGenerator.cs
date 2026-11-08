using System.Buffers.Binary;

namespace PptMcp.Images;

/// <summary>
/// 用 Codex CLI 内置的 image_gen 生图：每张图跑一轮 codex exec，生成的文件存在 $CODEX_HOME/generated_images/&lt;会话 id&gt;/ 下，
/// 取出来挪到目标路径。同时最多跑 4 轮，单张最多等 5 分钟。
/// </summary>
internal static class CodexImageGenerator
{
    private static readonly SemaphoreSlim Slots = new(4);
    private static readonly TimeSpan Timeout = TimeSpan.FromMinutes(5);

    public static async Task<GeneratedImage> GenerateAsync(string codex, ImageJob job, CancellationToken cancellationToken)
    {
        await Slots.WaitAsync(cancellationToken);
        try
        {
            var folder = Path.GetDirectoryName(job.Target)!;
            Directory.CreateDirectory(folder);
            var run = await CodexCli.ExecAsync(codex, job.Prompt, job.Source is { } source ? [source] : [], folder, Timeout, cancellationToken);
            if (Produced(run) is not { } file)
            {
                return new(job, null, Explain(run));
            }

            File.Move(file, job.Target);
            DeleteIfEmpty(Path.GetDirectoryName(file)!);
            return new(job, PngSize(job.Target), null);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception)
        {
            return new(job, null, e.Message);
        }
        finally
        {
            Slots.Release();
        }
    }

    private static string? Produced(CodexRun run)
    {
        var folder = run.ThreadId is { } id ? Path.Combine(CodexCli.Home, "generated_images", id) : null;
        return folder != null && Directory.Exists(folder)
            ? Directory.GetFiles(folder, "*.png").OrderByDescending(File.GetLastWriteTimeUtc).FirstOrDefault()
            : null;
    }

    // 没出图时给出最有用的一条原因：codex 报的错 → 它最后的回复（比如当前模型没有生图工具）→ 提示 → 标准错误
    private static string Explain(CodexRun run)
    {
        var reason = run.Errors.FirstOrDefault() ?? run.LastMessage ?? run.Notices.FirstOrDefault() ?? Tail(run.StdErr);
        return string.IsNullOrWhiteSpace(reason)
            ? "Codex finished without producing an image."
            : $"Codex produced no image: {reason.Trim()}";
    }

    private static string Tail(string text) => text.Length <= 400 ? text : "…" + text[^400..];

    private static void DeleteIfEmpty(string folder)
    {
        if (!Directory.EnumerateFileSystemEntries(folder).Any())
        {
            Directory.Delete(folder);
        }
    }

    // PNG 的 IHDR 紧跟在 8 字节签名后：长度、类型各 4 字节，然后是大端的宽、高
    private static (int Width, int Height)? PngSize(string path)
    {
        Span<byte> header = stackalloc byte[24];
        using var stream = File.OpenRead(path);
        if (stream.ReadAtLeast(header, header.Length, throwOnEndOfStream: false) < header.Length || header[12] != 'I' || header[13] != 'H' || header[14] != 'D' || header[15] != 'R')
        {
            return null;
        }

        return (BinaryPrimitives.ReadInt32BigEndian(header[16..]), BinaryPrimitives.ReadInt32BigEndian(header[20..]));
    }
}

/// <summary>一张图的结果：像素尺寸，或没生成出来的原因。</summary>
internal sealed record GeneratedImage(ImageJob Job, (int Width, int Height)? Pixels, string? Error);
