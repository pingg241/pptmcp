# 交互和非线性放映

演讲稿通常一路往下讲；需要按听众的问题跳转、让人自己点着看、做测验或在展台无人值守时，才需要交互。先画清楚"从哪页能去哪页、怎么回来"，再动手。每个能进去的地方都要有出口。

PowerPoint 没有变量和条件判断（只有宏能做，而宏会被拦截），所以"状态"一律用**多页**表示：一个状态一页，跳转就是换状态。

## 三种积木

| 积木 | 怎么做 | 用于 |
|---|---|---|
| 触发器 | `add_animation` 带 `triggerShapeId`：单击某形状时播放 | 单页内的弹窗、翻卡、答案揭示、热点图 |
| 链接和动作 | `update_shape` 的 `link`（单击）、`hoverLink`（鼠标悬停），如 `"slide:5"`、`"lastViewed"` | 跳页、返回、菜单 |
| 隐藏页 | `SlideShowTransition.Hidden = -1` | 顺序放映时跳过，只能通过链接、自定义放映到达；放附录、备用答案、分支、详情 |

```json
{"tool": "update_shape", "slide": 2, "shapeId": 6, "link": "slide:7"}
{"tool": "com_invoke", "path": "Slides(7).SlideShowTransition.Hidden", "action": "set", "value": -1}
```

- 动作的完整类型在 `ActionSettings(1 单击 | 2 悬停).Action`：1 下一页、2 上一页、3 第一页、4 最后一页、5 最近观看的页、6 结束放映、7 超链接、10 自定义放映、12 播放媒体。宏（8）和运行程序（9）不用。设了不生效时先检查 `Action` 是否对。
- 鼠标悬停**不能触发动画**，只能执行动作；`AnimateAction = -1` 只让按钮闪一下。
- 讲者的备用技巧：放映中输入页码再按回车，可以直接跳到任何一页，包括隐藏页。

## 触发器

```json
{"tool": "add_animation", "slide": 4, "shapeId": 9, "effect": "Fade", "triggerShapeId": 5}
{"tool": "add_animation", "slide": 4, "shapeId": 9, "effect": "Fade", "exit": true, "triggerShapeId": 12}
```

- 同一个按钮后续的效果用同一个 `triggerShapeId` 加 `withPrevious` / `afterPrevious` 接上。
- 每次单击都要重播时，设 `Timing.Restart = 1`（`com_invoke`，见 `animation.md`），否则重复点击会叠加。
- 按钮不能被别的形状盖住。透明的热点要点得到：填充透明度设 100%，不要设"无填充"（无填充的形状只有边框可点）。
- `preview_animation` 的 `triggers` 只列出交互动画，实际效果要放映时点。

### 开关面板

PowerPoint 没有"点一下开、再点一下关"。两种做法：

- 面板里放一个 × 按钮，作为关闭面板的触发器。
- 两个同位置的按钮 A、B：点 A 时面板进入、A 退出、B 进入；点 B 时反过来。四个效果分别挂在 A、B 两个触发器上。

### 视频书签触发

视频播到某个位置时自动出字幕、标注，不用讲者点：

1. 加书签：`Shapes("video").MediaFormat.MediaBookmarks.Add(3000, "feature1")`（毫秒，实测；同一位置不能重复）。
2. 加触发效果，一次调用里新建交互序列并加效果：`TimeLine.InteractiveSequences.Add().AddTriggerEffect("=Slides(2).Shapes(\"callout\")", 10, 5, "=Slides(2).Shapes(\"video\")", "feature1")`（5 = 媒体书签触发，最后一个参数是书签名）。实测，验收方法见 `media.md`。分两次调用时 `InteractiveSequences(1)` 不一定是刚建的那个。
3. 标注配"下次单击后隐藏"或退出效果，就是自动字幕。

## 导航结构

### 菜单页（枢纽）

一个菜单页 + 若干隐藏的分支页，每个分支页同一位置有"返回"按钮。

- 返回按钮放在自定义版式上，一次做完；链接到菜单页（`slide:n`）或"最近观看的页"（`lastViewed`）。版式上的按钮是否在放映中对每页生效需实测，不行就在每页放一个。
- 分支页都用同一个版式。
- 想标出"已访问"要为每种组合复制一份菜单页，页数是 2ⁿ，只适合 n ≤ 3。

### 菜单 + 平滑切换（App 式导航）

切换效果属于**目标页**，通过链接跳进去也会播放 Morph（社区经验，放映确认）。

1. 菜单页上的卡片命名 `!!c1`…`!!cn`。
2. 每个详情页复制菜单页，把 `!!ci` 放大成详情页的主图，其余卡片移出画外，再加详情内容；设 `morph`；隐藏。
3. 卡片链接到各自的详情页；详情页的返回按钮链接回菜单页（菜单页也设 `morph`）。

点卡片 → 卡片放大成详情 → 返回 → 缩回。这是缩放定位（Zoom）的自由版，过渡完全可控。

