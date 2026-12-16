---
name: ppt-motion
description: 给要现场讲的 PPT（汇报、技术分享、课件、发布会、路演、培训）规划并加上动画和切换：先写每页的讲解节拍表，再按页型套用 build_slide 动画配方，让相邻页用 Morph 连成一个舞台（贯穿锚点、画外进出场），每章挑一个招牌镜头（聚焦轮转、镜头推近、长画布平移、取景框聚光、滚动计数器、翻牌、拆解、从地平线升起、对向汇聚标题、讲完变暗、高亮跟随、画线走点等 28 招），最后用 preview_animation 核对。用 pptmcp 新建或改造演示稿时都应加载，用户没提"动画"也要用；只有纯阅读稿、只发 PDF 时才不加逐步动画。Plan and apply builds, Morph and transitions for decks that will be presented live.
---

# 让演示稿动起来

现场讲的稿子，每一页都是讲的人一句一句讲出来的。画面一次全出，听众会先把整页读完，不再听讲；这时 PPT 和放一份 PDF 没有区别。动画的任务是让画面跟着讲解走：讲到哪，出现到哪；说"变成了这样"，画面就真的变过去。

你看不见动画。`render_slide` 只给你最后的静态画面，所以只靠看图修改，结果一定是一份静态稿。动画必须在搭页之前就用文字计划好，搭页时一起写进去，搭完用 `preview_animation` 读出来核对。

## 第一步：判断这份稿怎么用

| 用法 | 怎么看出来 | 动画策略 |
|---|---|---|
| **现场讲**（默认） | "我来讲""汇报""分享""上课""发布会""路演""投屏" | 内容页按讲解顺序逐步出现，关键转折用 Morph。不动的页要说得出理由 |
| **自动播放** | 展台、循环播放、录成视频、"不用点" | 同样逐步出现，但一律 `afterPrevious` 串起来，页面设 `advanceAfter` |
| **阅读稿** | "发给大家看""打印""做成 PDF""会前预读" | 不加逐步动画（PDF 会丢掉动画，读者也看不到后出现的内容）；切换可留 |

用户说要讲，或没说清但场合像是讲（会议、课堂、发布会），就按现场讲做，不必问。同一份稿既要讲又要发时，按现场讲做，交付时提醒对方发 PDF 时一切内容都会显示。

## 第二步：先写节拍表

搭页之前，为每一页写一行：讲这一页时你会说几句话，每一句话对应画面上出现或变化的东西。一句话一拍，一拍一次点击（或一次自动的接续）。

```
页 | 页型 | 开页时看到 | 拍1 | 拍2 | 拍3 | 切换
3 | 问题页 | 标题"轮询把数据库拖垮了" | 左：轮询架构图出现 | 6× 大数字放大出现 | 一句结论淡入 | fade
4 | 图表 | 标题、坐标轴 | 7 月柱 | 8 月柱 | 9 月柱 + "9 月加速"注释接着出现 | fade
5 | 前后对比 | 和第 4 页同一张架构图 | （Morph：旧组件移走，Kafka 移入） | 新链路的箭头擦出 | | morph
```

写的时候按这几条：

- **开页画面**：切到这一页时就该在的东西（标题、坐标轴、背景、整页的主图）不加动画。不要把一页藏成全空白再一点点出现。
- **一拍只有一件事**。一起讲的几样东西放在同一拍：第一样 `onClick`，其余 `withPrevious` 或 `afterPrevious`。
- **拍数**：内容页一般 2–5 拍。超过 6 拍，多半是一页塞了太多，拆页。
- **一拍页也可以**：封面、大字结论、引言、整页图片，这些一句话就讲完的页可以没有点击，但可以用一个自动的入场（`withPrevious`）或 Morph 给它节奏。
- **页与页连起来**：同一章里相邻的页默认用 Morph 接上（共享一个贯穿锚点，或让下一项从画外滑进来），切换列写 `morph`；只有两页之间真的没有共同的东西时才写 `fade`。现场讲的稿，一半以上的页应该是 Morph 页。Morph 只负责翻页的那一下；翻过来之后，这一页自己的拍照样要有入场、缓动和重叠，不要因为用了 Morph 就把页内动画省掉。
- **招牌镜头**：每个章节挑一个（整份稿 3–5 个），从第四步的菜单里选，写进节拍表的"切换"列或对应的拍里，如"拍2：镜头推近到消费者模块"。其余页用基础配方，不必每页都有花样。
- 把节拍写进备注：`notes` 里用"【点击 1】…【点击 2】…"标出每次点击讲什么。讲的人排练时看得到，你核对时也有依据。

