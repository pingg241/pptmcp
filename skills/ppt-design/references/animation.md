# 动画和切换

动画是讲解的动作：讲到哪，出现到哪；说"变成了这样"，画面就真的变过去。用对了，听众跟着讲的人走；用错了，听众在看特效。几条有研究支撑的结论：

- **动画表现的是变化**：过程、先后、位置和大小的变化。它还要慢到看得清（Tversky、Morrison、Bétrancourt 2002，"一致性"和"可理解性"原则）。
- **按讲解顺序出现**，听众就不会抢先读完全部内容而不听讲（Kosslyn 等 2012；Mayer 的分段和信号原则）。
- **变化会被当成有含义**：换一种切换、换一种颜色，听众会以为内容换了性质（Kosslyn 等 2012，"有意义的变化"原则）。

所以先问这一页讲的时候发生了什么，再决定怎么动。现场讲的稿子默认每页按讲解顺序出现，不动的页要说得出理由（一句话讲完的封面、大字页、整页图片）；品牌节奏、情绪或交互反馈也可以构成运动的理由。独立阅读稿不加逐步动画，在静态状态保留必要信息。

先写节拍表、再按页型套配方的完整流程在 ppt-motion skill（没加载时读 `../../ppt-motion/SKILL.md`）。本文件是参考：效果选择、切换、Morph 的规则和进阶技法。

## 按讲解目的选

| 讲的时候 | 动画 | 做法 |
|---|---|---|
| 一步步讲流程、步骤、列表 | 讲一步出一步 | 列表 `animateBy: paragraph`；分开的形状各自 `onClick` |
| 讲一张图表，一组组地比 | 图表按类别或系列出现 | `animateBy: category / series`，坐标轴一开始就在 |
| 先看图，再指出重点 | 图先出现，注释后出现 | 注释 `afterPrevious` 或下一次点击淡入 |
| 先抛问题，再给答案 | 答案点击后出现 | 大字页、问答页上答案那一行 `onClick` 淡入 |
| 讲到某一项时 | 强调它，其余退后 | 平滑切换：复制这页，把这一项改成 `accent1`，其余改成灰色 |
| 前后两个状态、从整体到局部 | 画面变过去 | 平滑切换（morph），见下文 |
| 东西在移动（路线、流向） | 沿路径移动 | 路径动画（`PathRight` 等，`add_animation`） |

- 一起讲的图表和说明可同步分步；多个主体分步时，让当前焦点和阅读顺序清楚。
- 一页点到七八次以上，多半是一页塞了太多步：拆成两页，或把一起讲的几步用 `withPrevious` / `afterPrevious` 串起来。
- 讲解型稿子的标题和出处通常随页面出现；品牌叙事或场景转换需要时也可动画呈现。

## 效果和时长

- **进入**用 `Fade`、`Wipe`、`Appear`，必要时用 `Zoom`、`Float`。
- **强调**用 `Darken`、`Lighten`、`Transparency`、`GrowShrink`，比换颜色的平滑切换简单。
- 讲解型稿可从进入 0.3–0.6 秒、平滑切换 0.6–1.2 秒起步。按移动距离、讲者节奏和表达目的调整；需要观察过程或营造停顿时可以更慢。
- `Bounce`、`Spin`、`Swivel`、`Wheel`、`Teeter`、循环和标题飞入都需要明确作用，例如物理运动或品牌情绪；播放检查是否抢过内容。
- 顺序就是讲解顺序。条形图的第一个类别画在最下面，所以从下往上出现。

## 切换

- 不确定时可用 `fade` 0.3–0.4 秒或 `none`。章节、叙事和品牌可使用其他切换，让变化有清楚的含义。
- 两页需要建立对象、文字或场景的连续关系时可用 `morph`；单纯换页也可以直接切换或淡入。
- **先设全篇的切换，再设 morph**。`update_slide` 的 `slides: "all"` 会把每页都改掉，后设就会把已经设好的 morph 冲掉。也可以在 `build_slide` 里逐页写 `transition`。

