# 母版、版式和主题工程

一份稿子"像一套"还是"像拼的"，大半取决于母版：颜色、字体、版心、点缀、占位符都挂在母版和版式上，页面只引用。改一处，全篇跟着变。单页点缀和母版点缀的做法见 `decor.md`，色板和字体见 `styles.md`。

层级：**主题**（12 个颜色槽、标题和正文字体、效果）→ **母版**（背景、全篇点缀、文本样式）→ **版式**（每种构图的占位符和局部点缀）→ **页面**。一个文件可以有多个设计（`Designs(i)`），每个设计一个母版、一套版式、一个主题。

## 主题纪律：一键换肤的前提

- 页面上所有颜色引用主题色（`accent1`、`dark2`…），字体引用 `+mj-lt|+mj-ea`。这样 `set_theme` 换一次配色，形状、图表、表格、SmartArt、链接全部跟着变。
- 写死的 RGB 不跟主题走，深色背景时也不会自动反色。查硬编码：读形状的 `Fill.ForeColor.ObjectThemeColor`，0 就是写死的颜色。
- 图片、EMF 和没转成形状的 SVG 里的颜色不跟主题。
- 用 `com_invoke` 给形状上主题色时，前四个用 13–16（13 文字 1、14 背景 1、15 文字 2、16 背景 2），强调色 5–10；用 1–4 时颜色选择器不会高亮对应色块。
- 主题色的深浅一档（卡片底、分隔线、次要文字）用色阶，仍然引用主题槽：先设 `ObjectThemeColor`，再设 `Brightness`（0.8 ≈ 淡色 80%，-0.25 ≈ 深色 25%）。顺序反了会被重置；用 RGB 设色会清掉主题引用。对应界面色块的是 `Brightness`（实测：accent1 #4472C4 设 0.8 得 #DAE3F3、设 -0.25 得 #2F5597，和颜色选择器的"淡色 80%""深色 25%"一致；`TintAndShade` 0.8 得 #F8FAFD，不是界面色块）。先设 `Brightness` 再改 `ObjectThemeColor`，`Brightness` 读回 0（实测）。

```json
{"tool": "com_invoke", "path": "Slides(3).Shapes(\"Card\").Fill.ForeColor.ObjectThemeColor", "action": "set", "value": 5}
{"tool": "com_invoke", "path": "Slides(3).Shapes(\"Card\").Fill.ForeColor.Brightness", "action": "set", "value": 0.8}
```

## 主题字体：中文槽

主题字体分标题（Major）和正文（Minor），每组有西文、东亚、复杂文种三个槽（1、3、2）。中文稿必须设东亚槽，否则中文回落到"等线"。`set_theme` 的 `fonts` 已经分开写 `majorLatin` / `majorEastAsian`；直接改：`SlideMaster.Theme.ThemeFontScheme.MajorFont(3).Name`。

## 背景样式和自动反色

设计 → 背景样式的 12 格 = 4 列 {浅 1、浅 2、深 2、深 1} × 3 行（主题的三种背景填充；默认 Office 主题是纯色、略深一档的纯色、渐变）。选深色背景时，PowerPoint 把文字 1 映射成浅 1：引用主题色的文字自动变浅，同一套主题能同时出深色章节页和浅色内容页。

- `Slides(n).BackgroundStyle` 或 `SlideMaster.CustomLayouts(k).BackgroundStyle` 设 1–12，按行编号：1–4 第一行（实测默认主题为白、#E7E6E6、#44546A、黑），5–8 第二行，9–12 第三行（渐变）。读回 `Background.Fill.ForeColor.RGB` 可核对。
- 只对引用主题色的文字和形状有效；图表文字在部分版本不反色，渲染检查。
- 深浅两套差异更大时（不同点缀、不同版心），用两个设计：`Designs.Load(路径)` 把 .potx / .thmx 载入成新母版；`Designs(2).Preserved = -1` 防止没有页使用时保存被删。每个设计的主题色要分别改。

## 版式

版式是可复用的构图。好的版式名（"02 结论 + 三卡片""03 左图右文"）让人和代理按名字取用，不靠序号（序号会随增删变化，不同语言的 Office 版式名也不同）。