节拍表写在你给用户的方案里（可以并进 ppt-design 的方向卡），不需要等用户确认就开始搭。

## 第三步：按页型套配方

动画写在 `build_slide` 元素的 `animation`（一个效果）或 `animations`（几个效果，按顺序）里，和元素一起建好。动画按元素在数组里的顺序排进时间线，所以**元素数组的顺序就是讲解顺序**。已经建好的页用 `add_animation` 补（参数相同，`shapeId` 用 `get_slide` 或 `build_slide` 返回的 id）。

下面的 `animation` 片段直接放进对应元素。

### 要点列表：讲一条出一条

```json
{"type": "text", "name": "points", "text": "延迟高：订单状态最长 4 秒后才更新\n数据库压力大：轮询 QPS 是业务的 6 倍\n扩容只能加机器", "fontSize": 22,
 "animation": {"effect": "Fade", "animateBy": "paragraph", "duration": 0.4}}
```

每一段一次点击。自动播放时加 `"trigger": "afterPrevious", "stagger": 0.3`。要让讲过的条目退后，加 `"after": "dim:#BFBFBF"`（招牌镜头 7）。

### 几块并列的内容（卡片、步骤、两栏对比）

每块各自 `onClick`；块和块之间的箭头、连线接在后一块后面自动出现：

```json
{"type": "shape", "name": "step1", "...": "...", "animation": {"effect": "Fade", "duration": 0.4}},
{"type": "arrow", "name": "a1", "...": "...", "animation": {"effect": "Wipe", "direction": "left", "trigger": "afterPrevious", "duration": 0.3}},
{"type": "shape", "name": "step2", "...": "...", "animation": {"effect": "Fade", "duration": 0.4}}
```

`Wipe` 的 `direction` 是"从哪边擦出来"：箭头朝右就从 `left` 擦。两栏对比：左栏一拍、右栏一拍、结论一拍。

### 图表：按讲的顺序长出来

坐标轴一开页就在（`animateBackground: false`），数据一组一组出现：

```json
{"type": "chart", "chartType": "column", "...": "...",
 "animation": {"effect": "Wipe", "direction": "bottom", "animateBy": "category", "animateBackground": false, "duration": 0.4}},
{"type": "text", "name": "takeaway", "text": "9 月加速：新渠道上线", "...": "...",
 "animation": {"effect": "Fade", "trigger": "afterPrevious", "delay": 0.2, "duration": 0.4}}
```

| 图表 | animateBy | direction |
|---|---|---|
| 柱形图，逐类讲 | `category` | `bottom` |
| 条形图，逐类讲 | `category` | `left` |
| 多系列比较（今年 vs 去年） | `series` | 柱形 `bottom`，条形 `left` |
| 折线图（讲趋势） | 不分步，整张图 `Wipe` 一次 | `left` |
| 饼图、圆环 | 饼图只能按类别；更常见的是整体 `Fade`，或改成条形图 | — |
| 瀑布、漏斗、树状、旭日等新式图表 | 不支持分步，整体 `Fade` / `Wipe` | — |

条形图的第一个类别画在最下面。想从上往下讲，把类别顺序倒过来传。

### 大数字、结论页

数字跟着切换自动出现，说明紧接着出现，不用点：

