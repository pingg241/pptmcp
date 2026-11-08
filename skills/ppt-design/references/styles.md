# 色板和字体

下列色板和字体是可运行的起点，可以改造，也可以自行选取。色板和字体分开选、自由组合：同一套色板配不同的字体，气质就不一样。颜色和字体全部写进主题，页面上只引用主题色名，以后整套换配色只要再调一次 `set_theme`。

设主题前先查本机装了哪些字体（见文末），没装的按"候选"顺序换成第一个装了的。稿子要拷到别的电脑打开时，还要确认字体能嵌入（见文末"字体能不能带走"）。

## 示例配方中的主题色分工

下面是这些配方的约定。自定主题时可重新分配色槽，例如用多个 accent 编码类别，并保持同一含义前后一致。

| 主题色 | 用途 |
|---|---|
| `light1` | 页面背景（母版背景就是它） |
| `dark1` | 标题和正文：页面上的主要文字都用它 |
| `dark2` | 只给次要文字：说明、注释、坐标轴、来源 |
| `light2` | 浅底色面、背景大字、表格的线 |
| `accent1` | 主要强调色 |
| `accent2`–`accent6` | 图表里的中性色和第二数据色，按深到浅排 |

图表默认按 `accent1`、`accent2`……给系列上色。只强调一个系列时可把其他色槽设为中性灰；多个系列同等重要时，为它们安排可区分的颜色。

## 色板

每套一行：选用示例时，把名字后面的 `{…}` 整个填进 `set_theme` 的 `colors`。对比度都已核对：`dark1`、`dark2` 在 `light1` 上不低于 4.5:1。

| 色板 | 气质 | 风格来源 |
|---|---|---|
| 纸本 | 暖白纸面、墨色、一点朱红 | 科普杂志、读物 |
| 白底 | 纯白、近黑、一个醒目的信号红 | 商业汇报、产品 |
| 暗场 | 近黑的中性底、暖白字、琥珀色 | 发布会、作品集、演讲 |
| 学术 | 白底、深灰、沉稳的蓝 | 论文、答辩、技术评审 |
| 牛皮纸 | 牛皮纸色、深咖啡、印章红 | 小票、菜单、纸袋标签 |
| 宣纸 | 偏灰的米白、浓墨、朱砂 | 线装书、碑帖 |
| 年报 | 极淡的暖白、墨绿 | 上市公司年报 |
| 报纸 | 新闻纸灰白、纯黑、报头红 | 报纸头版 |
| 导视 | 纯白、近黑、导视绿 | 地铁、机场的导视牌 |
| 图纸 | 冷白、蓝黑、安全橙 | 施工图、设备铭牌 |
| 野外 | 灰绿调的米白、赭石 | 野外笔记、标本标签 |

