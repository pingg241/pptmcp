---
name: ppt-design
description: 用 pptmcp 新建、重做或美化 PowerPoint。根据用途、受众和内容选择视觉表达，提供可直接使用或改写的版式、配色和工具配方，并通过渲染检查可读性与构图；要现场讲的稿子配合 ppt-motion 规划每页的动画和平滑切换。Design and review PowerPoint decks with pptmcp.
---

# 按内容设计 PPT

目标：让听众看见重点、理解关系，并让视觉气质适合场合。既能做清楚的技术稿，也能做浓烈的品牌发布、密集的阅读材料或富有表现力的作品集。

## 如何使用这里的规则

- **交付要求**：内容真实、有效信息可读、无非预期遮挡、遵守用户指定的品牌和交付格式。
- **设计判断**：根据用途选择层级、分组、色彩、字体、节奏。参考文件里的默认值是起点；有更合适的做法就直接用，不必为偏离配方单独申请许可。
- **工具配方**：坐标、字体、色板和 JSON 是可运行的例子，可以照用、调整或自行设计。工具参数和调用顺序的技术限制仍需遵守。

只读当前需要的参考文件。不要把全部示例拼成一份稿，也不要为了显得不同而随机换风格。

## 工作流程

1. **明确用途**：从用户信息确定受众、投影 / 屏幕共享 / 独立阅读、时长、品牌模板和已有素材。缺失的信息确实影响设计时再问。有指定模板用 `create_presentation` 的 `templatePath`。
2. **组织内容**：列出各页要让人理解的事，以及支持它的证据。现场讲解控制信息量；阅读材料保留必要上下文。见 `references/writing.md`。
   - 现场讲的稿子，同时写出每页的**讲解节拍**：讲这一页会说哪几句，每句话对应画面上出现或变化什么。方法和格式见 ppt-motion skill（没加载时读 `../ppt-motion/SKILL.md`）。没有这一步，后面只会搭出一份静态稿，放映起来和 PDF 一样。
3. **定视觉方向**：用 `references/direction.md` 的简短方向卡说明选择依据。方向不明确时，比较两个适合任务的构思再选；明确时直接做。色板和字体可以参考 `references/styles.md`，也可以自行定义。
   - **接着写视觉系统卡**（`references/visual-system.md`）：气质参照、主色占多大面积、字号表、每页的三层、一种形状母题、卡片海拔、点缀词汇、图像层、每种页型的主角，以及从 `references/layout-gallery.md` 选出的 6–10 种页型和整份稿的页型序列。可以从 `references/presets.md` 的 10 套起手系统里挑最接近的一套改。后面每页照卡搭，不每页重新发明，也不全篇一个骨架。
   - **四条硬规则**（`visual-system.md` 第 0 节）：填充不描边；每页一个占约三分之一画面的主角；每页有底层；2.5pt 以下的细线一页不超过 3 条。
   - **让它像人做的**：从 `references/human-touch.md` 挑 2–3 种手法写进系统卡（具体的素材、有口吻的标题、色纸垫底、引语页、贴纸……），全篇反复用这几种。
   - **先定图像层**：问用户要照片、截图、Logo；`generate_images` 可用时先把封面、章节的无字背景和透明底的物件生成出来；都没有时写明用哪种原生的面（柔光、渐变色场、纹理、巨字）撑画面。
4. **搭建**：`create_presentation` → `set_theme` → 按需设置母版 → `build_slide`。需要探索构图时，先做好一张有代表性的内容页，渲染确认后再延展到全篇。
   - 内容布局参考 `references/layout.md`，封面和大字页参考 `references/covers.md`；
   - 图表和文字参考 `references/charts.md`、`references/typography.md`；
   - 需要背景、点缀、图片时，再读 `references/backgrounds.md`、`references/decor.md`、`references/images.md`；
   - **动画和页面一起搭**：现场讲的稿子，每页按节拍表在 `build_slide` 的元素里写 `animation`，元素按讲解顺序排；Morph 对在搭完第一页后马上 `duplicate_slide` 做出来。配方见 ppt-motion，进阶技法见 `references/animation.md`。阅读稿、只发 PDF 的稿子不加逐步动画。
   - 需要更强的表现力或某个具体效果时，从 `references/techniques.md` 按效果查技法和文件（见下面的"进阶参考"）。
