# pptmcp

通过 COM 实时控制本机 PowerPoint 的 MCP 服务器（C# / .NET 8）。模型的每一步操作用户都能在 PowerPoint 窗口里实时看到；`render_slide` 把幻灯片渲染成图片返回给模型，形成"编辑 → 看图 → 修正"的闭环。

常用功能有专门的工具（46 个），其余的 PowerPoint 对象模型可以通过 `com_invoke` 直接访问。

## 环境要求

- Windows + 桌面版 PowerPoint（Office 2013 及以上 / Microsoft 365；瀑布图等新式图表要 Office 2016 及以上）。图表不需要 Excel，只有曲面图、股价图和组合里的图表写数据时用到它
- .NET 8 SDK
- 编译时引用 GAC 中的 Office PIA（随 Office 安装）。路径不同可用 `-p:OfficePiaRoot=...` 覆盖；互操作类型已嵌入，运行时不需要这些 DLL。

## 构建与注册

```powershell
dotnet publish src/PptMcp -c Release -o publish

# 注册到 Claude Code（用户级，任意目录可用）
claude mcp add pptmcp --scope user -- E:\pptmcp\publish\PptMcp.exe

# 注册到 pi（写入 ~/.pi/agent/mcp.json）
pi mcp add pptmcp -- E:\pptmcp\publish\PptMcp.exe
```

其他 MCP 客户端同理：stdio 传输，命令为 `PptMcp.exe`，无参数。

**注册 MCP 不会安装设计 skill。** 还需按下方「设计 skill」配置 `ppt-design` 和 `ppt-motion`，模型才能发现并按需加载仓库中的设计和动画指导。

> 服务运行时 exe 被占用，重新 publish 前先在客户端里断开它（Claude Code、pi 里都是 `/mcp`）。

## 工具

