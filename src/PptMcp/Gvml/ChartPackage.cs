using System.Xml.Linq;

namespace PptMcp.Gvml;

/// <summary>新建图表的 GVML 包：图表 XML 加上模板的样式和配色部件，不带工作簿。</summary>
internal static class ChartPackage
{
    public const float EmuPerPoint = 12700;

    private const string ChartType = "http://schemas.openxmlformats.org/officeDocument/2006/relationships/chart";
    private const string ChartexType = "http://schemas.microsoft.com/office/2014/relationships/chartEx";
    private const string StyleType = "http://schemas.microsoft.com/office/2011/relationships/chartStyle";
    private const string ColorsType = "http://schemas.microsoft.com/office/2011/relationships/chartColorStyle";
    private static readonly XNamespace A = OpenXml.A;
    private static readonly XNamespace R = OpenXml.R;

    public static byte[] Build(string template, XDocument chart, float left, float top, float width, float height)
    {
        var modern = ChartTemplates.IsModern(template);
        var part = modern ? "clipboard/charts/chartEx1.xml" : "clipboard/charts/chart1.xml";
        var package = new GvmlPackage();
        package.AddPart(part, chart, modern ? "application/vnd.ms-office.chartex+xml" : "application/vnd.openxmlformats-officedocument.drawingml.chart+xml");
        package.AddPart("clipboard/charts/style1.xml", ChartTemplates.Style(template), "application/vnd.ms-office.chartstyle+xml");
        package.AddPart("clipboard/charts/colors1.xml", ChartTemplates.Colors(template), "application/vnd.ms-office.chartcolorstyle+xml");
        package.AddRelations(part, [new Relationship("rId1", StyleType, "style1.xml", false), new Relationship("rId2", ColorsType, "colors1.xml", false)]);
        package.AddDrawingRelation(new Relationship("rId1", modern ? ChartexType : ChartType, "../charts/" + Path.GetFileName(part), false));

        long x = Emu(left), y = Emu(top), cx = Emu(width), cy = Emu(height);
        XNamespace c = modern ? ChartexXml.Cx : ChartXml.C;
        var frame = new XElement(A + "graphicFrame",
            new XElement(A + "nvGraphicFramePr",
                new XElement(A + "cNvPr", new XAttribute("id", 2), new XAttribute("name", "Chart")),
                new XElement(A + "cNvGraphicFramePr")),
            new XElement(A + "graphic",
                new XElement(A + "graphicData", new XAttribute("uri", c.NamespaceName), new XElement(c + "chart", new XAttribute(R + "id", "rId1")))),
            new XElement(A + "xfrm",
                new XElement(A + "off", new XAttribute("x", x), new XAttribute("y", y)),
                new XElement(A + "ext", new XAttribute("cx", cx), new XAttribute("cy", cy))));
        return package.Build(frame, x, y, cx, cy);
    }

    private static long Emu(float points) => (long)Math.Round(points * EmuPerPoint);
}
