using System.Globalization;
using System.Text;

namespace PptMcp.Text;

// RichText 的读取方向：富文本 → 轻量 markdown
internal static partial class RichText
{
    /// <summary>读回的文本：markdown 里没标颜色、字号的文字，就是基准颜色、基准字号（get_slide 的 font）。</summary>
    internal sealed record ReadText(string Markdown, ColorValue? BaseColor, float? BaseSize);

    /// <summary>
    /// Apply 的逆操作：把文本转回同一种轻量 markdown，模型读到什么就能原样写回去。
    /// 只标记与基准不同的部分。基准和 Apply 写入时一样按字数取多数，所以读回的 markdown 写回去样式不变。
    /// </summary>
    /// <param name="isPlaceholder">占位符的基准字号按缩进级别分别取：母版里各级别本来就是不同字号，不算局部样式。</param>
    /// <param name="legacy">传入时读取文字超链接（较慢，只在幻灯片含超链接时传）。</param>
    public static ReadText ToMarkdown(TextRange2 range, bool isPlaceholder, TextRange? legacy = null)
    {
        var paragraphs = new List<(string Prefix, int Level, List<(string Text, RunStyle Style)> Runs)>();
        var paragraphCount = range.Paragraphs.Count;

        for (var i = 1; i <= paragraphCount; i++)
        {
            var para = range.Paragraphs[i, 1];
            var runs = new List<(string, RunStyle)>();
            var runCount = para.Runs.Count;
            for (var j = 1; j <= runCount; j++)
            {
                var run = para.Runs[j, 1];
                var text = run.Text.TrimEnd('\r').Replace('\v', '\n');
                if (text.Length == 0)
                {
                    continue;
                }

                // PowerPoint 会在西文和中文交界处断开 run（字体不同），样式相同就合并，免得一个标记被拆成两段
                var style = ReadStyle(run, legacy);
                if (runs.Count > 0 && runs[^1].Item2 == style)
                {
                    runs[^1] = (runs[^1].Item1 + text, style);
                }
                else
                {
                    runs.Add((text, style));
                }
            }

            var format = para.ParagraphFormat;
            var prefix = runs.Count == 0 ? ""
                : new string(' ', (format.IndentLevel - 1) * 2) + (!Ppt.IsTrue(format.Bullet.Visible) ? ""
                    : format.Bullet.Type == MsoBulletType.msoBulletNumbered ? "1. " : "- ");
            paragraphs.Add((prefix, format.IndentLevel, runs));
        }

        var all = paragraphs.SelectMany(p => p.Runs).Where(r => r.Text.Trim().Length > 0).ToList();
        var markBold = all.Any(r => r.Style.Bold) && !all.All(r => r.Style.Bold);
        var markItalic = all.Any(r => r.Style.Italic) && !all.All(r => r.Style.Italic);
        var markUnderline = all.Any(r => r.Style.Underline) && !all.All(r => r.Style.Underline);
        var mainColor = MostCommon(all, r => r.Style.Color);

        int SizeGroup(int level) => isPlaceholder ? level : 1;
        var mainSizes = paragraphs
            .GroupBy(p => SizeGroup(p.Level))
            .ToDictionary(g => g.Key, g => MostCommon(g.SelectMany(p => p.Runs).Where(r => r.Text.Trim().Length > 0).ToList(), r => r.Style.Size));

        var lines = paragraphs.Select(p =>
        {
            var mainSize = mainSizes[SizeGroup(p.Level)];
            var line = new StringBuilder(p.Prefix);
            var bold = false;
            var italic = false;
            foreach (var (text, style) in p.Runs)
            {
                // 纯空白的片段保持当前粗斜体状态，避免生成 "** **"
                if (text.Trim().Length > 0)
                {
                    var wantBold = markBold && style.Bold;
                    var wantItalic = markItalic && style.Italic;
                    if (italic && (!wantItalic || bold != wantBold))
                    {
                        line.Append('*');
                        italic = false;
                    }

                    if (bold != wantBold)
                    {
                        line.Append("**");
                        bold = wantBold;
                    }

                    if (italic != wantItalic)
                    {
                        line.Append('*');
                        italic = wantItalic;
                    }
                }

                line.Append(Span(text, style, mainColor, mainSize, markUnderline));
            }

            if (italic)
            {
                line.Append('*');
            }

            if (bold)
            {
                line.Append("**");
            }

            return line.ToString();
        });

        var baseSize = paragraphs.Count == 0 ? null : mainSizes[SizeGroup(paragraphs[0].Level)];
        return new ReadText(string.Join("\n", lines), mainColor, baseSize);
    }

    private static RunStyle ReadStyle(TextRange2 run, TextRange? legacy)
    {
        var font = run.Font;
        return new RunStyle(
            Bold: Ppt.IsTrue(font.Bold),
            Italic: Ppt.IsTrue(font.Italic),
            Color: ColorValue.Read(font.Fill.ForeColor),
            Size: font.Size,
            Underline: font.UnderlineStyle is not (MsoTextUnderlineType.msoNoUnderline or MsoTextUnderlineType.msoUnderlineMixed),
            Strike: font.Strike is MsoTextStrike.msoSingleStrike or MsoTextStrike.msoDoubleStrike,
            Superscript: Ppt.IsTrue(font.Superscript),
            Subscript: Ppt.IsTrue(font.Subscript),
            Link: legacy == null ? null : Ppt.Try(() =>
            {
                var action = legacy.Characters(run.Start, run.Length).ActionSettings[PpMouseActivation.ppMouseClick];
                return action.Action == PpActionType.ppActionHyperlink && !string.IsNullOrEmpty(action.Hyperlink.Address)
                    ? action.Hyperlink.Address
                    : null;
            }));
    }

    private static string Span(string text, RunStyle style, ColorValue? mainColor, float? mainSize, bool markUnderline)
    {
        var content = Escape(text);
        if (style.Link != null)
        {
            return $"[{content}]({style.Link})";
        }

        var attributes = new List<string>();
        if (style.Color is { } color && color != mainColor)
        {
            attributes.Add("color=" + color);
        }

        if (style.Size is { } size && size != mainSize)
        {
            attributes.Add("size=" + size.ToString(CultureInfo.InvariantCulture));
        }

        if (markUnderline && style.Underline)
        {
            attributes.Add("u");
        }

        if (style.Strike)
        {
            attributes.Add("s");
        }

        if (style.Superscript)
        {
            attributes.Add("sup");
        }

        if (style.Subscript)
        {
            attributes.Add("sub");
        }

        return attributes.Count == 0 ? content : $"[{content}]{{{string.Join(' ', attributes)}}}";
    }

    private static string Escape(string text)
    {
        var escaped = text.Replace("*", "\\*");
        return escaped.Contains("](") || escaped.Contains("]{") ? escaped.Replace("[", "\\[") : escaped;
    }

    // 按非空白字数取多数，和 Apply 写入时的基准（Dominant）算法一致
    private static T? MostCommon<T>(List<(string Text, RunStyle Style)> runs, Func<(string Text, RunStyle Style), T?> key) where T : struct =>
        runs.Where(r => key(r) != null)
            .GroupBy(r => key(r)!.Value)
            .OrderByDescending(g => g.Sum(r => VisibleLength(r.Text)))
            .Select(g => (T?)g.Key)
            .FirstOrDefault();

    private static int VisibleLength(string text) => text.Count(c => !char.IsWhiteSpace(c));
}