| 分组 | 工具 |
|---|---|
| 文稿 | `list_presentations` `open_presentation` `create_presentation`（模板 / 宽高比） `save_presentation`（可嵌入字体，并核对实际嵌进去了哪些） `export_presentation`（pdf：幻灯片、备注页、讲义或大纲，可带上隐藏页；png） `close_presentation` `find_replace` `manage_sections` `insert_slides_from_file` `slideshow` |
| 幻灯片 | `get_deck_outline` `list_layouts` `add_slide` `update_slide`（版式 / 背景 / 切换 / 隐藏 / 页脚 / 页码） `get_slide`（含替代文字、装饰标记、链接对象的源文件） `delete_slide` `duplicate_slide` `move_slide` `set_notes` |
| 整页构建 | `build_slide`：一次调用创建（或 `clear` 后重建）整页，含标题、正文、任意元素（支持 `softEdge` 柔化边缘、`shadow` / `elevation` 卡片投影（0–4 档柔和、5 档硬投影；形状默认无轮廓）、`rotation`、`adjustments`、`link` 点击跳转、`hoverLink` 悬停跳转、`tableStyle` 极简表格、多步 `animations` 数组）、备注、背景、切换，并返回检查结果 |
| 形状 | `add_textbox` `add_shape` `add_image` `add_media` `add_table` `update_table` `update_shape` `set_text` `arrange_shapes`（对齐 / 分布 / 组合 / 取消组合） `duplicate_shape` `delete_shape` |
| 图表 | `add_chart` `update_chart`：柱形 / 条形 / 折线 / 饼图 / 圆环 / 面积 / 散点 / 雷达 / 气泡，新式的瀑布图（`totals` 标出汇总柱）、漏斗图、树状图和旭日图（类别写成 `亚洲 > 中国` 这样的路径）、直方图、箱形图、排列图；组合图、次坐标轴、系列颜色和单点颜色、数据标签及其数字格式、网格线和数值轴的开关、柱间距、坐标轴标题 |
| SmartArt | `add_smartart` `list_smartart_layouts` |
| 动画 | `add_animation` `remove_animation`：文字可按段落出现，图表可按系列 / 类别 / 元素逐步出现（`animateBy`），支持 `stagger` 微错落级联延迟、`dx`/`dy` 精确磅值位移路径、`scale` 缩放倍率、`triggerShapeId` 页内交互点击触发序列（整个对象或段落；不与图表 category/series 分步组合）、`moveTo` 所在序列内排序、`ease` 缓动（smooth / in / out / bounce）、`after` 播完变暗或隐藏、`textUnit` 逐词 / 逐字、`autoReverse` 往返、`repeat` 重复；读取与删除使用主序列、交互序列依次排列的全局动画 index；页面切换（含平滑 `morph` / `morphWords` / `morphChars`）在 `update_slide` / `build_slide` 里设置。`preview_animation`：模型看不了动画，用它读"分镜"——逐次点击的文字时间线、Morph 配对、开场时隐藏的内容、问题提示，加上每一步结束时的关键帧图 |
| 主题 | `get_theme` `set_theme`（内置主题 / .thmx 文件，覆盖主题色和字体；东亚字体连同主题里按简体、繁体、日文、韩文单独指定的字体一起改） |
| 母版点缀 | `decorate_master`：在母版（每页都有）或某个版式上加点缀（文字、形状、线条、图片）、设背景（含原生图案纹理、多色标线性与径向渐变），版式上可关掉母版的点缀；点缀以 `Decor `（或跨页平滑的 `!!Decor `）开头命名，`clear` 只删这些，模板自带的形状不动 |
| 视觉 | `render_slide`（返回 PNG） `check_slide`（溢出 / 越界 / 重叠 / 文字压住图表刻度或母版细线 / 文字被叠在上面的图片或色块挡住 / 空占位符 / 小字号 / 链接的源文件不存在；重叠按动画时间线判断，从不同时出现的形状不算。每条带严重程度：warning 必须改，motion 是动画时间线上要放一遍看的问题，info 只是提示） `get_selection`（用户在 PowerPoint 里选中的内容） `score_design`（分三部分：errors 定位溢出、遮挡、低对比、小字等问题；motion 列出需用 preview_animation 核对的动画；deck 和 slides[].items 给出有关形状、色彩、文字、空间与重复布局的观察。每项含 why 和可选 shapes，按用途和渲染结果判断。不输出审美分数、扣分或 A–D 等级；status 为 needs fixes 或 reviewed，仅表示是否检出 errors，不能证明内容正确或审美合格） |
| 生图 | `generate_images`：调用本机装好并登录的 Codex CLI（OpenAI 的 `codex`）里的生图模型，一次最多 8 张、并行生成，期间报进度。可以按版位比例出图、出透明底的抠图、拿一张现有图片改（淡化成背景、改色、扩幅、抠图）；一句 `style` 加到每张图上，保证成套。没装 codex 时报错并说明怎么装 |
| 兜底 | `com_invoke`：按路径读写 / 调用任意对象模型成员，或列出某个对象的成员 |

约定：

- 单位是磅（pt），原点在左上角，16:9 幻灯片为 960×540。`render_slide` 默认 1 像素 = 1 磅，图上坐标即形状坐标。
- 幻灯片从 1 开始编号；形状用 `get_slide` 返回的 `id` 定位（增删其他形状后不变）。
- 不传 `presentation` 时操作"当前文稿"，即最近一次打开、新建或通过 `presentation` 参数指定的那个。
- 字体参数可写 `Arial|微软雅黑` 分别指定西文和中文字体，只写一个则两者相同。
- 颜色参数（文字、填充、线条、图表系列和单点、markdown 里的 `{color=…}`）可以写 `#RRGGBB`，也可以写主题色名 `dark1` `light1` `dark2` `light2` `accent1`–`accent6`。主题色名引用主题，之后 `set_theme` 改配色时自动跟着变；`get_slide` 读回时也写成主题色名。
- 填充参数：颜色（纯色，可带 `@透明度` 如 `dark1@0.4`）；`颜色[@透明度],颜色[@透明度][,颜色...][,角度]` 双色或多色线性渐变（如 `dark1@0.1,dark1@1,0` 平滑透明遮罩）；`radial:中心色[@透明度],边缘色[@透明度]` 径向渐变；`pattern:名称,前景色,背景色` 原生图案纹理（如 `pattern:5Percent,light2,light1`）；图片绝对路径；`none`。
- 名字以 `Decor ` 或 `!!Decor ` 开头的形状是点缀：`check_slide` 不查（出血、压在文字下面是有意的），`score_design` 把它算作点缀而不是内容；`!!Decor ` 同时触发 PowerPoint 的跨页平滑切换（Morph）强制配对。
- `build_slide` 的文字元素可以直接设行距（`lineSpacing`）、段后距（`spaceAfter`）、内边距（`margins`，无框文字写 `0` 时与网格线精确对齐，带框卡片写 `16,20,16,20` 留出呼吸内边距）和竖排（`vertical`）；线条和形状边框可以设虚线、点线（`lineDash`），形状填充可以设透明度（`transparency`）和柔化边缘（`softEdge`，营造氛围光晕）；形状支持 `link`（点击跳转，含 `slide:N`、`lastViewed` 返回上一浏览页等）与 `hoverLink`（鼠标悬停跳转）。