```json
{"type": "text", "name": "big", "text": "180 ms", "fontSize": 120, "...": "...",
 "animation": {"effect": "Zoom", "trigger": "withPrevious", "duration": 0.6}},
{"type": "text", "name": "caption", "text": "P99 延迟，原来是 4.2 秒", "...": "...",
 "animation": {"effect": "Fade", "trigger": "afterPrevious", "duration": 0.4}}
```

想制造悬念（先说"猜猜降了多少"），把数字改成 `onClick`。

### 问题 → 答案、练习题

问题开页就在，答案 `onClick` 淡入；几问几答就几拍：

```json
{"type": "text", "name": "answer1", "text": "答：变浅。光从水射入空气时折射角大于入射角……", "...": "...",
 "animation": {"effect": "Fade", "duration": 0.4}}
```

### 图 + 标注

主图开页就在，标注一条一条出现；引线和标注一起出：

```json
{"type": "line", "name": "lead1", "...": "...", "animation": {"effect": "Wipe", "direction": "left", "duration": 0.3}},
{"type": "text", "name": "note1", "...": "...", "animation": {"effect": "Fade", "trigger": "withPrevious", "duration": 0.3}}
```

### 结构图、架构图：一层一层搭

从底层往上（或沿数据流向）每层一拍，层间箭头 `afterPrevious` 擦出。讲到某一层时，可以给它加一个强调：

```json
"animations": [
  {"effect": "Wipe", "direction": "bottom", "duration": 0.4},
  {"effect": "GrowShrink", "scale": 1.06, "trigger": "onClick", "duration": 0.3}
]
```

强调只用 `GrowShrink`（1.05–1.1）、`Darken`、`Lighten`、`Transparency`。第二个效果排在这个元素的入场后面；它要在后面几块都出现之后才播放的话，改用 `add_animation` 并用 `moveTo` 放到合适的位置。

### 过程、路线：东西真的在动

沿路线移动用路径动画，`dx` / `dy` 是相对形状中心的磅值：

```json
{"type": "shape", "name": "packet", "...": "...", "animations": [
  {"effect": "Fade", "duration": 0.3},
  {"effect": "PathRight", "dx": 360, "dy": 0, "trigger": "afterPrevious", "ease": "smooth", "duration": 1.2}
]}
```

### 封面、章节页

封面不需要点击：主标题 `withPrevious` 淡入（0.6–0.8 秒），副标题、讲者 `afterPrevious` 接上。章节页用 `push` 切换，或用 Morph 让一个贯穿全篇的进度标记移到新位置（见下）。

## 第四步：招牌镜头

基础配方让画面跟着讲；招牌镜头让听众记住。一份稿只有淡入和复制页 Morph，看起来仍然单调。从下面的菜单里按"讲的时候说什么"挑，每个章节一个。搭之前读 `references/signature-moves.md` 里对应的配方（有完整的调用和坐标公式）。

