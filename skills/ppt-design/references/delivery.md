# 交付：无障碍、导出、体积和兼容

做完设计后，稿子还要能被读屏软件读、在别人电脑上打开、按需要变成 PDF / 视频 / 图片。这一页讲交付前最后一轮要做的事。

## 先问清交付形态

| 场景 | 主交付 | 保底 |
|---|---|---|
| 自己现场讲 | .pptx（嵌入字体） | PDF |
| 发给别人讲、会场电脑 | .pptx + 嵌入字体，或图片版 .pptx（36） | PDF、MP4 |
| 独立阅读、邮件附件 | PDF（带备注页可选） | — |
| 社交媒体、网页、IM | PNG / GIF / MP4 | — |
| 政企、高校、对外公开 | 无障碍达标的 .pptx + 带标签 PDF | — |

对外交付默认附一份 PDF 或 MP4：Morph、缩放定位、SVG、3D、新图表类型在旧版 PowerPoint、WPS、Keynote 里会降级，PDF/MP4 不会。

## 无障碍

读屏软件按页标题导航，按叠放次序朗读，读图时念替代文字。这几项也决定了 PDF 书签、大纲视图和缩放定位摘要能不能用，所以不只是"合规项"。

### 替代文字和装饰

- 有信息的图片、图表、图标、组合：写替代文字，写"这张图说明了什么"——结论 + 关键数字，不写"一张柱状图"。`update_shape` 的 `altText`，或：

```json
{"tool": "com_invoke", "path": "Slides(4).Shapes(\"Chart 3\").AlternativeText", "action": "set", "value": "2019–2024 年营收增长 3 倍，2024 年 12 亿元"}
```

- 纯装饰（线条、色块、背景纹理、`Decor ` 前缀的形状）：标记为装饰，读屏跳过，辅助功能检查器也不再报。

```json
{"tool": "com_invoke", "path": "Slides(4).Shapes(\"Decor 1\").Decorative", "action": "set", "value": -1}
```

- 组合形状给组合本身写；转成形状或图片的标题（拆字、镂空字、书法字 PNG）必须补替代文字，写出原文。
- 图表和相邻文字已经说出结论时，替代文字可以简短引用它。

### 阅读顺序 = 叠放次序

读屏从最底层读到最顶层（选择窗格里是从下往上）。agent 按"先背景、后内容"逐个加形状，顺序通常对；后补的装饰或说明会插到最后读。

- 检查：`get_slide` 的 `shapes` 就是从底到顶的叠放次序，也就是读屏顺序；每个形状带 `altText`（有替代文字时）和 `decorative: true`（标为装饰、不朗读时）。按序看是不是标题 → 主证据 → 说明 → 来源，有信息的图片、图表、组合有没有 `altText`。
- 调整：`Shapes("Title 1").ZOrder(1)`（1 送到最底，最先读；0 置顶；2 上移一层；3 下移一层）。
- 别把标题送到最底后被背景色块挡住：背景色块放母版、或标记为装饰，不靠叠放次序。

```json
{"tool": "com_invoke", "path": "Slides(4).Shapes(\"Title 1\").ZOrder(1)"}
```

#### 验收：阅读顺序窗格

Microsoft 365、PowerPoint 2021 / 2024 有"阅读顺序"窗格（Windows；Mac 版 2025 年起）。它没有对象模型，agent 按上面调好后，请用户在界面里过一遍：

1. 审阅 › 检查辅助功能 › 阅读顺序窗格；或在检查结果的"检查阅读顺序"下指向某页，点下拉箭头 › 验证对象顺序。
2. 窗格按朗读顺序列出对象，数字是位置；取消勾选 = 标为装饰，数字消失。
3. 顺序不对就在窗格里拖动或用上移 / 下移。重叠的对象外观会跟着变（窗格改的就是叠放次序），改完 `render_slide` 再看一眼，不对就 Ctrl+Z。
4. 检查结果里的"检查阅读顺序"是提醒，凡有非占位符文本的页都会列出，确认过顺序即可，它不会自己消失。

窗格结果和 `get_slide` 的顺序应当一致；不一致时以窗格为准，再用 `ZOrder` 改回脚本里。

### 每页都有标题

封面、全图页、大字页也要有标题占位符。视觉上不要标题时，把标题占位符移到页面外（`Left` 设为 -1000），或文字设为与背景同色并标注。用普通文本框冒充标题，检查器会报"缺少幻灯片标题"，PDF 书签也会缺页。