### 文本格式

文本参数支持轻量 markdown，`get_slide` 读回的文本也是同一格式，可以原样改了再写回：

```
每行一段
- 项目符号，两个空格缩进一级
1. 编号列表
**粗体**、*斜体*
[链接文字](https://example.com)
[局部样式]{color=#C00000 size=24 u s sup sub}    # 颜色（也可写 accent1 等主题色名）、字号、下划线、删除线、上标、下标
```

### com_invoke

路径写法同 VBA，例如 `Slides(2).Shapes("标题 1").TextFrame.TextRange.Font.Size`；以 `Application` 开头时从应用对象出发，否则从文稿出发。`action` 为 `get` / `set` / `members`；路径里的方法在 `get` 时被调用（如 `Slides(1).Shapes.AddShape(1, 10, 10, 50, 50)`）。参数值写 JSON：`"=Slides(1)"` 表示引用另一个对象（`"=="` 开头转义为字面的 `=`），`null` 跳过可选参数，数组按数组传（如 `Shapes.Range(["A","B"])`），等长数字数组组成的数组转成二维点数组（如 `Shapes.AddPolyline([[0,0],[120,0],[60,90],[0,0]])`），全是整数的数组转成 Long 数组（如 `NamedSlideShows.Add("精简版", [256, 258])`，要 `Long()` 的参数不收 VARIANT 数组）。写法、读回法和常用枚举见 `skills/ppt-design/references/com-recipes.md`。

出于安全考虑，`Run`、`VBE`、`VBProject`、`Quit`、`FollowHyperlink`、`COMAddIns` 等成员默认被拦截；确实需要时给服务器设置环境变量 `PPTMCP_ALLOW_UNSAFE_COM=1`。

两个会损坏文稿的成员也有防护：

- 图表系列的 `Formula` / `FormulaLocal` / `FormulaR1C1` / `FormulaR1C1Local` 在数据工作簿没加载时一读就让 PowerPoint 崩溃（从文件打开的文稿里的图表都是这种状态）。`com_invoke` 会先在后台加载工作簿（不弹 Excel 窗口）再读，读完关闭并恢复文稿的保存状态；用户正开着"编辑数据"窗口时读完不关，保持原样（实测替用户关掉偶尔会让 PowerPoint 崩溃）。`members` 列成员时跳过这几个值。pptmcp 新建的图表只有缓存数据，在用户第一次"编辑数据"之前没有公式可读，会直接报错说明。
- 设置 `AnimationSettings` 的属性会把整页动画改写成旧格式，强调、路径、退出动画全部丢失，默认拦截（只放行 `LoopUntilStopped`）。改动画请用 `add_animation`，或编辑 `Slides(n).TimeLine.MainSequence` 下的效果。

## 已知限制

