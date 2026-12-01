using System.Diagnostics;
using System.Text.Encodings.Web;
using System.Text.Json;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using static Fixtures;
using static Outputs;

// 端到端冒烟测试：像 MCP 客户端那样启动 PptMcp.exe，逐个调用工具并检查输出。
// 会在 PowerPoint 里新建演示文稿，结束时不保存关闭；渲染图、导出文件和测试素材写到仓库的 artifacts/ 目录。
// 用法：dotnet run --project tests/PptMcp.SmokeTest [PptMcp.exe 路径] [--regressions]

var root = FindRepoRoot();
var serverPath = args.FirstOrDefault(a => a != "--regressions");
var serverExe = serverPath != null
    ? Path.GetFullPath(serverPath)
    : Path.Combine(root, "src", "PptMcp", "bin", "Debug", "net8.0-windows", "PptMcp.exe");
var outDir = Path.Combine(root, "artifacts");
Directory.CreateDirectory(outDir);

if (!File.Exists(serverExe))
{
    Console.Error.WriteLine($"Server not found: {serverExe}. Build src/PptMcp first.");
    return 1;
}

var transport = new StdioClientTransport(new StdioClientTransportOptions { Name = "pptmcp", Command = serverExe });
await using var client = await McpClient.CreateAsync(transport);

var tools = await client.ListToolsAsync();
Console.WriteLine($"{tools.Count} tools: {string.Join(", ", tools.Select(t => t.Name))}\n");