```json
纸本  {"dark1": "#1C1B19", "light1": "#F4F1EA", "dark2": "#6B665E", "light2": "#D8D2C6", "accent1": "#C8401E", "accent2": "#3A3833", "accent3": "#8C877D", "accent4": "#B9B3A7", "accent5": "#5F7A8A", "accent6": "#A39A88"}
白底  {"dark1": "#111111", "light1": "#FFFFFF", "dark2": "#6E6E6E", "light2": "#E3E3E3", "accent1": "#E5322D", "accent2": "#4A4A4A", "accent3": "#8C8C8C", "accent4": "#C4C4C4", "accent5": "#1F4FD8", "accent6": "#6E6E6E"}
暗场  {"dark1": "#ECE9E2", "light1": "#141413", "dark2": "#9C978D", "light2": "#34322E", "accent1": "#E8A33D", "accent2": "#D6D2CA", "accent3": "#8A867E", "accent4": "#5A5750", "accent5": "#7FA7B5", "accent6": "#B0AA9F"}
学术  {"dark1": "#222222", "light1": "#FFFFFF", "dark2": "#5F6B76", "light2": "#DCE1E6", "accent1": "#1F5F99", "accent2": "#333F4B", "accent3": "#8796A5", "accent4": "#C3CDD6", "accent5": "#B5562B", "accent6": "#6A8F6B"}
牛皮纸 {"dark1": "#2A2119", "light1": "#E8DDCB", "dark2": "#66553F", "light2": "#CBBBA0", "accent1": "#A3301C", "accent2": "#3E342A", "accent3": "#8A7A66", "accent4": "#B5A68C", "accent5": "#4F6B5A", "accent6": "#9C8B72"}
宣纸  {"dark1": "#1D1C1A", "light1": "#F0EDE4", "dark2": "#625E56", "light2": "#D5CFC1", "accent1": "#A82B26", "accent2": "#3B3934", "accent3": "#8D887E", "accent4": "#BDB7AA", "accent5": "#4E6E6A", "accent6": "#A39C8E"}
年报  {"dark1": "#17201D", "light1": "#FAFAF7", "dark2": "#56625E", "light2": "#DCE1DE", "accent1": "#1E5B4F", "accent2": "#34403C", "accent3": "#85908C", "accent4": "#BFC7C3", "accent5": "#B07A2A", "accent6": "#6F7D78"}
报纸  {"dark1": "#121212", "light1": "#EDEBE6", "dark2": "#58564F", "light2": "#CCC8C0", "accent1": "#BE1E1E", "accent2": "#3A3937", "accent3": "#86837D", "accent4": "#B5B1A9", "accent5": "#2B5C8A", "accent6": "#9D9992"}
导视  {"dark1": "#141414", "light1": "#FFFFFF", "dark2": "#626262", "light2": "#E0E0E0", "accent1": "#00753A", "accent2": "#3C3C3C", "accent3": "#8A8A8A", "accent4": "#C6C6C6", "accent5": "#0057B8", "accent6": "#6E6E6E"}
图纸  {"dark1": "#1B242B", "light1": "#F5F7F8", "dark2": "#56626C", "light2": "#D0D7DC", "accent1": "#C2410C", "accent2": "#3A444C", "accent3": "#85909A", "accent4": "#BAC3CA", "accent5": "#2F6690", "accent6": "#9AA4AC"}
野外  {"dark1": "#1E241D", "light1": "#EFEEE6", "dark2": "#596355", "light2": "#D0D2C3", "accent1": "#8E4A1C", "accent2": "#38402F", "accent3": "#858C7C", "accent4": "#B9BCAA", "accent5": "#4D6E3A", "accent6": "#9AA08C"}
```

- **暗场**：`dark1` 填的是浅色、`light1` 填的是深色，页面背景取 `light1`、文字取 `dark1`，所有引用主题色的元素自动正确。可用于图片、文字或数据页；信息密时尤其要检查字号、对比和长时间阅读的舒适度。照片上压文字时，在照片和文字之间加一块 `light1` 色、透明度 0.3–0.5 的矩形（`update_shape` 的 `transparency`）。
- **学术**：正文按观看方式确定；`accent5` 可用于第二组数据，更多类别可以调整其余色槽。
- **导视**：强调色可以换成线路色（地铁某号线的颜色），但要保证在白底上对比度不低于 4.5:1；亮黄、亮橙可用于底色或图形，作为文字时需另查对比。
- 强调色可以换成和题材本身有关的颜色：茶叶的褐、故宫的红、某品牌的标准色。中性色可以统一冷暖，也可以有意用冷暖对比建立层级；文字和背景的对比度至少 4.5:1。
- 深蓝、霓虹、渐变、高饱和多色都可使用；先说明它们承担的品牌、分类或情绪作用，再检查焦点与对比。

## 字体搭配

| 搭配 | 标题（`major`） | 正文（`minor`） | 气质 |
|---|---|---|---|
| 书宋 | 思源宋体 → Noto Serif SC → 华文中宋 | 等线 → 微软雅黑 | 书卷气，科普、人文 |
| 细宋 | 思源宋体 Light → Noto Serif SC Light → 华文中宋 | 等线 | 克制、高级，年报 |
| 粗宋 | 思源宋体 Heavy → Noto Serif SC Black → 华文中宋（加粗） | 等线 | 报纸大标题，有分量 |
| 楷体 | 中文 华文楷体 → 楷体；西文 Noto Serif SC → Cambria | 等线 | 手写、传统，茶、书法、历史 |
| 黑体 | 思源黑体 → Noto Sans SC → 微软雅黑，加粗 | 等线 | 直接、现代，商业 |
| 数字黑 | 西文 Bahnschrift，中文 思源黑体 → Noto Sans SC → 微软雅黑，加粗 | 等线 | 数字窄而硬，图纸、导视、比分、小票 |
| 全等线 | 等线 | 等线 | 中性，学术、密集的技术稿 |

