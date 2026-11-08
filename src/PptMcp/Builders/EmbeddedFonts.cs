using System.IO.Compression;
using System.Xml.Linq;
using PptMcp.Gvml;

namespace PptMcp.Builders;

/// <summary>
/// 嵌入字体保存后，核对文件里实际嵌进去了哪些字体。PowerPoint 只能嵌入 TrueType 字体，.otf（如常见的思源宋体）会被悄悄跳过；
/// COM 的 Font.Embedded / Embeddable 也不可靠（实测已嵌入的字体报未嵌入、.otf 报可嵌入），所以直接读保存好的文件。
/// </summary>
internal static class EmbeddedFonts
{
    /// <summary>附在保存结果后面的说明：嵌入了哪些字体、文稿用到的哪些字体没嵌进去。.ppt 不是 zip 包，不核对。</summary>
    public static string Report(Presentation p, string path)
    {
        if (Path.GetExtension(path).Equals(".ppt", StringComparison.OrdinalIgnoreCase))
        {
            return "";
        }

        var embedded = Read(path);

        // 文件里记录的可能是另一个名字（主题写 DengXian，文件里是 等线），按规范名比
        var embeddedNames = embedded.Select(FontNames.Canonical).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var missing = UsedFonts(p).Where(name => !embeddedNames.Contains(FontNames.Canonical(name))).Distinct().ToList();
        var report = $" Embedded fonts: {(embedded.Count == 0 ? "none" : string.Join(", ", embedded))}.";
        return missing.Count == 0 ? report : report +
            $" Not embedded: {string.Join(", ", missing)}. PowerPoint skips OpenType .otf fonts (such as the usual 思源 / Source Han builds) " +
            "and fonts whose license forbids embedding, so computers without them show a substitute font. " +
            "Switch to an installed TrueType font (.ttf/.ttc), or hand over a PDF.";
    }

    private static List<string> Read(string path)
    {
        using var zip = new ZipArchive(new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete), ZipArchiveMode.Read);
        if (zip.GetEntry("ppt/presentation.xml") is not { } entry)
        {
            return [];
        }

        using var stream = entry.Open();
        return XDocument.Load(stream).Descendants(OpenXml.P + "embeddedFont")
            .Select(f => (string?)f.Element(OpenXml.P + "font")?.Attribute("typeface"))
            .OfType<string>()
            .Distinct()
            .ToList();
    }

    // 主题字体的引用（+mj-lt、+mn-ea 等）不是字体名，跳过
    private static IEnumerable<string> UsedFonts(Presentation p)
    {
        var names = new List<string>();
        foreach (Font font in p.Fonts)
        {
            if (!font.Name.StartsWith('+'))
            {
                names.Add(font.Name);
            }
        }

        return names;
    }
}
