using System.Text.Json;
using static Outputs;

/// <summary>
/// skills/ppt-design 里 com_invoke 配方的回归：自定义放映、整数数组、图片效果参数、备注页和讲义 PDF。
/// 这几条曾在真机上失败过；独立临时文稿，finally 关闭，支持 --regressions 单独运行。
/// </summary>
internal static class RecipeRegressions
{
    public static async Task Run(
        Func<string, Dictionary<string, object?>?, bool, string?, bool, Task<string>> call,
        Action<bool, string> check, string outDir)
    {
        Task<string> Call(string tool, Dictionary<string, object?>? args = null, bool error = false, string? expect = null) =>
            call(tool, args, error, expect, true);
        async Task<JsonElement> Read(string path)
        {
            var root = JsonDocument.Parse(await Call("com_invoke", new() { ["path"] = path })).RootElement;
            return root.TryGetProperty("result", out var result) ? result.Clone() : JsonSerializer.SerializeToElement<object?>(null);
        }
        Task<string> Set(string path, object value) => Call("com_invoke", new() { ["path"] = path, ["action"] = "set", ["value"] = value });
        static string NameOf(string json) => JsonDocument.Parse(json).RootElement.GetProperty("name").GetString()!;

        await Call("create_presentation");
        try
        {
            for (var i = 1; i <= 3; i++) await Call("add_slide", new() { ["title"] = $"Page {i}" });

            // 自定义放映：SlideID 列表必须是 Long 数组，VARIANT 数组会被拒绝
            var ids = new[] { (await Read("Slides(2).SlideID")).GetInt32(), (await Read("Slides(3).SlideID")).GetInt32() };
            await Call("com_invoke", new() { ["path"] = $"SlideShowSettings.NamedSlideShows.Add(\"Detail\", [{ids[0]}, {ids[1]}])" });
            check((await Read("SlideShowSettings.NamedSlideShows(\"Detail\").Count")).GetInt32() == 2, "recipes: custom show accepts a SlideID array");
            var button = NameOf(await Call("add_shape", new()
            {
                ["slide"] = 1, ["shapeType"] = "rectangle", ["left"] = 60, ["top"] = 400, ["width"] = 160, ["height"] = 50, ["text"] = "Detail",
            }));
            var action = $"Slides(1).Shapes(\"{button}\").ActionSettings(1)";
            await Set($"{action}.Action", 10);
            await Set($"{action}.SlideShowName", "Detail");
            await Set($"{action}.ShowAndReturn", -1);
            check((await Read($"{action}.Action")).GetInt32() == 10 && (await Read($"{action}.SlideShowName")).GetString() == "Detail" &&
                (await Read($"{action}.ShowAndReturn")).GetInt32() == -1, "recipes: button plays the custom show and returns");
            check((await Read("Slides(1).Shapes.Range([1, 2]).Count")).GetInt32() == 2, "recipes: Shapes.Range still accepts an index array");

            // 图片效果参数只能按名字取；Insert 写在 set 路径里也只调用一次
            await Call("render_slide", new() { ["slide"] = 1 });
            var picture = NameOf(await Call("add_image", new()
            {
                ["slide"] = 2, ["path"] = Path.Combine(outDir, "render_slide-1.png"), ["left"] = 500, ["top"] = 300, ["width"] = 300,
            }));
            var fill = $"Slides(2).Shapes(\"{picture}\").Fill";
            await Set($"{fill}.PictureEffects.Insert(24).EffectParameters(\"Saturation\").Value", 0);
            await Set($"{fill}.PictureEffects.Insert(9).EffectParameters(\"Grain Size\").Value", 60);
            check((await Read($"{fill}.PictureEffects.Count")).GetInt32() == 2 &&
                (await Read($"{fill}.PictureEffects(1).EffectParameters(\"Saturation\").Value")).GetDouble() == 0 &&
                (await Read($"{fill}.PictureEffects(2).EffectParameters(\"Grain Size\").Value")).GetDouble() == 60,
                "recipes: picture effect parameters are set by name");
            await Set($"Slides(2).Shapes(\"{picture}\").PictureFormat.ColorType", 2);
            check((await Read($"Slides(2).Shapes(\"{picture}\").PictureFormat.ColorType")).GetInt32() == 2, "recipes: picture switches to grayscale");

            // 备注页、讲义 PDF 走 export_presentation（com_invoke 调 ExportAsFixedFormat 会类型不匹配）
            await Call("set_notes", new() { ["slide"] = 1, ["notes"] = "Speaker notes" });
            await Call("com_invoke", new() { ["path"] = "Slides(3).SlideShowTransition.Hidden", ["action"] = "set", ["value"] = -1 });
            foreach (var (content, hidden, pages) in new[] { ("notes", false, 2), ("notes", true, 3), ("handouts6", true, 1) })
            {
                var pdf = Path.Combine(outDir, $"recipe-{content}{(hidden ? "-hidden" : "")}.pdf");
                File.Delete(pdf);
                await Call("export_presentation", new() { ["path"] = pdf, ["content"] = content, ["includeHidden"] = hidden }, expect: content);
                check(File.Exists(pdf) && PdfPages(pdf) == pages, $"recipes: {content} PDF{(hidden ? " with hidden slides" : "")} has {pages} page(s)");
            }

            check((await Read("Slides(3).SlideShowTransition.Hidden")).GetInt32() == -1, "recipes: exporting hidden slides leaves them hidden");

            await Call("export_presentation", new() { ["path"] = Path.Combine(outDir, "recipe-bad.pdf"), ["content"] = "notez" }, error: true, expect: "handouts6");

            // 断链：源文件不在时 get_slide 标 sourceMissing、check_slide 报警；改 SourceFullName 修复（链接图片和链接的 Excel 对象同一套 LinkFormat）
            var linkDir = Path.Combine(outDir, "recipe-links");
            Directory.CreateDirectory(linkDir);
            var original = Path.Combine(linkDir, "original.png");
            var moved = Path.Combine(linkDir, "moved.png");
            File.Copy(Path.Combine(outDir, "render_slide-1.png"), original, true);
            File.Copy(original, moved, true);
            var linked = $"Slides(3).Shapes.AddPicture(\"{original.Replace("\\", "\\\\")}\", true, false, 500, 300, 200, 112)";
            // 空内容占位符会接住图片：形状类型是占位符，ContainedType 才是链接图片
            var linkedName = JsonDocument.Parse(await Call("com_invoke", new() { ["path"] = linked })).RootElement.GetProperty("result").GetProperty("name").GetString();
            check((await Call("get_slide", new() { ["slide"] = 3 })).Contains("original.png") &&
                !(await Call("check_slide", new() { ["slide"] = 3 })).Contains("missing"), "links: get_slide reports the source of a linked picture");
            File.Delete(original);
            check((await Call("get_slide", new() { ["slide"] = 3 })).Contains("\"sourceMissing\":true") &&
                (await Call("check_slide", new() { ["slide"] = 3 })).Contains("missing"), "links: a missing source is flagged by get_slide and check_slide");
            await Set($"Slides(3).Shapes(\"{linkedName}\").LinkFormat.SourceFullName", moved);
            check(!(await Call("get_slide", new() { ["slide"] = 3 })).Contains("sourceMissing"), "links: repointing SourceFullName repairs the link");
            Directory.Delete(linkDir, true);

            // 无障碍验收：get_slide 按叠放次序（读屏顺序）列出替代文字和装饰标记
            await Set($"Slides(2).Shapes(\"{picture}\").AlternativeText", "Team photo");
            await Set("Slides(2).Shapes(1).Decorative", -1);
            var a11y = await Call("get_slide", new() { ["slide"] = 2 });
            check(a11y.Contains("\"altText\":\"Team photo\"") && a11y.Contains("\"decorative\":true"), "a11y: get_slide reports alt text and decorative shapes");

            // 媒体书签触发：COM 写得进去，get_slide / preview_animation 要报成书签而不是单击
            var tone = Path.Combine(outDir, "recipe-tone.wav");
            Fixtures.WriteTone(tone);
            var media = NameOf(await Call("add_media", new() { ["slide"] = 3, ["path"] = tone, ["left"] = 60, ["top"] = 300, ["width"] = 60, ["height"] = 60 }));
            var point = NameOf(await Call("add_textbox", new() { ["slide"] = 3, ["left"] = 160, ["top"] = 300, ["width"] = 300, ["height"] = 40, ["text"] = "Point" }));
            await Call("com_invoke", new() { ["path"] = $"Slides(3).Shapes(\"{media}\").MediaFormat.MediaBookmarks.Add(500, \"point\")" });
            await Call("com_invoke", new()
            {
                ["path"] = $"Slides(3).TimeLine.InteractiveSequences.Add().AddTriggerEffect(\"=Slides(3).Shapes(\\\"{point}\\\")\", 10, 5, \"=Slides(3).Shapes(\\\"{media}\\\")\", \"point\")",
            });
            var bookmarked = await Call("get_slide", new() { ["slide"] = 3 });
            var bookmarkPreview = await Call("preview_animation", new() { ["slide"] = 3, ["images"] = false });
            check(bookmarked.Contains("\"trigger\":\"OnMediaBookmark\",\"bookmark\":\"point\"") && bookmarkPreview.Contains("whenBookmark"),
                "animations: media bookmark triggers are reported as bookmarks");
            File.Delete(tone);
        }
        finally
        {
            await Call("close_presentation", new() { ["save"] = false });
        }
    }

    // PowerPoint 写出的 PDF 每页一个 /Type /Page 对象（/Pages 是页树节点，不算）
    private static int PdfPages(string path) =>
        System.Text.RegularExpressions.Regex.Matches(File.ReadAllText(path, System.Text.Encoding.Latin1), @"/Type\s*/Page(?![a-zA-Z])").Count;
}