```json
{"tool": "update_slide", "slides": "all", "transition": "fade", "transitionDuration": 0.4}
{"tool": "update_slide", "slides": "6", "transition": "morph", "transitionDuration": 0.8}
```

## 配方

动画直接写在 `build_slide` 元素的 `animation` 字段里；已经建好的元素用 `add_animation`（参数相同）。

**列表逐条出现**：

```json
"animation": {"effect": "Fade", "animateBy": "paragraph", "duration": 0.4}
```

**柱形图逐类出现**（坐标轴一开始就在，柱子自底部一根根长出来）：

```json
"animation": {"effect": "Wipe", "direction": "bottom", "animateBy": "category", "animateBackground": false, "duration": 0.4}
```

| 图表 | animateBy | direction |
|---|---|---|
| 柱形图，按类别讲 | `category` | `bottom` |
| 条形图，按类别讲 | `category` | `left` |
| 多个系列，按系列比较 | `series` | 柱形 `bottom`，条形 `left` |
| 折线图，按时间讲 | 不分步（整张图 `Wipe` 一次） | `left` |
| 饼图 | 不分步，或换成条形图 | — |

**图上的注释接在图后面出现**：

```json
"animation": {"effect": "Fade", "trigger": "afterPrevious", "duration": 0.3}
```

**讲到下一项时，上一项退后**：几项是分开的文字框、各自点击出现时，给上一项加一个 `Lighten`，`trigger` 写 `withPrevious`，和下一项同时发生。动画按添加的顺序排，所以这个 `Lighten` 要加在下一项的出现之后。

## 平滑切换（morph）

适合"同一个东西变了"：
- 改造前和改造后；
- 整体放大到局部；
- 一张图里的重点换了一处；
- 一个数从页中间缩到角落，让出位置给解释。

做法：

1. 做好第一页，要变的形状 `name` 写成 `!!` 开头（如 `"!!roof"`）。名字相同的形状，两页之间会一一配对。
2. `duplicate_slide` 复制这一页。
3. 在复制出来的页上改：
   - 用 `update_shape` 移动、缩放、改颜色；
   - 用 `set_text` 改字号；
   - 用 `build_slide`（带 `slide` 参数，不带 `clear`）加新内容，新内容在切换时淡入。

   第二页要形成有意的构图；可以保留留白，不为填满页面增加无关内容。
4. 第二页设 `morph`（在全篇切换之后设）。文字要按词或按字重组时用 `morphWords` / `morphChars`（见下文"三种模式"）。
5. `preview_animation` 看配对：
   - 输出里 `morph.morphs` 列出每个形状怎么变，`morph.fadesIn` 是新出现的；
   - 没配上的形状会淡出淡入，而不是移动。把两页里的名字改成同一个 `!!名字`。

## 检查

- `preview_animation`：点击次数、每一步出现了什么、顺序和讲解是否一致、关键帧里每一步的画面是否完整（有没有一步只剩半页）。
- `score_design` 的 `motion` 不计分，只列出值得放一遍看的地方：时间线上的问题、引人注意的效果、点击很多、慢、循环、花哨的切换。效果是有意的、能说出它表现了什么，就保留。
- `render_slide` 显示编辑态静态布局；退出、路径、缩放等动画会改变播放状态。结合 `preview_animation` 检查主时间线关键帧，交互和过渡过程需要实际放映确认。

## 精确参数与交互

下面的 `shapeId` 是 `get_slide` 返回的整数 id，不是形状名。

```json
{"tool":"add_animation","slide":4,"shapeId":7,"effect":"PathRight","dx":180,"dy":0,"duration":0.5}
{"tool":"add_animation","slide":4,"shapeId":7,"effect":"GrowShrink","scale":1.12,"duration":0.35}
```