空白版式上补不出标题：`Shapes.AddTitle()` 只能恢复版式里本来有、被删掉的标题，空白版式会报"This slide layout does not permit a title"（实测）。全图页用"仅标题"版式，或先 `update_slide` 换成带标题的版式。

- 检查：`Slides(5).Shapes.HasTitle`（-1 有）。
- 同一篇里标题完全相同的页（如连续的"案例"）加区分词："案例一：…"。

### 结构语义

- 表格第一行是标题行：`Shapes("Table 1").Table.FirstRow` 设 -1；读屏会按列名读单元格。合并单元格和空行会打乱朗读，阅读型表格尽量规整。
- 列表用真正的项目符号或编号，不手打"•""1."。
- 链接文字写目标（"查看 2024 年报"），不写"点这里"。
- 中文文字的语言设简体中文，读屏发音和拼写检查才对：`TextFrame2.TextRange.LanguageID` 设 2052。整页批量改要遍历形状。
- 颜色不是唯一编码：图例、状态、涨跌同时用文字、形状或位置区分（`styles.md` 的色盲友好色板）。
- 对比度：普通文字 4.5:1，大字（≥ 24pt 或 ≥ 18.7pt 粗体）3:1。图片和渐变上的文字检查器判断不了，看渲染图。

### 视频和音频

- 视频的旁白、对白提供字幕：UI 里"播放 > 插入字幕"挂 .vtt 文件，没有对象模型入口，交给用户；导出 MP4 时这种字幕不会烧进画面，需要烧录就在视频文件里做好。
- 自动播放的背景视频静音，并且不承担信息。
- 放映时 Microsoft 365 的实时字幕会占页面底部 10–15%：要开字幕的场合，底边别放关键内容。

### 检查器没有接口

"审阅 > 检查辅助功能"的结果读不到。agent 自己逐页查：`HasTitle`、每个形状的 `AlternativeText` 或 `Decorative`、叠放次序、表格标题行、语言、对比度。查完可以提醒用户在 UI 里再跑一遍检查器。

## 导出

`export_presentation` 覆盖最常用的：`pdf`（`content` 选幻灯片、备注页、讲义或大纲，`includeHidden` 带上隐藏页）和 `png`（每页一张，`scale` 控制倍数，2 = 1920×1080）。其他格式用 `com_invoke` 调 `SaveCopyAs`（另存副本，不改当前文件的路径）。路径写绝对路径。表里标"实测"的在 PowerPoint（Microsoft 365，2026-12）上跑过。

| 产出 | 调用 | 说明 |
|---|---|---|
| PDF | `export_presentation` `format: "pdf"` | 最稳 |
| 备注页 / 讲义 / 大纲 PDF | `export_presentation` `content: "notes"` / `"handouts6"` / `"outline"` | 见下；实测 |
| 每页 PNG | `export_presentation` `format: "png"`, `scale: 4` | 4 = 3840×2160 |
| 单页指定像素 | `Slides(3).Export("D:\\out\\s3.png", "PNG", 1080, 1920)` | 竖版页面、海报、封面图；宽高比要和页面一致，16:9 的页按 1080×1920 导出会被拉变形（实测）；总像素上限约 1 亿 |
| MP4 | `CreateVideo` 或 `SaveCopyAs("…\\deck.mp4", 39)` | 见下；两种都异步，实测；`37` WMV 实测写出 MP4 容器，不用 |
| 动画 GIF | `SaveCopyAs("…\\anim.gif", 40)` | Microsoft 365；256 色，照片和渐变会有色带；实测 |
| WMV | `SaveCopyAs("…\\deck.wmv", 37)` | 兼容旧播放器 |
| 图片版 .pptx | `SaveCopyAs("…\\deck-pic.pptx", 36)` | 每页拍成一张图：防改、字体不丢；动画、链接、视频全没；实测 |
| 单个形状 SVG | `Shapes("Logo").Export("…\\logo.svg", 6)` | Windows 2302+；图标、示意图给网页或设计软件；实测 |
| 单个形状 PNG | `Shapes("Logo").Export("…\\logo.png", 2)` | 透明背景，约 96 dpi（200pt 宽 = 267px），宽高参数不起作用；实测 |
| 模板 / 主题 | `SaveCopyAs(…, 26)` .potx；`SaveCopyAs(…, 31)` .thmx | 见 `masters.md`；实测 |

