# 点缀和排版手法

点缀可以组织导航、表达材质、强化品牌或营造情绪。先确定它在当前任务里的作用，再决定强度和数量。

点缀的强度由内容、品牌和情绪决定，下面主要是适合克制排版的示例，也可自定更有表现力的做法。点缀是页边的小字、小色标、纸张本身的质感；成片的色面、背景大字、满版深色这些背景层见 `backgrounds.md`。

点缀不是必需的。用途朴素、内容密、有照片撑画面的稿子，不加点缀也完全成立。方向卡的"手法"一项可以写"不用"。

## 原则

- 重复出现的点缀可放在母版上（`decorate_master`），需要按章节或页面变化的可以逐页放；让变化有一致的视觉语言。
- 下面的克制示例主要用 `light2`、`dark2`、`accent1`；也可使用其他主题色表达品牌和情绪。
- 点缀待在页边距或背景里，不进内容区，不压文字。
- 母版上的线可用于导航或框定页面；若反而切碎内容或抢过主体，再减弱或去掉。
- 逐页放的点缀，`name` 一律以 `Decor ` 开头（如 `"Decor seal"`）：`check_slide` 不会把有意的出血、压在文字下面报成问题，`score_design` 也把它算作点缀而不是内容。
- 图标、形状、照片和生成的画都可用；选择能表达具体内容或需要的视觉气质的方式，避免仅凭题材关键词堆符号。

## 母版点缀示例

下面的例子都是 `decorate_master` 的 `elements` 里的一项；几项可以写进同一次调用：

```json
{"tool": "decorate_master", "elements": [ 第一项, 第二项 ]}
```

### 刊头色标

标题左上方一个 32×4 的 `accent1` 小色条，像杂志的栏目标。顶题放在 (60, 24)，悬挂放在 (204, 24)，侧题放在 (60, 44)。

```json
{"type": "shape", "name": "tag", "shapeType": "rectangle", "left": 60, "top": 24, "width": 32, "height": 4, "fillColor": "accent1", "lineColor": "none"}
```

### 页眉小字

右上角 12pt `dark2`，写稿子标题或场合，只写真实信息，右边对齐到 900。小票、账本类的来源可以放在左上角，像票据抬头。需要页码时用 `update_slide` 的 `slideNumber`，不要自己写"03 / 10"。

```json
{"type": "text", "name": "running head", "left": 660, "top": 18, "width": 240, "height": 18, "text": "宇宙射线 · 科普讲座",
 "fontSize": 12, "color": "dark2", "margins": "0", "align": "right"}
```

### 顶部色带（导视）

页面最上沿一条 8pt 高的 `accent1` 通栏色带，出血到左右边，像导视牌的线路色。它是一块色面，不是分隔线。

```json
{"type": "shape", "name": "band", "shapeType": "rectangle", "left": 0, "top": 0, "width": 960, "height": 8, "fillColor": "accent1", "lineColor": "none"}
```

### 版框（线装书、证书）

离页边 24 一圈 0.75pt `dark2` 细框，像古籍的版框。内容仍按版心排，离框至少 36。版框会让每页都很"满"，可用于需要框定页面或表现纸本的构图；与纸面图或整页画叠加时检查是否拥挤。

```json
{"type": "shape", "name": "frame", "shapeType": "rectangle", "left": 24, "top": 24, "width": 912, "height": 492, "fillColor": "none", "lineColor": "dark2", "lineWidth": 0.75}
```

### 标题栏（图纸）

右下角一个细框小字，像图纸的标题栏，写项目名和稿子用途。

```json
{"type": "text", "name": "title block", "left": 636, "top": 498, "width": 264, "height": 24, "text": "屋面光伏改造 · 方案评审",
 "fontSize": 12, "color": "dark2", "margins": "8,0,8,0", "verticalAnchor": "middle", "autoFit": "none", "lineColor": "dark2", "lineWidth": 0.75}
```

