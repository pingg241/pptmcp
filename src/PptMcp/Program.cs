using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using PptMcp;

var builder = Host.CreateApplicationBuilder(args);

// stdout 专用于 MCP 协议消息，日志一律写到 stderr
builder.Logging.ClearProviders();
builder.Logging.AddConsole(options => options.LogToStandardErrorThreshold = LogLevel.Trace);

builder.Services.AddSingleton<PowerPointSession>();
builder.Services
    .AddMcpServer(options =>
    {
        options.ServerInfo = new() { Name = "pptmcp", Version = "0.1.0" };
        options.ServerInstructions =
            """
            Controls the PowerPoint application running on this Windows machine; the user sees every change live.
            - Units are points (1/72 inch), origin at the slide's top-left. A 16:9 slide is 960x540.
            - Slides are 1-based. Shapes are addressed by the `id` from get_slide; ids stay stable while indexes shift.
            - Tools act on the current presentation: the one most recently opened, created or targeted via the `presentation` parameter.
              Unsaved presentations get renamed after their first title, so check list_presentations when unsure.
            - Text parameters take light markdown: one paragraph per line, '- ' / '1. ' bullets, two-space indent per level, **bold**, *italic*,
              [link](https://…), [styled]{color=#C00000 size=24 u s sup sub}. get_slide returns text in the same format.
            - Workflow: get_deck_outline → get_slide → edit → render_slide to look at the result → check_slide → fix what is wrong.
            - build_slide creates a whole slide (placeholders, elements, charts, SmartArt, animations, notes) in one call and reports layout issues.
            - Charts can build up step by step: animateBy series / category / seriesElements / categoryElements on add_animation or an element's animation.
            - You cannot watch animations: after adding animations or a Morph transition, call preview_animation. It describes the slide click by click
              in words and returns a keyframe image after each step. check_slide only flags overlaps between shapes that are visible at the same time.
            - Prefer the layout's placeholders and theme colors/fonts so the deck stays consistent; get_theme/set_theme manage them.
            - When the user refers to "this" or "the selected …", call get_selection.
            - Anything without a dedicated tool (shadows/glow details, 3D, picture effects, comments, slide size, …) is reachable through
              com_invoke, which exposes the full PowerPoint object model (VBA API). Use action=members to explore an object.
            """;
    })
    .WithStdioServerTransport()
    .WithToolsFromAssembly();

await builder.Build().RunAsync();