- `stagger: 0.1` 让段落或图表各步以 0.1 秒间隔开始。需要讲者逐项控制时保留逐次点击；不把所有列表统一改成自动级联。
- `scale` 是缩放倍率，仅用于 `GrowShrink`；`dx` / `dy` 是相对页面尺寸换算的磅值路径。
- `moveTo` 是所在序列的 1-based 位置；元素的 `animations` 数组可按顺序添加多个效果。
- `triggerShapeId` 让特定形状的点击触发动画。支持整个对象或按段落出现；不支持与图表 `category` / `series` 等逐步模式组合。图表可以整体按按钮出现，或在主时间线上按类别分步。
- `triggerShapeId` 配 `stagger` 可让一次按钮点击触发一组段落。后续效果需要接着播放时，使用相同触发器和 `withPrevious` / `afterPrevious`。

```json
{"tool":"add_animation","slide":6,"shapeId":5,"effect":"Fade","triggerShapeId":4}
{"tool":"add_animation","slide":6,"shapeId":5,"effect":"Fade","exit":true,"triggerShapeId":4}
```

`get_slide` / `add_animation` 返回全局 `index`：主序列在前，其次各交互序列，并带 `interactiveSequence` 和 `triggerShapeId`。`remove_animation` 可以按该 index、形状 id 或整页删除；增删后重新读取索引。

`preview_animation` 的 `triggers` 只列出交互动画，不能代替实际点击播放；主序列才有关键帧图。链接和悬停动作使用 `link` / `hoverLink`，例如 `"slide:3"`、`"lastViewed"`，不是动画参数。隐藏附录是否需要返回按钮由导航设计决定。

## 平滑切换进阶

### 配对规则

- 两页名字完全相同、都以 `!!` 开头的同类对象强制配对；有了 `!!`，圆和方、两张不同的图片、文字不同的形状也能配上。`!!` 对象不会和没有 `!!` 的对象配对。
- 一页上每个 `!!名字` 只用一次：PowerPoint 不拦重名，但重名时配对不可预期。名字只用 ASCII，大小写和空格都算。
- 没有 `!!` 时，PowerPoint 按"同类型、外观相近、文字或图片相同"猜。完全相同的几个圆点、卡片会被乱配，显式命名。
- `duplicate_slide` 保留名字，所以复制出来的页默认就是同名配对。
- 创建 `!!` 配对需要较新的版本（M365 1903+、2019 的 1908+、Mac 16.23+）；PowerPoint 2016 只能播放。要兼容旧版本编辑，给成对的形状输入相同的隐藏文字（文字填充 `Visible = 0`）辅助配对。

### 三种模式

| 模式 | `transition` | 文字怎么变 | 用于 |
|---|---|---|---|
| 对象 | `morph` | 文本框整体移动；文字变了就整框淡变 | 默认 |
| 字词 | `morphWords` | 相同的词移动到新位置，新词淡入，旧词淡出 | 标题改写、句子重组、关键词留下其余替换 |
| 字符 | `morphChars` | 相同的字母或汉字移动重组 | 字谜、品牌名拆字、短词；长句会乱 |

- 只有完全相同的字符才配对，区分大小写。中文的分词方式不明，中文句子重组优先试 `morphChars`，用放映确认。
- 模式由切换编号决定（3954 对象、3955 字词、3956 字符），没有单独的"效果选项"属性。

### 能平滑变化的和会退化的

| 能插值 | 会退化成淡变或变形异常 |
|---|---|
| 位置（含从画外进出）、尺寸、旋转、翻转 | 图表：同名也只交叉淡变（用形状画图表再变，见下） |
| 形状和文字的颜色、字号、字体样式 | 组内单个对象的移动、旋转（和组的缩放混在一起）；组的三维旋转 |
| 三维旋转（`ThreeD.RotationX/Y/Z`） | 两个不同的自选图形之间换几何（矩形→椭圆），即使 `!!` 也常不干净 |
| 图片的裁剪区域 | 带一个以上孔洞的形状；连接线（两端移动时会断开） |
| 黄色调整控点（圆角、弧角、箭头粗细） | 纯色↔渐变↔图片这类填充类型的变化；两页渐变光圈数不同 |
| 任意多边形的顶点（顶点数、方向一致时） | 文字转出来的任意多边形；拼成的伪三维 |

