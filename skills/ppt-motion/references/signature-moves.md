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

## 编排手法（所有动画都适用）

- **移动都加缓动**：路径、`Fly`、`GrowShrink`、长距离 `Wipe` 写 `"ease": "smooth"`。匀速移动看起来像机器。
- **重叠而不是排队**：第二个动作在前一个快结束时就开始。`afterPrevious` 换成 `withPrevious` 加 `delay`（前一个时长的 60%–80%）。
- **成组的东西错峰**：一排图标、一组卡片用 `stagger` 0.06–0.12 秒，比一个一个点或同时出现都好看。
- **方向一致**：内容从左往右讲，就都从左擦入、往右移动。退场方向和入场方向相同或相反，全篇统一。
- **一个镜头一个意思**：同一拍里只让一样东西大幅移动，其余只淡入淡出。
- **时长按距离**：短距离 0.3–0.5 秒，跨半页 0.6–0.9 秒，镜头推拉 1.2–1.8 秒。