- `update_chart` 改了数据或在新式 / 普通图表之间换类型时，会粘贴一个新图表替换原来的：位置、大小、名称、层次、替代文字、标签、点击动作和动画都保留，但形状 `id` 会变，返回值里是新的 `id`。只改标题、图例等格式时原地修改，`id` 不变。新图表配好、动画搬好之后才删旧图表，中途出错时原图表原样保留。
- 只改调用方给出的部分：只给 `series` 时每个系列原有的类别（散点图里各自的 x 值）不动，只给 `categories` 时系列名和值不动。
- 图表带嵌入工作簿（用户在 PowerPoint 里插入的图表都带）时，只改工作簿里图表引用的、值变了的单元格：别的工作表、公式、格式都保留，依赖这些数据的公式打开时重新计算；数据区那张表格随数据伸缩，系列名同步成表格列名。不再被引用的旧数据（删掉的系列、少了的点）留在原处，和在 PowerPoint 里删系列时一样。工作簿改不了时（要改的单元格属于共享公式或数组公式，两个系列同名等），普通图表退回经 Excel 修改并在结果里注明原因，新式图表直接报错，都不会丢掉工作簿。链接到外部文件的图表要在那个文件里改。
- pptmcp 新建的图表把数据存在图表缓存里，不带嵌入工作簿。用户在 PowerPoint 里点"编辑数据"时，PowerPoint 会按缓存生成工作簿（A 列类别，B 列起每列一个系列），之后和普通图表一样。
- 新式图表的数据 COM 读不到，`get_slide` 从文稿副本的 XML 里读。在新式和普通图表之间换类型时按新类型的模板重新生成，只带上数据和标题，原来的配色等格式和嵌入工作簿不保留（结果里会注明）。
- 曲面图、股价图没有模板，组合里的图表不能单独替换，这几种仍通过嵌入的 Excel 写数据，会短暂弹出 Excel 数据窗口。
- 图表逐步出现的方式受 PowerPoint 按图表类型限制：柱形 / 条形 / 圆环四种都行，折线 / 散点只能按系列或类别，面积 / 雷达只能按系列，饼图只能按类别；新式图表 PowerPoint 不支持逐步出现（会明确报错，图表保持原样），可以整体加动画。设置逐步出现会替换该图表原有的动画。
- 新建图表、改图表数据、跨幻灯片 `duplicate_shape` 会短暂占用剪贴板（约零点几秒），用完把用户原来的内容放回去；这期间用户要是又复制了别的东西，保留用户的新内容。放上去的内容标记为不进剪贴板历史（Win+V，已人工确认）、不同步到云剪贴板；少数剪贴板管理软件可能仍会记下一条。恢复失败时工具结果里会注明。
- PowerPoint 开着对话框时调用会被拒绝，并报出对话框标题，请用户关掉后重试。调用执行中弹出对话框并停留超过 2 秒时，调用立即返回，说明 PowerPoint 正在等这个对话框；对话框不会被自动关掉，因为它可能是用户自己打开的，看不出归属。另存或导出到只读、被占用的文件这类已知会弹报错的情况，调用前就检查并直接返回错误。

## 代码结构

`src/PptMcp/` 下：

- **`Tools/`**：MCP 工具，按主题分成文稿、放映、幻灯片结构、幻灯片、形状、表格、文字、排列、图表、SmartArt、动画、主题、母版点缀、查看、设计评分、`com_invoke` 几组。只负责参数和返回值，具体操作交给 `Builders/`；共用的参数说明在 `Params.cs`。
- **`Builders/`**：在 PowerPoint 里新建、修改、读出内容。
  - **图表**：`ChartBuilder` 负责合成后粘贴，`ExcelChartData` 是经 Excel 写数据的那条路。另外还有 `ChartTypes`（类型和模板）、`ChartOptions`（标题、图例等选项）、`ChartReader`（读给模型看的数据）。
  - **动画**：`AnimationBuilder`、`ChartBuild`（图表逐步动画）、`AnimationTimeline`（时间线和状态推演）、`AnimationPreview`（关键帧）。
  - **其他**：元素、幻灯片、SmartArt、形状替换和跨页复制、版面检查、母版点缀（`MasterDecor`，命名约定在 `Decoration`）、嵌入字体核对（`EmbeddedFonts`）。
