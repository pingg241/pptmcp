using System.Text.Json;

namespace PptMcp.Images;

/// <summary>一轮 codex exec 的结果：会话 id（生成的图按它归档）、最后一条回复、出错原因和提示。</summary>
internal sealed class CodexRun
{
    public string? ThreadId { get; private set; }

    public string? LastMessage { get; private set; }

    /// <summary>让这一轮失败的错误（turn.failed、顶层 error、超时）。</summary>
    public List<string> Errors { get; } = [];

    /// <summary>不影响运行的提示（error 类型的条目，如配置里有不认识的设置）。</summary>
    public List<string> Notices { get; } = [];

    public string StdErr { get; set; } = "";

    // 事件形如 {"type":"thread.started","thread_id":…}、{"type":"item.completed","item":{"type":"agent_message","text":…}}、{"type":"turn.failed","error":{"message":…}}
    public void Read(string line)
    {
        try
        {
            using var document = JsonDocument.Parse(line);
            Read(document.RootElement);
        }
        catch (JsonException)
        {
            // 不是 JSON 的行（启动提示之类）跳过
        }
    }

    private void Read(JsonElement root)
    {
        switch (Text(root, "type"))
        {
            case "thread.started":
                ThreadId = Text(root, "thread_id");
                break;
            case "turn.failed" when root.TryGetProperty("error", out var error):
                Add(Errors, Text(error, "message"));
                break;
            case "error":
                Add(Errors, Text(root, "message"));
                break;
            case "item.completed" when root.TryGetProperty("item", out var item):
                if (Text(item, "type") == "agent_message")
                {
                    LastMessage = Text(item, "text");
                }
                else if (Text(item, "type") == "error")
                {
                    Add(Notices, Text(item, "message"));
                }

                break;
        }
    }

    private static void Add(List<string> list, string? message)
    {
        if (!string.IsNullOrWhiteSpace(message) && !list.Contains(message))
        {
            list.Add(message);
        }
    }

    private static string? Text(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;
}
