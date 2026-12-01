# 专业功能、隐藏功能和插件对照

PowerPoint 里有很多藏在对话框、右键菜单、快速访问工具栏里的功能，国内外设计师还靠插件（iSlide、OK插件、口袋动画、BrightSlide、think-cell）补齐。这一页按"agent 能怎么用"整理：有专用工具的用工具，有对象模型的用 `com_invoke`，只有 UI 的告诉用户在哪点。

调用写法见 `com-recipes.md`。标 [需实测] 的成员没在官方页核对过数值或行为，第一次用先 `get` 读一下或渲染确认。

## 画布

### 页面尺寸

`PageSetup.SlideWidth` / `SlideHeight`，单位磅（72 磅 = 1 英寸），任一边 1–56 英寸（最大 4032 磅）。

| 用途 | 宽 × 高（磅） | 导出像素 |
|---|---|---|
| 16:9 演示 | 960 × 540 | 1920 × 1080 |
| 9:16 竖屏（短视频封面、手机） | 540 × 960 | 1080 × 1920 |
| 1:1 社交方图 | 540 × 540 | 1080 × 1080 |
| 3:4 小红书 | 540 × 720 | 1080 × 1440 |
| A4 竖版阅读稿（Slidedoc） | 595.3 × 841.9 | 打印 / PDF |
| A0 海报 | 按比例缩到 56 英寸以内设计 | `Slide.Export` 放大导出 |

```json
{"tool": "com_invoke", "path": "PageSetup.SlideWidth", "action": "set", "value": 540}
{"tool": "com_invoke", "path": "PageSetup.SlideHeight", "action": "set", "value": 960}
```

- **建稿前定好尺寸**：事后改会缩放所有对象（实测：宽 960 改成 720，形状按 0.75 等比缩小并纵向居中；对象模型没有"最大化 / 确保合适"选项），字号不跟着变，文字可能溢出。
- 一份文件只能有一种尺寸和方向，**不能横竖混排**。要混排就拆成两个文件，用超链接打开另一个。
- 竖版、方图之外的版式规则（版心、字号）按画布短边等比换算，见 `composition.md`。
- 竖版做完用 `Slides(n).Export(路径, "PNG", 1080, 1920)` 按精确像素导出（`delivery.md`）。

### 大画布镜头

把整份内容拼成一张比页面大几倍的"世界图"（编组，命名 `!!World`），每页只缩放、平移它，页间平滑切换，就是 Prezi 式的推拉平移。看区域 (x, y, w) 时：scale = 960 / w，`Left` = −x × scale，`Top` = −y × scale，`Width` = 世界宽 × scale。世界图里的图片用高分辨率原图，否则放大后发糊。详见 `animation.md` 的平滑切换进阶。

### 网格和参考线

- 母版参考线：`SlideMaster.Guides.Add(2, 48)`（1 水平、2 垂直，位置磅）。母版上的参考线在普通视图里不能拖动，是全稿共享的版心，见 `masters.md`。
- 网格吸附：`SnapToGrid` 设 -1，`GridDistance` 设网格单位（如 12）。agent 按坐标放置不受影响，但用户之后手动拖动会被吸到网格上，网格设成版心单位能帮忙而不是添乱（两项实测能写入并读回，单位是磅；吸附效果只在手动拖动时出现）。
- 智能参考线开关没有对象模型入口。

## 选择、命名、锁定

- **给每个关键形状起语义名**（`update_shape` 的 `name`）。`com_invoke` 路径、动画、平滑切换（`!!` 前缀强制配对）都靠名字。
- 隐藏：`Visible` 设 0，用来放备用版本或页外草稿；交付前清掉（`delivery.md`）。
- 锁定：界面里右键 › 锁定，防止用户编辑正文时误拖背景、装饰、Logo；占位符锁不了。对象模型的 `Shapes("Logo").Locked` 在本机 Microsoft 365（16.0 build 20625）上写入报 E_NOTIMPL（实测），旧版本报 438：别依赖它，需要锁定时请用户在界面里点。
- 用户说"这个""选中的那个"时用 `get_selection` 拿到 id。