- **`Gvml/`**：Open XML 层。
  - **读取与打包**：文稿副本的读取（`SourcePackage`），剪贴板包（`GvmlPackage`、`ChartPackage`）。
  - **图表 XML**：`ChartXml`、`ChartexXml`。
  - **跨页复制的形状转换**：`ShapeConverter`。
  - **嵌入工作簿的改写**：`ChartWorkbook`；工作表和表格的改写在 `Xlsx/` 下。
- **`Com/`**：COM 基础设施，包括 STA 线程、消息过滤器、对话框检测、引用的释放时机、剪贴板（`ClipboardGate` 加内容、会话、Win32 声明各一个文件）和 `com_invoke`（`ComInvoker`）。
- **`Scoring/`**：`score_design` 的设计检查。`PartReader` 把形状读成 `Part`，`SlideFacts` 汇总一页的事实，`SlideRules`、`DeckRules` 分别是单页和整篇的规则，`Marks` 记条目（建议、错误、动画三类，均不计审美分数），`DesignScore` 汇总。规则和阈值的依据见 `skills/ppt-design/references/scoring.md`。
- **`Images/`**：`generate_images` 的实现。`CodexCli` 找到 codex（npm 装的优先直接调平台包里的 `codex.exe`）并跑一轮 `codex exec`（只读沙箱，提示词走标准输入），`CodexRun` 解析它输出的 JSON 事件，`ImageJob` 校验参数、拼提示词，`CodexImageGenerator` 并行执行，并从 `$CODEX_HOME/generated_images/<会话 id>/` 取出图片、挪到目标路径。
- **`Text/`**：轻量 markdown 的解析（`MarkdownDocument`），它和富文本之间的转换（`RichText`），以及文字格式和查找。
- **根目录**：`PowerPointSession` 是所有调用的入口，`Ppt` 是通用 COM 辅助方法，`ShapeDescriber` 生成形状描述，另有颜色（`Colors` 换算 RGB，`ColorValue` 解析和读回主题色名）、填充、点击动作几个小类。

仓库根目录的 `skills/ppt-design/` 是给模型用的设计 skill，见下一节。

## 设计 skill

`skills/ppt-design/` 教模型按用途、受众和内容关系设计幻灯片。主文件区分交付要求、设计判断和工具配方；参考文件保留可直接使用或改造的色板、字体、坐标与工具示例，并说明如何按任务选择。允许自定视觉方向，用同一题材的不同用途示例避免关键词套风格。每页渲染后检查重点、分组和阅读顺序，最后用 `score_design` 定位错误并按场景判断建议，不用统一审美分数约束设计。除了基础的版式、配色、字体、图表、动画参考，还有一组进阶参考：布尔运算与矢量、图片蒙版与毛玻璃、光影三维与文字特效、构图与网格、平滑切换和动画进阶、交互、信息可视化、母版主题、图标、视频音频、交付（无障碍、导出、体积）、专业与隐藏功能（含插件功能的原生对照）、风格配方和 `com_invoke` 配方；`references/techniques.md` 按"想要什么效果"索引全部技法；`references/cards-*.md` 是 65 张技法卡（界面路径、参数、图层、实现、常见错误、兼容、验收和来源可靠度），`references/openxml.md` 给出对应的 Open XML 写法，`references/sources.md` 列出来源和验证状态。

`skills/ppt-motion/` 是配套的动画 skill：模型只看得到渲染出的静态画面，只靠看图修改，做出来的稿子放映时和 PDF 一样。它要求搭页之前先为每页写讲解节拍表（讲几句、每句对应画面上出现或变化什么），再按页型（列表、并列块、图表、大数字、问答、图加标注、架构图、路线、封面）套用 `build_slide` 的动画配方，同一章里的相邻页默认用 Morph 连起来（贯穿锚点、画外进出场），每个章节挑一个招牌镜头（聚焦轮转、镜头推近、长画布平移、取景框聚光、滚动计数器、翻牌、拆解、从地平线升起、讲完变暗、高亮条跟随、画线走点等 28 种，配方在 `references/signature-moves.md`），最后用 `preview_animation` 核对点击次数。阅读稿、只发 PDF 的稿子不加逐步动画。`score_design` 的 `motion` 也会在全篇没有任何逐步动画、或一半以上的逐项页一次全出时提醒。两个 skill 放在同一个 skills 目录下，互相引用的相对路径才对。

