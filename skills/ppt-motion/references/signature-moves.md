# 招牌镜头：配方

每一招都给出讲的时候说什么、搭法和要点。坐标按 960×540 磅的 16:9 页面写，`shapeId` 用 `build_slide` 或 `get_slide` 返回的 id。干跑或拿不到 id 时用你给元素起的 `name` 记账。

## 1. 聚焦轮转：讲到哪项，哪项亮

适合 3–5 个并列项（卡片、模块、地图区域）逐个展开讲。和"讲一条出一条"的区别：所有项一开始都在，听众先看到全貌，再跟着讲的人一项项看。

1. 第一页：几项全部正常显示，再放一个高亮框 `!!focus`（无填充的圆角矩形，`lineColor: accent1`，`lineWidth: 3`），套住第 1 项。
2. `duplicate_slide`，在复制页上做三件事：
   - 把 `!!focus` 移到第 2 项；
   - 第 1 项的 `transparency` 改成 0.6（或 `fillColor` 改灰）；
   - 用 `build_slide`（带 `slide`，不带 `clear`）在旁边加第 2 项的说明文字。
3. 每一项重复一次，每张复制页都设 `morph`，时长 0.7–0.9 秒。
4. 最后一页把所有项恢复原样、去掉高亮框，作为小结。

```json
{"tool": "duplicate_slide", "slide": 4}
{"tool": "update_shape", "slide": 5, "shapeId": 9, "left": 352, "top": 150}
{"tool": "update_shape", "slide": 5, "shapeId": 4, "transparency": 0.6}
{"tool": "update_slide", "slides": "5", "transition": "morph", "transitionDuration": 0.8}
```

（9 是 `!!focus`、4 是第 1 项的 id，复制页里的 id 用 `duplicate_slide` 的返回值或 `get_slide` 查。）

不想拆页时，用一页内的动画做简化版：高亮框用 `PathRight` 加 `dx` 走到下一项（`"ease": "smooth"`），说明文字用 `"after": "hideOnNextClick"` 在下一次点击时让位。

## 2. 镜头推近、拉远

适合"我们放大看这一块"：架构图里的一个模块、地图上的一个城市、截图里的一个按钮、产品图的一个细节。

画面主体最好是一张图（截图、地图、导出的架构图），或不含文字的形状组合（文字不会跟着组合缩放）。主体命名 `!!world`。

把点 (x, y) 推到页面中心、放大 s 倍（主体原来的位置和尺寸是 left0、top0、W0、H0）：

```
width  = W0 × s          height = H0 × s
left   = 480 − (x − left0) × s
top    = 270 − (y − top0) × s
```

1. `duplicate_slide`，在复制页上用 `update_shape` 按公式改 `!!world` 的 `left`、`top`、`width`、`height`。
2. 推近后的页再加局部的说明文字（新元素，切换时淡入；也可以加 `afterPrevious` 的入场，形成"先推近、再出字"）。
3. 设 `morph`，时长 1.2–1.8 秒。
4. 讲完拉回：再复制第一页放在后面，设 `morph`。

## 3. 长画布平移

适合时间线、路线图、流程很长的链路、长截图。整条内容放在一个比页面宽得多的组合里，每页平移一段。

1. 第一页按真实比例排好整条时间线（可以超出页面右边），全部选中后 `arrange_shapes` `group`，`groupName: "!!track"`。
2. 每讲一段：`duplicate_slide`，`update_shape` 把 `!!track` 的 `left` 减去一段距离，`morph` 1.0–1.4 秒。
3. 页面上固定不动的东西（标题、"现在讲到这里"的指针、背景）不要放进组合。

可以加视差：背景层（大号淡色年份、柔边色块，命名 `!!bg`）每页移动的距离只有前景的 1/3，画面会有纵深感。

## 4. 卡片展开成详情页

适合目录 → 章节、概览 → 细节。目录页上的第 2 张卡片，在下一页变成占满页面的章节头。

1. 目录页每张卡片命名 `!!sec1`、`!!sec2`……
2. 第 2 章的章节页上放一个同类型的形状，也叫 `!!sec2`，尺寸是整页或页面上方的大色块，文字改成章节标题。其余卡片不放（切换时淡出），或缩小排在一侧做进度提示。
3. 章节页设 `morph`。

每个章节都这样做，整份稿的结构就"长"在画面上了。章节结束回到目录页时，同样用 `morph`，下一张卡片高亮。

