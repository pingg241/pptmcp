using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace PptMcp.Text;

/// <summary>
/// 解析好的轻量 markdown（写法见 <see cref="RichText"/>）：纯文本（段落间用 \r 分隔）、每段的缩进级别和项目符号、带局部样式的文字段。
/// </summary>
internal sealed partial record MarkdownDocument(string Text, List<MarkdownDocument.Paragraph> Paragraphs, List<MarkdownDocument.Run> Runs)
{
    private const string Escapable = "*[]{}()\\";

    public enum BulletKind
    {
        None,
        Unnumbered,
        Numbered,
    }

    public sealed record Paragraph(int Level, BulletKind Bullet);

    public sealed record Run(int Start, int Length, RunStyle Style);

    public bool HasBullets => Paragraphs.Any(p => p.Bullet != BulletKind.None);

    public bool HasLevels => Paragraphs.Any(p => p.Level > 1);

    public bool Uses(Func<RunStyle, bool> predicate) => Runs.Any(r => predicate(r.Style));

    /// <summary>每段的纯文本（不含格式标记），供 SmartArt 节点等只接受纯文本的场合使用。</summary>
    public string[] ParagraphTexts => Text.Split('\r');

    /// <summary>解析轻量 markdown；格式标记不成对时按字面文字处理。</summary>
    public static MarkdownDocument Parse(string markdown)
    {
        var normalized = ExpandMultilineSpans(markdown.Replace("\r\n", "\n").Replace('\r', '\n').TrimEnd('\n'));
        var lines = normalized.Split('\n');
        var text = new StringBuilder();
        var paragraphs = new List<Paragraph>();
        var runs = new List<Run>();

        for (var i = 0; i < lines.Length; i++)
        {
            if (i > 0)
            {
                text.Append('\r');
            }

            var line = lines[i].Replace("\t", "  ");
            var content = line.TrimStart(' ');
            var level = Math.Clamp((line.Length - content.Length) / 2 + 1, 1, 9);
            var bullet = BulletKind.None;

            if (content.StartsWith("- ") || content.StartsWith("* ") || content.StartsWith("• "))
            {
                bullet = BulletKind.Unnumbered;
                content = content[2..];
            }
            else if (NumberedPrefix().Match(content) is { Success: true } match)
            {
                bullet = BulletKind.Numbered;
                content = content[match.Length..];
            }

            paragraphs.Add(new Paragraph(level, bullet));
            ParseInline(content, RunStyle.Plain, text, runs);
        }

        return new MarkdownDocument(text.ToString(), paragraphs, runs);
    }

    private static void ParseInline(string content, RunStyle inherited, StringBuilder text, List<Run> runs)
    {
        var boldOpen = false;
        var italicOpen = false;
        var buffer = new StringBuilder();

        RunStyle Current() => inherited with { Bold = inherited.Bold || boldOpen, Italic = inherited.Italic || italicOpen };

        void Flush()
        {
            if (buffer.Length > 0)
            {
                AddRun(text, runs, buffer.ToString(), Current());
                buffer.Clear();
            }
        }

        var i = 0;
        while (i < content.Length)
        {
            var c = content[i];
            if (c == '\\' && i + 1 < content.Length && Escapable.Contains(content[i + 1]))
            {
                buffer.Append(content[i + 1]);
                i += 2;
                continue;
            }

            // 只有能找到配对的关闭标记时才当作格式，避免把 "5 * 3" 之类的字面星号吃掉
            if (string.CompareOrdinal(content, i, "**", 0, 2) == 0 && (boldOpen || Opens(content, i + 2, "**")))
            {
                Flush();
                boldOpen = !boldOpen;
                i += 2;
                continue;
            }

            if (c == '*' && (italicOpen || Opens(content, i + 1, "*")))
            {
                Flush();
                italicOpen = !italicOpen;
                i++;
                continue;
            }

            if (c == '[' && TryParseBracket(content, i, Current(), out var inner, out var innerStyle, out var end))
            {
                Flush();
                ParseInline(inner, innerStyle, text, runs);
                i = end;
                continue;
            }

            buffer.Append(c);
            i++;
        }

        Flush();
    }

