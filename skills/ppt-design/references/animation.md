# 动画和切换

动画是讲解的动作：讲到哪，出现到哪；说"变成了这样"，画面就真的变过去。用对了，听众跟着讲的人走；用错了，听众在看特效。几条有研究支撑的结论：

- **动画表现的是变化**：过程、先后、位置和大小的变化。它还要慢到看得清（Tversky、Morrison、Bétrancourt 2002，"一致性"和"可理解性"原则）。
- **按讲解顺序出现**，听众就不会抢先读完全部内容而不听讲（Kosslyn 等 2012；Mayer 的分段和信号原则）。
- **变化会被当成有含义**：换一种切换、换一种颜色，听众会以为内容换了性质（Kosslyn 等 2012，"有意义的变化"原则）。

所以先问这一页讲的时候发生了什么，再决定动不动、怎么动。静态已满足任务时可以不动；品牌节奏、情绪或交互反馈也可以构成运动的理由。独立阅读稿应在静态状态保留必要信息。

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
4. 第二页设 `morph`（在全篇切换之后设）。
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