## 5. 数据变形

原生图表在 Morph 里只会交叉淡变。要表现"柱子长高""排名交换""份额此消彼长"，用矩形画柱子：

1. 每根柱子是一个矩形，命名 `!!bar_华东` 等，数值标签是文本框 `!!val_华东`。
2. 下一页改高度（柱底固定时 `top` 和 `height` 一起改），按新排名改 `left`，`set_text` 改数值。
3. `morph` 1.0 秒。备注里写清数据来源。

## 6. 文字重组

标题从一句变成另一句、只换关键词："从「轮询」到「事件驱动」"、"成本 ↓ 效率 ↑"。

两页标题文本框同名（复制页默认同名），第二页 `set_text` 改字，切换设 `morphWords`（换词）或 `morphChars`（同一批字重新排列，适合短词和品牌名）。中文句子先试 `morphChars`，用 `preview_animation` 看配对。

## 7. 讲完变暗

列表或几个分开的要点，讲到下一条时上一条自动变灰，听众的视线总在当前这一条：

```json
"animation": {"effect": "Fade", "animateBy": "paragraph", "after": "dim:#BFBFBF", "duration": 0.4}
```

深色背景用比背景稍亮的灰（如 `dim:#5A5F66`）。最后一条讲完后不会自动变暗，需要的话加一拍让全部恢复，或者直接进入下一页。

## 8. 高亮条跟随

一张静态表格或清单，讲到哪一行，一条半透明的高亮条移到哪一行：

```json
{"type": "shape", "name": "hl", "shapeType": "rectangle", "left": 60, "top": 150, "width": 840, "height": 44,
 "fillColor": "accent1@0.85", "lineColor": "none",
 "animations": [
   {"effect": "Fade", "duration": 0.3},
   {"effect": "PathDown", "dy": 52, "ease": "smooth", "duration": 0.5},
   {"effect": "PathDown", "dy": 52, "ease": "smooth", "duration": 0.5}
 ]}
```

高亮条放在表格下面（元素数组里排在表格前面），`dy` 等于行高。路径是累加的：第二段从第一段的终点出发。

## 9. 画线和沿线移动

流程、链路、数据流向：先把连线画出来，再让一个小圆点沿线走一遍。

```json
{"type": "line", "name": "pipe", "left": 120, "top": 300, "width": 720, "height": 0, "lineColor": "accent1", "lineWidth": 3,
 "animation": {"effect": "Wipe", "direction": "left", "duration": 0.8}},
{"type": "shape", "name": "msg", "shapeType": "ellipse", "left": 110, "top": 290, "width": 20, "height": 20, "fillColor": "accent2",
 "animations": [
   {"effect": "Fade", "trigger": "afterPrevious", "duration": 0.2},
   {"effect": "PathRight", "dx": 720, "trigger": "withPrevious", "delay": 0.1, "ease": "smooth", "duration": 1.4}
 ]}
```

`Wipe` 的 `direction` 写"从哪边开始擦"。斜线和曲线会按外框整块擦出，拆成水平、竖直的几段，用 `afterPrevious` 串起来。

## 10. 原地替换

同一个位置换内容：前后对比照片、旧数字换新数字、一个问题换下一个问题。

```json
{"type": "image", "name": "before", "...": "...", "animation": {"effect": "Fade", "trigger": "withPrevious", "after": "hideOnNextClick", "duration": 0.3}},
{"type": "image", "name": "after", "...": "...", "animation": {"effect": "Fade", "duration": 0.5}}
```

`before` 开页出现，下一次点击时消失，`after` 同时淡入。两张图要尺寸、位置一致。

## 11. 数字弹一下

讲到关键数字时让它"弹"一下，不换颜色、不加框：

```json
"animations": [
  {"effect": "Zoom", "trigger": "withPrevious", "duration": 0.5},
  {"effect": "GrowShrink", "scale": 1.12, "autoReverse": true, "ease": "smooth", "duration": 0.25}
]
```

第二个效果是一次点击，讲到这个数字时点。整份稿用一两次。

## 12. 逐字点题

一句短的结论、口号、发布会上的产品名，逐词或逐字出现：

```json
"animation": {"effect": "Fade", "textUnit": "word", "duration": 0.6}
```

只用在一句话上，10 个字以内。正文、列表不要逐字出现，太慢。

## 13. 遮罩揭开

答案、谜底、产品图先被盖住，讲到时揭开：