### 纹理背景

整页的极淡纹理，写在 `decorate_master` 的 `background` 里。数据很密的稿子、暗场色板不用。更自然的纸面可以生成（`images.md` 的"纸面"）。

| 纹理 | 写法 | 来源 |
|---|---|---|
| 纸纹 | `"pattern:5Percent,light2,light1"` | 纸本、牛皮纸、宣纸 |
| 方格纸 | `"pattern:LargeGrid,#E3E7EA,light1"` | 图纸（纹理色取 `light1` 和 `light2` 正中间的颜色，用 `light2` 本身太重） |

```json
{"tool": "decorate_master", "background": "pattern:5Percent,light2,light1"}
```

## 单页点缀（封面、章节页、大字页）

### 色块

左侧三分之一铺满色块（x 0–320，整页高，出血到页边），标题写在色块右边；或者用 `light1` 的字直接写在色块上。色块用 `accent1` 或 `dark1`，也可根据需要用于内容页。

```json
{"type": "shape", "name": "Decor field", "shapeType": "rectangle", "left": 0, "top": 0, "width": 320, "height": 540, "fillColor": "accent1", "lineColor": "none"}
```

### 背景大字

章节号或一个和主题有关的字，出血到页角，`light2`，见 `backgrounds.md`。

### 印章

36 × 36 的 `accent1` 方块里一个 `light1` 字，可用于竖排题签（`covers.md`）或其他需要印记感的构图。

### 抠图

透明底的一枝叶子、一块石头，压在大字页的页角（`images.md` 的"抠图点缀"）。

## 排版手法

除了母版上的形状，风格来源还体现在排版习惯上。选 0–2 个，全篇每次遇到同类内容都这样做，听众看几页就认得出：

| 手法 | 做法 | 来源 |
|---|---|---|
| 价目单 | 名目在左、数字右对齐，两列靠近（`layout.md`） | 菜单、账本、价目表 |
| 栏外标签 | 悬挂版心的栏外放"图 1"、年份、单位（`layout.md`） | 期刊、图纸、技术手册 |
| 图号图注 | 每张图下面一行"图 n　说明。来源"，全篇按顺序编号 | 期刊、论文、科普杂志 |
| 侧题 | 标题放在左侧 4 栏（`layout.md` 的版心） | 书籍、作品集 |
| 色标编号 | 编号用 `accent1` 标题字体，和页标题一样大；数字窄而硬（数字黑字体） | 导视、说明书 |
| 竖排 | 封面、引言的短句竖排（`"vertical": true`） | 线装书、碑帖 |

## 封面和大字页不要内容页的点缀

刊头色标、页眉、标题栏放在封面和大字页上会显得多余。在这些页用的版式上关掉：

```json
{"tool": "decorate_master", "layout": "空白", "showMasterDecor": false}
```

只关某一页：`{"tool": "com_invoke", "path": "Slides(1).DisplayMasterShapes", "action": "set", "value": 0}`。版框、纹理这类"纸张"本身的点缀，封面上可以保留：只关掉某一页的形状时，纹理背景还在。

重做点缀时带 `"clear": true`，只会删掉之前加的点缀（名字以 Decor 开头），模板自带的形状不动。

## 检查风险

- 线、框、图标是否真的帮助组织内容或表达气质？
- 渐变、发光、阴影是否让主体失去焦点？
- 点缀是否意外遮住有效信息，或每页随机变化？
- 页眉页脚是否提供有用的导航、品牌或场合信息？页码优先使用占位符。

## 检查

`render_slide` 看整体是否符合选定气质，主体是否清楚。`score_design` 的建议里：
- "long rules on this slide"：一页里只起分隔作用的长线不止一条，检查分隔是否必要，间距是可选替代；
- "a rule from the master or layout runs across"：母版上的线贯穿全篇，检查它是否帮助导航或表达品牌；
- "decorative shapes"：检查点缀是否抢过主体。