填充色、透明度和渐变到底是插值还是淡变，各方实测不一致，跟版本有关：用 `preview_animation` 看配对，放映看过程。即便是淡变，两张渐变之间的淡变看起来也像流动。

Morph 的缓动固定，只能调时长：局部强调 0.6–0.9 秒，镜头推拉 1.2–2 秒，字符重组 1–1.5 秒。

### 形状变形（图标变形、液态背景）

两个**任意多边形**之间 Morph 会对顶点插值；预设形状之间不会。

1. 把预设形状变成任意多边形：和一个藏在它内部的小形状做联合（`MergeShapes(1, "=预设形状")`，见 `shapes.md`），结果是新形状，**重新命名 `!!名字`**。
2. 复制页，在第二页只移动顶点、不增删顶点（`Nodes.SetPosition(i, x, y)`），得到目标形状。顶点数、起点和方向一致，变形最干净；顶点类型（平滑、角部）不同时曲线会抖。
3. 第二页设 `morph`。

适合播放↔暂停、汉堡菜单↔关闭、液滴、山脉起伏、波形。宽线条的任意多边形容易碎裂，用填充不用描边。

### 技法

| 技法 | 做法 | 要点 |
|---|---|---|
| 画外进出场 | 第一页把对象放在页外（`left` 为负或大于页宽），第二页放进来；出场反过来 | 比"飞入"柔和；同时放大或旋转 = 甩入；画外对象在编辑态看不到，用 `get_slide` 管理 |
| 超大画布镜头 | 整张"世界"（地图、长时间线、思维导图）组合或导出成一张图，命名 `!!world`；每页平移缩放 | 把点 (x, y) 放到页中心、放大 s 倍：`width = W0·s`，`left = 480 − (x − left0)·s`，`top = 270 − (y − top0)·s`。图片要导出 2–4 倍分辨率；见 `composition.md` |
| 长图滚动 | 网页或长信息图每页上移一段；上面叠一个固定的手机框 | `!!hl` 高亮框跟着移到当前条目 |
| 局部推移 | 旧内容移出画外、新内容从另一侧移入，标题栏、背景、Logo 不动 | 比 `push` 精致：`push` 推走整页 |
| 取景框 | 同一张图，第一页裁成局部小框，第二页放宽或改裁剪偏移 | 裁剪会插值；外框不动只改偏移 = 画面在窗口里滑动。用图片对象加裁剪，不用图片填充（见 `pictures.md`） |
| 分屏开门 | 全屏图复制两份，各裁一半（`!!left` / `!!right`），下一页推到两侧 | 两半必须像素对齐，否则有接缝 |
| 手风琴 | n 张竖条卡片 `!!card_i`，每页把一张拉宽、其余压窄 | 卡片用裁剪的图片，变宽时露出更多画面；详情文字是新元素，淡入 |
| 转盘 | 所有项和一个透明大圆组合成 `!!wheel`，每页 `rotation += 360/n` | Morph 位置走直线，分别命名的项会穿过圆心；转整个组才走圆弧。透明圆固定旋转中心。超过 180° 可能反向转，分两页 |
| 数据过渡 | 用矩形画柱子 `!!bar_类别`、文本框画数值，下一页改高度和位置 | 原生图表不会变形。柱底固定时 `top` 和 `height` 一起改；按新排名改 `left` = 排名赛跑。备注里记数据来源 |
| 碎裂 / 拼合 | Logo 或大字用 `MergeShapes(5)` 拆成碎块，逐块命名 `!!frag_i`，另一页打散到画外或旋转 | 碎块越多越卡；同色同尺寸的碎块必须显式命名 |
| 旅行锚点 | 同一个 `!!anchor`（进度条、高亮块、吉祥物）出现在连续多页的不同位置 | 中间夹一页非 Morph 就断开；进度条宽度随章节增长 |
| 流动背景 | 几个大号柔边圆 `!!blob_i`（`softEdge`），每页换位置和大小 | 比改渐变稳：位置和尺寸一定插值。配合自动连播 |
| 三维转台 | 形状改 `ThreeD.RotationY`，或三维模型改 `Model3D.RotationY`，配 Morph | 见 `effects.md`；三维模型专用动画（转台、摇摆）没有接口 |
| 先变形再出字 | Morph 页上的新元素加 `afterPrevious` 的淡入 | 切换先播，时间线后播，形成两拍节奏；参与动画的元素不要再 `!!` 配对 |