- 一个和背景同色的矩形盖在内容上面（元素数组里排在内容后面），揭开时这个矩形 `Wipe` 退场（`"exit": true`），像擦掉一层。
- 或者用 Morph 的裁剪：第一页图片 `crop` 成一小条，复制页把 `crop` 改回 0，画面在原位"展开"。

## 14. 呼吸提示

在讲的人停留很久的页上（问答页、讨论页、等待页），让一个小元素慢慢呼吸，提示"这里在等你"：

```json
{"effect": "GrowShrink", "scale": 1.05, "autoReverse": true, "repeat": 6, "ease": "smooth", "trigger": "withPrevious", "duration": 1.2}
```

一页最多一个，不放在正在讲的内容上。

## 15. 交互目录

需要跳着讲（问答环节按问题跳转、培训按学员选择）时：

- 目录页每张卡片 `link: "slide:N"`，各章节最后一页放一个小的"返回"按钮 `link: "lastViewed"`。
- 放映时鼠标悬停只能触发链接（`hoverLink`），不能触发动画；要"点一下出现"用 `triggerShapeId`（见 ppt-design 的 `references/animation.md`）。

## 16. 贯穿锚点：整份稿是一个舞台

适合发布会、路演、品牌稿。一个视觉元素（一团光、品牌色块、产品图、进度标记）出现在每一页，每页换位置、大小或颜色；页与页之间全部用 Morph，整份稿像一个镜头拍下来的。

1. 定一个锚点元素，每页都放，名字固定为 `!!anchor`（软边光斑：`ellipse`，`fillColor: accent1@0.3`，`softEdge: 60`；或一根细进度条）。
2. 每页按内容给它一个位置：封面在中心放大、问题页缩到角落、产品页移到产品身后当背光、结尾回到中心。
3. 除了第一页，每页 `morph`，0.8–1.2 秒。用 `build_slide` 建新页时把锚点写进 `elements`，名字和上一页完全一样。
4. 章节换场时锚点走得远（对角线），章节内部只挪一点。

```json
{"type": "shape", "shapeType": "ellipse", "name": "!!anchor", "left": 620, "top": -120, "width": 520, "height": 520, "fillColor": "accent1@0.35", "lineColor": "none", "softEdge": 80}
```

锚点不加动画，它的移动全靠 Morph。一页上的其他内容照常用基础配方。

## 17. 取景框聚光

适合一张大图（截图、地图、照片、仪表盘）上依次讲几个区域。四块半透明深色矩形围出一个"窗口"，窗口移动，聚光就移动。比裁剪做法稳：不用算图片裁剪坐标。

窗口在 (x, y, w, h)、页面 960×540 时，四块遮板是：

```
!!mask_t  left 0      top 0      width 960        height y
!!mask_b  left 0      top y+h    width 960        height 540−y−h
!!mask_l  left 0      top y      width x          height h
!!mask_r  left x+w    top y      width 960−x−w    height h
```

1. 第一页：大图铺满（或放在内容区），四块遮板 `fillColor: "#000000@0.55"`，`lineColor: "none"`，排在图片后面的元素里（盖在图上）。再加一个细边框 `!!lens`（无填充，`lineColor: light1`，`lineWidth: 2`）套住窗口。
2. 每讲下一个区域：`duplicate_slide`，按新窗口改五个形状的位置和尺寸（高度或宽度算出来是 0 时写 1），`morph` 0.8–1.0 秒。说明文字作为新元素放在窗口旁边。
3. 最后一页把四块遮板的 `transparency` 改成 1（或高度、宽度改 1），回到全图。

## 18. 滚动计数器

适合"从 0 涨到 12""价格从 399 变 349"。数字像老虎机一样滚动，比直接换字有分量。

1. 每一位数字是一个竖排的文本框：`text` 写 `0\n1\n2\n3\n4\n5\n6\n7\n8\n9`（一行一个数字），`lineSpacing: 1.0`，`spaceAfter: 0`，`margins: 0`，名字 `!!d1`、`!!d2`……每行高度记作 `lh`（约等于字号 × 1.2）。
2. 数字区上下各放一块和背景同色的遮板（`!!cover_top`、`!!cover_bottom`），只露出一行高的窗口；遮板排在数字后面的元素里。
3. 让第 n 行露出：把这一位的 `top` 设成 `窗口顶 − n × lh`。
4. 两种动法：
   - 一页内滚动：给 `!!d1` 加 `PathUp`（或 `PathDown`），`dy` = −n × `lh`，`"ease": "out"`，时长 1.0–1.6 秒；几位数字 `withPrevious` 一起滚，高位晚 0.1 秒停（`delay`）。
   - 跨页滚动：`duplicate_slide`，改每一位的 `top`，`morph` 1.2 秒。