写进 `set_theme` 的 `fonts`（例：数字黑）：

```json
"fonts": {"majorLatin": "Bahnschrift", "majorEastAsian": "Noto Sans SC", "minorLatin": "等线", "minorEastAsian": "等线"}
```

- 一个名字同时写西文和中文时（书宋、粗宋、黑体……），`majorLatin` 和 `majorEastAsian` 填同一个字体。
- 宋体系标题用常规字重（细宋、粗宋本身就是字重），不再加粗。黑体、数字黑的标题加粗：在母版标题配方之后执行 `{"tool": "com_invoke", "path": "SlideMaster.Shapes.Placeholders(1).TextFrame2.TextRange.Font.Bold", "action": "set", "value": -1}`，封面、大数字等文字框写 `"bold": true`。
- 加粗只给标题和需要突出的那几个字。一个文字框里既有主句又有补充说明时，用 `**主句**` 只加粗主句；给整个框写 `"bold": true`，补充说明也会跟着变粗。
- 细字重在投影时要特别检查；正文可从等线或微软雅黑起步，也可选择适合品牌和阅读方式的其他字体，确认本机存在并查看实际渲染。
- 带走用（要拷到别的电脑时换成这些）：书宋、细宋 → 华文中宋；粗宋 → 华文中宋加粗；楷体 → 楷体；黑体、数字黑 → 微软雅黑（Bahnschrift 每台 Windows 10 以上都有，不用换）。

## 字体是否存在

主题里写了本机没装的字体，PowerPoint 会悄悄换成别的字体。设主题前先查。Windows PowerShell 7 示例：

```powershell
Add-Type -AssemblyName System.Drawing
([System.Drawing.Text.InstalledFontCollection]::new()).Families.Name -match '思源|Noto|华文|等线|雅黑|宋体|楷体|Bahnschrift'
```

设完主题后 `get_slide` 看字体名，再 `render_slide` 看实际效果。

## 字体能不能带走

在本机放映、或者交给别人的是 PDF：字体随便用。稿子要拷到别的电脑打开时，没装这款字体的电脑会换成别的字体，版面跟着走样。两种办法：

1. 只用每台 Windows 都有的字体：等线、微软雅黑、宋体、黑体、楷体、仿宋、Bahnschrift。
2. 用能嵌入的字体，保存时嵌入。能不能嵌入看字体文件：
   - TrueType（`.ttf` / `.ttc`）能嵌入，PowerPoint 只嵌用到的字，文件只大几百 KB。华文中宋、华文楷体都是。
   - `.otf` 嵌不进去，PowerPoint 保存时直接跳过、不报错。本机装的思源宋体 / 思源黑体通常是 `.otf`。
   - 可变字体（文件名带 `-VF`，例如 `NotoSerifSC-VF.ttf`）能嵌入，但整套嵌入，每种字重 6–8 MB。

查字体文件（PowerShell 7）：

```powershell
'HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion\Fonts', 'HKCU:\SOFTWARE\Microsoft\Windows NT\CurrentVersion\Fonts' |
    ForEach-Object { (Get-ItemProperty -LiteralPath $_).PSObject.Properties.Value } |
    Where-Object { $_ -is [string] -and $_ -match 'SourceHan|Noto|STZHONGS|STKAITI|Deng' } |
    ForEach-Object { Split-Path -Path $_ -Leaf }
```

嵌入字体保存：

```json
{"tool": "save_presentation", "path": "D:\\out\\deck.pptx", "embedFonts": true}
```

已经保存过的文稿，不写 `path` 只写 `"embedFonts": true` 就是原地保存并嵌入。返回结果会列出实际嵌进去的字体（`Embedded fonts`）和没嵌进去的字体（`Not embedded`）。标题或正文字体出现在 `Not embedded` 里，就用 `set_theme` 把它换成"带走用"的字体（所有引用主题字体的文字一起变），渲染检查后再保存一次；或者告诉用户这份稿要以 PDF 交付。
