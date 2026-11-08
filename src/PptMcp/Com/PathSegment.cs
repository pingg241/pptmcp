using System.Text.Json;

namespace PptMcp.Com;

/// <summary>com_invoke 路径里的一段：成员名和括号里的参数（JSON 字面量）。</summary>
internal sealed record PathSegment(string Name, JsonElement[] Args)
{
    /// <summary>解析 Name(arg, …).Name… 形式的路径。</summary>
    public static List<PathSegment> Parse(string path)
    {
        var segments = new List<PathSegment>();
        var i = 0;
        path = path.Trim();
        while (i < path.Length)
        {
            var start = i;
            while (i < path.Length && (char.IsLetterOrDigit(path[i]) || path[i] == '_'))
            {
                i++;
            }

            if (i == start)
            {
                throw new McpException($"Invalid path '{path}' at position {i}: expected a member name.");
            }

            var name = path[start..i];
            var args = Array.Empty<JsonElement>();
            if (i < path.Length && path[i] == '(')
            {
                var close = FindClosingParen(path, i);
                var inner = path[(i + 1)..close];
                try
                {
                    args = string.IsNullOrWhiteSpace(inner) ? [] : JsonDocument.Parse($"[{inner}]").RootElement.EnumerateArray().Select(e => e.Clone()).ToArray();
                }
                catch (JsonException)
                {
                    throw new McpException($"Invalid arguments '({inner})' in path. Arguments are JSON literals: numbers, \"strings\", true/false, null.");
                }

                i = close + 1;
            }

            segments.Add(new PathSegment(name, args));
            if (i < path.Length)
            {
                if (path[i] != '.')
                {
                    throw new McpException($"Invalid path '{path}' at position {i}: expected '.'.");
                }

                i++;
            }
        }

        return segments;
    }

    private static int FindClosingParen(string path, int open)
    {
        var depth = 0;
        var inString = false;
        for (var i = open; i < path.Length; i++)
        {
            var c = path[i];
            if (inString)
            {
                if (c == '\\')
                {
                    i++;
                }
                else if (c == '"')
                {
                    inString = false;
                }
            }
            else if (c == '"')
            {
                inString = true;
            }
            else if (c == '(')
            {
                depth++;
            }
            else if (c == ')' && --depth == 0)
            {
                return i;
            }
        }

        throw new McpException($"Unbalanced parentheses in path '{path}'.");
    }
}