格式遵循 Agent Skills 规范，pi、Claude Code 等支持 skill 的客户端都能用：

- **pi**：在 `~/.pi/agent/settings.json` 里加 `"skills": ["E:/pptmcp/skills"]`，直接读仓库里的文件，改了 `/reload` 即生效。
- **Claude Code**：把 `skills/ppt-design`、`skills/ppt-motion` 两个目录复制（或建目录联接）到 `~/.claude/skills/` 下。
- **Codex**：把 `skills/ppt-design`、`skills/ppt-motion` 两个目录复制（或建目录联接）到 `~/.agents/skills/` 下。

Windows 下可在仓库根目录运行以下 PowerShell 命令，为使用的客户端建立目录联接。这样 skill 和 `references/` 始终使用仓库中的版本，不需要每次修改后重新复制；目标已存在时无需重复创建。

```powershell
foreach ($root in "$HOME\.claude\skills", "$HOME\.agents\skills") {   # Claude Code、Codex
    New-Item -ItemType Directory -Force -Path $root | Out-Null
    foreach ($name in 'ppt-design', 'ppt-motion') {
        if (-not (Test-Path "$root\$name")) {
            New-Item -ItemType Junction -Path "$root\$name" -Target (Resolve-Path ".\skills\$name").Path | Out-Null
        }
    }
}
```

安装后检查客户端的技能列表是否包含 `ppt-design` 和 `ppt-motion`；未刷新时新开会话。可以明确要求「使用 ppt-design 制作幻灯片」来触发。MCP 提供 PowerPoint 操作工具，skill 提供设计工作流程，两者需要分别配置。

## 实现要点

- **STA 线程**：所有 COM 调用都排到一个专用 STA 线程上串行执行（`Com/StaThread.cs`），并注册 OLE 消息过滤器，在 PowerPoint 忙时自动重试（`Com/OleMessageFilter.cs`）。
- **不缓存 COM 对象**：每次调用都重新获取 `Application`，结束后释放全部引用，用户关闭 PowerPoint 时不会残留后台进程。
- **自己启动的 PowerPoint 自己关**（`Com/LaunchedPowerPoint.cs`）：调用前 PowerPoint 没在运行、是这次调用把它拉起来的，就记下进程号和启动时间。服务退出时（客户端断开），如果还是这个进程、没有对话框、也没有打开的文稿，就让它正常退出；用户自己打开的、还开着文稿的 PowerPoint 不动。
- **图表：合成后粘贴**（`Gvml/`）：PowerPoint 复制形状时在剪贴板上放一份 "Art::GVML ClipFormat"，这是一个 Open XML 风格的 zip，里面的绘图是一块 lockedCanvas 包着形状，形状引用的部件也放在包里。pptmcp 自己组装这样的包再调 `Shapes.Paste()`：
  - **模板**：图表 XML 以内置模板为底（`Resources/chart-templates.zip`）。模板由 `tools/ChartTemplates` 让 PowerPoint 用 `AddChart2` 原生插入每种图表后取出，外观和在 PowerPoint 里插入的一样。
  - **只换数据**：数据写进图表缓存，不带工作簿。系列按模板克隆，配色按配色部件的循环规则。新式图表（`cx:` chartex）按各类型的维度写数据。
  - **效果**：每次约 150–300 ms，不经过 Excel，也不会碰上"图表数据网格已打开"后整份文稿都写不进数据的老毛病。
  - **改数据**：把文稿另存副本，读出这个图表现有的 XML，只改调用方给出的部分（`Gvml/ChartXml.cs`）。原有的单元格引用保持起点、按新点数伸缩，新增的系列接在前一个系列旁边。
  - **嵌入工作簿**（`Gvml/ChartWorkbook.cs`，工作表、表格的改写在 `Gvml/Xlsx/`）：比较改前改后的缓存，逐格写回值变了的单元格，必要时同步表格（列名、范围）、删掉计算链并设成打开时重算，改好的工作簿随新图表一起粘贴。
  - **替换**（`Builders/ShapeReplacer.cs`）：新图表先配置好，再接过位置、名称、层次、替代文字、标签、动作和动画。动画用动画刷复制，每个新效果挪到对应旧效果的前面，删旧图表时旧效果随之消失。删旧图表是最后一步，之前失败只删新图表。
