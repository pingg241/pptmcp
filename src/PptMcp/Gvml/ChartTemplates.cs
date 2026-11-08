using System.IO.Compression;
using System.Reflection;
using System.Xml.Linq;

namespace PptMcp.Gvml;

/// <summary>内置的图表模板（tools/ChartTemplates 从 PowerPoint 原生图表采集）：每种图表的 XML、样式和配色部件，以及一份主题。</summary>
internal static class ChartTemplates
{
    private static readonly Lazy<Dictionary<string, byte[]>> Parts = new(() =>
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("chart-templates.zip")!;
        using var zip = new ZipArchive(stream, ZipArchiveMode.Read);
        var parts = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
        foreach (var entry in zip.Entries)
        {
            using var input = entry.Open();
            using var memory = new MemoryStream();
            input.CopyTo(memory);
            parts[entry.FullName] = memory.ToArray();
        }

        return parts;
    });

    public static byte[] Theme => Parts.Value["theme.xml"];

    public static bool Has(string name) => Parts.Value.ContainsKey($"{name}/chart.xml") || Parts.Value.ContainsKey($"{name}/chartEx.xml");

    public static bool IsModern(string name) => Parts.Value.ContainsKey($"{name}/chartEx.xml");

    public static XDocument Chart(string name)
    {
        using var stream = new MemoryStream(Parts.Value[IsModern(name) ? $"{name}/chartEx.xml" : $"{name}/chart.xml"]);
        return OpenXml.Load(stream);
    }

    public static byte[] Style(string name) => Parts.Value[$"{name}/style.xml"];

    public static byte[] Colors(string name) => Parts.Value[$"{name}/colors.xml"];
}