5. **看图修改**：用 `render_slide` 看实际效果，`check_slide` 查问题。`render_slide` 只显示最后的静态画面；有动画或 Morph 的页再用 `preview_animation` 核对点击次数是否等于节拍数、开页画面和每一步是否成立。按 `references/review.md` 检查重点、阅读顺序和关系。先改最影响理解的一处，再看效果。看图时专门问一句：这页是"面"撑起来的，还是"线"撑起来的？是线就把框改成实心块、把细箭头改成粗连线或箭头块。
6. **全篇复查**：连看各页，检查重复是否帮助比较、变化是否表达转折。最后用 `score_design` 定位错误和待判断项，处理方式见 `references/scoring.md`。它不裁定风格优劣，也不能代替看图。
7. **交付**：替代文字、阅读顺序、字体嵌入、导出格式和文件体积按 `references/delivery.md` 收尾。

## 进阶参考

基础稿用上面的文件就够。下面这些在需要某种效果或场景时再读；`references/techniques.md` 是按"想要什么效果"排的总索引。

| 需要 | 读 |
|---|---|
| 稿子做出来平、旧、像 Markdown；要定一套丰富而不杂乱的视觉系统 | `references/visual-system.md`（先读） |
| 有层次的整页骨架：色场封面、分屏结论、色带跨层卡片、面板图示、斜切图文、Bento、箭头块流程、照片拼贴、柔光主角、巨字等 18 种 | `references/layout-gallery.md` |
| 从一套写好的视觉系统起步：杂志编辑、发布会暗场、色场海报、清爽产品、咨询汇报、技术深色、课堂明快、新中式、剪贴本、数据 Bento | `references/presets.md` |
| 稿子像机器做的或像手绘草稿；想要"人味"：具体素材、有口吻的字、色纸、拍立得、胶带、贴纸、划重点、引语页 | `references/human-touch.md` |
| 合并形状、任意曲线、编辑顶点、渐变深挖、控点 | `references/shapes.md` |
| 图片裁剪、蒙版、人在字前、调色、毛玻璃、样机 | `references/pictures.md` |
| 阴影层次、发光倒影、材质、三维、文字特效 | `references/effects.md` |
| 纵深、动势、网格、多图排版、大画布镜头 | `references/composition.md` |
| 平滑切换进阶、缓动、自定义路径、关键帧、导出视频 | `references/animation.md` 的进阶部分 |
| 触发器、菜单导航、自定义放映、测验、展台 | `references/interaction.md` |
| 图表改造、形状按数据画、图示、SmartArt、仪表板 | `references/infographics.md` |
| 主题色纪律、东亚字体槽、版式、占位符、模板包 | `references/masters.md` |
| 图标来源、着色、转形状、插画风格 | `references/icons.md` |
| 视频、音频、背景视频、Cinemagraph | `references/media.md` |
| 无障碍、导出、体积、字体、兼容 | `references/delivery.md` |
| 页面尺寸、字符格式、墨迹、公式、组件库、插件对照、只有 UI 的功能 | `references/pro-features.md` |
| 用户点名某种风格（发布会、玻璃、国潮、瑞士……） | `references/style-recipes.md` |
| `com_invoke` 写法、读回法、常用枚举、禁区 | `references/com-recipes.md` |
| 某个技法的完整操作卡：界面路径、参数、图层、实现、常见错误、兼容、验收、来源 | `references/cards-vector.md`（矢量、填充、蒙版）、`cards-effects.md`（光影、材质、三维）、`cards-picture-text.md`（图片、文字、构图）、`cards-motion.md`（平滑、动画、交互、图表、母版、组合） |
| 读写 .pptx 的 XML、生成端不是 PowerPoint | `references/openxml.md`；测试稿 `scripts/openxml_samples.py` |
| 某条说法有多可靠、出自哪里 | `references/sources.md` |

这些文件里大量用 `com_invoke`。写之前看一眼 `com-recipes.md`：方法写在路径里，对象用 `"=路径"` 传，三态布尔用 -1 / 0，枚举传数字；**不要给 `AnimationSettings` 赋值**（会毁掉整页动画）。写着"实测"的调用在 PowerPoint（Microsoft 365）上跑过；标 [需实测]、"单源"或"视频单源"的做法第一次用先 `get` 读回或渲染确认（标记含义和实测范围见 `references/sources.md`）。只有 UI 才能做的（缩放定位、素材库、录屏、Cameo、插入字幕等），告诉用户在哪点，不要假装做到了。

## 交付要求

