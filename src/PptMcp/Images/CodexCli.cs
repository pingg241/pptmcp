using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace PptMcp.Images;

/// <summary>
/// 本机的 Codex CLI（OpenAI 的 codex）：在 PATH 上找到它，用 codex exec 以非交互方式跑一轮，收集 --json 输出的事件。
/// 提示词走标准输入，不经命令行转义；只读沙箱，并关掉用户配置里的 MCP 服务器，免得每轮都白白启动一遍。
/// </summary>
internal static class CodexCli
{
    private static readonly string[] Arguments =
    [
        "exec", "--skip-git-repo-check", "--ephemeral", "--sandbox", "read-only", "--color", "never", "--json",
        "-c", "model_reasoning_effort=low", "-c", "mcp_servers={}",
    ];

    /// <summary>codex 可执行文件的完整路径；没装时为 null。</summary>
    public static string? Find()
    {
        var dirs = (Environment.GetEnvironmentVariable("PATH") ?? "")
            .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        foreach (var dir in dirs)
        {
            var exe = Path.Combine(dir, "codex.exe");
            if (File.Exists(exe))
            {
                return exe;
            }

            var script = Path.Combine(dir, "codex.cmd");
            if (File.Exists(script))
            {
                return NpmNative(dir) ?? script;
            }
        }

        return null;
    }

    /// <summary>Codex 的数据目录：CODEX_HOME，默认 ~/.codex。</summary>
    public static string Home =>
        Environment.GetEnvironmentVariable("CODEX_HOME") is { Length: > 0 } home
            ? home
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".codex");

    /// <param name="images">附在提示词上的图片（要编辑的原图）。</param>
    public static async Task<CodexRun> ExecAsync(string codex, string prompt, IEnumerable<string> images, string workingDirectory, TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        var utf8 = new UTF8Encoding(false);
        var start = new ProcessStartInfo(codex)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            WorkingDirectory = workingDirectory,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardInputEncoding = utf8,
            StandardOutputEncoding = utf8,
            StandardErrorEncoding = utf8,
        };

        // --image 能跟多个值，写成 --image=路径 才不会把后面表示"提示词读标准输入"的 - 也当成图片
        foreach (var argument in Arguments.Concat(images.Select(image => $"--image={image}")).Append("-"))
        {
            start.ArgumentList.Add(argument);
        }

        using var process = Process.Start(start) ?? throw new McpException($"Could not start {codex}.");
        var stderr = process.StandardError.ReadToEndAsync(CancellationToken.None);
        try
        {
            await process.StandardInput.WriteAsync(prompt);
            process.StandardInput.Close();
        }
        catch (IOException)
        {
            // codex 一启动就退出了（比如不认识的参数），原因在标准错误里
        }

        var run = new CodexRun();
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(timeout);
        try
        {
            while (await process.StandardOutput.ReadLineAsync(deadline.Token) is { } line)
            {
                run.Read(line);
            }

            await process.WaitForExitAsync(deadline.Token);
        }
        catch (OperationCanceledException)
        {
            process.Kill(entireProcessTree: true);
            cancellationToken.ThrowIfCancellationRequested();
            run.Errors.Add($"Codex did not finish within {timeout.TotalMinutes:0} minutes.");
        }

        run.StdErr = (await stderr).Trim();
        return run;
    }

    // npm 装的 codex.cmd 只是用 node 转一道，去启动平台包 vendor 目录里的 codex.exe。直接调它：
    // 参数（图片路径）不经过 cmd 的转义，也省一次 node 启动。找不到时退回 codex.cmd
    private static string? NpmNative(string npmDir)
    {
        var (package, triple) = RuntimeInformation.OSArchitecture == Architecture.Arm64
            ? ("codex-win32-arm64", "aarch64-pc-windows-msvc")
            : ("codex-win32-x64", "x86_64-pc-windows-msvc");
        var modules = Path.Combine(npmDir, "node_modules", "@openai");
        string[] vendors =
        [
            Path.Combine(modules, "codex", "node_modules", "@openai", package, "vendor"),
            Path.Combine(modules, package, "vendor"),
            Path.Combine(modules, "codex", "vendor"),
        ];
        return vendors.Select(vendor => Path.Combine(vendor, triple, "bin", "codex.exe")).FirstOrDefault(File.Exists);
    }
}