```json
{"tool": "com_invoke", "path": "SaveCopyAs(\"D:\\\\out\\\\deck-pic.pptx\", 36)"}
```

### 视频

- 每页时长先定好：有动画的页按动画总时长 + 2–3 秒阅读；纯文字页 5–8 秒。逐页设 `SlideShowTransition.AdvanceOnTime` -1、`AdvanceTime` 秒数（`animation.md` 的自动连播）。
- 要控制分辨率、帧率和质量用 `CreateVideo(文件, 用计时和旁白, 默认每页秒数, 垂直分辨率, 帧率, 质量)`。它是**异步**的：调用后轮询 `CreateVideoStatus`，0 没在导出，1 进行中，3 完成，4 失败；导出期间不要改稿（实测：两页 720p 几秒内从 1 变成 3）。

```json
{"tool": "com_invoke", "path": "CreateVideo(\"D:\\\\out\\\\deck.mp4\", true, 5, 1080, 30, 85)"}
{"tool": "com_invoke", "path": "CreateVideoStatus"}
```

- 2160（4K）在部分版本通过对象模型会失败，失败就退到 1080。
- 缺失的字体在视频里会被替换，先嵌入或用系统字体。

### 带备注的 PDF、讲义

用 `export_presentation` 的 `content`：`notes` 备注页、`handouts1` / `2` / `3` / `4` / `6` / `9` 每页几张的讲义、`outline` 大纲；`includeHidden: true` 把隐藏页也导出（导完隐藏页仍是隐藏的）。

```json
{"tool": "export_presentation", "path": "D:\\out\\notes.pdf", "content": "notes", "includeHidden": false}
```

不要用 `com_invoke` 调 `ExportAsFixedFormat`：后期绑定下无论传几个参数都报"类型不匹配"（实测）；它的 `PrintHiddenSlides` 参数和 `PrintOptions.PrintHiddenSlides` 也都不起作用，`SaveCopyAs(…, 32)` 只出幻灯片、不认 `PrintOptions.OutputType`。导出前确认备注母版的版式（`masters.md`）。验收：备注页 PDF 是竖版（16:9 稿子每页 540×720pt），页数等于导出的幻灯片数。

### 导出前

- 隐藏页（交互稿的后台页、附录）默认不进 PDF 和视频，需要时说明。
- 缩放定位、触发器、超链接以外的交互在 PDF 里都不生效，PDF 只当阅读版。
- PNG 和 SVG 按页数和像素会很大，长图先确认用途再定倍数。

## 文件体积

| 来源 | 做法 |
|---|---|
| 图片 | **插入前**就缩到显示尺寸的 1.5–2 倍（全屏图 2560–3840 px 宽）并裁好；PNG 照片转 JPG（质量 85）。PowerPoint 的"压缩图片"和"放弃编辑数据"没有对象模型入口，只能请用户在 UI 里点 |
| 视频 | 嵌入后压缩：`Shapes("v").MediaFormat.ResampleFromProfile(2)`（2 小、3 更小、4 最小），不可逆；或先在外部转成 H.264 MP4 再插 |
| 字体 | 中文字体全字符嵌入动辄 10–20 MB；UI 里"仅嵌入使用的字符"更小（对象模型只能选嵌入与否） |
| 版式 | 删掉没用到的版式：`SlideMaster.CustomLayouts(i).Delete()`，正被使用的会报错，从后往前删 |
| 隐藏和页外内容 | 交付前清掉页外的草稿形状 |

## 字体

- `save_presentation` 的 `embedFonts: true` 嵌入字体，返回会报出没能嵌入的字体。
- 很多中文商用字体禁止嵌入，或只允许"预览打印"（对方能看不能改）。没能嵌入的：换成可嵌入或系统自带的字体（思源、等线、微软雅黑），或者交 PDF / 图片版。
- 字体许可本身也要确认：商用字库用在对外材料里要授权。
- Office 云字体（Microsoft 365 内置的部分字体）在对方的 365 上会自动下载，不必嵌入；对方是旧版或 WPS 时仍然要嵌入或转换。

## 媒体：嵌入还是链接

- 默认嵌入（`add_media`），一个文件就能带走。
- 视频很大、或要在现场换片源时用链接：文件和稿子放同一文件夹，用相对路径；换电脑前请用户用 UI 的"打包成 CD"（无对象模型入口）。
- 格式、背景视频、播放控制、海报帧见 `media.md`。海报帧决定 PDF 和缩略图里显示什么，交付前确认不是黑屏。