## 对齐、分布、复制格式

- `arrange_shapes` 做对齐、分布、编组、取消编组；`relativeToSlide: true` 相对页面。
- 分布是"间距相等"，不是"中心等距"；尺寸不同的元素要中心等距，自己算坐标。
- 分布在相对彼此时首尾不动，只排中间：先放好首尾再分布。
- PowerPoint 没有"关键对象"：要对齐到某个形状，直接读它的 `Left/Top/Width/Height` 算坐标，比对齐命令可靠。
- **复制格式**（格式刷、Ctrl+Shift+C/V）：`Shapes("样本").PickUp()`，再 `Shapes("目标").Apply()`，填充、线条、阴影、三维、文字格式一起带过去。跨页、跨稿都行（两次调用之间格式存在 PowerPoint 里）。
- **复制动画**：`PickupAnimation()` + `ApplyAnimation()`，见 `animation.md`。
- **设为默认形状**：`Shapes("卡片样本").SetShapesDefaultProperties()`，之后 `AddShape` 新建的形状就是这个样式。会影响用户以后手画的形状，交付时说一声。见 `masters.md`。
- **更改形状**：`Shapes("Card").AutoShapeType` 设新类型（5 圆角矩形、9 椭圆、10 六边形），保留尺寸、填充、文字和动画。（实测：带文字和淡入动画的矩形设 9，文字、填充、动画都在，名字变成"Oval n"。）线条、任意多边形、连接符不能换。对视频设 9 实测可行（`media.md`）。

```json
{"tool": "com_invoke", "path": "Slides(2).Shapes(\"Ref\").PickUp()"}
{"tool": "com_invoke", "path": "Slides(5).Shapes(\"Target\").Apply()"}
```

## 字符级格式

都在 `TextFrame2.TextRange.Characters(起始, 长度).Font` 上（起始从 1 算）。

| 效果 | 成员 | 用途 |
|---|---|---|
| 小型大写 | `Smallcaps` -1 | 英文眉标（kicker），比全大写优雅；对汉字无效 |
| 全大写 | `Allcaps` -1 | 英文标签 + 字距加宽 1–3 |
| 双删除线 | `DoubleStrikeThrough` -1 | "原价 ¥999"划价 |
| 基线偏移 | `BaselineOffset` 0.3 | 抬高货币符号、单位、"%"、脚注号；比例，实测 0.3 可写入，2 报"指定的值超出了范围" |
| 字符等高 | `Equalize` -1 | 装饰效果，少用 |
| 下划线颜色 | `UnderlineStyle`、`UnderlineColor.RGB` | 下划线和文字不同色，做粗彩色下划线 |
| 荧光笔底色 | `Highlight.RGB` | 马克笔式划重点，随文字换行；写入实测可用（渲染出黄底），对象模型里没找到清除的方法（`Highlight` 没有 `Visible`），要去掉就重写这段文字 |
| 字距 / 字偶距 | `Spacing`、`Kerning` | 见 `typography.md` |

**KPI 大数字**：96pt 的"98" + 48pt 的"%"设 `BaselineOffset` 0.3，单位顶部和数字对齐；下面一行 Smallcaps + 加宽字距的英文说明。

```json
{"tool": "com_invoke", "path": "Slides(2).Shapes(\"KPI\").TextFrame2.TextRange.Characters(3, 1).Font.BaselineOffset", "action": "set", "value": 0.3}
```

简单上下标继续用 `[15]{sup}` / `[2]{sub}`。

## 公式

PowerPoint 的公式（Alt+=，支持 LaTeX 和 UnicodeMath 输入）是矢量、可编辑、读屏可读的，但**没有创建公式的对象模型**：`TextRange2.MathZones` 只能读。社区用 `ExecuteMso` 插公式再转换，依赖窗口和选区，不可靠。