5. 每一位的名字都不同（`!!d1`、`!!d2`），否则 Morph 会把两位数字配错，互相交换位置。

## 19. 画外进场、出场（传送带）

适合一个话题接一个话题地往下讲（案例、客户、产品型号），内容从右边滑进、讲完从左边滑出，不用任何动画。

1. 第 N 页：正在讲的内容在页面中间；下一项内容已经建好，放在页面外右侧（`left` 980 以上），同样命名 `!!item2`。
2. 第 N+1 页（`duplicate_slide`）：`!!item1` 移到页面外左侧（`left` = −宽度 − 20），`!!item2` 移到中间。`morph` 0.8–1.0 秒。
3. 同一拍里移动的东西走的距离要相近：Morph 里所有东西用同一个时长，走得远的就快。想让某样东西慢一点到，就让它起点离得近一点。
4. 画外的东西要和它的目标位置在同一条水平线上，否则会斜着飞进来。

## 20. 自动衔接页：开场自己组装

适合封面、章节页、结尾：一开页，标题和元素从四周飞入、组装好，不用点击。

1. 先做好最终的页面（第 B 页）。
2. 在它前面复制一页（第 A 页），把元素挪到画外、缩小或改透明（`transparency` 1），标题拆散到几个方向。
3. 第 A 页 `update_slide` `"advanceAfter": 0`（切到 A 立刻进入 B）；第 B 页 `morph` 1.0–1.4 秒。
4. 在备注里写清楚第 A 页是衔接页，不要删。

```json
{"tool": "update_slide", "slides": "1", "advanceAfter": 0}
{"tool": "update_slide", "slides": "2", "transition": "morph", "transitionDuration": 1.2}
```

同样的办法可以做"开页先慢慢推近一点再停住"：A 页的主图比 B 页大 8%，`morph` 3–4 秒。

## 21. 翻牌

适合"正面是问题、背面是答案""正面是旧方案、背面是新方案"。卡片像被翻过来一样换内容。

1. 第 1 页：卡片 `!!card`（正面内容和卡片分开放，文字命名 `!!front`）。
2. 第 2 页（`duplicate_slide`）：`!!card` 宽度改成 4，`left` 改成卡片中线 − 2；`!!front` 的 `transparency` 改成 1（或直接删掉）。`morph` 0.25 秒，`"advanceAfter": 0`。
3. 第 3 页（再复制）：`!!card` 恢复原宽度和位置，换成背面的颜色；加背面的文字（新元素）。`morph` 0.25 秒。
4. 第 1 页本身照常点击进入第 2 页；第 2 页自动接第 3 页，听众看到的是一次翻转。

## 22. 拆解（爆炸图）

适合讲产品构造、系统分层、套餐组成：先看到整体，再"炸开"成几层，每层带一个标签。

1. 第 1 页：几层（图片或形状）叠在一起组成整体，各自命名 `!!layer1`、`!!layer2`……
2. 第 2 页（`duplicate_slide`）：沿一条方向把各层拉开（竖向每层错开 60–90 磅，或斜向错开），加上每层的引线和标签（新元素，用 `withPrevious` 的 `Fade` 依次出现，`delay` 依次加 0.1 秒）。`morph` 1.0–1.2 秒，`"ease"` 不用写，Morph 自带缓动。
3. 讲完再复制第 1 页放在后面，合拢回去。

## 23. 从地平线升起

适合产品揭幕、结论登场：东西从一条"地平线"后面升上来，下半截一开始被挡住。

1. 地平线下方放一块和背景同色的遮板 `stage`（从地平线一直到页面底），排在产品后面的元素里，盖住产品。
2. 产品放在地平线以下（被遮住），给它 `PathUp`，`dy` = −（升起的高度），`"ease": "out"`，时长 0.8–1.2 秒。
3. 想要落地感，紧跟一个 `GrowShrink` 1.03 + `"autoReverse": true`，`withPrevious`，`delay` 为上一个时长的 85%。