### 自动连播

几页 Morph 串成一段不用点击的"影片"：中间页设自动换片 0 秒、关闭单击换片。

```json
{"tool": "com_invoke", "path": "Slides(5).SlideShowTransition.AdvanceOnTime", "action": "set", "value": -1}
{"tool": "com_invoke", "path": "Slides(5).SlideShowTransition.AdvanceTime", "action": "set", "value": 0}
{"tool": "com_invoke", "path": "Slides(5).SlideShowTransition.AdvanceOnClick", "action": "set", "value": 0}
```

- 每段 Morph 自带缓入缓出，段与段之间会有停顿感；要匀速连续运动用路径动画并关闭平滑（下文）。
- 最后一页链接回第一页 = 循环背景，适合开场、等待页、展台（`interaction.md`）。
- 换片时间从这一页的动画全部结束后才开始算。编辑态不会自动连播，放映确认。

### 和其他切换搭配

- 章节内部用 Morph（连续），章节之间用 `fade` 或 `push`（告诉观众换话题了）。
- 切换本身有含义：`push` / `pan` 是空间上的前进；`fade` 中性；幕布是揭幕（发布会）；折纸、飞机轻松；漩涡、碎片、粉碎是戏剧性转折，全稿最多一次。
- 华丽切换的编号直接写 `EntryEffect`：`PushLeft 3853`、`PanLeft 3930`、`FadeSmoothly 3849`、`RevealSmoothLeft 3894`、`VortexLeft 3863`、`Honeycomb 3898`、`FlipLeft 3905`、`CubeLeft 3914`。
- 切换声音：`SlideShowTransition.SoundEffect.ImportFromFile(路径)`，只在展台、儿童课件里用。

## 动画进阶

工具参数够用时先用 `add_animation` 或 `build_slide` 的 `animation`：缓动（`ease`：smooth / in / out / bounce / none）、讲完变暗或隐藏（`after`：dim、dim:颜色、hide、hideOnNextClick）、逐词逐字（`textUnit`：word / letter）、往返（`autoReverse`）、重复（`repeat`）都是参数。各种招牌镜头的完整配方见 `../../ppt-motion/references/signature-moves.md`。下面这些参数之外的细节要 `com_invoke`：方法写在路径里（`action` 默认 `get`，路径里的方法会被调用），先加效果，再用序列索引找回它改参数。`"=路径"` 把对象当参数传；三态值写 -1 / 0。不要碰旧接口 `AnimationSettings`（会把整页动画改写成旧格式，`com_invoke` 默认拦截），一律走 `TimeLine`。

### 缓动

| 属性（`Effect.Timing`） | 作用 |
|---|---|
| `SmoothStart` / `SmoothEnd` | -1 开、0 关；都关 = 匀速，用于巡航、循环、跑马灯 |
| `Accelerate` / `Decelerate` | 0–1，占时长的比例 |
| `BounceEnd` + `BounceEndIntensity` | 终点回弹；打开后强度默认 0.38（实测读回） |