- 简单的：上下标 + 正确字符（×、−、≤、√、∑、希腊字母）直接打。
- 复杂的：外部把 LaTeX 渲染成 SVG（IguanaTex 插件的做法）再 `add_image`，补替代文字写出公式。
- 需要可编辑原生公式时，告诉用户在 UI 里"插入 > 公式"，给出 LaTeX 原文让他粘贴。

## 墨迹

- 墨迹对象（`Type` 22）保存每一笔的顺序。**重播**动画能按笔顺把字"写"出来（签名、板书、手绘圈注），普通擦除做不到；但这个动画**没有公开的枚举值**。
- agent 版手写：用户手写一次，`Shapes("Ink 3").InkXML` 读出 XML，之后 `Shapes.AddInkShapeFromXML(xml, 左, 上)` 在任意页复用。重播动画可以先在 UI 给一个墨迹加好，读出 `TimeLine.MainSequence(1).EffectType` 再 `AddEffect` 套用，或用 `PickupAnimation`/`ApplyAnimation`（动画刷：实测能把一个形状的效果和时长加到另一个形状上，排在序列末尾；对墨迹重播没测）。
- 墨迹转形状、转文字、转公式只有 UI；agent 直接画形状就行。
- 墨迹 + 重播 + `SaveCopyAs(…, 40)` = 手写签名动图。

## 复用和组件库

- **从别的文件拿页**：`insert_slides_from_file`。插入的页会套用当前稿的主题；组件库和目标稿用同一套母版效果最好。
- **隐藏组件页**：在稿子末尾放一页隐藏页（`Hidden` 设 -1），存标准按钮、卡片、图标、色卡、样本形状。需要时 `duplicate_shape` 复制到目标页，全稿一致。交付前决定删除还是保留。
- **节**：`manage_sections` 按章节分组，批量移动、批量设切换，也是"节缩放"和多受众自定义放映的基础（`interaction.md`）。
- **替换字体**：`Fonts.Replace("宋体", "思源宋体")` 清理接手稿里的杂乱字体，包括母版。不能把中文字体换成西文字体；挂主题的字体（+mj-ea）要改主题。先 `Fonts.Count`、`Fonts(i).Name` 列出用到的字体。

```json
{"tool": "com_invoke", "path": "Fonts.Replace(\"宋体\", \"思源宋体\")"}
```

## 嵌入对象和 3D 模型

- **嵌入 Excel / Word**：`Shapes.AddOLEObject(左, 上, 宽, 高, null, "D:\\data\\q3.xlsx", false, null, null, null, true)`（最后一个参数 true 是链接），双击可以原位编辑，链接模式可刷新 `LinkFormat.Update()`。显示样式不好看：数据页用原生图表，嵌入的 Excel 放隐藏页当数据源或附件。文件变大，链接路径换机器会断：刷新、查断链、修复、交付前断开的完整步骤见 `delivery.md`"链接的数据"。
- **3D 模型**：`Shapes.Add3DModel("D:\\m\\car.glb", 0, -1, 左, 上, -1, -1)`（反斜杠路径；插入时的进度框见 `effects.md` 第 6 节），角度用 `Model3D.RotationX / RotationY / RotationZ`。相邻两页不同角度 + 平滑切换 = 产品转台；+ 自动连播 + MP4 = 产品短片。面数大会卡，旧版和 Mac 显示为静态图 [需实测]。

## 放映与讲者

- 放映控制用 `slideshow` 工具（开始、翻页、跳页、结束）。
- 给讲者的提示（写进备注或交付说明）：数字 + Enter 跳页；B 黑屏、W 白屏（问答时聚焦讲者）；Ctrl+L 激光笔，Ctrl+P 笔，E 清除墨迹；H 显示下一张隐藏页；演讲者视图的放大镜可以放大局部，高密度图纸、地图、截图墙要留出可放大的焦点区。
- **展台模式**（ShowType 3）、自定义放映、隐藏页后台见 `interaction.md`。
- Teams 的 PowerPoint Live **不支持缩放定位**，依赖 Zoom 导航的稿子在 Teams 里会退化，要配按钮导航。