    /// <summary>识别 [内容](网址) 或 [内容]{属性}；不符合格式时按字面文字处理。</summary>
    private static bool TryParseBracket(string s, int start, RunStyle current, out string inner, out RunStyle style, out int end)
    {
        inner = "";
        style = current;
        end = start;

        var close = FindClosing(s, start, '[', ']');
        if (close < 0 || close + 1 >= s.Length || s[close + 1] is not ('(' or '{'))
        {
            return false;
        }

        var open = s[close + 1];
        var argEnd = FindClosing(s, close + 1, open, open == '(' ? ')' : '}');
        if (argEnd < 0)
        {
            return false;
        }

        var argument = s[(close + 2)..argEnd].Trim();
        if (open == '(')
        {
            if (argument.Length == 0)
            {
                return false;
            }

            style = current with { Link = argument };
        }
        else if (!TryParseAttributes(argument, current, out style))
        {
            return false;
        }

        inner = s[(start + 1)..close];
        end = argEnd + 1;
        return true;
    }

    private static bool TryParseAttributes(string attributes, RunStyle current, out RunStyle style)
    {
        style = current;
        foreach (var token in attributes.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            var parts = token.Split('=', 2);
            var key = parts[0].ToLowerInvariant();
            var value = parts.Length > 1 ? parts[1] : null;
            switch (key)
            {
                case "color" when value != null:
                    style = style with { Color = ColorValue.Parse(value) };
                    break;
                case "size" when float.TryParse(value, CultureInfo.InvariantCulture, out var size):
                    style = style with { Size = size };
                    break;
                case "u" or "underline":
                    style = style with { Underline = true };
                    break;
                case "s" or "strike":
                    style = style with { Strike = true };
                    break;
                case "sup":
                    style = style with { Superscript = true };
                    break;
                case "sub":
                    style = style with { Subscript = true };
                    break;
                default:
                    return false;
            }
        }

        return true;
    }

    private static int FindClosing(string s, int openIndex, char open, char close)
    {
        var depth = 0;
        for (var i = openIndex; i < s.Length; i++)
        {
            if (s[i] == '\\')
            {
                i++;
                continue;
            }

            if (s[i] == open)
            {
                depth++;
            }
            else if (s[i] == close && --depth == 0)
            {
                return i;
            }
        }

        return -1;
    }

    private static void AddRun(StringBuilder text, List<Run> runs, string value, RunStyle style)
    {
        if (!style.IsPlain)
        {
            if (runs.Count > 0 && runs[^1] is var last && last.Style == style && last.Start + last.Length == text.Length)
            {
                runs[^1] = last with { Length = last.Length + value.Length };
            }
            else
            {
                runs.Add(new Run(text.Length, value.Length, style));
            }
        }

        text.Append(value);
    }

    private static bool Opens(string content, int after, string marker) =>
        after < content.Length && !char.IsWhiteSpace(content[after]) && content.IndexOf(marker, after, StringComparison.Ordinal) > after;

    /// <summary>
    /// 当模型写出跨行的 [第一行\n第二行]{size=16 color=dark2} 时，将其自动展开为每行独立的 [第一行]{...}\n[第二行]{...}，
    /// 避免按 \n 切分段落后中括号配对断裂导致字面输出 {size=16 color=dark2}。
    /// </summary>
    private static string ExpandMultilineSpans(string s)
    {
        if (!s.Contains('\n') || !s.Contains('['))
        {
            return s;
        }

        var sb = new StringBuilder(s.Length + 32);
        var i = 0;
        while (i < s.Length)
        {
            // Preserve escaping until ParseInline handles it; an escaped '[' cannot open a span.
            if (s[i] == '\\' && i + 1 < s.Length && Escapable.Contains(s[i + 1]))
            {
                sb.Append(s[i]).Append(s[i + 1]);
                i += 2;
                continue;
            }

            if (s[i] == '[' && FindClosing(s, i, '[', ']') is var close && close > i &&
                close + 1 < s.Length && s[close + 1] is ('(' or '{') &&
                FindClosing(s, close + 1, s[close + 1], s[close + 1] == '(' ? ')' : '}') is var argEnd && argEnd > close + 1)
            {
                var inner = s[(i + 1)..close];
                var suffix = s[(close + 1)..(argEnd + 1)];
                if (inner.Contains('\n'))
                {
                    var expandedInner = ExpandMultilineSpans(inner);
                    var subLines = expandedInner.Split('\n');
                    for (var k = 0; k < subLines.Length; k++)
                    {
                        if (k > 0)
                        {
                            sb.Append('\n');
                        }

                        var sub = subLines[k];
                        if (sub.Length > 0)
                        {
                            sb.Append('[').Append(sub).Append(']').Append(suffix);
                        }
                    }

                    i = argEnd + 1;
                    continue;
                }
            }

            sb.Append(s[i]);
            i++;
        }

        return sb.ToString();
    }

    [GeneratedRegex(@"^\d+[.)]\s+")]
    private static partial Regex NumberedPrefix();
}
