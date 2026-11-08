using System.Diagnostics;
using System.IO.Compression;
using System.Xml.Linq;

// 生成 src/PptMcp/Resources/chart-templates.zip：每种图表一份 PowerPoint 原生的图表 XML、样式和配色部件。
// pptmcp 创建图表时以它们为模板，只换数据，外观和在 PowerPoint 里插入的完全一样。
// 做法：自己启动一个 PowerPoint，用 AddChart2 建出每种图表（不写数据，不打开数据窗口），另存副本后从包里取出部件。
// PowerPoint 已在运行时不执行，免得动到用户的实例。用法：dotnet run --project tools/ChartTemplates

var root = FindRepoRoot();
var output = Path.Combine(root, "src", "PptMcp", "Resources", "chart-templates.zip");
string CopyPath(string name) => Path.Combine(root, "artifacts", $"chart-template-{name}.pptx");

// 名称与 XlChartType 值；后 7 种是新式图表（chartex）
(string Name, int Type)[] charts =
[
    ("column", 51), ("stackedColumn", 52), ("stackedColumn100", 53),
    ("bar", 57), ("stackedBar", 58), ("stackedBar100", 59),
    ("line", 4), ("lineMarkers", 65), ("stackedLine", 63),
    ("pie", 5), ("doughnut", -4120),
    ("area", 1), ("stackedArea", 76),
    ("scatter", -4169), ("scatterLines", 74), ("scatterSmooth", 72),
    ("radar", -4151), ("radarFilled", 82), ("bubble", 15),
    ("treemap", 117), ("histogram", 118), ("waterfall", 119), ("sunburst", 120), ("boxWhisker", 121), ("pareto", 122), ("funnel", 123),
];

var watch = Stopwatch.StartNew();
void Log(string message) => Console.WriteLine($"[{watch.Elapsed:mm\\:ss\\.f}] {message}");

// 副本留在 artifacts/ 里直到打包完成，中途失败重跑时只补缺的
var missing = charts.Where(c => !File.Exists(CopyPath(c.Name))).ToList();
if (missing.Count > 0)
{
    if (Process.GetProcessesByName("POWERPNT").Length > 0)
    {
        Console.Error.WriteLine("PowerPoint is running. Close it first; this tool starts and quits its own instance.");
        return 1;
    }

    Capture(missing);
}

File.Delete(output);
using (var target = ZipFile.Open(output, ZipArchiveMode.Create))
{
    foreach (var (name, _) in charts)
    {
        using var source = ZipFile.OpenRead(CopyPath(name));
        XDocument Load(string part)
        {
            using var stream = source.GetEntry(part)!.Open();
            return XDocument.Load(stream);
        }

        void Copy(string from, string to)
        {
            using var input = source.GetEntry(from)!.Open();
            using var stream = target.CreateEntry(to).Open();
            input.CopyTo(stream);
        }

        XNamespace rel = "http://schemas.openxmlformats.org/package/2006/relationships";
        (string Type, string Target)[] Relations(string part)
        {
            var path = Path.GetDirectoryName(part)!.Replace('\\', '/') + "/_rels/" + Path.GetFileName(part) + ".rels";
            return Load(path).Root!.Elements(rel + "Relationship")
                .Select(e => ((string)e.Attribute("Type")!, Resolve(part, (string)e.Attribute("Target")!))).ToArray();
        }

        if (name == charts[0].Name)
        {
            Copy("ppt/theme/theme1.xml", "theme.xml");
        }

        var chart = Relations("ppt/slides/slide1.xml").Single(r => r.Type.EndsWith("/chart") || r.Type.EndsWith("/chartEx")).Target;
        Copy(chart, $"{name}/{(chart.Contains("chartEx") ? "chartEx" : "chart")}.xml");
        foreach (var (type, part) in Relations(chart))
        {
            if (type.EndsWith("/chartStyle"))
            {
                Copy(part, $"{name}/style.xml");
            }
            else if (type.EndsWith("/chartColorStyle"))
            {
                Copy(part, $"{name}/colors.xml");
            }
        }
    }
}

foreach (var (name, _) in charts)
{
    File.Delete(CopyPath(name));
}

Log($"wrote {output}");
return 0;

// 自己启动 PowerPoint，每种图表建在单独的文稿里另存副本
void Capture(List<(string Name, int Type)> missing)
{
    dynamic app = Activator.CreateInstance(Type.GetTypeFromProgID("PowerPoint.Application")!)!;
    var started = Process.GetProcessesByName("POWERPNT");
    try
    {
        foreach (var (name, type) in missing)
        {
            // 每种图表单独一个文稿：同一文稿里连续建十几个图表会撞上"图表数据网格已打开"，之后整份文稿都建不了图表。
            // 没有窗口的文稿里 AddChart2 会失败（E_FAIL）
            dynamic presentation = app.Presentations.Add(-1);
            try
            {
                presentation.Slides.Add(1, 12).Shapes.AddChart2(-1, type, 60f, 40f, 600f, 380f);
                presentation.SaveCopyAs(CopyPath(name));
            }
            finally
            {
                presentation.Saved = -1;
                presentation.Close();
            }

            Log($"{name} ({type})");
        }
    }
    finally
    {
        app.Quit();

        // 有的加载项会让 PowerPoint 无视 Quit 留在后台；这个进程是本工具启动的（启动前没有 PowerPoint），可以直接结束
        foreach (var process in started)
        {
            if (!process.WaitForExit(10_000))
            {
                process.Kill();
            }
        }
    }
}

// 关系里的相对路径 → 包内绝对路径
static string Resolve(string part, string target)
{
    var parts = (Path.GetDirectoryName(part)!.Replace('\\', '/') + "/" + target).Split('/').ToList();
    for (var i = 0; i < parts.Count; i++)
    {
        if (parts[i] == "..")
        {
            parts.RemoveRange(i - 1, 2);
            i -= 2;
        }
    }

    return string.Join("/", parts);
}

static string FindRepoRoot()
{
    for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir != null; dir = dir.Parent)
    {
        if (File.Exists(Path.Combine(dir.FullName, "PptMcp.sln")))
        {
            return dir.FullName;
        }
    }

    throw new InvalidOperationException("PptMcp.sln not found above " + AppContext.BaseDirectory);
}