## 只有 UI 的功能

agent 用不到，但用户会问，或者影响设计：

| 功能 | 在哪 | 对设计的影响 |
|---|---|---|
| 缩放定位（摘要 / 节 / 幻灯片缩放） | 插入 > 缩放定位 | 无对象模型；替代方案见 `interaction.md` |
| 素材库（图标、人像抠图、贴纸、插图、库存图） | 插入 > 图标 / 图片 > 库存图像 | 无对象模型；agent 用本地 SVG 或 `generate_images`，见 `icons.md` |
| 设计灵感（Designer） | 设计 > 设计器 | 会改版式、抢焦点；agent 建稿时提醒用户可在"选项 > 常规"关掉自动显示 |
| Copilot | 开始 > Copilot | 不能用 COM 驱动；它和 agent 一样，模板有示例页、命名占位符、主题色和主题字体时产出最好 |
| 演讲教练 | 幻灯片放映 > 与教练一起排练 | 报告里"照读幻灯片"多，就删字 |
| 实时字幕 | 幻灯片放映 > 字幕设置 | 占底部 10–15%，底边别放关键内容 |
| Cameo（摄像头画面） | 插入 > Cameo | 讲者头像固定"座位" + 平滑切换；做录课版时预留位置 |
| 录制、排练计时 | 幻灯片放映 > 录制 / 排练计时 | 写入每页时长，导出视频用 |
| 插入字幕（.vtt）、压缩图片、打包成 CD、兼容性检查、辅助功能检查 | 各自菜单 | 见 `delivery.md` |

### 值得建议用户改的选项

agent 改不了（文件 > 选项），在合适时提一句：

- **高级 > 图像大小和质量 > 不压缩文件中的图像**：海报、大屏、高清照片稿必开（按文件保存）。
- **校对 > 自动更正 > 键入时自动套用格式**：关掉"根据占位符自动调整标题 / 正文文本"，避免同级文字被悄悄缩小。agent 自己在形状上设 `TextFrame2.AutoSize` 为 0（`typography.md`）。
- **高级 > 显示 > 禁用硬件图形加速**：平滑切换、3D、视频闪烁或黑屏、远程桌面渲染异常时试。
- **高级 > 编辑 > 最多可撤销次数**：默认 20，可改到 150，大量手动微调时有用。
- **默认模板**：把品牌母版另存为 `Blank.potx` 放到用户模板目录，新建文件就自带品牌。这会影响用户所有新文件，**只建议，不替用户写入**。

## ExecuteMso：最后手段

`CommandBars.ExecuteMso("idMso")` 能执行任何功能区命令，但需要活动窗口、正确的视图和选区，很多命令会弹对话框阻塞 COM，不同版本命令名也不同。只在没有对象模型路线、用户在场能处理弹窗时考虑；能用对象模型就用对象模型：

| 想做的 | 对象模型 |
|---|---|
| 合并形状 | `Shapes.Range([...]).MergeShapes(1–5, "=主形状")`（`shapes.md`） |
| 格式刷 | `PickUp` / `Apply` |
| 动画刷 | `PickupAnimation` / `ApplyAnimation` |
| 重用幻灯片 | `insert_slides_from_file` |
| 选择性粘贴 | `Shapes("X").Copy()` 后 `Shapes.PasteSpecial(6)`（6 PNG、2 EMF）；能用 `Export` + `add_image` 就别动剪贴板（`com-recipes.md`） |
| 拍平成图片 | `Shape.Export(路径, 2)` 后 `add_image`，原件隐藏或放页外备份 |

## 插件功能怎么原生实现

`com_invoke` 禁止调用加载项，插件 agent 用不了；但插件的大部分功能本质上是批量读写坐标、颜色和动画，agent 可以直接算。