- 列出：`list_layouts`。新建：`SlideMaster.CustomLayouts.Add(7)`（参数是插入位置，返回新版式），改名 `CustomLayouts(7).Name`；复制 `CustomLayouts(2).Duplicate()`，副本名字是"1_原名"（都实测过）。
- 版式上的点缀：`decorate_master` 带 `layout`；封面、章节页、全图页要"干净纸面"时，在那个版式上隐藏母版点缀（`decorate_master` 的显示开关，或 `CustomLayouts(k).DisplayMasterShapes = 0`）。隐藏的只是母版形状，母版背景还在。
- **占位符**：`Shapes.AddPlaceholder` 只能恢复版式上曾经有、后来删掉的占位符，不能新建图片占位符（类型 18）。要图片版式时，从自带的"图片与标题"版式复制占位符到目标版式（需实测是否仍是占位符），或者在页面上用图片填充的普通形状代替。
- **异形图片占位符**：先选占位符、再选一个自绘形状（六边形、文字轮廓、地图块），合并形状 → 相交，结果仍是图片占位符但几何是任意轮廓，放进去的图自动裁成这个形状。对象模型实测可行：版式上加六边形，`SlideMaster.CustomLayouts(9).Shapes.Range([2, 7]).MergeShapes(3, "=SlideMaster.CustomLayouts(9).Shapes(2)")`（2 是图片占位符，7 是六边形），结果仍是占位符（`Type` 14，改名"任意多边形: 形状 n"），范围是两者的交集；用这个版式的新页，图片占位符是类型 18，填图后按六边形裁切。
- **提示文字**：版式占位符里的文字就是"单击此处添加"的提示，改成"一句话结论（20 字以内）""数据来源：……"，等于把写作规范写进模板。空占位符放映和导出时不显示。
- **母版参考线**：`SlideMaster.Guides.Add(2, 60)`（1 横、2 竖，单位磅），每页可见、普通视图里锁定，把版心和栏线固定进模板（`composition.md`）。参考线不导出、不打印，只帮人工编辑。

## 母版文本样式

标题和正文 1–5 级的字号、行距、段距、项目符号都在母版上，改一处所有占位符跟着变。直接改母版占位符：`SlideMaster.Shapes.Placeholders(2).TextFrame2.TextRange.Paragraphs(1).ParagraphFormat.SpaceBefore`。版式上的局部覆盖会挡住母版修改，必要时先在版式上重置。

## 默认形状

把一个调好的形状（填充、线条、字体、阴影）设为默认，之后新插入的形状都继承它：`Slides(1).Shapes("Card").SetShapesDefaultProperties()`。等于建立组件样式。默认形状存在当前文件的主题里，换主题会丢，先设好再存成模板。主题效果选扁平的（Office 方案），避免形状样式库里的浮雕风。

## 超链接颜色

主题第 11、12 个颜色槽是超链接和已访问超链接。默认的蓝紫链接色是破坏配色的头号元凶，做导航、目录、交互稿时改成主题内的颜色：

```json
{"tool": "com_invoke", "path": "SlideMaster.Theme.ThemeColorScheme.Colors(11).RGB", "action": "set", "value": 3355443}
{"tool": "com_invoke", "path": "SlideMaster.Theme.ThemeColorScheme.Colors(12).RGB", "action": "set", "value": 8421504}
```

RGB 整数 = R + 256·G + 65536·B（#333333 = 3355443）。已访问色只在放映中点击后出现。链接色同样要满足对比度（`delivery.md`）。

## 备注母版和讲义母版

导出"带备注的 PDF"或讲义时，版面来自 `NotesMaster` 和 `HandoutMaster`。默认很粗糙：设好品牌字体、页眉页脚、缩略图位置，就得到一份能直接分发的阅读版。

## 主题和模板文件

- `.thmx` 只有主题（颜色、字体、效果、母版、版式）；`.potx` 还带示例页和默认形状。
- 存主题：`SaveCopyAs(路径.thmx, 31)`；存模板：`save_presentation` 写 `.potx`，或 `SaveCopyAs(路径, 26)`。
- 套用：`set_theme` 的 `theme` 写 .thmx / .potx 路径。套主题会重置母版，母版上手工加的点缀会丢；已有页按**版式名**重新匹配，名字对不上就退回默认版式。
- 主题里的配色和字体方案也能单独存取：`ThemeColorScheme.Save(路径.xml)` / `Load`。
- "设为默认主题"、颜色选择器里的"自定义颜色"行只能在界面或主题 XML 里做，没有接口。

**品牌模板包** = 命名版式 + 提示文字 + 异形图片占位符 + 默认形状 + 中西字体方案 + 改好的链接色 → 存成 .potx。之后每页只是填空，风格不会漂移。

## 检查

- `get_theme` 看颜色和字体；抽几页 `get_slide`，看形状颜色是否引用主题。
- 换一套配色（`set_theme` 只改 `accent1`）后 `render_slide` 抽查：所有该变的都变了，没变的就是写死了颜色。
- 深色背景页上的文字自动反色了。
- `list_layouts` 的名字能说明用途；没有页使用的母版和版式要么删掉，要么有意保留。