### 悬停效果

悬停时跳到一张"悬停状态"的复制页（卡片微微放大、出现阴影），该页设 `morph`；状态页上卡片的 `hoverLink` 再指回原页或相邻卡片的状态页。页数随状态数增长；鼠标一经过就跳，只适合展台和自助浏览。

### 标签页

每个标签一页（复制页），标签栏位置不动，高亮块 `!!tabHL` 在标签之间移动，内容区淡变；每个标签链接到对应页。

### 自定义放映：下钻再返回

把一组详情页定义成自定义放映，按钮的动作设为"自定义放映"并勾选"放映后返回"：放完这组自动回到按钮所在页。所有版本都能用。

```json
{"tool": "com_invoke", "path": "SlideShowSettings.NamedSlideShows.Add(\"详情A\", [258, 259, 260])"}
{"tool": "com_invoke", "path": "Slides(3).Shapes(\"btnA\").ActionSettings(1).Action", "action": "set", "value": 10}
{"tool": "com_invoke", "path": "Slides(3).Shapes(\"btnA\").ActionSettings(1).SlideShowName", "action": "set", "value": "详情A"}
{"tool": "com_invoke", "path": "Slides(3).Shapes(\"btnA\").ActionSettings(1).ShowAndReturn", "action": "set", "value": -1}
```

参数是 SlideID（`Slides(k).SlideID`，`get_slide` 返回的 `id`），不是页码。四步都实测过：`com_invoke` 把全是整数的 JSON 数组按 Long 数组传，`NamedSlideShows("详情A").Count` 读回页数；旧版 pptmcp 传的是 VARIANT 数组，会报 "expected 1D array of Integers, or Longs"，升级服务端。`SlideShowName` 要在放映建好之后再设，否则报"找不到"。同一份文件还能用自定义放映给不同听众（完整版、20 分钟版、客户版），各自导出 PDF。

### 缩放定位（Zoom）

摘要缩放、节缩放、幻灯片缩放是"带缩放动画的可点击缩略图"，在插入 → 缩放定位里做。**没有对象模型接口**，代理做不出来。可以：

- 请用户在界面里插入；
- 用上面的"菜单 + 平滑切换"模拟；
- 用户插入后，再帮着设计：开"缩放背景"让缩略图融进背景像漂浮的卡片；"更改图像"换成定制封面（传送门）；目标页隐藏。

需要 M365 / 2019+；2016 只当普通链接播放，网页版不支持。改了目标页要在缩略图上右键更新。节可以用 `SectionProperties.AddBeforeSlide(5, "第二部分")`（实测返回新节的序号）或 `manage_sections` 建。

## 测验和分支

- **单页测验**：每个选项是触发器，点了弹出"正确 / 再想想"的反馈，反馈带 `Restart = 1` 和退出效果。
- **跳页测验**：选项链接到隐藏的"正确"或"错误"反馈页，反馈页再回到题目或前进到下一题。展台模式下最稳。
- 不能计分。用分支代替：答对走 A 线，答错走 B 线。
- **分支情景**：先画决策树，每个节点一页（隐藏），每页 2–3 个选择链接到不同的节点；结局页"重新开始"链接回第一页。同一角色或场景 `!!` 命名，在节点之间 Morph 移动。

## 图表下钻

原生图表的系列不能单独加链接。在图表上方放透明热点矩形（填充透明度 100%、无线条），链接或触发到详情页。图表尺寸一变热点就错位，改完图表重新对位。

## 展台模式

展台模式下单击和按键不能翻页，只能用链接、动作按钮、触发器导航，或按排练计时自动换片，全屏循环，按 Esc 退出。

```json
{"tool": "com_invoke", "path": "SlideShowSettings.ShowType", "action": "set", "value": 3}
{"tool": "com_invoke", "path": "SlideShowSettings.LoopUntilStopped", "action": "set", "value": -1}
{"tool": "com_invoke", "path": "SlideShowSettings.AdvanceMode", "action": "set", "value": 2}
```

三项设置和下面的 `AdvanceOnClick = 0` 实测能写入并读回；放映时的行为（单击不翻页、循环）要请用户放映一遍确认，代理开放映会占满屏幕。

- 每一页都要有出口按钮，否则卡死。
- 吸引页：几页自动连播的 Morph（`animation.md`）循环播放，加一个"点此开始"按钮进入交互区。
- 单页禁止单击翻页：`SlideShowTransition.AdvanceOnClick = 0`。

## 检查

- 列出每页的出口，确认没有死胡同；隐藏页都有返回。
- 链接目标对：`get_slide` 读回每个形状的 `link`。
- `preview_animation` 看主时间线；触发器、链接、悬停、展台必须放映实测（`slideshow`），并告诉用户这一步要看屏幕。
- 交互稿导出 PDF 会失去全部交互，导出视频也不保留链接和触发器；交付时说明要用 PowerPoint 放映。