## 链接的数据：刷新、查断链、修复、交付

指链接到外部文件的对象：`AddOLEObject(…, true)` 插入的 Excel / Word 对象、从 Excel"选择性粘贴 › 粘贴链接"进来的区域、`AddPicture` 链接的图片、链接的视频。它们共用 `Shape.LinkFormat`。下面每一步都在 PowerPoint（Microsoft 365，2026-12）上用链接的 Excel 工作表跑过；"保留源格式并链接数据"粘贴的原生图表没有实测。

1. **建立**：

   ```json
   {"tool": "com_invoke", "path": "Slides(3).Shapes.AddOLEObject(60, 120, 400, 200, null, \"D:\\\\data\\\\q3.xlsx\", false, null, null, null, true)"}
   ```

   `Type` 是 10（链接的 OLE 对象），`LinkFormat.SourceFullName` 是源路径，`AutoUpdate` 默认 2（打开文稿时更新；1 = 手动）。只要某一块区域时，源写成 `路径!Sheet1!R1C1:R5C2`（第 4 步）。

2. **找链接和断链**：`get_slide` 给链接对象报 `source`；源文件不在时加 `"sourceMissing": true`，`check_slide` 也会报一条警告。占位符里的链接图片、对象同样能认出来。逐页看一遍就是整份稿子的链接清单。

3. **刷新**：`Shapes("Q data").LinkFormat.Update()`。会临时启动 Excel，更新完自己退出。**源文件不在时 `Update()` 不报错，画面停在旧数据**：刷新前先确认没有 `sourceMissing`，刷新后 `render_slide` 看数字真的变了。

4. **修复断链**（换了电脑、挪了文件夹）：问用户新位置，或在稿子同目录找同名文件；然后

   ```json
   {"tool": "com_invoke", "path": "Slides(3).Shapes(\"Q data\").LinkFormat.SourceFullName", "action": "set", "value": "E:\\data\\q3.xlsx!Sheet1!R1C1:R5C2"}
   {"tool": "com_invoke", "path": "Slides(3).Shapes(\"Q data\").LinkFormat.Update()"}
   ```

   - 新路径的文件必须存在，否则报 E_FAIL。
   - 原来带 `!工作表!区域` 后缀的要照抄：后缀决定显示哪一块，换了后缀对象会按新区域重画、尺寸跟着变。
   - 更新后重新对位，`get_slide` 确认 `sourceMissing` 消失。

5. **交付**：
   - 对方拿不到源文件：`LinkFormat.BreakLink()` 断开。链接的 Excel 对象会变成静态图片（`Type` 13），名字变成 "Picture N"，原来的名字没了；断开后用 `get_slide` 找到它，改名、补替代文字，有动画的重新确认。
   - 对方还要能改数据：改成嵌入（同样的 `AddOLEObject` 最后一个参数写 false，再删掉旧的），文件会变大。
   - 只交 PDF、视频或图片版：不用断开，但导出前先刷新一次。
   - 对外交付前提醒用户：源路径里可能带着内部服务器名和目录结构。

## 交付前清理

- 删页外草稿、空占位符、没用的版式。
- 检查备注：备注会随 .pptx 和备注页 PDF 一起交出去，别留内部讨论。
- 文档检查器（删除作者、批注、隐藏内容）对象模型是 `RemoveDocumentInformation(99)`，它会**删掉备注**：只在用户明确要求、且备注 PDF 已经导出后才用，并告诉用户。
- 外部交付前确认没有带出客户或公司未公开的数据（隐藏页、图表的嵌入数据表里也可能有）。

## 检查清单

- [ ] 每页有标题，标题不重复
- [ ] 有信息的图片、图表、图标有替代文字；装饰标记为装饰
- [ ] 叠放次序 = 想让人读的顺序；请用户在阅读顺序窗格里核对过
- [ ] 表格有标题行；中文语言 2052；颜色不是唯一编码
- [ ] 字体已嵌入，或报告的未嵌入字体已处理
- [ ] 视频压缩过；自动播放的静音
- [ ] 链接对象没有 `sourceMissing`，已刷新；对方拿不到源文件的已断开或改成嵌入
- [ ] 交付格式齐：主交付 + 保底
- [ ] 备注、隐藏页、嵌入数据里没有不该外传的内容
