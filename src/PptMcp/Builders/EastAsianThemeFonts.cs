using System.Xml.Linq;
using PptMcp.Gvml;
using ThemeFontScheme = Microsoft.Office.Core.ThemeFontScheme;

namespace PptMcp.Builders;

/// <summary>
/// 设置主题的东亚字体。主题除了通用的东亚字体（a:ea），还按脚本单独指定了简体、繁体、日文、韩文字体
/// （a:font script="Hans" 等），PowerPoint 排中文时优先用后者，而 COM 只能改前者。
/// 所以把字体方案存成 XML，两处一起改掉后再载回。
/// </summary>
internal static class EastAsianThemeFonts
{
    private static readonly string[] Scripts = ["Hans", "Hant", "Jpan", "Hang"];

    public static void Set(ThemeFontScheme scheme, string? major, string? minor)
    {
        if (major == null && minor == null)
        {
            return;
        }

        var path = Path.Combine(Path.GetTempPath(), $"pptmcp-fonts-{Guid.NewGuid():N}.xml");
        try
        {
            scheme.Save(path);
            var xml = XDocument.Load(path);
            Replace(xml.Root!.Element(OpenXml.A + "majorFont"), major);
            Replace(xml.Root!.Element(OpenXml.A + "minorFont"), minor);
            xml.Save(path);
            scheme.Load(path);
        }
        finally
        {
            File.Delete(path);
        }
    }

    private static void Replace(XElement? fonts, string? name)
    {
        if (fonts == null || name == null)
        {
            return;
        }

        fonts.Element(OpenXml.A + "ea")?.SetAttributeValue("typeface", name);
        foreach (var font in fonts.Elements(OpenXml.A + "font").Where(f => Scripts.Contains((string?)f.Attribute("script"))))
        {
            font.SetAttributeValue("typeface", name);
        }
    }
}