| 讲的时候说 | 招牌镜头 | 一句话做法 |
|---|---|---|
| "这几块我们一个个看" | 1 聚焦轮转 | 几项全显示，`!!focus` 高亮框逐页移到下一项，讲过的变淡，Morph |
| "我们放大看这一块" | 2 镜头推近、拉远 | 主体图命名 `!!world`，复制页按公式放大平移，Morph 1.2–1.8 秒，讲完拉回 |
| "从 2019 年说起……" | 3 长画布平移 | 整条时间线组合成 `!!track`，每页左移一段，背景层移得少（视差） |
| "接下来讲第二部分" | 4 卡片展开 | 目录卡片 `!!sec2` 在下一页变成整页章节头，Morph |
| "排名变了""涨到了…" | 5 数据变形 | 矩形画柱子 `!!bar_x`，下一页改高度和位置，Morph |
| "从 A 到 B" | 6 文字重组 | 标题同名，第二页改字，`morphWords` / `morphChars` |
| 一条条讲要点 | 7 讲完变暗 | `"after": "dim:#BFBFBF"`，讲到下一条时上一条变灰 |
| 一行行讲表格、清单 | 8 高亮条跟随 | 半透明高亮条在表格下面，每次点击 `PathDown` 一行，`"ease": "smooth"` |
| "数据从这里流到那里" | 9 画线走点 | 连线 `Wipe` 画出，小圆点 `PathRight` 沿线走过去 |
| "改造前……改造后" | 10 原地替换 | 前图 `"after": "hideOnNextClick"`，后图同一位置淡入 |
| "关键是这个数" | 11 数字弹一下 | 第二个效果 `GrowShrink` 1.12 + `"autoReverse": true` |
| 一句口号、产品名 | 12 逐字点题 | `"textUnit": "word"`，只用在一句 10 字以内的话上 |
| "答案是……" | 13 遮罩揭开 | 同背景色的矩形盖住，`Wipe` 退场；或图片裁剪 Morph 展开 |
| 问答、讨论、等待 | 14 呼吸提示 | 一个小元素 `GrowShrink` 1.05 + `autoReverse` + `repeat` |
| 要跳着讲 | 15 交互目录 | 卡片 `link: "slide:N"`，章节末页放返回按钮 |
| 整份稿要像一个镜头拍下来 | 16 贯穿锚点 | 一个 `!!anchor`（光斑、色块、进度条）每页换位置，全部 Morph |
| "看这张图的这里……再看这里" | 17 取景框聚光 | 四块半透明遮板围出窗口，窗口逐页移动，Morph |
| "从 0 涨到 12""降到 349" | 18 滚动计数器 | 每位数字一个 0–9 竖排文本框，遮板挡住只露一行，上移 |
| 一个接一个讲案例、型号 | 19 画外进场出场 | 下一项放在页面外右侧，下一页滑进来，旧的滑出左侧 |
| 封面、章节页一开页就有动作 | 20 自动衔接页 | 前一页把元素拆散放到画外，`advanceAfter: 0`，下一页 Morph 组装 |
| "反过来看""答案是" | 21 翻牌 | 卡片宽度压成 4 再展开成背面，两次 0.25 秒 Morph |
| 讲构造、分层、组成 | 22 拆解 | 叠在一起的几层在下一页拉开，标签依次出现 |
| 产品揭幕、结论登场 | 23 从地平线升起 | 同背景色遮板挡住下半截，`PathUp` + `"ease": "out"` |
| 封面、口号 | 24 对向汇聚标题 | 两行大字一左一右同时 `Fly` 进来，`"ease": "out"` |
| 大图页、引言页 | 25 慢推 | `GrowShrink` 1.08，`withPrevious`，10–12 秒 |
| 代码、命令、原话 | 26 打字机 | `Appear` + `"textUnit": "letter"` |
| 给观众自己点着看 | 27 悬停展开 | 每项 `hoverLink` 到它展开的那一页，Morph |
| "两条路，我们走右边这条" | 28 分屏推开 | 左半推出页面，右半展开成整页，Morph |

挑的时候：

- 招牌镜头要和讲的内容对得上。说得出"这里镜头推近，是因为要讲这个模块的内部"，才用。
- 同一招在一份稿里可以重复（比如每章都用卡片展开），这是节奏；但一份稿至少用四种不同的招，其中至少两种是 Morph 镜头（1–6、13、16–22、27、28）。
- 发布会、路演多用 16、20、23、24、2、18、21；技术分享多用 1、2、9、17、19、22、26；汇报复盘多用 5、7、8、11、17、18；课件多用 1、10、13、21、27。
- 16 贯穿锚点和 19 画外进出场是"底色"，可以和其他招一起用：锚点在每页挪位置的同时，这一页自己的招照常做。

### Morph 的基本做法

镜头 1–6、13、16–22、27、28 都是 Morph。一对 Morph 只要四步：

1. 在第一页里，给要变的形状起名 `!!` 开头（如 `"name": "!!kafka"`）。名字只用 ASCII，同一页里不重名。
2. `duplicate_slide` 复制这一页。
3. 在复制出来的页上用 `update_shape`（`left` / `top` / `width` / `height` / `fillColor` / `transparency` / `rotation` / `crop`）改位置、大小、颜色；用 `set_text` 改字；用 `build_slide`（带 `slide`，不带 `clear`）加新内容，新内容在切换时淡入，也可以再给它们加 `afterPrevious` 的入场形成"先变形、再出字"的两拍。
4. 设第二页 `"transition": "morph"`，时长 0.8–1.2 秒（镜头推拉 1.2–1.8 秒）。