| 插件功能 | 来自 | agent 的做法 |
|---|---|---|
| 矩阵复制、图片墙 | OK插件、iSlide | 算网格坐标，`build_slide` 一次放好；图片用图片填充 |
| 环形复制（花瓣、表盘） | OK插件、iSlide | cos/sin 算位置 + `rotation` |
| 一键分形、碎片 | OK插件 | `MergeShapes(5)` + 网格线（`shapes.md`） |
| EMF 拆分、矢量化 | OK插件 | 粘贴为 EMF 后取消编组两次（`icons.md`） |
| 拆字 | OK插件 | 逐字文本框：读 `Characters(i)` 的 `BoundLeft/BoundTop` 定位；或文字与矩形 `MergeShapes` 转字形（`effects.md`） |
| 渐变色阶、补色 | OK插件 | HSL 插值后逐个设色（`styles.md`） |
| 统一配色、一键换肤 | iSlide、OK插件 | 所有颜色挂主题色槽，改 `ThemeColorScheme`（`masters.md`），比逐个换色稳 |
| 统一字体、段落 | iSlide | 主题字体 + `Fonts.Replace` + 遍历 `ParagraphFormat` |
| 智能图表、图示库 | iSlide | 原生图表 + 形状公式（`infographics.md`） |
| 资源库（图标、插图） | iSlide | 本地 SVG、`generate_images` |
| 瘦身 | iSlide | 删除未用版式、插入前缩图、压缩媒体（`delivery.md`） |
| 导出长图 | iSlide | 逐页 `Slide.Export` 后外部拼接；或者直接把画布设成长条（不超 56 英寸） |
| 安全导出 | iSlide | `SaveCopyAs(…, 36)` 图片版 |
| 动画复制追加、动画风暴 | 口袋动画 | `AddEffect` + `Behaviors.Add` + 时间参数（`animation.md`） |
| 形状转路径 | 口袋动画 | 读 `Nodes` 坐标归一化为页面比例，写 `MotionEffect.Path` |
| 随机 / 公式延迟 | 口袋动画 | 循环设 `TriggerDelayTime`；等差用 `stagger` |
| 旋转中心 | 口袋动画 | 加透明矩形和对象编组，组中心就是旋转中心 |
| 交换位置、匹配尺寸、复制位置 | BrightSlide | 读写 `Left/Top/Width/Height` |
| 瀑布图 | think-cell | 原生瀑布图（2016+）或堆叠柱 + 透明底（`infographics.md`） |
| Mekko、甘特、Harvey 球 | think-cell | 堆叠条形图或形状公式（`infographics.md`） |
| 实时投票（Mentimeter、Slido） | 网页加载项 | 只能用户在 UI 插入；agent 留出位置 |
| 图片混合模式（正片叠底、滤色） | OK插件 | **做不到**：PowerPoint 没有混合模式。近似：图片 + 半透明色块、灰度 + 主题色叠加（`pictures.md`），或外部处理 |
| 极坐标、弧形扭曲图片 | OK插件 | 做不到，外部处理 |

## 组合

- **社交竖版图文**：540 × 960 画布 + 竖排标题（`typography.md`）+ 竖幅主图 + `Export` 1080 × 1920。
- **Slidedoc 阅读报告**：A4 竖版 + 正文两栏 + 小数点制表位对齐数字 + 悬挂缩进 + `AutoSize` 0 + 交 PDF。
- **KPI 卡**：大数字 + 上抬单位（`BaselineOffset`）+ Smallcaps 英文眉标 + 平滑切换让数字变化。
- **品牌组件库**：同一母版下的组件库文件 + `insert_slides_from_file` + 隐藏组件页 + `SetShapesDefaultProperties`。
- **只读交付三件套**：图片版 .pptx（36）+ PDF + 嵌入字体版（`delivery.md`）。
- **手写签名封面**：收割一次签名 `InkXML` → 封面 `AddInkShapeFromXML` → 重播动画 → GIF。
