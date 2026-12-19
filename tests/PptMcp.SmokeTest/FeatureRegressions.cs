using System.Text.Json;
using static Outputs;

/// <summary>新增设计能力的行为回归；独立临时文稿，finally 关闭，支持 --regressions 单独运行。</summary>
internal static class FeatureRegressions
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
        async Task<int> Box(int slide, string text, int x) => IdOf(await Call("add_shape", new()
        {
            ["slide"] = slide, ["shapeType"] = "rectangle", ["left"] = x, ["top"] = 60,
            ["width"] = 150, ["height"] = 60, ["text"] = text,
        }));
        async Task<JsonElement> Animations(int slide)
        {
            var root = JsonDocument.Parse(await Call("get_slide", new() { ["slide"] = slide })).RootElement;
            return root.TryGetProperty("animations", out var items) ? items.Clone() : JsonSerializer.SerializeToElement(Array.Empty<object>());
        }

        await Call("create_presentation");
        var open = true;
        try
        {
            var layouts = JsonDocument.Parse(await Call("list_layouts")).RootElement;
            var blank = layouts.EnumerateArray().First(l => l.GetProperty("placeholders").GetArrayLength() == 0).GetProperty("index").ToString();
            await Call("add_slide", new() { ["layout"] = blank });
            var cancel = await Box(1, "Cancel", 60);
            var url = await Box(1, "Website", 240);
            var next = await Box(1, "Next", 420);
            var hover = await Box(1, "Hover", 600);
            foreach (var id in new[] { cancel, url, next, hover })
            {
                await Call("update_shape", new() { ["slide"] = 1, ["shapeId"] = id, ["link"] = "slide:4" });
            }

            await Call("update_shape", new() { ["slide"] = 1, ["shapeId"] = cancel, ["link"] = "none" });
            await Call("update_shape", new() { ["slide"] = 1, ["shapeId"] = url, ["link"] = "https://example.invalid/" });
            await Call("update_shape", new() { ["slide"] = 1, ["shapeId"] = next, ["link"] = "next" });
            await Call("update_shape", new() { ["slide"] = 1, ["shapeId"] = hover, ["hoverLink"] = "slide:4" });
            await Call("update_shape", new() { ["slide"] = 1, ["shapeId"] = hover, ["hoverLink"] = "none" });
            for (var i = 2; i <= 4; i++) await Call("add_slide", new() { ["layout"] = blank });
            check((await Read("Slides(1).Shapes(1).ActionSettings(1).Action")).GetInt32() == 0, "links: cancelled forward link stays cancelled");
            check((await Read("Slides(1).Shapes(2).ActionSettings(1).Hyperlink.Address")).GetString() == "https://example.invalid/", "links: website replaces pending slide target");
            check((await Read("Slides(1).Shapes(3).ActionSettings(1).Action")).GetInt32() == 1, "links: next-slide action survives pending resolution");
            check((await Read("Slides(1).Shapes(4).ActionSettings(2).Action")).GetInt32() == 0 &&
                (await Read("Slides(1).Shapes(4).ActionSettings(1).Hyperlink.SubAddress")).GetString()!.Length > 0,
                "links: hover and click states are independent");
            check(string.IsNullOrEmpty((await Read("Tags(\"PPTMCP_PENDING_LINK_TARGET\")")).GetString()), "links: resolved deck no longer needs scanning");

            // Pending links survive grouping, saving/reopening, and a target created by duplicate_slide.
            await Call("update_shape", new() { ["slide"] = 1, ["shapeId"] = cancel, ["link"] = "slide:6" });
            await Call("arrange_shapes", new() { ["slide"] = 1, ["shapeIds"] = new[] { cancel, url }, ["action"] = "group" });
            var saved = Path.Combine(outDir, "forward-link-regression.pptx");
            await Call("save_presentation", new() { ["path"] = saved, ["overwrite"] = true });
            await Call("close_presentation", new() { ["save"] = false });
            open = false;
            await Call("open_presentation", new() { ["path"] = saved });
            open = true;
            await Call("add_slide", new() { ["layout"] = blank });
            await Call("duplicate_slide", new() { ["slide"] = 5 });
            var grouped = JsonDocument.Parse(await Call("get_slide", new() { ["slide"] = 1 })).RootElement.GetRawText();
            check(grouped.Contains("slide:6") && string.IsNullOrEmpty((await Read("Tags(\"PPTMCP_PENDING_LINK_TARGET\")")).GetString()),
                "links: grouped pending target resolves after reopening and duplicating");

            var built = JsonDocument.Parse(await Call("build_slide", new()
            {
                ["slide"] = 2, ["layout"] = blank, ["clear"] = true,
                ["elements"] = J(new object[]
                {
                    new { type = "shape", name = "Button", shapeType = "rectangle", left = 60, top = 60, width = 160, height = 50, text = "Reveal" },
                    new { type = "text", name = "Steps", left = 60, top = 160, width = 500, height = 160, text = "First\nSecond\nThird", fontSize = 24 },
                    new { type = "shape", name = "Main", shapeType = "ellipse", left = 700, top = 60, width = 80, height = 80 },
                }),
            })).RootElement.GetProperty("slide").GetProperty("shapes");
            var button = built[0].GetProperty("id").GetInt32();
            var steps = built[1].GetProperty("id").GetInt32();
            var main = built[2].GetProperty("id").GetInt32();
            await Call("add_animation", new() { ["slide"] = 2, ["shapeId"] = main, ["effect"] = "Fade" });
            var interactive = JsonDocument.Parse(await Call("add_animation", new()
            {
                ["slide"] = 2, ["shapeId"] = steps, ["effect"] = "Fade", ["animateBy"] = "paragraph", ["stagger"] = 0.1, ["triggerShapeId"] = button,
            })).RootElement;
            check(interactive.GetArrayLength() == 4 && interactive[1].GetProperty("triggerShapeId").GetInt32() == button &&
                interactive[2].GetProperty("trigger").GetString() == "WithPrevious" && Math.Abs(interactive[3].GetProperty("delay").GetDouble() - 0.2) < 0.001,
                "animations: interactive paragraphs are readable and stagger correctly");
            await Call("add_animation", new()
            {
                ["slide"] = 2, ["shapeId"] = main, ["effect"] = "GrowShrink", ["scale"] = 1.12, ["triggerShapeId"] = button, ["moveTo"] = 1,
            });
            var moved = await Animations(2);
            check(moved[1].GetProperty("shapeId").GetInt32() == main && moved[1].GetProperty("interactiveSequence").GetInt32() == 1,
                "animations: moveTo orders effects inside their interactive sequence");
            await Call("remove_animation", new() { ["slide"] = 2, ["index"] = 2 }, expect: "Removed 1");
            await Call("remove_animation", new() { ["slide"] = 2, ["shapeId"] = steps }, expect: "Removed 3");
            check((await Animations(2)).GetArrayLength() == 1, "animations: global-index and shape deletion preserve unrelated main effects");
            await Call("add_animation", new() { ["slide"] = 2, ["shapeId"] = steps, ["effect"] = "Fade", ["triggerShapeId"] = button });
            await Call("remove_animation", new() { ["slide"] = 2 }, expect: "Removed 2");
            check((await Animations(2)).GetArrayLength() == 0, "animations: removing all clears main and interactive sequences");
            await Call("add_animation", new() { ["slide"] = 2, ["shapeId"] = steps, ["effect"] = "Fade", ["scale"] = 1.2 }, error: true, expect: "GrowShrink");
            check((await Animations(2)).GetArrayLength() == 0, "animations: invalid parameter combination leaves no partial animation");
            await Call("add_animation", new() { ["slide"] = 2, ["shapeId"] = steps, ["effect"] = "Fade", ["animateBy"] = "category", ["triggerShapeId"] = button }, error: true, expect: "Interactive chart builds");
            check((await Animations(2)).GetArrayLength() == 0, "animations: unsupported chart triggers are rejected before mutation");

            // 进阶参数：讲完变暗、逐字、缓动、重复、往返；preview_animation 用文字说出来
            await Call("add_animation", new()
            {
                ["slide"] = 2, ["shapeId"] = steps, ["effect"] = "Fade", ["animateBy"] = "paragraph", ["after"] = "dim:#B0B0B0",
            });
            await Call("add_animation", new()
            {
                ["slide"] = 2, ["shapeId"] = main, ["effect"] = "GrowShrink", ["scale"] = 1.1, ["autoReverse"] = true, ["repeat"] = 2, ["ease"] = "smooth",
            });
            var advanced = await Call("preview_animation", new() { ["slide"] = 2, ["images"] = false });
            check(advanced.Contains("then dims") && advanced.Contains("plays backwards") && advanced.Contains("repeats 2"),
                "animations: after dim, autoReverse and repeat are applied and described");
            var smooth = (await Read("Slides(2).TimeLine.MainSequence.FindFirstAnimationFor(\"=Slides(2).Shapes(3)\").Timing.SmoothEnd")).ToString();
            check(smooth is "-1" or "True" or "true" or "msoTrue", "animations: ease smooth sets a smooth end");
            await Call("remove_animation", new() { ["slide"] = 2 });
            await Call("add_animation", new() { ["slide"] = 2, ["shapeId"] = steps, ["effect"] = "Fade", ["textUnit"] = "letter" });
            check((await Read("Slides(2).TimeLine.MainSequence(1).EffectInformation.TextUnitEffect")).ToString() is "1" or "msoAnimTextUnitEffectByCharacter",
                "animations: textUnit letter plays the text letter by letter");
            await Call("remove_animation", new() { ["slide"] = 2 });
            await Call("add_animation", new() { ["slide"] = 2, ["shapeId"] = steps, ["effect"] = "Fade", ["after"] = "fade" }, error: true, expect: "Invalid after");
            await Call("add_animation", new() { ["slide"] = 2, ["shapeId"] = steps, ["effect"] = "Fade", ["after"] = "hide:accent1" }, error: true, expect: "Only dim");
            check((await Animations(2)).GetArrayLength() == 0, "animations: invalid after values are rejected before mutation");

            await Call("com_invoke", new() { ["path"] = "Slides(3).Shapes.AddPlaceholder(15,60,430,700,40)" });
            await Set("Slides(3).Shapes(1).TextFrame2.TextRange.Text", "Source: essential evidence");
            await Set("Slides(3).Shapes(1).TextFrame2.TextRange.Font.Size", 8);
            await Set("Slides(3).Shapes(1).TextFrame2.TextRange.Font.Fill.ForeColor.RGB", 16777215);
            var footer = JsonDocument.Parse(await Call("score_design", new() { ["slides"] = "3" })).RootElement;
            check(footer.GetProperty("errors").GetRawText().Contains("low-contrast") && footer.GetProperty("errors").GetRawText().Contains("pt text is too small"),
                "scoring: footer readability is checked independently of body statistics");

            var literal = await Call("add_textbox", new() { ["slide"] = 4, ["left"] = 60, ["top"] = 60, ["width"] = 700, ["height"] = 120, ["text"] = "\\[literal\nsecond]{size=36}" });
            check((await Read("Slides(4).Shapes(1).TextFrame2.TextRange.Text")).GetString() == "[literal\rsecond]{size=36}", "markdown: escaped multiline brackets remain literal");
            await Call("add_textbox", new() { ["slide"] = 4, ["left"] = 60, ["top"] = 220, ["width"] = 700, ["height"] = 120, ["text"] = "[first\n[second]{size=30}]{size=24 color=accent1}" });
            check((await Read("Slides(4).Shapes(2).TextFrame2.TextRange.Text")).GetString() == "first\rsecond" &&
                (await Read("Slides(4).Shapes(2).TextFrame2.TextRange.Paragraphs(2).Font.Size")).GetDouble() == 30,
                "markdown: nested multiline styles preserve text and inner formatting");
            var beforeTable = (await Read("Slides(4).Shapes.Count")).GetInt32();
            await Call("add_table", new() { ["slide"] = 4, ["left"] = 60, ["top"] = 360, ["width"] = 500, ["height"] = 90, ["rows"] = J(new[] { new[] { "A", "B" } }), ["tableStyle"] = "not-a-guid" }, error: true, expect: "Invalid table style");
            check((await Read("Slides(4).Shapes.Count")).GetInt32() == beforeTable, "tables: malformed style is rejected before creating a table");
            var table = IdOf(await Call("add_table", new() { ["slide"] = 4, ["left"] = 60, ["top"] = 360, ["width"] = 500, ["height"] = 90, ["rows"] = J(new[] { new[] { "A", "B" }, new[] { "C", "D" } }), ["tableStyle"] = "minimal" }));
            await Call("update_table", new() { ["slide"] = 4, ["shapeId"] = table, ["tableStyle"] = "not-a-guid", ["addRows"] = 1 }, error: true, expect: "Invalid table style");
            check((await Read("Slides(4).Shapes(3).Table.Rows.Count")).GetInt32() == 2, "tables: invalid style does not mutate row count");
            await Call("update_table", new() { ["slide"] = 4, ["shapeId"] = table, ["tableStyle"] = "{00000000-0000-0000-0000-000000000001}" }, error: true);
            var blankCells = await Call("add_table", new() { ["slide"] = 4, ["left"] = 600, ["top"] = 360, ["width"] = 300, ["height"] = 90, ["rows"] = J(new[] { new[] { "A", "" }, new[] { "", "" } }), ["fontSize"] = 14 });
            check(blankCells.Contains("\"cells\":[[\"A\",\"\"],[\"\",\"\"]]"), "tables: empty cells are allowed");

            await Call("build_slide", new()
            {
                ["slide"] = 5, ["layout"] = blank, ["clear"] = true,
                ["elements"] = J(new object[]
                {
                    new { type = "shape", name = "!!Decor gradient", shapeType = "rectangle", left = 60, top = 60, width = 600, height = 120,
                        fillColor = "#FF0000@0.1,#00FF00@0.4,#0000FF@0.7,0", lineColor = "none" },
                }),
            });
            check((await Read("Slides(5).Shapes(1).Fill.GradientStops.Count")).GetInt32() == 3 &&
                Math.Abs((await Read("Slides(5).Shapes(1).Fill.GradientStops(2).Transparency")).GetDouble() - 0.4) < 0.001 &&
                (await Read("Slides(5).Shapes(1).Fill.GradientStops(2).Color.RGB")).GetInt32() == 65280,
                "fills: multistop gradients retain color and per-stop transparency");

            // 验证保存文件的实际效果，不能只比较由同一张错误映射表读回的名称。
            await Call("update_slide", new() { ["slides"] = "1", ["transition"] = "OrigamiRight" });
            await Call("update_slide", new() { ["slides"] = "4", ["transition"] = "morph" });
            await Call("update_slide", new() { ["slides"] = "5", ["transition"] = "morphWords" });
            await Call("update_slide", new() { ["slides"] = "6", ["transition"] = "morphChars" });
            var origamiPreview = JsonDocument.Parse(await Call("preview_animation", new() { ["slide"] = 1, ["images"] = false })).RootElement;
            check(!origamiPreview.TryGetProperty("morph", out _), "transitions: OrigamiRight is not mistaken for Morph");
            var transitionFile = Path.Combine(outDir, "transition-regression.pptx");
            await Call("save_presentation", new() { ["path"] = transitionFile, ["overwrite"] = true });
            using var package = System.IO.Compression.ZipFile.OpenRead(transitionFile);
            foreach (var (page, option) in new[] { (4, "byObject"), (5, "byWord"), (6, "byChar") })
            {
                using var stream = package.GetEntry($"ppt/slides/slide{page}.xml")!.Open();
                var xml = System.Xml.Linq.XDocument.Load(stream);
                check(xml.Descendants().Any(e => e.Name.LocalName == "morph" && (string?)e.Attribute("option") == option),
                    $"transitions: saved slide {page} contains real Morph {option}");
            }

        }
        finally
        {
            if (open) await Call("close_presentation", new() { ["save"] = false });
        }
    }
}