```json
{"tool": "duplicate_slide", "slide": 5}
{"tool": "update_shape", "slide": 6, "shapeId": 12, "left": 1000}
{"tool": "update_shape", "slide": 6, "shapeId": 15, "left": 380, "top": 200}
{"tool": "update_slide", "slides": "6", "transition": "morph", "transitionDuration": 1.0}
```

- 先设全篇切换，再设 Morph：`update_slide` 的 `"slides": "all"` 会把已经设好的 Morph 冲掉。
- 原生图表不会变形，只会交叉淡变。要做"柱子长高、排名交换"，用矩形画柱子（镜头 5）。
- 中间夹一页非 Morph，链条就断了。
- 更多 Morph 技法（画外进出场、取景框、转盘、手风琴、分屏开门）见 ppt-design 的 `references/animation.md`"平滑切换进阶"。

### 编排：让动作看起来像设计过

这几条对每一个页内动画都适用，Morph 页也一样。

- **移动都加缓动**：路径、`Fly`、`GrowShrink` 写 `"ease": "smooth"`；入场想要"落定"感用 `"ease": "out"`。
- **重叠而不是排队**：第二个动作在前一个快结束时开始：`withPrevious` 加 `delay`（前一个时长的 60%–80%），比 `afterPrevious` 流畅。
- **成组的东西错峰**：一排图标、一组卡片一起出现时，都用 `withPrevious`，`delay` 依次加 0.06–0.12 秒；列表段落和图表分步用 `stagger`。
- **方向一致**：内容从左往右讲，入场就从左擦入、往右移动。
- **一拍里只有一样东西大幅移动**，其余只淡入淡出。

## 切换

- 默认用 `morph`：同一章里相邻的页都有共同的元素（锚点、标题、主图、上一页的内容），Morph 会让它们移动、缩放过去，新内容淡入。章节之间也可以用 Morph（锚点走一个大的对角线），或用 `push`。
- 两页之间确实没有共同的东西时用 `fade` 0.3–0.5 秒。不要用 `fade` 作为全篇的默认值，那样每一页都是独立的一张图。
- 一份稿里除 Morph 外最多两种切换。华丽切换（涡流、折纸、碎片）全稿最多一次，并且说得出它表现了什么。

```json
{"tool": "update_slide", "slides": "all", "transition": "fade", "transitionDuration": 0.4}
{"tool": "update_slide", "slides": "3-5,7-9", "transition": "morph", "transitionDuration": 1.0}
```

## 效果和时长

| 用途 | 效果 | 时长 |
|---|---|---|
| 一般入场 | `Fade`；有方向感时 `Wipe`；轻微上浮 `Float` | 0.3–0.6 秒 |
| 要被注意到的入场（大数字、结论） | `Zoom` | 0.5–0.8 秒 |
| 强调当前讲的这一项 | `GrowShrink` 1.05–1.1、`Darken` | 0.3 秒 |
| 让讲过的退后 | `Lighten`、`Transparency` | 0.3 秒 |
| 离场 | `Fade` + `"exit": true` | 0.3 秒 |
| 真实的移动 | `PathRight` 等 + `dx` / `dy` + `"ease": "smooth"` | 按距离，0.8–1.5 秒 |
| 讲过的退后 | 任意入场 + `"after": "dim:颜色"` | — |
| 原地换一张 | 前一个 `"after": "hideOnNextClick"` | — |
| 弹一下 | `GrowShrink` 1.1 + `"autoReverse": true` | 0.2–0.3 秒 |
| 一句话逐词出现 | 任意入场 + `"textUnit": "word"` | 0.5–0.8 秒 |