图表的柱子也可以这样"从地面长出来"：一根根柱子 `Fly`（`direction: bottom`）从遮板后面升起，`withPrevious` 加 0.15 秒的递增 `delay`。

## 24. 对向汇聚标题

适合封面、口号、章节标题：两行字从左右两边同时飞进来，在中间对齐。

```json
{"type": "text", "name": "line1", "text": "把热水", "...": "...", "animation": {"effect": "Fly", "direction": "left", "trigger": "withPrevious", "ease": "out", "duration": 0.7}},
{"type": "text", "name": "line2", "text": "留到下午", "...": "...", "animation": {"effect": "Fly", "direction": "right", "trigger": "withPrevious", "ease": "out", "duration": 0.7}}
```

`direction` 是"从哪边飞进来"。字要大（60 磅以上），只用两三行。第三行（副标题）`afterPrevious` 淡入。

## 25. 慢推（肯·伯恩斯）

适合整页大图、引言页、结尾页：画面在讲话时极慢地放大，让静止的页也有呼吸。

```json
{"type": "image", "name": "hero", "...": "...",
 "animation": {"effect": "GrowShrink", "scale": 1.08, "trigger": "withPrevious", "ease": "smooth", "duration": 12}}
```

图片要比页面大一点（四周各出血 3%），放大时边缘才不会露出来。一份稿用一两次。

## 26. 打字机、逐字符出现

适合代码、命令、引用的一句原话、搜索框里的关键词：

```json
"animation": {"effect": "Appear", "textUnit": "letter", "trigger": "withPrevious", "duration": 0.05}
```

只用在一行以内的字上。后面可以接一个闪烁的光标（小竖线 `repeat` + `autoReverse` 的 `Transparency`）。

## 27. 悬停展开

适合交互式的人物介绍、产品型号对比（不讲、给观众自己看时）：鼠标移到哪一项，画面平滑切到那一项展开的样子。

1. 第 P 页：所有项都变暗（总览）。
2. 为每一项做一页：这一项亮、放大，其余变暗；每页 `morph`。
3. 总览页上每一项 `hoverLink: "slide:N"` 指向它的展开页；展开页上其他项 `hoverLink` 指回总览页或各自的展开页。
4. 放映时要用鼠标；用遥控笔讲的场合不要用。

## 28. 分屏推开

适合"左边是 A，右边是 B"变成"只讲 B"：两半画面一半被推出页面，另一半展开成整页。

1. 第 1 页：左半 `!!left`、右半 `!!right` 各占一半（图片或色块 + 文字）。
2. 第 2 页（`duplicate_slide`）：`!!left` 的 `left` 改成 −480（推出页面），`!!right` 的 `left` 改成 0、`width` 改成 960；新的详情文字作为新元素加进来。`morph` 1.0 秒。

## 编排手法（所有动画都适用）

- **移动都加缓动**：路径、`Fly`、`GrowShrink`、长距离 `Wipe` 写 `"ease": "smooth"`。匀速移动看起来像机器。
- **重叠而不是排队**：第二个动作在前一个快结束时就开始。`afterPrevious` 换成 `withPrevious` 加 `delay`（前一个时长的 60%–80%）。
- **成组的东西错峰**：一排图标、一组卡片都用 `withPrevious`，`delay` 依次加 0.06–0.12 秒（列表的段落、图表的分步用 `stagger`），比一个一个点或同时出现都好看。
- **方向一致**：内容从左往右讲，就都从左擦入、往右移动。退场方向和入场方向相同或相反，全篇统一。
- **一个镜头一个意思**：同一拍里只让一样东西大幅移动，其余只淡入淡出。
- **时长按距离**：短距离 0.3–0.5 秒，跨半页 0.6–0.9 秒，镜头推拉 1.2–1.8 秒。
- **跟随**：大动作落定之后，挂在它身上的小东西（标签、阴影、引线）晚 0.1–0.2 秒到位，用 `withPrevious` + `delay`。
- **落定感**：东西停下时用 `"ease": "out"`；要有重量感时，紧跟一个 1.03–1.05 的 `GrowShrink` + `autoReverse`，或用 `"ease": "bounce"`（只给真的会弹的东西）。
- **入场和退场成对**：从哪边进来，就往另一边出去，像经过镜头；Morph 页用画外进出场（招牌镜头 19）代替淡入淡出。
- **整页时长**：一拍里所有动作加起来不超过 1.5 秒（慢推、呼吸提示这类背景动作除外），讲的人不用等动画。