- **跨页复制**（`Gvml/ShapeConverter.cs`）：从副本的幻灯片 XML 取出形状，转成剪贴板包的格式（`p:` → `a:`、文字框改成 `a:txSp` 等），引用的图片、图表、SmartArt 部件按原来的相对路径整棵复制。幻灯片和剪贴板绘图在包里的目录深度相同，所以关系编号和目标都不用改写。组合里的连接线两端都在组合内时保留连接（粘贴后连到复制出的形状上），连到组合外的断开。遇到 OLE 对象、音视频等转换不了的内容时，退回 PowerPoint 自己的复制粘贴。
- **剪贴板**（`Com/ClipboardGate.cs`、`ClipboardContents.cs`、`ClipboardSession.cs`）：备份用户的剪贴板（文字、图片、文件列表等所有可备份的格式）和写入我们的数据在同一次打开里完成；粘贴后再打开、核对剪贴板序号，没被别的程序改过才放回备份。
  - **所有者窗口**：打开剪贴板用一个临时的纯消息窗口作所有者。实测用空所有者打开时，别的进程照样能打开，核对和恢复就不是互斥的。
  - **用完即毁**：窗口关闭剪贴板后立即销毁，不跨调用存在，免得别的程序清空剪贴板时等一个不处理消息的窗口回话。
- **其余图表数据**（曲面图、股价图、组合里的图表，`Builders/ExcelChartData.cs`）：仍通过内嵌工作簿写入，用后期绑定（en-US 区域）调用 Excel，写完先刷新图表再关闭工作簿，并校验数据。不主动退出 Excel，嵌入进程由 PowerPoint 自行回收。
- **Excel 引用的释放时机**（`Com/ComScope.cs`、`Com/DeferredRelease.cs`）：工作表、单元格的引用在关闭工作簿前立即释放。工作簿关闭时数据已经交回 PowerPoint，但嵌入的 Excel 还会停留 2–3 秒才退出，工作簿引用保守地等 3.5 秒、它退出之后再释放；STA 线程在每次任务结束和空闲时检查到期的引用，连续调用时也不会一直拖着。之前留给 GC 统一释放，单次图表调用要多等 4–15 秒，还会让嵌入的 Excel 频繁崩溃。
- **图表逐步动画**（`Builders/ChartBuild.cs`）：COM 拒绝直接设置图表的构建级别，但"动画刷"（`PickupAnimation` / `ApplyAnimation`）能复制它。内置一个只有柱形图的模板文稿，运行时写好对应模式的动画 XML，隐藏打开后把动画刷到目标图表上，再用 COM 调整效果、时长和触发方式。不经过剪贴板，不影响页面上的其他内容。刷完用 `Effect.MoveTo` 把新效果移回图表原来动画所在的位置。
  - **模板文稿每次用完就关**：没有采用"服务器启动时把模板隐藏打开、一直开着"的做法。隐藏打开的文稿会出现在 `Presentations` 里，用户关掉所有窗口后它还会让 PowerPoint 进程留在后台。每次打开、关闭只让加载项多看到一对事件，没有窗口闪动。