一页之内只用一两种效果，同类内容用同一种。不用 `Bounce`、`Spin`、`Swivel`、`Wheel`、`Teeter`、`BoldFlash`、`Wave`，除非它表现的正是那个物理动作。标题、页脚、页码、装饰不加动画。

## 第五步：核对

1. **每搭完一页有动画的页**，调用 `preview_animation`：
   - `clicks` 等于节拍表里这一页的拍数；
   - `startHidden` 里没有开页就该看到的东西（标题、坐标轴、主图）；
   - 每一步的关键帧画面都成立，不会有某一拍只剩半页、或箭头先于它连接的两块出现；
   - Morph 页的 `morph.morphs` 列出了你预期移动的形状；没配上的形状会淡出淡入，把两页的名字改成同一个 `!!名字`。
   - 数一下 Morph 页：现场讲的稿里应该超过一半；少于一半时，回到节拍表看哪些相邻页可以共享锚点或画外进场。
   - 再看页内的拍：移动、放大的效果写了 `ease`，同一拍里的几个动作用 `withPrevious` + `delay` 重叠，而不是全部 `afterPrevious` 排队。Morph 页也要检查。
   - 用了 `after`、`autoReverse`、`repeat` 的步骤，时间线里会写"then dims""then plays backwards""repeats n×"；没写说明参数没生效。
2. 全篇做完后，`score_design` 的 `motion` 会列出值得复看的地方（点击太多、太慢、花哨、全篇没有动画、逐项的页一次全出）。逐条对照节拍表处理。
3. 交付时给用户一份放映提示：哪几页要点几下、哪几页是 Morph、哪几页自动播放。提醒用户在 PowerPoint 里放映一遍；你看不到真实的播放效果。

## 常见错误

| 错误 | 后果 | 改法 |
|---|---|---|
| 只在看图修改阶段想动画 | 动画一直被推迟，最后整份稿是静态的 | 搭页之前写节拍表，搭页时一起写 |
| 每页所有元素都加同一个 `Fade onClick` | 点击很多，节奏单调，标题也要点出来 | 开页画面不动；一拍一件事；一起讲的用 `withPrevious` |
| 元素数组按版面排，不按讲解排 | 播放顺序和讲解对不上 | 元素按节拍顺序写；z 顺序要求冲突时用 `moveTo` 调 |
| 先设 Morph 再 `update_slide "all"` | Morph 被冲掉 | 先全篇，后单页 |
| 折线图、饼图用 `category` 分步 | 报错或效果不对 | 按上面的图表表选 |
| 给 `AnimationSettings` 赋值 | 整页动画被改写成旧格式 | 只用 `add_animation` 或 `TimeLine` |
| 整份稿只有淡入和复制页 Morph | 动了，但每页一个样，听众记不住任何一页 | 每章挑一个招牌镜头，一份稿至少四种 |
| 只有两三页 Morph，其余都是 `fade` | 每翻一页画面就整个换掉，像翻相册 | 同一章的页共享一个 `!!anchor`，下一项从画外滑进来，切换写 `morph` |
| 每页都 Morph 了，页内只剩一两个淡入 | 翻页好看，讲的时候画面不动 | 页内的拍照常按配方做：讲完变暗、缓动、重叠、强调 |
| 用 `build_slide` 新建页做 Morph，名字和上一页不一样 | Morph 配不上，只剩交叉淡变 | 要变形的元素在两页里用同一个 `!!名字`；或用 `duplicate_slide` 再改 |
| 移动不加缓动、一拍接一拍排队 | 匀速、生硬，像幻灯片自动播放 | 移动写 `"ease": "smooth"`；后一个动作 `withPrevious` + `delay` 和前一个重叠 |
| 用 `com_invoke` 改缓动、变暗、逐字 | 调用多、容易写错索引 | 直接写 `ease`、`after`、`textUnit`、`autoReverse`、`repeat` |
| 阅读稿、PDF 交付也加逐步动画 | 读者拿到的是最终画面，逐步动画白做；带退场的内容还会叠在一起 | 阅读稿不加逐步动画，切换可留 |