入场 `Decelerate 0.6–0.9`（快进慢停，"落定"）；离场 `Accelerate 0.6–0.9`；落地加小强度 `BounceEnd`。

```json
{"tool": "com_invoke", "path": "Slides(3).TimeLine.MainSequence(1).Timing.Decelerate", "action": "set", "value": 0.8}
```

### 循环和往返

`Timing.AutoReverse = -1`（正放后倒放）、`RewindAtEnd = -1`（播完回到初始状态，适合临时强调）、`RepeatCount = 3`、`RepeatDuration = 10`（秒）、`Restart = 1`（每次触发都重播）。

- 呼吸按钮：`GrowShrink` 105% + `AutoReverse` + 重复；加载圈：`Spin` + 匀速 + 重复；钟摆：路径 + `AutoReverse`。
- 漂浮：上下小幅路径 + `AutoReverse` + 重复 + 平滑开始和结束。
- 跑马灯 / Logo 墙：一条宽 2W 的长条（内容重复一遍），匀速左移 W 后跳回（关平滑、关 `RewindAtEnd`、重复）。两半相同，跳回看不出接缝。
- "直到下一次单击"和"直到幻灯片末尾"的编码没有文档：在界面里设一次，用 `com_invoke` 读回 `RepeatCount` / `RepeatDuration` 再照抄。
- 循环抢注意力：用在封面、等待页、展台页。

### 自定义运动路径

路径存在 `MotionEffect.Path` 里，写法像 SVG：`M x y` 移到、`L x y` 直线、`C x1 y1 x2 y2 x y` 三次贝塞尔、`Z` 闭合、`E` 结束。**坐标是页宽、页高的分数**，原点是形状当前的中心：右移 240 磅在 960 宽的页上是 0.25。

先加一个预设路径（这样在界面里仍是可编辑的路径），再改写：

```json
{"tool": "com_invoke", "path": "Slides(3).TimeLine.MainSequence.AddEffect(\"=Slides(3).Shapes(\\\"car\\\")\", 149, 0, 3)"}
{"tool": "com_invoke", "path": "Slides(3).TimeLine.MainSequence(1).Behaviors(1).MotionEffect.Path", "action": "set", "value": "M 0 0 C 0.1 -0.25 0.3 -0.25 0.4 0 E"}
```

- `149` 是 `PathRight`，最后一个 3 是"上一动画之后"。序列索引按实际位置取（`MainSequence.Count`）。
- 用 `AddEffect(..., 0)` + `Behaviors.Add(1)` 自建的路径在界面里显示为"自定义"，看不到路径线，难维护。
- 路径终点不会吸附到目标：按目标中心算偏移。文字按段落拆分时每段有自己的原点。
- 用于弧线飞入、抛物线、绕行、沿地图路线行驶、签名笔迹。没有"反转路径方向"的接口：读出 Path 字符串，自己倒序点再写回。
- 路径"锁定"后，代码移动形状会让起点错位；批量调整布局前确认路径是解除锁定的。

### 叠加：一个对象多个效果

同一个形状多次 `AddEffect`，后几个用 `withPrevious`（2），合成复合运动：

- 落叶：S 形路径 + `Teeter`（80）或小角度 `Spin` 往返 + 末段 `Transparency`。
- 抛物线弹球：`PathArcDown`（122）+ `BounceEnd` + 落地瞬间压扁（`GrowShrink` 横 110%、竖 85%，`AutoReverse`，0.1 秒）。
- 行星：`PathCircle`（86）匀速重复 + 自身 `Spin` 匀速重复。
- 聚焦飞入：路径 + `GrowShrink` 60%→100% + 淡入。
- 旋转入场：淡入 + `Spin` 90° + `GrowShrink` 80%→100%。