- **内容可信**：不编造数据、日期、机构、来源；不确定的事实标明待核对。数据图优先用可编辑的原生图表，示意图不能冒充真实测量结果。
- **看得清**：无非预期溢出、出界、重叠或遮挡；字不压住图表刻度。投影正文从 18pt 起，阅读稿从 16pt 起，注释从 12pt 起，再结合观看距离和渲染效果调整。工具按固定阈值报错，实际信息的可读性仍需人工检查；装饰字不承担阅读任务。
- **对比足够**：普通文字优先达到 4.5:1；工具把低于 3:1 的文字列为错误。图片上的字要看渲染图核对，工具不能判断。
- **遵守交付约定**：模板、品牌、可编辑性和用户明确的视觉偏好优先。问答、致谢、目录是否需要，由使用场合决定。
- **技术一致性**：需要随主题切换的颜色和字体用主题引用；主题各色槽的角色由本稿决定。对齐到文字边缘的框用 `"margins": "0"`，有底色容器可以保留内边距。上标用 `[15]{sup}`；页码用 `update_slide` 的 `slideNumber`。

## 设计时怎么选

| 要解决的问题 | 可以先试 | 什么时候换一种 |
|---|---|---|
| 听众不知道先看哪 | 让核心证据在大小、位置、颜色或留白上占优势 | 多项同等重要时，用共同层级和稳定的对齐帮助比较 |
| 几项信息的关系不清 | 同组靠近、同类对齐，组间拉开 | 卡片、线、色面能更清楚地表达边界时就用 |
| 数字难比较 | 图表表现差异，表格支持精确查读 | 少量指标需要同时监控时可并排；单个数字承担结论时可放大 |
| 颜色很多却读不懂 | 给颜色分配含义，再删重复编码 | 分类、品牌或表达气氛需要多色时保留，并保证辨认和对比 |
| 画面没有气质 | 从用户素材、品牌、观看场景或媒介特征提取字形、色彩和构图关系 | 借用的风格妨碍内容时，改掉它；题材名称不决定风格 |
| 翻页后分不清关系 | 同类页沿用规则，转折处调整密度、尺度、图像或背景 | 成组案例需要横向比较时保持布局；不用给变化设配额 |

圆角、渐变、阴影、发光、卡片、对称、多色、深蓝、满版图、大数字都可用。判断依据是它是否改善理解、情绪或品牌表达，以及是否产生可见的问题。没有理由反复套用某种手法时，参考 `references/ai-tells.md` 定位原因。

## 常见的默认组合

下面这些组合本身没有错，但在 AI 做的稿子里出现得太多，观众一眼就会把它们读成"模板"：

- 深蓝或近黑的渐变底，配霓虹色、发光、光晕；
- 一屏等大的圆角卡片，卡片左边或顶上一条彩色细条；
- 每页一个巨大的数字；
- 每个标题下面一条分隔线，页眉、页脚再各一条；
- 米色纸面 + 宋体标题 + 一个锈红或朱红强调色 + 标题旁的小色条 + 右上角页眉小字，被当成"有质感"的通用答案；
- 从头到尾同一个骨架：顶部标题，下面左文右图或三栏卡片。

反方向的默认组合更常见，也更难察觉，观众会把它读成"像 Markdown""像十年前的 Office"：

- 白底，每页顶上一行标题，下面几行字、几个灰框或一张默认图表；
- 灰色细线框加细箭头画的图，没有底，也没有容器，看起来像手绘草稿或线框图；
- 每个色块外面还带着一圈细边（PowerPoint 新形状的默认轮廓；现在 `build_slide` 默认去掉了，不要再写 `lineColor` 加回来）；
- 一张图片都没有，也没有用柔光、渐变色场、纹理补上图像层；
- 一个强调色只出现在几个小点上，主色没有面积；
- 全篇只有两三种字号，标题和正文差不到两倍；
- 卡片用了阴影，却是模糊为 0 的硬投影（用 `elevation`，不要只开 `shadow` 再不管）。

避开前一组时不要退到这一组。两组的共同解法是先写视觉系统卡（`references/visual-system.md`）：系统要窄（一种母题、两个字族、固定色槽），变化要大（尺度、明暗、页型）。

内容、品牌、素材或用户要求它们时，照用。没有这些理由时，不要把它们当起手式；用到其中一项，在方向卡的"依据与取舍"里写一句它对这份稿的作用。连着做几份稿时，每份都从这份的素材和用途重新起步，不沿用上一份的组合。

## pptmcp 配方

下面的 JSON 里，`tool` 是工具名，其余字段是参数。

**主题**：`set_theme` 的 `colors` 可以用 `references/styles.md` 的示例，也可以自定；`fonts` 按选定的字体搭配填。背景色就是 `light1`，正文色就是 `dark1`，不用逐页设背景。

**母版标题**：采用统一标题位置时，按版心执行一次 `references/layout.md` 的"母版标题配方"，之后所有带标题的页都会继承。