- **动画分镜**（`Builders/AnimationTimeline.cs`、`AnimationPreview.cs`、`MorphAnalysis.cs`）：
  - **时间线**：从每个效果的行为（显示、运动路径、缩放、旋转）和计时读出它的真实作用，按单击、与上一动画同时、上一动画之后排出每一步里各动画的起止秒数。
  - **状态模拟**：逐步推演每个形状的可见性、段落、图表构建步和位移缩放旋转，检查出常见错误，例如已可见又入场、已退场又退场、隐藏时做强调、第一段自动播放而后面的段落等单击。
  - **关键帧**：把文稿另存副本、隐藏打开，按各帧状态改副本后导出图片。用户的文稿不动，也不进撤销记录。
  - **图表构建方式**：`get_slide`、`preview_animation`、`check_slide` 都以副本的幻灯片 XML（`a:bldChart`）为准：COM 读不到它，按系列和按类别的效果个数又可能一样，用户在界面里改过之后形状标签也会过期。是否要关键帧图片不影响读到的事实；图表多步动画和交互动画的真实触发方式按需读取副本；同次调用共用一份副本。
  - **Morph**：按 `!!名称`、同名、同类型同文字的顺序配对两页的形状，描述每对的位移、缩放、旋转、填充和文字变化。
- **对话框**（`Com/ModalDialogs.cs`、`PowerPointSession.cs`）：PowerPoint 开着模态对话框时，COM 调用会一直排队等待。判断依据是主窗口（`PPTFrameClass`）被禁用，并且有一个属于它的可见窗口。
  - **调用前**：发现对话框就直接拒绝，并报出对话框标题。
  - **调用中**：从调用真正开始执行时起，每 0.5 秒检查一次，只看此后新出现的窗口（有的加载项平时就挂着可见窗口；排队等待期间的对话框与本次调用无关）。停留超过 2 秒就返回，告诉调用方 PowerPoint 在等这个对话框。
  - **不自动关**：最初的方案会发 `WM_CLOSE` 关掉。实测别的线程打开的文件选择框也会被当成本次调用引发的给关掉，窗口本身看不出是谁打开的，所以只报告，不替用户关。
  - **超时**：单次调用 60 秒无响应即返回错误，排队中还没轮到的工作不再执行。
- **错误**：参数错误、COM 错误都转成可读的 `McpException`，方便模型自行纠正。

## 冒烟测试

```bash
dotnet build
dotnet run --project tests/PptMcp.SmokeTest                         # 测 Debug 版
dotnet run --project tests/PptMcp.SmokeTest -- publish/PptMcp.exe   # 测发布版
dotnet run --project tests/PptMcp.SmokeTest -- --regressions        # 仅测新增设计能力的回归
```

测试会用 MCP 客户端启动服务器，在 PowerPoint 里新建两个文稿，依次调用全部类别的工具并检查输出（约 230 项，每项附耗时），最后不保存关闭；渲染图和导出的 pptx/pdf 放在 `artifacts/`。它不会改动你已经打开的其他文稿，只读取剪贴板来确认用完已恢复，结束时还会确认没有残留的 Excel 进程；测试开始时 PowerPoint 没在运行的话，也确认服务退出后 PowerPoint 跟着退出。`generate_images` 默认只测参数校验；设环境变量 `PPTMCP_SMOKE_CODEX=1` 时会真的调 codex 生成一张小图（约 40 秒，消耗账号额度）。

## 重新生成图表模板

```bash
dotnet run --project tools/ChartTemplates
```

PowerPoint 正在运行时不会执行（它要自己启动一个 PowerPoint，用完退出）。每种图表单独建一份文稿插入、另存副本后取出部件，写到 `src/PptMcp/Resources/chart-templates.zip`，重新编译服务器即生效。换了 Office 版本、想让默认外观跟着新版本走时才需要。

新增能力的回归覆盖：延迟链接更换与取消、分组后保存重开、交互动画读取与删除、段落错峰、参数组合失败不留残留、页脚可读性、跨行 Markdown 转义、表格样式失败和渐变色标；以及 `ppt-design` 配方：自定义放映、按名字取艺术效果参数、备注页和讲义 PDF（含隐藏页）、链接源丢失的报告和修复、替代文字和装饰标记、媒体书签触发、带空单元格的表格。延迟链接用文稿标签记录最早待解析目标，普通加页不扫描所有形状；目标出现时才解析，导入或打开已有文稿时重建待解析状态。