`Spin` 的角度在 `Behaviors(1).RotationEffect.By`（度），`GrowShrink` 的比例在 `Behaviors(1).ScaleEffect.ByX/ByY`（百分比）；先读 `Behaviors(1).Type` 确认是旋转（4）或缩放（3）。复杂组合做一次，用动画刷复制给其他对象：`Shapes("A").PickupAnimation()` 再 `Shapes("B").ApplyAnimation()`，刷上的效果排在序列末尾，`Effect.MoveTo(n)` 挪回。

### 交错

"与上一动画同时 + 递增延迟"比"上一动画之后"更流畅，因为前后重叠。`Timing.TriggerType` 2 同时、3 之后、1 单击；`Timing.TriggerDelayTime = 0.08 × i`。

- 列表 0.08 秒；卡片网格按对角线：延迟 = (行 + 列) × 0.06；Logo 墙打乱顺序。
- 段落和图表步骤直接用 `add_animation` 的 `stagger`。

### 关键帧

`Behaviors.Add(5)`（属性动画）可以给不透明度、位置、旋转、颜色设多个关键帧，做闪烁、心电图式跳动、二段回弹：

```json
{"tool": "com_invoke", "path": "Slides(2).TimeLine.MainSequence.AddEffect(\"=Slides(2).Shapes(\\\"glow\\\")\", 0, 0, 2)"}
{"tool": "com_invoke", "path": "Slides(2).TimeLine.MainSequence(1).Behaviors.Add(5)"}
{"tool": "com_invoke", "path": "Slides(2).TimeLine.MainSequence(1).Behaviors(2).PropertyEffect.Property", "action": "set", "value": 5}
{"tool": "com_invoke", "path": "Slides(2).TimeLine.MainSequence(1).Behaviors(2).PropertyEffect.Points.Add().Time", "action": "set", "value": 0.5}
{"tool": "com_invoke", "path": "Slides(2).TimeLine.MainSequence(1).Behaviors(2).PropertyEffect.Points(1).Value", "action": "set", "value": "0.2"}
```

- **新行为是 `Behaviors(2)`**：`AddEffect(…, 0, …)` 自带一个"设置"行为（`Type` 8），`Behaviors.Add(5)` 加的排在它后面。对 `Behaviors(1)` 取 `PropertyEffect` 报"Invalid request"（实测）。先读 `Behaviors.Count`，取最后一个。
- `PropertyEffect.Points.Add()` 若干次，逐个设 `Points(i).Time`（0–1，占时长的比例；实测保存成 `tm="50000"`）和 `Value`。
- **`Value` 写成字符串**（`"0.2"`）：写 JSON 数字时读回正常，但保存进文件的是 `<p:boolVal val="0"/>`，关键帧全部失效；写字符串保存成 `<p:strVal val="0.2"/>`，和 PowerPoint 自己写的一样（实测保存的 XML；放映效果请在放映里确认）。
- 只要两态时用 `PropertyEffect.From` / `To`，写数字就行（实测保存成 `from="1" to="0.3"`）。
- 属性编号：X 1、Y 2、宽 3、高 4、不透明度 5、旋转 6、颜色 7、填充色 1005、填充不透明度 1006、线条色 1009。自定义行为在界面里不能编辑，`preview_animation` 只报"Custom"，不描述关键帧。

### 文字

- **按字出现**：先加效果，再 `MainSequence.ConvertToTextUnitEffect("=Slides(1).TimeLine.MainSequence(1)", 1)`（0 段落、1 字符、2 词）。打字机 = `Appear` + 按字；波浪标题 = `RiseUp`（34）+ 按字。"字间延迟百分比"没有接口，只能在界面里设。
- **倒序构建**：`MainSequence.ConvertToAnimateInReverse("=...MainSequence(1)", -1)`，排行榜从最后一名出。
- **播完变暗**：`MainSequence.ConvertToAfterEffect("=...MainSequence(1)", 1, 12632256)`（1 变暗成指定颜色、2 播完隐藏、3 下次单击后隐藏；颜色是 RGB 整数）。讲到哪亮到哪，比给上一项单独加 `Lighten` 省事。