**版式**：
- 需要继承母版标题的内容页用"仅标题"版式（Title Only，默认主题里是第 6 个，以 `list_layouts` 为准）。`title` 填结论句，其余用 elements 精确摆放。
- 封面、大字页、整页图片页或自定构图用"空白"版式（Blank，默认第 7 个）。

下面是顶题版心、图在左、说明在右的一页。悬挂、侧题版心按 `references/layout.md` 的分栏表换坐标：

```json
{"tool": "build_slide", "layout": "仅标题", "title": "到达地球的宇宙射线，近九成是质子", "elements": [
  {"type": "chart", "left": 52, "top": 140, "width": 560, "height": 320, "chartType": "bar",
   "categories": ["电子", "更重的原子核", "氦核", "质子"],
   "series": [{"name": "占比", "values": [1, 1, 9, 89], "color": "accent4", "pointColors": [null, null, null, "accent1"]}],
   "legend": "none", "dataLabels": true, "labelFormat": "0\"%\"", "gridlines": false, "valueAxis": false, "gapWidth": 60, "chartTitle": "", "fontSize": 16,
   "animation": {"effect": "Wipe", "direction": "left", "animateBy": "category", "animateBackground": false, "duration": 0.4}},
  {"type": "text", "left": 636, "top": 150, "width": 264, "height": 120, "text": "按粒子数计。\n电子和重核加起来不到 2%，却是判断加速源性质的关键线索。",
   "fontSize": 18, "color": "dark2", "margins": "0", "lineSpacing": 1.35, "spaceAfter": 10,
   "animation": {"effect": "Fade", "animateBy": "paragraph", "duration": 0.4}}],
 "notes": "【点击 1–4】四根条从下往上出现，讲到质子停一下。【点击 5】按粒子数计。【点击 6】电子和重核虽少，却是线索。"}
```

说明文字投影用 18pt；阅读稿可以降到 16pt。这一页现场讲：标题和坐标轴开页就在，条形一类一拍，说明一段一拍；做阅读稿时去掉两个 `animation`。

- 标题字体的文字框写 `"fontName": "+mj-lt|+mj-ea"`。正文默认就是主题的正文字体，不用写。这样字体都跟着主题走。
- 线条写 `"lineDash": "dash"` 是虚线，`"dot"` 是点线；文字写 `"vertical": true` 是竖排。
- `render_slide` 的渲染图默认 1 像素 = 1 磅，图上量到的坐标可以直接用来核对位置、量留白。

## 可选能力

- `fillColor` 和 `background` 支持多色线性渐变，每个颜色可带透明度（`@` 后面是透明度，0 不透明、1 全透明），如 `"dark1@0.15,dark1@1,0"`；径向渐变用 `"radial:accent1@0.5,light1@1"`；原生图案用 `"pattern:5Percent,light2,light1"`。纯色、硬边衬底、渐变或柔边都可用，按可读性和视觉效果选择，见 `references/backgrounds.md`。
- 元素可设置 `elevation`（卡片海拔 1–4，柔和投影；`shadow: true` 等于 2 档；5 是右下错开的硬投影，给贴纸和海报风卡片）、`softEdge`、`rotation`、`adjustments`；表格可设置 `tableStyle: "minimal"`、`columnWidths`、`columnAligns`。
- 形状（`type: "shape"`）默认没有轮廓。要边框才写 `lineColor` / `lineWidth`；有填充的形状几乎不需要。
- 元素可设置 `link` 和 `hoverLink`，支持 `slide:N`、`lastViewed` 等导航；待创建的目标页会在加页、复制或导入后解析。交付前确认所有目标页都已存在。
- `animation` 或 `animations` 支持 `stagger`、`dx` / `dy`、`scale`、`triggerShapeId`、`moveTo`。参数限制与例子见 `references/animation.md`。
- `!!Decor ` 同时表示装饰和跨页 Morph 配对。只把不承担必要信息的元素标记为装饰，不能用改名绕过可读性检查。
- 切换效果除 `morph` 外还有 `morphWords`、`morphChars`（按词、按字符变形），用法见 `references/animation.md`。
- `add_media` 的 `autoPlay`、`loop` 做进页自动播放和循环；海报帧、淡入淡出、触发播放见 `references/media.md`。
- `update_shape` 的 `altText` 写替代文字；`save_presentation` 的 `embedFonts` 嵌入字体；`export_presentation` 导出 PDF（`content` 选幻灯片、备注页、讲义或大纲，`includeHidden` 带上隐藏页）或按倍数导出 PNG。其他格式（MP4、GIF、图片版、SVG）见 `references/delivery.md`。