var failures = 0;
var printOptions = new JsonSerializerOptions { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
var excelBefore = ExcelProcessCount();
var powerPointBefore = PowerPointRunning();

// expect: 输出里必须包含的片段，用来断言工具行为而不只是"没报错"
async Task<string> Call(string tool, Dictionary<string, object?>? arguments = null, bool expectError = false, string? expect = null, bool quiet = false)
{
    var watch = Stopwatch.StartNew();
    var result = await client.CallToolAsync(tool, arguments ?? []);
    watch.Stop();
    var texts = new List<string>();
    var images = 0;
    foreach (var block in result.Content)
    {
        switch (block)
        {
            case TextContentBlock text:
                texts.Add(text.Text);
                break;
            case ImageContentBlock image:
                // 一次返回多张图（动画关键帧）时加序号，免得互相覆盖
                var file = Path.Combine(outDir, $"{tool}-{arguments?["slide"]}{(++images > 1 ? $"-{images}" : "")}.png");
                await File.WriteAllBytesAsync(file, image.DecodedData.ToArray());
                texts.Add($"[image saved to {file}]");
                break;
        }
    }

    var output = string.Join("\n", texts);
    var failed = (result.IsError ?? false) != expectError || (expect != null && !output.Contains(expect));
    if (failed)
    {
        failures++;
    }

    var shown = quiet && !failed && output.Length > 300 ? output[..300] + "…" : output;
    Console.WriteLine($"{(failed ? "FAIL" : "ok  ")} {tool} {(arguments == null ? "" : JsonSerializer.Serialize(arguments, printOptions))} ({watch.ElapsedMilliseconds} ms)");
    Console.WriteLine($"     {shown.Replace("\n", "\n     ")}\n");
    return output;
}

// 输出之外的断言（例如数量）
void Check(bool condition, string what)
{
    if (!condition)
    {
        failures++;
    }

    Console.WriteLine($"{(condition ? "ok  " : "FAIL")} {what}\n");
}

// 单独运行新增能力的回归，无需执行完整冒烟套件。
if (args.Contains("--regressions"))
{
    await FeatureRegressions.Run(Call, Check, outDir);
    await RecipeRegressions.Run(Call, Check, outDir);
    Console.WriteLine(failures == 0 ? "ALL REGRESSIONS PASSED" : $"{failures} FAILURE(S)");
    return failures == 0 ? 0 : 1;
}

// ───────── 基础：新建、版式、占位符、备注 ─────────
await Call("create_presentation");
await Call("list_presentations", expect: "\"current\":true");
await Call("list_layouts", quiet: true);

await Call("add_slide", new() { ["layout"] = "1", ["title"] = "PPT MCP 冒烟测试", ["body"] = "C# + COM · 实时控制 PowerPoint" });
await Call("add_slide", new()
{
    ["title"] = "功能一览",
    ["body"] = "- 读取：大纲、幻灯片、形状\n- 编辑：**文本**、形状、表格、图片\n  - 支持 *斜体* 与多级缩进\n- 视觉：渲染截图、版面检查",
});
await Call("set_notes", new() { ["slide"] = 2, ["notes"] = "这一页介绍工具分组。\n第二段备注。" });
await Call("get_slide", new() { ["slide"] = 2 }, expect: "  - 支持 *斜体* 与多级缩进");

// ───────── 第 3 页：形状、表格、溢出检查 ─────────
await Call("add_slide", new() { ["layout"] = "6", ["title"] = "形状与表格" });
var rounded = await Call("add_shape", new()
{
    ["slide"] = 3, ["shapeType"] = "roundedRectangle", ["left"] = 60, ["top"] = 140, ["width"] = 260, ["height"] = 120,
    ["fillColor"] = "#1F4E79", ["lineColor"] = "none", ["text"] = "**圆角矩形**\n白色文字", ["fontSize"] = 20, ["fontColor"] = "#FFFFFF",
}, expect: "**圆角矩形**");
await Call("add_shape", new() { ["slide"] = 3, ["shapeType"] = "arrow", ["left"] = 330, ["top"] = 200, ["width"] = 80, ["height"] = 0, ["lineColor"] = "#C00000", ["lineWidth"] = 3 });
var table = await Call("add_table", new()
{
    ["slide"] = 3, ["left"] = 430, ["top"] = 140, ["width"] = 470, ["fontSize"] = 16,
    ["rows"] = new[] { new[] { "工具", "作用" }, new[] { "render_slide", "截图给模型看" }, new[] { "check_slide", "检查溢出与重叠" } },
}, expect: "检查溢出与重叠");
var overflowId = IdOf(await Call("add_textbox", new()
{
    ["slide"] = 3, ["left"] = 60, ["top"] = 300, ["width"] = 200, ["height"] = 40, ["autoFit"] = "none", ["fontSize"] = 18,
    ["text"] = "这段文字很长，用来测试 check_slide 能否发现文本溢出。",
}, expect: "\"height\":40"));
var outsideId = IdOf(await Call("add_textbox", new() { ["slide"] = 3, ["left"] = 700, ["top"] = 480, ["width"] = 400, ["height"] = 40, ["text"] = "超出右边界的文本框" }));

await Call("check_slide", new() { ["slide"] = 3 }, expect: "overflows its shape");
await Call("set_text", new() { ["slide"] = 3, ["shapeId"] = overflowId, ["autoFit"] = "resize", ["color"] = "#7F7F7F" });
await Call("update_shape", new() { ["slide"] = 3, ["shapeId"] = overflowId, ["width"] = 340 });
await Call("update_shape", new() { ["slide"] = 3, ["shapeId"] = outsideId, ["left"] = 560, ["width"] = 340 });
await Call("check_slide", new() { ["slide"] = 3 }, expect: "No layout issues");

// 表格：列宽、单元格颜色、合并、增行
await Call("update_table", new()
{
    ["slide"] = 3, ["shapeId"] = IdOf(table), ["columnWidths"] = new[] { 170f, 300f }, ["addRows"] = 1,
    ["cells"] = J(new object[]
    {
        new { row = 4, column = 1, text = "合并后的备注行", fill = "#FFF2CC", fontColor = "#7F6000" },
        new { row = 2, column = 2, bold = true },
    }),
    ["merge"] = new[] { 4, 1, 4, 2 },
}, expect: "合并后的备注行");

// 富文本：颜色片段、下标、超链接，读回后格式不变
var richId = IdOf(await Call("add_textbox", new()
{
    ["slide"] = 3, ["left"] = 560, ["top"] = 300, ["width"] = 340, ["height"] = 60, ["fontSize"] = 16,
    ["text"] = "水是 H[2]{sub}O，[重点]{color=#FF0000} 见 [官网](https://example.com)",
}));
await Call("get_slide", new() { ["slide"] = 3 }, expect: "[重点]{color=#FF0000}", quiet: true);
await Call("get_slide", new() { ["slide"] = 3 }, expect: "[官网](https://example.com", quiet: true);
await Call("get_slide", new() { ["slide"] = 3 }, expect: "H[2]{sub}O", quiet: true);

// 整行字号、颜色不同的两行：font 报的是没标样式的那部分（字数多的一行），另一行标出来；读回的 markdown 写回去样式不变
var twoLineId = IdOf(await Call("add_textbox", new()
{
    ["slide"] = 3, ["left"] = 560, ["top"] = 380, ["width"] = 340, ["height"] = 60, ["fontSize"] = 24,
    ["text"] = "主句\n[补充说明 10[15]{sup} eV，比主句长一些]{size=14 color=#7F7F7F}",
}));
var (twoLineText, twoLineFont) = TextAndFontOf(await Call("get_slide", new() { ["slide"] = 3 }, quiet: true), twoLineId);
Check(twoLineFont.Contains("\"size\":14") && twoLineFont.Contains("#7F7F7F") && twoLineText.StartsWith("[主句]{", StringComparison.Ordinal) &&
    twoLineText.Contains("size=24") && twoLineText.Contains("10[15]{sup} eV"), "get_slide: font is the unmarked style, the other line is marked");
await Call("set_text", new() { ["slide"] = 3, ["shapeId"] = twoLineId, ["text"] = twoLineText });
Check(TextAndFontOf(await Call("get_slide", new() { ["slide"] = 3 }, quiet: true), twoLineId).Text == twoLineText, "markdown read back and written again keeps each line's size and color");
await Call("update_shape", new() { ["slide"] = 3, ["shapeId"] = twoLineId, ["name"] = "两行" });
await Call("com_invoke", new() { ["path"] = "Slides(3).Shapes(\"两行\").TextFrame2.TextRange.Paragraphs(1).Font.Size" }, expect: "\"result\":24");

// 形状效果与点击动作
await Call("update_shape", new()
{
    ["slide"] = 3, ["shapeId"] = IdOf(rounded), ["fillColor"] = "#1F4E79,#2E75B6,90", ["shadow"] = true,
    ["link"] = "slide:1", ["adjustments"] = new[] { 0.3f }, ["altText"] = "圆角矩形按钮",
}, expect: "\"link\":\"slide:1\"");
await Call("set_text", new() { ["slide"] = 3, ["shapeId"] = richId, ["lineSpacing"] = 1.2f, ["margins"] = "4", ["underline"] = false });
await Call("render_slide", new() { ["slide"] = 3 });

// 版面检查按动画时间线判断重叠：旧内容退场后新内容在同一位置入场，两者从不同时可见，不算重叠
var oldId = IdOf(await Call("add_textbox", new() { ["slide"] = 3, ["left"] = 60, ["top"] = 440, ["width"] = 200, ["height"] = 40, ["text"] = "旧版本" }));
var newId = IdOf(await Call("add_textbox", new() { ["slide"] = 3, ["left"] = 60, ["top"] = 440, ["width"] = 200, ["height"] = 40, ["text"] = "新版本" }));
await Call("update_shape", new() { ["slide"] = 3, ["shapeId"] = oldId, ["name"] = "旧版本" });
await Call("update_shape", new() { ["slide"] = 3, ["shapeId"] = newId, ["name"] = "新版本" });
await Call("check_slide", new() { ["slide"] = 3 }, expect: "'旧版本' and '新版本' overlap");
await Call("add_animation", new() { ["slide"] = 3, ["shapeId"] = oldId, ["effect"] = "Fade", ["exit"] = true });
await Call("add_animation", new() { ["slide"] = 3, ["shapeId"] = newId, ["effect"] = "Fade", ["trigger"] = "afterPrevious" });
Check(!(await Call("check_slide", new() { ["slide"] = 3 })).Contains("新版本"), "check_slide: shapes that are never visible together do not overlap");
// 动画预览的时间线：一次点击里先退场、再入场；只要文字不要关键帧
var preview3 = await Call("preview_animation", new() { ["slide"] = 3, ["images"] = false }, expect: "\"startHidden\":[\"#" + newId);
Check(preview3.Contains("exits: Fade") && preview3.Contains("enters: Fade") && preview3.Contains("\"step\":\"click 1\"") && !preview3.Contains("click 2"),
    "preview_animation: the swap plays as one click, exit then entrance");
// 时间线检查：对已经退场的形状再做退场动画
await Call("add_animation", new() { ["slide"] = 3, ["shapeId"] = oldId, ["effect"] = "Fade", ["exit"] = true });
await Call("preview_animation", new() { ["slide"] = 3, ["images"] = false }, expect: "exits while it is already hidden");
await Call("remove_animation", new() { ["slide"] = 3, ["index"] = 3 }, expect: "Removed 1");

// ───────── 第 4 页：build_slide 一次生成整页（图表、SmartArt、动画、背景、切换） ─────────
var built = await Call("build_slide", new()
{
    ["layout"] = "6",
    ["title"] = "季度业绩",
    ["background"] = "#FFFFFF,#DEEBF7,90",
    ["transition"] = "morph",
    ["notes"] = "build_slide 生成的页面。",
    ["elements"] = J(new object[]
    {
        new
        {
            type = "chart", chartType = "column", left = 40, top = 130, width = 520, height = 330,
            categories = new[] { "Q1", "Q2", "Q3", "Q4" },
            series = new object[]
            {
                new { name = "收入", values = new double?[] { 120, 150, 170, 210 }, color = "#2E75B6" },
                new { name = "利润率", values = new double?[] { 0.12, 0.15, 0.14, 0.18 }, type = "lineMarkers", secondaryAxis = true, color = "#C00000" },
            },
            chartTitle = "收入与利润率", legend = "bottom", fontSize = 12,
            animation = new { effect = "Fade", trigger = "afterPrevious", duration = 0.8, animateBy = "series" },
        },
        new
        {
            type = "smartart", smartArtLayout = "process1", left = 590, top = 150, width = 330, height = 120,
            text = "调研\n设计\n上线",
            animation = new { effect = "Wipe", direction = "left", trigger = "afterPrevious" },
        },
        new
        {
            type = "shape", shapeType = "roundedRectangle", left = 590, top = 300, width = 330, height = 150,
            fillColor = "#F2F2F2", lineColor = "none", fontSize = 16, color = "#404040",
            text = "- 收入同比 **+32%**\n- 利润率 [18%]{color=#C00000}\n- 新客户 120 家",
            animation = new { effect = "Fly", direction = "bottom", animateBy = "paragraph" },
        },
    }),
}, expect: "\"chart\"");
await Call("get_slide", new() { ["slide"] = 4 }, expect: "\"effect\":\"morph\"", quiet: true);
var slide4 = await Call("get_slide", new() { ["slide"] = 4 }, expect: "\"animations\"", quiet: true);
// 两个系列的组合图按系列出现：背景一步 + 每个系列一步
Check(slide4.Split("\"animateBy\":\"series\"").Length - 1 == 3, "combo chart animated by series: background + 2 steps");
// 整体文字颜色（color）不能覆盖 markdown 里的局部颜色
await Call("get_slide", new() { ["slide"] = 4 }, expect: "[18%]{color=#C00000}", quiet: true);
await Call("render_slide", new() { ["slide"] = 4 });

// get_slide 的 step：图表和 SmartArt 随幻灯片自动播放（0），逐段动画每段一次点击。
// 带填充的形状先有一个形状本身（背景框）的效果，第一段与它同一次点击出现
var listId = IdByText(built, "新客户");
Check(StepNumbers(slide4, listId).SequenceEqual([1, 1, 2, 3]), "paragraph build on click: the box comes with paragraph 1, then one click per paragraph");
// 动画预览：Morph 与上一页的配对、自动部分、逐次点击和关键帧
var preview4 = await Call("preview_animation", new() { ["slide"] = 4, ["scale"] = 0.3f }, expect: "\"match\":\"same name\"", quiet: true);
Check(preview4.Contains("automatic (starts with the slide)") && preview4.Contains("\"step\":\"click 3\"") && !preview4.Contains("click 4"),
    "preview_animation: chart and SmartArt play automatically, then 3 clicks");
Check(!preview4.Contains("empty shape") && !preview4.Contains("plays automatically"), "preview_animation: no paragraph trigger warnings");
Check(preview4.Split("[image saved").Length - 1 >= 5, "preview_animation: keyframes for the start, the automatic part and each click");
// 第一段改回单击（PowerPoint 的默认做法）：第一次点击只出现空框，预览要指出来
await Call("com_invoke", new() { ["path"] = "Slides(4).TimeLine.MainSequence.Item(6).Timing.TriggerType", ["action"] = "set", ["value"] = J(1) });
await Call("preview_animation", new() { ["slide"] = 4, ["images"] = false }, expect: "click 1 only brings in the empty shape");
// 逐段动画设为 afterPrevious：后面的段落也要自动接上，而不是落回 PowerPoint 默认的单击
await Call("remove_animation", new() { ["slide"] = 4, ["shapeId"] = listId }, expect: "Removed 4");
await Call("add_animation", new() { ["slide"] = 4, ["shapeId"] = listId, ["effect"] = "Fade", ["animateBy"] = "paragraph", ["trigger"] = "afterPrevious" });
Check(StepNumbers(await Call("get_slide", new() { ["slide"] = 4 }, quiet: true), listId).SequenceEqual([0, 0, 0, 0]),
    "paragraph build after previous: every paragraph plays automatically");

// build_slide 出错时报出是第几个元素
await Call("build_slide", new() { ["elements"] = J(new object[] { new { type = "text", left = 0, top = 0, width = 100, height = 20, text = "ok" }, new { type = "bogus" } }) },
    expectError: true, expect: "elements[1]");

// ───────── 第 6 页：单独的图表、SmartArt、动画工具 ─────────
await Call("build_slide", new() { ["slide"] = 5, ["clear"] = true, ["layout"] = "7" });
var pie = await Call("add_chart", new()
{
    ["slide"] = 5, ["chartType"] = "pie", ["left"] = 40, ["top"] = 40, ["width"] = 400, ["height"] = 300,
    ["categories"] = new[] { "华东", "华南", "华北" },
    ["series"] = J(new[] { new { name = "占比", values = new double[] { 45, 30, 25 } } }),
    ["chartTitle"] = "区域占比", ["dataLabels"] = true,
}, expect: "华南");
var chartId = IdOf(pie);
var chartName = NameOf(pie);
// 改数据会粘贴一个新图表替换原来的：id 变了，名字不变
var updatedPie = await Call("update_chart", new() { ["slide"] = 5, ["shapeId"] = chartId, ["categories"] = new[] { "东", "南", "北" }, ["chartTitle"] = "区域占比（更新）" },
    expect: "\"values\":[45,30,25]");
Check(NameOf(updatedPie) == chartName && IdOf(updatedPie) != chartId, "update_chart re-pastes the chart under the same name");
chartId = IdOf(updatedPie);
var smartArtId = IdOf(await Call("add_smartart", new()
{
    ["slide"] = 5, ["layout"] = "hierarchy1", ["left"] = 480, ["top"] = 40, ["width"] = 440, ["height"] = 300,
    ["text"] = "总经理\n  产品部\n    设计组\n  技术部",
}, expect: "    设计组"));
await Call("set_text", new() { ["slide"] = 5, ["shapeId"] = smartArtId, ["text"] = "CEO\n  CTO\n  CFO" }, expect: "  CFO");
await Call("list_smartart_layouts", new() { ["category"] = "process" }, expect: "process1", quiet: true);
await Call("add_animation", new() { ["slide"] = 5, ["shapeId"] = chartId, ["effect"] = "Zoom" }, expect: "Zoom");
// 图表逐步出现会替换图表原有的动画；饼图 3 个类别 → 背景 + 3 步
var chartBuild = await Call("add_animation", new()
{
    ["slide"] = 5, ["shapeId"] = chartId, ["effect"] = "Wipe", ["direction"] = "bottom", ["animateBy"] = "category", ["duration"] = 0.6,
}, expect: "\"animateBy\":\"category\"");
Check(StepsOf(chartBuild, chartId) == 4 && !chartBuild.Contains("Zoom"), "pie animated by category: background + 3 steps, Zoom replaced");
chartBuild = await Call("add_animation", new()
{
    ["slide"] = 5, ["shapeId"] = chartId, ["effect"] = "Fade", ["animateBy"] = "category", ["animateBackground"] = false, ["trigger"] = "afterPrevious",
}, expect: "\"animateBy\":\"category\"");
Check(StepsOf(chartBuild, chartId) == 3 && chartBuild.Contains("\"trigger\":\"AfterPrevious\""), "pie by category without background: 3 automatic steps");
// 饼图不支持按系列元素：提前报错，原有动画保持不变
await Call("add_animation", new() { ["slide"] = 5, ["shapeId"] = chartId, ["effect"] = "Fade", ["animateBy"] = "seriesElements" },
    expectError: true, expect: "can only build a pie chart by category");
Check(StepsOf(await Call("get_slide", new() { ["slide"] = 5 }, quiet: true), chartId) == 3, "rejected chart build left the existing animation intact");
await Call("add_animation", new() { ["slide"] = 5, ["shapeId"] = smartArtId, ["effect"] = "Fade", ["animateBy"] = "series" }, expectError: true, expect: "only applies to charts");
await Call("add_animation", new() { ["slide"] = 5, ["shapeId"] = smartArtId, ["effect"] = "Spin" }, expect: "Spin");
await Call("remove_animation", new() { ["slide"] = 5, ["shapeId"] = chartId }, expect: "Removed 3");
// 动画删光后逐步模式的标签也要清掉，之后的整体动画不能再报成逐步
var plainChart = await Call("add_animation", new() { ["slide"] = 5, ["shapeId"] = chartId, ["effect"] = "Zoom" }, expect: "Zoom");
Check(!plainChart.Contains("animateBy"), "chart build tag cleared after its animations were removed");
// 带动画的图表改数据：新图表保留原来的层次（仍是最底层）和动画在序列里的位置
chartId = IdOf(await Call("update_chart", new() { ["slide"] = 5, ["shapeId"] = chartId, ["series"] = J(new[] { new { name = "占比", values = new double[] { 50, 30, 20 } } }) },
    expect: "\"values\":[50,30,20]"));
var repasted = await Call("get_slide", new() { ["slide"] = 5 }, expect: "区域占比（更新）", quiet: true);
Check(AnimatedShapes(repasted).SequenceEqual([smartArtId, chartId]) && repasted.Contains("\"effect\":\"Zoom\""), "re-pasted chart keeps its animation in place");
await Call("com_invoke", new() { ["path"] = "Slides(5).Shapes(1).Id" }, expect: $"\"result\":{chartId}");
// 新图表配置失败（这里是无效的图例位置）时原图表原样保留：删除旧图表是替换的最后一步
await Call("update_chart", new() { ["slide"] = 5, ["shapeId"] = chartId, ["series"] = J(new[] { new { name = "占比", values = new double[] { 1, 2, 3 } } }), ["legend"] = "bogus" },
    expectError: true, expect: "Invalid legend");
var afterFailure = await Call("get_slide", new() { ["slide"] = 5 }, quiet: true);
Check(afterFailure.Contains($"\"id\":{chartId},") && afterFailure.Contains("\"values\":[50,30,20]") && StepsOf(afterFailure, chartId) == 1,
    "a failed update_chart leaves the original chart, its data and its animation");

// 图片与音频（素材由测试生成）
var tone = Path.Combine(outDir, "tone.wav");
WriteTone(tone);
await Call("add_image", new() { ["slide"] = 5, ["path"] = Path.Combine(outDir, "render_slide-3.png"), ["left"] = 40, ["top"] = 360, ["width"] = 240 }, expect: "Picture");
await Call("add_media", new() { ["slide"] = 5, ["path"] = tone, ["left"] = 300, ["top"] = 380, ["autoPlay"] = true, ["loop"] = true }, expect: "Media");
// 自动播放用动画序列里的播放效果实现；旧的 AnimationSettings 写法会把页上其他动画改写成旧格式并删掉强调动画
var slide5 = await Call("get_slide", new() { ["slide"] = 5 }, expect: "\"effect\":\"MediaPlay\"", quiet: true);
Check(slide5.Contains("\"effect\":\"Spin\"") && slide5.Contains("\"effect\":\"Zoom\""), "media autoplay kept the other animations on the slide");

// 排列：对齐、组合、取消组合、复制到其他页
var a = IdOf(await Call("add_shape", new() { ["slide"] = 5, ["shapeType"] = "ellipse", ["left"] = 480, ["top"] = 380, ["width"] = 60, ["height"] = 60, ["fillColor"] = "#70AD47" }));
var b = IdOf(await Call("add_shape", new() { ["slide"] = 5, ["shapeType"] = "star", ["left"] = 580, ["top"] = 420, ["width"] = 60, ["height"] = 60, ["fillColor"] = "#FFC000" }));
await Call("arrange_shapes", new() { ["slide"] = 5, ["shapeIds"] = new[] { a, b }, ["action"] = "alignTop" }, expect: "\"top\":380");
var group = await Call("arrange_shapes", new() { ["slide"] = 5, ["shapeIds"] = new[] { a, b }, ["action"] = "group", ["groupName"] = "图标组" }, expect: "\"items\"");
await Call("update_shape", new() { ["slide"] = 5, ["shapeId"] = b, ["rotation"] = 15 }, expect: "\"rotation\":15");
// 复制到其他页经剪贴板，用完恢复：剪贴板上原有的文字不变
var clipboardBefore = ClipboardText();
await Call("duplicate_shape", new() { ["slide"] = 5, ["shapeId"] = IdOf(group), ["toSlide"] = 1, ["left"] = 800, ["top"] = 20 }, expect: "图标组");
var chartCopy = await Call("duplicate_shape", new() { ["slide"] = 5, ["shapeId"] = chartId, ["toSlide"] = 2, ["left"] = 500, ["top"] = 300 }, expect: chartName);
Check(chartCopy.Contains("\"values\":[50,30,20]"), "duplicate_shape copies a chart to another slide with its data");
Check(ClipboardText() == clipboardBefore, "duplicate_shape restored the clipboard");
await Call("delete_shape", new() { ["slide"] = 2, ["shapeId"] = IdOf(chartCopy) });
await Call("arrange_shapes", new() { ["slide"] = 5, ["shapeIds"] = new[] { IdOf(group) }, ["action"] = "ungroup" }, expect: "Ungrouped");

// 组合里连接线连着的两端都在组合内：复制后仍然连着（连到复制出来的形状上）
var endA = IdOf(await Call("add_shape", new() { ["slide"] = 5, ["shapeType"] = "rectangle", ["left"] = 700, ["top"] = 400, ["width"] = 40, ["height"] = 30 }));
var endB = IdOf(await Call("add_shape", new() { ["slide"] = 5, ["shapeType"] = "rectangle", ["left"] = 860, ["top"] = 400, ["width"] = 40, ["height"] = 30 }));
await Call("update_shape", new() { ["slide"] = 5, ["shapeId"] = endA, ["name"] = "端点A" });
await Call("update_shape", new() { ["slide"] = 5, ["shapeId"] = endB, ["name"] = "端点B" });
var link = JsonDocument.Parse(await Call("com_invoke", new() { ["path"] = "Slides(5).Shapes.AddConnector(1,740,415,860,415).Id" })).RootElement.GetProperty("result").GetInt32();
await Call("update_shape", new() { ["slide"] = 5, ["shapeId"] = link, ["name"] = "连线" });
await Call("com_invoke", new() { ["path"] = "Slides(5).Shapes(\"连线\").ConnectorFormat.BeginConnect(\"=Slides(5).Shapes(\\\"端点A\\\")\",4)" });
await Call("com_invoke", new() { ["path"] = "Slides(5).Shapes(\"连线\").ConnectorFormat.EndConnect(\"=Slides(5).Shapes(\\\"端点B\\\")\",2)" });
var linked = IdOf(await Call("arrange_shapes", new() { ["slide"] = 5, ["shapeIds"] = new[] { endA, endB, link }, ["action"] = "group", ["groupName"] = "连线组" }));
await Call("duplicate_shape", new() { ["slide"] = 5, ["shapeId"] = linked, ["toSlide"] = 1, ["left"] = 700, ["top"] = 300 }, expect: "端点B");
await Call("com_invoke", new() { ["path"] = "Slides(1).Shapes(\"连线组\").GroupItems(\"连线\").ConnectorFormat.BeginConnected" }, expect: "\"result\":-1");
await Call("com_invoke", new() { ["path"] = "Slides(1).Shapes(\"连线组\").GroupItems(\"连线\").ConnectorFormat.EndConnectedShape.Name" }, expect: "端点B");
await Call("render_slide", new() { ["slide"] = 5 });

// ───────── 幻灯片级属性、节、查找替换 ─────────
await Call("update_slide", new() { ["slides"] = "all", ["transition"] = "fade", ["transitionDuration"] = 0.7f }, expect: "Updated 5 slides");
await Call("update_slide", new() { ["slides"] = "2", ["footer"] = "PPT MCP", ["slideNumber"] = true, ["background"] = "#F7F7F7" }, expect: "\"effect\":\"fade\"");
await Call("manage_sections", new() { ["action"] = "add", ["name"] = "开场", ["beforeSlide"] = 1 });
await Call("manage_sections", new() { ["action"] = "add", ["name"] = "数据", ["beforeSlide"] = 4 }, expect: "数据");
await Call("get_deck_outline", expect: "\"section\":\"数据\"");
await Call("find_replace", new() { ["find"] = "白色文字" }, expect: "\"matches\":1");
await Call("find_replace", new() { ["find"] = "白色文字", ["replace"] = "白色字体" }, expect: "\"replaced\":1");
await Call("find_replace", new() { ["find"] = "白色文字" }, expect: "\"matches\":0");

await Call("duplicate_slide", new() { ["slide"] = 2 }, expect: "Created slide 3");
await Call("move_slide", new() { ["slide"] = 3, ["toPosition"] = 6 });
await Call("delete_slide", new() { ["slide"] = 6 }, expect: "5 slide(s) remain");

// ───────── 兜底通道 com_invoke ─────────
await Call("com_invoke", new() { ["path"] = "Slides.Count" }, expect: "\"result\":5");
await Call("com_invoke", new() { ["path"] = "Application.Version" }, expect: "16.");
await Call("com_invoke", new() { ["path"] = "Slides(3).Shapes(1).TextFrame2.TextRange.Font.Size", ["action"] = "set", ["value"] = J(40) }, expect: "\"result\":40");
await Call("com_invoke", new() { ["path"] = "Slides(1).Shapes(\"Title 1\").Name" }, expect: "Title 1");
// set 路径里的方法只调用一次（读回时不再重走整条路径）
var shapesBefore = JsonDocument.Parse(await Call("com_invoke", new() { ["path"] = "Slides(5).Shapes.Count" })).RootElement.GetProperty("result").GetInt32();
await Call("com_invoke", new() { ["path"] = "Slides(5).Shapes.AddShape(1,0,0,10,10).Name", ["action"] = "set", ["value"] = J("只加一次") }, expect: "只加一次");
await Call("com_invoke", new() { ["path"] = "Slides(5).Shapes.Count" }, expect: $"\"result\":{shapesBefore + 1}");
await Call("com_invoke", new() { ["path"] = "Slides(5).Shapes(\"只加一次\").Delete()" });
// 等长数字数组组成的数组按二维点阵传给 AddPolyline；首尾同点时闭合，闭合点不另算顶点
await Call("com_invoke", new() { ["path"] = "Slides(5).Shapes.AddPolyline([[0,0],[40,0],[20,30],[0,0]]).Name", ["action"] = "set", ["value"] = J("折线") }, expect: "折线");
await Call("com_invoke", new() { ["path"] = "Slides(5).Shapes(\"折线\").Nodes.Count" }, expect: "\"result\":3");
await Call("com_invoke", new() { ["path"] = "Slides(5).Shapes(\"折线\").Delete()" });
await Call("com_invoke", new() { ["path"] = "Slides(2)", ["action"] = "members" }, expect: "SlideIndex", quiet: true);
await Call("com_invoke", new() { ["path"] = "Slides(2).CustomLayout", ["action"] = "set", ["value"] = J("=SlideMaster.CustomLayouts(2)") }, expect: "CustomLayout");
await Call("com_invoke", new() { ["path"] = "Application.Quit" }, expectError: true, expect: "blocked");
await Call("com_invoke", new() { ["path"] = "Slides(1).NoSuchThing" }, expectError: true, expect: "not a member");
// 系列公式：数据工作簿没加载时直接读会让 PowerPoint 崩溃，com_invoke 先在后台加载工作簿再读；
// 新建的图表只有缓存数据（"编辑数据"时 PowerPoint 才按缓存生成工作簿），没有公式可读。有工作簿的情形见第二个文稿的曲面图
await Call("com_invoke", new() { ["path"] = "Slides(5).Shapes(1).Chart.SeriesCollection(1).Formula" }, expectError: true, expect: "cached data only");
await Call("com_invoke", new() { ["path"] = "Slides(5).Shapes(1).Chart.SeriesCollection(1)", ["action"] = "members" }, expect: "\"name\":\"Formula\"", quiet: true);
// 设置 AnimationSettings 会把整页动画改写成旧格式，默认拦截；只有 LoopUntilStopped 是安全的
await Call("com_invoke", new() { ["path"] = "Slides(5).Shapes(1).AnimationSettings.AdvanceMode", ["action"] = "set", ["value"] = J(2) },
    expectError: true, expect: "rewrites every animation");

// ───────── 放映与选中 ─────────
await Call("slideshow", new() { ["action"] = "start", ["slide"] = 2 }, expect: "started");
await Call("slideshow", new() { ["action"] = "next" }, expect: "\"slide\":3");
await Call("slideshow", new() { ["action"] = "end" }, expect: "ended");
await Call("get_selection", expect: "\"type\"");

await Call("get_deck_outline", expect: "季度业绩");

// ───────── 多个文稿、主题、从文件插入 ─────────
await Call("create_presentation");
await Call("add_slide", new() { ["layout"] = "1", ["title"] = "第二个文稿" });
await Call("get_deck_outline", expect: "第二个文稿");

// 连续创建多个图表：PowerPoint 在这种场景下偶尔会丢数据，逐个校验
await Call("add_slide", new() { ["layout"] = "7" });
var chartTypes = new[] { "pie", "column", "doughnut", "line", "bar", "pie" };
for (var i = 0; i < chartTypes.Length; i++)
{
    await Call("add_chart", new()
    {
        ["slide"] = 2, ["chartType"] = chartTypes[i], ["left"] = 20 + i * 155, ["top"] = 200, ["width"] = 150, ["height"] = 150,
        ["categories"] = new[] { "a", "b", "c" }, ["series"] = J(new[] { new { name = $"S{i}", values = new double[] { i + 1, i + 2, i + 3 } } }),
    }, expect: $"\"values\":[{i + 1},{i + 2},{i + 3}]", quiet: true);
}
// 没有模板的类型（曲面图）仍经嵌入的 Excel 工作簿写数据，它的系列公式可以安全读取
await Call("add_chart", new()
{
    ["slide"] = 2, ["chartType"] = "Surface", ["left"] = 20, ["top"] = 360, ["width"] = 200, ["height"] = 150, ["categories"] = new[] { "a", "b", "c" },
    ["series"] = J(new[] { new { name = "S1", values = new double[] { 1, 2, 3 } }, new { name = "S2", values = new double[] { 2, 3, 1 } } }),
}, expect: "\"values\":[2,3,1]", quiet: true);
await Call("com_invoke", new() { ["path"] = "Slides(2).Shapes(7).Chart.SeriesCollection(2).Formula" }, expect: "=SERIES(");

// 新式图表：瀑布图的汇总柱、树状图的层级路径，读回的数据与写入一致；改类型在新式与普通图表之间切换
await Call("add_slide", new() { ["layout"] = "7" });
var waterfall = await Call("add_chart", new()
{
    ["slide"] = 3, ["chartType"] = "waterfall", ["left"] = 20, ["top"] = 20, ["width"] = 440, ["height"] = 300,
    ["categories"] = new[] { "期初", "收入", "支出", "期末" }, ["totals"] = new[] { "期初", "期末" }, ["chartTitle"] = "现金流",
    ["series"] = J(new[] { new { name = "现金", values = new double[] { 100, 40, -30, 110 } } }),
}, expect: "\"totals\":[\"期初\",\"期末\"]");
Check(waterfall.Contains("\"type\":\"waterfall\"") && waterfall.Contains("\"values\":[100,40,-30,110]") && waterfall.Contains("现金流"), "waterfall chart reads back its data");
var waterfallId = IdOf(await Call("update_chart", new()
{
    ["slide"] = 3, ["shapeId"] = IdOf(waterfall), ["series"] = J(new[] { new { name = "现金", values = new double[] { 100, 60, -20, 140 } } }),
}, expect: "\"values\":[100,60,-20,140]"));
var treemap = await Call("add_chart", new()
{
    ["slide"] = 3, ["chartType"] = "treemap", ["left"] = 500, ["top"] = 20, ["width"] = 440, ["height"] = 300,
    ["categories"] = new[] { "亚洲 > 中国", "亚洲 > 日本", "欧洲 > 德国" },
    ["series"] = J(new[] { new { name = "销量", values = new double[] { 50, 20, 30 } } }),
}, expect: "\"categories\":[\"亚洲 > 中国\",\"亚洲 > 日本\",\"欧洲 > 德国\"]");
await Call("update_chart", new() { ["slide"] = 3, ["shapeId"] = IdOf(treemap), ["chartType"] = "sunburst" }, expect: "\"type\":\"sunburst\"");
var column = await Call("update_chart", new() { ["slide"] = 3, ["shapeId"] = waterfallId, ["chartType"] = "column" }, expect: "\"values\":[100,60,-20,140]");
Check(column.Contains("\"type\":\"column\"") && column.Contains("\"title\":\"现金流\""), "changing a waterfall into a column chart keeps the data and the title");
await Call("render_slide", new() { ["slide"] = 3 });

// 用户在 PowerPoint 里插入的图表带嵌入工作簿（数据区是一张表格）。改数据时只改工作簿里对应的单元格：
// 工作簿里别的公式保留并重算，表格随数据伸缩，系列名同步成表格列名。工作簿在后台加载，不弹 Excel 窗口
await Call("add_slide", new() { ["layout"] = "7" });
await Call("com_invoke", new() { ["path"] = "Slides(4).Shapes.AddChart2(-1,51,40,40,400,260).Name" });
const string NativeSheet = "Slides(4).Shapes(1).Chart.ChartData.Workbook.Worksheets(1)";
await Call("com_invoke", new() { ["path"] = NativeSheet + ".Range(\"F1\").Formula", ["action"] = "set", ["value"] = J("==SUM(B2:B5)") }, expect: "=SUM(B2:B5)");
await Call("com_invoke", new() { ["path"] = "Slides(4).Shapes(1).Chart.ChartData.Workbook.Close()" });
var native = JsonDocument.Parse(await Call("get_slide", new() { ["slide"] = 4 }, quiet: true)).RootElement.GetProperty("shapes")[0].GetProperty("id").GetInt32();
await Call("update_chart", new()
{
    ["slide"] = 4, ["shapeId"] = native,
    ["series"] = J(new[] { new { name = "收入", values = new double[] { 10, 20, 30, 40, 50 } }, new { name = "成本", values = new double[] { 1, 2, 3, 4, 5 } } }),
}, expect: "\"values\":[10,20,30,40,50]");
await Call("com_invoke", new() { ["path"] = "Slides(4).Shapes(1).Chart.SeriesCollection(1).Formula" }, expect: "=SERIES(Sheet1!$B$1,Sheet1!$A$2:$A$6,Sheet1!$B$2:$B$6,1)");
await Call("com_invoke", new() { ["path"] = NativeSheet + ".Range(\"F1\").Formula" }, expect: "=SUM(B2:B5)");
await Call("com_invoke", new() { ["path"] = NativeSheet + ".Range(\"F1\").Value" }, expect: "\"result\":100");
await Call("com_invoke", new() { ["path"] = NativeSheet + ".ListObjects(1).Range.Address" }, expect: "$A$1:$C$6");
await Call("com_invoke", new() { ["path"] = NativeSheet + ".ListObjects(1).ListColumns(2).Name" }, expect: "收入");
await Call("com_invoke", new() { ["path"] = "Slides(4).Shapes(1).Chart.ChartData.Workbook.Close()" });
await Call("get_deck_outline", new() { ["presentation"] = "PPT MCP 冒烟测试" }, expect: "功能一览");
var theme = await Call("get_theme", new() { ["presentation"] = "第二个文稿" }, expect: "accent1", quiet: true);
var firstTheme = JsonDocument.Parse(theme).RootElement.GetProperty("builtInThemes").EnumerateArray().First().GetString();
await Call("set_theme", new()
{
    ["theme"] = firstTheme,
    ["colors"] = J(new { accent1 = "#C00000" }),
    ["fonts"] = J(new { majorEastAsian = "微软雅黑", minorEastAsian = "微软雅黑" }),
}, expect: "\"accent1\":\"#C00000\"");
await Call("render_slide", new() { ["slide"] = 1 });

// 东亚主题字体要连主题里按脚本指定的简体中文字体一起改，否则中文标题仍是原主题的字体。
// 颜色写主题色名时引用主题，之后改主题色会跟着变；文字框和图表的排版参数一次给全
await Call("set_theme", new() { ["fonts"] = J(new { majorEastAsian = "楷体" }) });
var themed = await Call("build_slide", new()
{
    ["title"] = "主题字体和主题色",
    ["elements"] = J(new object[]
    {
        new { type = "text", name = "Spaced", left = 60, top = 300, width = 400, height = 60, text = "第一段\n第二段 [μ 子]{color=accent1}", color = "dark2", margins = "0", lineSpacing = 1.3, spaceAfter = 6 },
        new
        {
            type = "chart", name = "Clean", chartType = "column", left = 480, top = 300, width = 400, height = 200, categories = new[] { "a", "b" },
            series = new[] { new { name = "s", values = new[] { 1.0, 2.0 }, color = "accent4", pointColors = new string?[] { null, "accent1" } } },
            dataLabels = true, labelFormat = "0\"%\"", gridlines = false, valueAxis = false, gapWidth = 60,
        },
    }),
}, expect: "\"nameFarEast\":\"楷体\"");
Check(themed.Contains("[μ 子]{color=accent1}"), "markdown reads a theme color back by name, as one span across Latin and CJK runs");
var themedSlide = $"Slides({JsonDocument.Parse(themed).RootElement.GetProperty("slide").GetProperty("index").GetInt32()})";
await Call("com_invoke", new() { ["path"] = themedSlide + ".Shapes(\"Spaced\").TextFrame2.MarginLeft" }, expect: "\"result\":0");
await Call("com_invoke", new() { ["path"] = themedSlide + ".Shapes(\"Spaced\").TextFrame2.TextRange.ParagraphFormat.SpaceWithin" }, expect: "\"result\":1.3");
await Call("com_invoke", new() { ["path"] = themedSlide + ".Shapes(\"Clean\").Chart.ChartGroups(1).GapWidth" }, expect: "\"result\":60");
await Call("com_invoke", new() { ["path"] = themedSlide + ".Shapes(\"Clean\").Chart.Axes(2).HasMajorGridlines" }, expect: "\"result\":false");
await Call("com_invoke", new() { ["path"] = themedSlide + ".Shapes(\"Clean\").Chart.SeriesCollection(1).DataLabels().NumberFormat" }, expect: "0\\\"%\\\"");
await Call("set_theme", new() { ["colors"] = J(new { accent1 = "#00B050" }) });
// #00B050 的 BGR 整数
await Call("com_invoke", new() { ["path"] = themedSlide + ".Shapes(\"Clean\").Chart.SeriesCollection(1).Points(2).Format.Fill.ForeColor.RGB" }, expect: "\"result\":5287936");
await Call("com_invoke", new() { ["path"] = themedSlide + ".Shapes(\"Spaced\").TextFrame2.TextRange.Characters(11, 1).Font.Fill.ForeColor.RGB" }, expect: "\"result\":5287936");

// 标注压在图表的类别轴刻度上要报出来；数值轴已隐藏，那一侧不算
var themedIndex = JsonDocument.Parse(themed).RootElement.GetProperty("slide").GetProperty("index").GetInt32();
await Call("add_textbox", new() { ["slide"] = themedIndex, ["left"] = 600, ["top"] = 478, ["width"] = 120, ["height"] = 20, ["fontSize"] = 12, ["text"] = "压住刻度的标注" });
var axisCheck = await Call("check_slide", new() { ["slide"] = themedIndex }, expect: "category axis labels of chart 'Clean'");
Check(!axisCheck.Contains("value axis labels"), "check_slide ignores the hidden value axis");

// 整页重建换到没有占位符的版式时，旧标题不能孤零零留下
var layouts = JsonDocument.Parse(await Call("list_layouts", quiet: true)).RootElement;
var blankLayout = layouts.EnumerateArray().First(l => l.GetProperty("placeholders").GetArrayLength() == 0).GetProperty("index").GetInt32();
var rebuilt = await Call("build_slide", new()
{
    ["slide"] = themedIndex,
    ["layout"] = blankLayout.ToString(),
    ["clear"] = true,
    ["elements"] = J(new[] { new { type = "text", left = 60, top = 60, width = 400, height = 40, text = "重建后的页面" } }),
});
Check(!rebuilt.Contains("\"placeholder\"") && rebuilt.Contains("重建后的页面"), "build_slide clear removes placeholders the new layout does not have");

// 母版点缀和设计评分在单独的临时文稿里测，测完关掉
await Call("create_presentation", expect: "\"slides\":0");
var decorated = await Call("decorate_master", new()
{
    ["background"] = "pattern:5Percent,light2,light1",
    ["elements"] = J(new object[]
    {
        new { type = "shape", name = "tag", shapeType = "rectangle", left = 60, top = 24, width = 32, height = 4, fillColor = "accent1", lineColor = "none" },
        new { type = "line", left = 60, top = 510, width = 840, height = 0, lineColor = "light2", lineWidth = 0.75, lineDash = "dash" },
    }),
}, expect: "Decor tag");
Check(decorated.Contains("pattern:5Percent") && decorated.Contains("\"Decor 2\""), "decorate_master: pattern background and named decorations on the master");
await Call("com_invoke", new() { ["path"] = "SlideMaster.Shapes(\"Decor 2\").Line.DashStyle" }, expect: "\"result\":4");
await Call("decorate_master", new() { ["layout"] = "7", ["showMasterDecor"] = false }, expect: "\"showsMasterDecor\":false");
await Call("decorate_master", new() { ["elements"] = J(new[] { new { type = "chart" } }) }, expectError: true, expect: "Decoration elements can be");
Check(!(await Call("decorate_master", new() { ["clear"] = true }, quiet: true)).Contains("Decor tag"), "decorate_master clear removes only the earlier decorations");

// 多种视觉手法产生检查建议，不能直接决定风格优劣或审美分数
var cards = new List<object> { new { type = "text", left = 60, top = 36, width = 300, height = 20, text = "PART 01 / OVERVIEW", fontSize = 11, color = "#5CE1E6" } };
foreach (var (x, color) in new[] { (60, "#5CE1E6"), (280, "#8A7CFF"), (500, "#F2C14E"), (720, "#FF5C8A") })
{
    cards.Add(new
    {
        type = "shape", shapeType = "roundedRectangle", left = x, top = 180, width = 195, height = 260, fillColor = "#1B2250", lineColor = "none",
        text = "要点\n说明文字", fontSize = 10, color = "#7C85B4", animation = new { effect = "Bounce" },
    });
    cards.Add(new { type = "shape", shapeType = "rectangle", left = x, top = 180, width = 5, height = 260, fillColor = color, lineColor = "none" });
}

await Call("build_slide", new() { ["layout"] = "7", ["background"] = "#070A1E,#151B4D,90", ["transition"] = "vortex", ["elements"] = J(cards) });
await Call("build_slide", new()
{
    ["layout"] = "6", ["title"] = "到达地球的宇宙射线，近九成是质子",
    ["elements"] = J(new object[]
    {
        new { type = "line", left = 60, top = 140, width = 840, height = 0, lineColor = "dark1", lineWidth = 1 },
        new { type = "text", left = 60, top = 160, width = 552, height = 120, text = "按粒子数计，质子约占 89%，氦核约占 9%。", fontSize = 20, margins = "0" },
        new { type = "line", left = 60, top = 300, width = 840, height = 0, lineColor = "light2", lineWidth = 0.75 },
    }),
});

// 出血的大号淡字以 Decor 命名：check_slide 不报越界；两个列表都逐条出现，9 次点击太多
var stepByStep = new { effect = "Fade", animateBy = "paragraph" };
await Call("build_slide", new()
{
    ["layout"] = "7",
    ["elements"] = J(new object[]
    {
        new { type = "text", name = "Decor numeral", left = 600, top = 230, width = 420, height = 340, text = "02", fontSize = 320, color = "light2", margins = "0", autoFit = "none" },
        new { type = "text", left = 60, top = 160, width = 400, height = 200, text = "- 太阳\n- 超新星遗迹\n- 活动星系核\n- 伽马暴\n- 中子星\n- 黑洞", fontSize = 20, margins = "0", animation = stepByStep },
        new { type = "text", left = 60, top = 380, width = 400, height = 100, text = "- 质子\n- 氦核\n- 重核", fontSize = 20, margins = "0", animation = stepByStep },
    }),
});
await Call("check_slide", new() { ["slide"] = 3 }, expect: "No layout issues");

// 大数字和解释它的那句话隔得太远，旁边还有第二个放大的数字；11 个字在 10 个字宽的框里折行，最后一行只剩一个字
await Call("build_slide", new()
{
    ["layout"] = "7",
    ["elements"] = J(new object[]
    {
        new { type = "text", left = 52, top = 100, width = 600, height = 160, text = "28%", fontSize = 120, margins = "0", autoFit = "none" },
        new { type = "text", left = 680, top = 100, width = 160, height = 80, text = "+3%", fontSize = 60, margins = "0", autoFit = "none" },
        new { type = "text", left = 60, top = 360, width = 205, height = 60, text = "一二三四五六七八九十一", fontSize = 20, margins = "0" },
        new { type = "text", name = "竖排", left = 860, top = 100, width = 40, height = 160, text = "竖排题签", fontSize = 24, margins = "0", vertical = true, autoFit = "none" },
    }),
});
await Call("check_slide", new() { ["slide"] = 4 }, expect: "last line is only '一'");
await Call("com_invoke", new() { ["path"] = "Slides(4).Shapes(\"竖排\").TextFrame2.Orientation" }, expect: "\"result\":4");
var scored = JsonDocument.Parse(await Call("score_design", quiet: true)).RootElement;
var motion = scored.GetProperty("motion").GetRawText();
Check(motion.Contains("9 clicks"), "score_design: too many clicks on one slide are listed under motion");
Check(motion.Contains("Bounce") && motion.Contains("vortex"), "score_design: showy effects and transitions are listed under motion");
Check(scored.GetProperty("errors").GetRawText().Contains("pt text is too small") && scored.GetProperty("status").GetString() == "needs fixes",
    "score_design: text under 12 pt is an error, and detected errors set status to 'needs fixes'");
var bigNumbers = scored.GetProperty("slides")[3].GetProperty("items").GetRawText();
Check(bigNumbers.Contains("more than 90 pt above") && bigNumbers.Contains("oversized numbers"),
    "score_design: a big number far from its explaining line, and two enlarged numbers on one slide, are flagged");
var aiSlide = scored.GetProperty("slides")[0];
var aiWhy = aiSlide.GetProperty("items").GetRawText();
Check(!aiSlide.TryGetProperty("score", out _) && aiWhy.Contains("rounded-corner") && aiWhy.Contains("left edge of a card"),
    "score_design: cards and side bars produce observations without a style score");
Check(!scored.TryGetProperty("score", out _) && !scored.TryGetProperty("grade", out _) &&
    !aiSlide.GetProperty("items").EnumerateArray().Any(i => i.TryGetProperty("points", out _)),
    "score_design: no aggregate score, letter grade or aesthetic penalty points");
var cleanSlide = scored.GetProperty("slides")[1];
Check(cleanSlide.GetProperty("items").GetRawText().Contains("long rules"),
    "score_design: separator rules remain visible for contextual review");
Check(scored.GetProperty("deck").GetRawText().Contains("English decoration labels"), "score_design: English eyebrow labels in a Chinese deck are flagged");
// 表现性风格有建议但没有交付错误时，不能被判为低分或需修复。
await Call("build_slide", new()
{
    ["layout"] = "7", ["background"] = "#101030,#303080,90",
    ["elements"] = J(new object[]
    {
        new { type = "text", left = 60, top = 60, width = 500, height = 70, text = "品牌构图", fontSize = 40, color = "#FFFFFF", margins = "0" },
        new { type = "shape", shapeType = "roundedRectangle", left = 60, top = 180, width = 340, height = 180, fillColor = "#F8B84E,#F2D4A0,0", lineColor = "none" },
        new { type = "shape", shapeType = "roundedRectangle", left = 460, top = 180, width = 340, height = 180, fillColor = "#70DDC0", lineColor = "none" },
    }),
});
var expressive = JsonDocument.Parse(await Call("score_design", new() { ["slides"] = "5" }, quiet: true)).RootElement;
Check(expressive.GetProperty("errors").GetArrayLength() == 0 && expressive.GetProperty("status").GetString() == "reviewed" &&
    expressive.GetProperty("slides")[0].GetProperty("items").GetRawText().Contains("gradient") && !expressive.TryGetProperty("deck", out _),
    "score_design: a readable gradient/card design is reviewed with suggestions; partial review omits deck checks");

await Call("close_presentation", new() { ["save"] = false }, expect: "Closed");
// 背景层：五页内容页只有母版上一个小色标，报"页页素底"；内容页版式加一条半透明标题色带后不再报。
// 深色色面上的浅色字不算低对比，太深的背景大字要报
await Call("create_presentation", expect: "\"slides\":0");
await Call("decorate_master", new()
{
    ["elements"] = J(new object[]
    {
        new { type = "shape", name = "tag", shapeType = "rectangle", left = 60, top = 24, width = 32, height = 4, fillColor = "accent1", lineColor = "none" },
        new { type = "line", name = "base rule", left = 60, top = 510, width = 840, height = 0, lineColor = "light2", lineWidth = 0.75 },
    }),
});
for (var i = 1; i <= 5; i++)
{
    await Call("build_slide", new()
    {
        ["layout"] = "6", ["title"] = $"第 {i} 页的结论",
        ["elements"] = J(new[] { new { type = "text", left = 60, top = 160, width = 552, height = 80, text = "正文说明，证明标题的那句结论。", fontSize = 20, margins = "0" } }),
    }, quiet: true);
}

async Task<string> DeckItems() => JsonDocument.Parse(await Call("score_design", quiet: true)).RootElement.GetProperty("deck").GetRawText();
var plainDeck = await DeckItems();
Check(plainDeck.Contains("have anything on the background") && !plainDeck.Contains("\"points\""),
    "score_design: content slides on a blank page one after another get a contextual reminder without points");
Check(plainDeck.Contains("runs across 5 of 5 slides"), "score_design: a rule on the master across every slide is pointed out");
await Call("decorate_master", new()
{
    ["layout"] = "6",
    ["elements"] = J(new[] { new { type = "shape", name = "title band", shapeType = "rectangle", left = 0, top = 0, width = 960, height = 112, fillColor = "light2", lineColor = "none", transparency = 0.5 } }),
});
await Call("com_invoke", new() { ["path"] = "SlideMaster.CustomLayouts(6).Shapes(\"Decor title band\").Fill.Transparency" }, expect: "\"result\":0.5");
Check(!(await DeckItems()).Contains("have anything on the background"), "score_design: a tinted title band on the content layout counts as a background layer");

await Call("build_slide", new()
{
    ["layout"] = "7",
    ["elements"] = J(new object[]
    {
        new { type = "shape", name = "Decor field", shapeType = "rectangle", left = 0, top = 0, width = 480, height = 540, fillColor = "dark1", lineColor = "none" },
        new { type = "text", left = 60, top = 200, width = 380, height = 60, text = "深色色面上的浅色字", fontSize = 28, color = "light1", margins = "0" },
        new { type = "text", name = "Decor glyph", left = 560, top = 150, width = 460, height = 420, text = "豚", fontSize = 360, color = "dark2", margins = "0", autoFit = "none" },
        new { type = "text", left = 520, top = 500, width = 300, height = 20, text = "来源：页底注释压在母版的底部细线上", fontSize = 12, margins = "0" },
    }),
});
await Call("check_slide", new() { ["slide"] = 6 }, expect: "runs into the line 'Decor base rule'");
var layered = JsonDocument.Parse(await Call("score_design", new() { ["slides"] = "6" }, quiet: true)).RootElement;
Check(!layered.GetProperty("errors").GetRawText().Contains("low-contrast") &&
    layered.GetProperty("slides")[0].GetProperty("items").GetRawText().Contains("oversized background type is too dark"),
    "score_design: light text on a dark field is fine; dark oversized background type is flagged");

// 后加的不透明色块（或图片）叠在文字上面，字被挡住了
await Call("build_slide", new()
{
    ["layout"] = "7",
    ["elements"] = J(new object[]
    {
        new { type = "text", left = 60, top = 60, width = 400, height = 40, text = "被后加的色块挡住的字", fontSize = 20, margins = "0" },
        new { type = "shape", name = "Cover box", shapeType = "rectangle", left = 40, top = 40, width = 300, height = 100, fillColor = "accent2", lineColor = "none" },
    }),
});
await Call("check_slide", new() { ["slide"] = 7 }, expect: "is hidden under 'Cover box'");

// 以 Decor 命名的整页画也算有图的页；写在画的留白里的标题不算"空白版式上自己摆的标题"
await Call("build_slide", new()
{
    ["layout"] = "7",
    ["elements"] = J(new object[]
    {
        new { type = "image", name = "Decor painting", path = Path.Combine(outDir, "render_slide-3.png"), left = 0, top = 0, width = 960, height = 540 },
        new { type = "text", left = 60, top = 48, width = 400, height = 50, text = "画留出的空白里写标题", fontSize = 30, margins = "0" },
        new { type = "text", left = 60, top = 140, width = 400, height = 240, fontSize = 18, margins = "0",
            text = "正文写在画留出的空纸上，这一页的画面就是那张整页的画，标题也跟着画的留白走，不在母版标题的位置。再多写几句话，让它不像只有一两句话的大字页。画和字之间不需要分隔线。" },
    }),
});
var painted = await DeckItems();
Check(painted.Contains("only 1 of 8 slides") && !painted.Contains("a title drawn as a text box"),
    "score_design: a full-page 'Decor' painting counts as a visual, and a title in its empty paper is not a misplaced title");

// 标题坐在一条竖着贯穿整页的淡色侧栏上，正文离侧栏的边只有 12：像一道缝
await Call("build_slide", new()
{
    ["layout"] = "7",
    ["elements"] = J(new object[]
    {
        new { type = "shape", name = "Decor side field", shapeType = "rectangle", left = 0, top = 0, width = 336, height = 540, fillColor = "light2", lineColor = "none", transparency = 0.45 },
        new { type = "text", left = 60, top = 60, width = 264, height = 120, text = "三十年里，保护从一部法律扩大到整片山水", fontSize = 28, margins = "0" },
        new { type = "text", left = 348, top = 100, width = 552, height = 200, text = "1989 年《野生动物保护法》施行，国家开始依法保护野生动物。", fontSize = 18, margins = "0" },
    }),
});
var sideField = JsonDocument.Parse(await Call("score_design", new() { ["slides"] = "9" }, quiet: true)).RootElement.GetProperty("slides")[0].GetProperty("items").GetRawText();
Check(sideField.Contains("faint color field"), "score_design: content right at the edge of a faint full-height side field is pointed out");
await Call("close_presentation", new() { ["save"] = false }, expect: "Closed");
await Call("get_theme", new() { ["presentation"] = "第二个文稿" }, quiet: true);

// 生图：参数先校验（不需要 codex）；PPTMCP_SMOKE_CODEX=1 时真的调本机的 codex 生成一张透明底小图（约 40 秒，消耗账号额度）
await Call("generate_images", new() { ["images"] = J(new[] { new { prompt = "a pebble", path = "pebble.png" } }) }, expectError: true, expect: "must be an absolute path ending in .png");
await Call("generate_images", new() { ["images"] = J(new[] { new { prompt = "a pebble", path = Path.Combine(outDir, "pebble.png"), aspect = "5:1" } }) },
    expectError: true, expect: "too stretched");
await Call("generate_images", new() { ["images"] = J(new[] { new { prompt = "paler", path = Path.Combine(outDir, "pebble.png"), source = Path.Combine(outDir, "missing.png") } }) },
    expectError: true, expect: "existing png, jpg or webp");
if (Environment.GetEnvironmentVariable("PPTMCP_SMOKE_CODEX") == "1")
{
    var pebble = Path.Combine(outDir, "smoke-pebble.png");
    File.Delete(pebble);
    await Call("generate_images", new()
    {
        ["images"] = J(new[] { new { prompt = "a single smooth grey river pebble, soft daylight", path = pebble, aspect = "1:1", transparent = true } }),
    }, expect: "Generated 1 of 1");
    Check(File.Exists(pebble), "generate_images writes the picture to the given path");
}

// 错误路径：应返回 isError 且带可读信息
await Call("get_slide", new() { ["slide"] = 99, ["presentation"] = "PPT MCP 冒烟测试" }, expectError: true, expect: "has 5 slide(s)");
await Call("add_shape", new() { ["slide"] = 1, ["shapeType"] = "nope", ["left"] = 0, ["top"] = 0, ["width"] = 10, ["height"] = 10 }, expectError: true, expect: "Unknown shapeType");

// 目标文件只读时先拦下：交给 PowerPoint 的话它会弹出报错对话框，把调用卡住
var readOnly = Path.Combine(outDir, "readonly.pptx");
File.WriteAllBytes(readOnly, [0]);
File.SetAttributes(readOnly, FileAttributes.ReadOnly);
await Call("save_presentation", new() { ["path"] = readOnly, ["overwrite"] = true, ["presentation"] = "PPT MCP 冒烟测试" }, expectError: true, expect: "is read-only");
File.SetAttributes(readOnly, FileAttributes.Normal);
File.Delete(readOnly);
await Call("save_presentation", new() { ["path"] = Path.Combine(outDir, "smoke.pptx"), ["overwrite"] = true, ["presentation"] = "PPT MCP 冒烟测试" }, expect: "smoke.pptx");
// 模型常把路径写成正斜杠，PowerPoint 的 FullName 是反斜杠
await Call("get_deck_outline", new() { ["presentation"] = Path.Combine(outDir, "smoke.pptx").Replace('\\', '/') }, expect: "功能一览", quiet: true);
// 原地保存并嵌入字体：要另存到和 FullName 完全一致的路径，写法不同会被当成别的文件而报"正在使用"
// 结果里列出实际嵌进文件的字体（读保存好的文件，不信 COM 的标志）
var embedResult = await Call("save_presentation", new() { ["embedFonts"] = true, ["presentation"] = "smoke.pptx" }, expect: "Embedded fonts: ");
Check(!embedResult.Contains("Embedded fonts: none"), "save_presentation embedFonts reports the fonts it embedded");
using (var saved = System.IO.Compression.ZipFile.OpenRead(Path.Combine(outDir, "smoke.pptx")))
{
    Check(saved.Entries.Any(e => e.FullName.StartsWith("ppt/fonts/", StringComparison.Ordinal)), "save_presentation embedFonts embeds the fonts in place");
}

// 主题里写英文名 DengXian，文件里记录的是本地化名：按同一款字体算，不能报成没嵌进去
await Call("set_theme", new() { ["fonts"] = J(new { minorLatin = "DengXian", minorEastAsian = "DengXian" }), ["presentation"] = "smoke.pptx" });
var aliasResult = await Call("save_presentation", new() { ["embedFonts"] = true, ["presentation"] = "smoke.pptx" }, expect: "Embedded fonts: ");
Check(!(aliasResult.Split("Not embedded:").ElementAtOrDefault(1) ?? "").Contains("DengXian"), "save_presentation embedFonts matches a font's English and localized names");
await Call("export_presentation", new() { ["path"] = Path.Combine(outDir, "smoke.pdf") });
await Call("insert_slides_from_file", new() { ["path"] = Path.Combine(outDir, "smoke.pptx"), ["fromSlide"] = 2, ["toSlide"] = 3, ["presentation"] = "第二个文稿" }, expect: "Inserted 2");
await Call("close_presentation", new() { ["save"] = false, ["presentation"] = "第二个文稿" }, expect: "Closed");
// 显式指定文稿：用户若同时开着别的文稿，不指定时可能落到用户的活动窗口上
await Call("close_presentation", new() { ["save"] = false, ["presentation"] = "smoke.pptx" }, expect: "Closed smoke.pptx");

await FeatureRegressions.Run(Call, Check, outDir);
await RecipeRegressions.Run(Call, Check, outDir);

// 图表数据编辑会拉起后台 Excel，结束后不应残留（进程数不比开始时多）
// 后台 Excel 由 PowerPoint 管理，文稿关闭后会自行退出，给它一点时间
var excelAfter = ExcelProcessCount();
for (var waited = 0; waited < 15000 && excelAfter > excelBefore; waited += 500)
{
    await Task.Delay(500);
    excelAfter = ExcelProcessCount();
}
var excelOk = excelAfter <= excelBefore;
if (!excelOk)
{
    failures++;
}

Console.WriteLine($"{(excelOk ? "ok  " : "FAIL")} Excel processes: before {excelBefore}, after {excelAfter}");

// 测试开始时 PowerPoint 没在运行：服务退出时应关掉它自己启动的、已经没有文稿的 PowerPoint
if (!powerPointBefore)
{
    await client.DisposeAsync();
    var powerPointAfter = PowerPointRunning();
    for (var waited = 0; waited < 15000 && powerPointAfter; waited += 500)
    {
        await Task.Delay(500);
        powerPointAfter = PowerPointRunning();
    }

    failures += powerPointAfter ? 1 : 0;
    Console.WriteLine($"{(powerPointAfter ? "FAIL" : "ok  ")} PowerPoint started by the server quits when the server exits");
}

Console.WriteLine(failures == 0 ? "ALL PASSED" : $"{failures} FAILURE(S)");
return failures == 0 ? 0 : 1;