### 画线

- 直线、折线用 `Wipe`（22）沿线的方向擦出；`EffectParameters.Direction` 1 上、2 右、3 下、4 左（"自左侧"是从左往右擦；新加的擦除读回是 3，即默认"自底部"）。斜线和曲线会按外框整块擦出，带箭头的线箭头会整体先出或后出。
- 圆和弧用 `Wheel`（21）。复杂曲线拆成几段，用"上一动画之后"串起来；或者在实色背景上盖一个同色形状，用路径把它移开，"露出"曲线。
- 画线 + 路径 = 小车沿刚画出的路线行驶（两者 `withPrevious`、同样时长）。

### 局部动的画面

画面大部分静止、只有局部在动（水、烟、灯光）：底层放视频循环、静音，上层放同一帧的 PNG，把要动的区域抠成透明洞。也可以用柔边光斑做不透明度关键帧，或直接插入 GIF（放映时自动循环）。视频设置见 `delivery.md`。

### 排序和查找

- `Effect.MoveTo(n)` / `MoveBefore` / `MoveAfter` 调整顺序；`MainSequence.FindFirstAnimationFor("=Slides(k).Shapes(\"X\")")` 找某形状的第一个效果；`FindFirstAnimationForClick(n)` 找第 n 次单击的第一个效果。
- 有意义的形状名（`name`）会显示在动画窗格里，复杂时间线全靠它维护。

### 不知道编码时

"直到下一次单击"、回弹强度、透明度强调的量、路径锁定这类没有文档的值：在界面里设一次（或者找一份已有的样稿），用 `com_invoke` 的 `members` 列出 `Timing` 和 `EffectParameters` 的当前值，记下编码再写到别的效果上。比猜枚举可靠。

### 编号速查

| 类别 | 编号 |
|---|---|
| 触发 | 单击 1、同时 2、之后 3、形状单击 4、媒体书签 5 |
| 常用效果 | 自定义 0、出现 1、飞入 2、淡入 10、轮子 21、擦除 22、缩放 23、浮入 30、上升 34、弹跳 26、放大缩小 59、陀螺旋 61、透明 62、加深 73、去色 74、变淡 78、跷跷板 80、媒体播放 83 |
| 路径 | 圆 86、左 120、弧形向下 122、下 127、上 148、右 149 |
| 行为类型 | 运动 1、颜色 2、缩放 3、旋转 4、属性 5、命令 6、滤镜 7、设置 8 |
| 构建级别 | 图表整体 7、按类别 8、按系列 10；SmartArt 逐个 13、按分支 14、按级别 16、环形向内 23、向外 24 |

## 导出动画

PDF 会丢掉全部动画和切换；要给没有 PowerPoint 的人看，导出视频或 GIF：

- `SaveCopyAs(路径, 39)` MP4、`40` 动画 GIF（都实测）。视频导出是异步的，调用马上返回，轮询 `CreateVideoStatus` 到 3 再做下一件事；上一个没完成时再导出，第二个不出文件（实测）。`37`（WMV）在 Microsoft 365 上实测写出的是 MP4 容器（文件头 `ftyp mp42`），扩展名却是 .wmv，不要用。`SaveAs` 会把当前文档切换成新格式，用 `SaveCopyAs`。
- `CreateVideo(路径, true, 3, 1080, 30, 85)`：用排练计时、无计时的页停 3 秒、1080p、30 帧、质量 85。它在后台运行，轮询 `CreateVideoStatus` 直到 3（完成）或 4（失败），导出期间 PowerPoint 很忙。
- 触发器、超链接不会进视频。导出前排练计时：`SlideShowSettings.AdvanceMode = 3` 后 `Run()` 会打开放映，属于可见操作，交给用户。
- 详细的导出设置见 `delivery.md`。
