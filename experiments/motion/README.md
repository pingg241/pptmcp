# 动画实验：模型为什么做出"像翻 PDF"的稿子

起因：用 pptmcp 做演示稿时，模型很少加动画，或者加了也不按讲解顺序出现，放映起来和翻 PDF 没区别。

这里放的是一组干跑（dry run）实验：让模型读工具说明和 skill，把它会发出的全部工具调用写成 JSON，再用脚本回放成稿子、统计动画。沙箱里没有 PowerPoint，所以这些数字说明"模型打算怎么做"，不说明 PowerPoint 里真的播得对。

## 原因（看源码和 skill 得出的）

- `ppt-design` 的流程把动画放在"有运动或逐步讲解需求时"才读的参考里，`animation.md` 开头写"静态已满足任务时可以不动"。
- 示范的 `build_slide` 调用没有一处 `animation`；方向卡片里也没有讲法和动效这一行。
- 复查表和 `score_design` 的动效提示只管"太多、太花、太慢"，没有一条会因为整篇没有动画而提醒。
- `build_slide` 和元素的 `animation` 参数只写了"可选"，没说不加会怎样。
- 模型只能看到 `render_slide` 的静态图，看不到动起来是什么样，所以只要流程不要求，它就默认交静态稿。

## 改了什么

- 新增 `skills/ppt-motion`：先写每页的讲解节拍表（开页看到什么、每次点击出现什么），再按页型套 `build_slide` 动画配方，挑 2–4 处用平滑切换（Morph），最后用 `preview_animation` 核对点击数等于节拍数。阅读稿、只发 PDF 的稿子不加逐步动画。
- `ppt-design`：节拍和页面一起规划；示范调用里图表按类别出现、要点按段落出现、备注里写【点击 n】提示。
- 工具说明：`build_slide`、元素 `animation`、`trigger`、`add_animation` 写清楚"要现场讲的稿子按讲解顺序加动画，不加就是整页一次出现"。
- `score_design`：新增整篇节奏提示（4 页以上、一页动画和 Morph 都没有，或者一半以上的列表、图表、多块页面是静态的）。这段 C# 没有在 Windows 上编译过。

## 方法

- 四个题目（`briefs.json`）：技术分享、季度复盘、新品发布、初中物理课。
- 条件：
  - A = 改动前的 skill + 改动前的工具说明
  - B = 改动后的 skill（ppt-design + ppt-motion）+ 改动后的工具说明
  - A0 = 不装 skill + 改动前的工具说明
  - B0 = 不装 skill + 改动后的工具说明
- `extract_tools.py` 从 C# 源码抽出工具列表，相当于客户端给模型的工具说明；`make_prompt.py` 拼出提示词；每次由一个子代理按提示词产出 `plans/` 里的 JSON。
- `sim.py` 回放计划并统计；`to_pptx.py` 把计划转成带真实 `p:timing` 和切换的 .pptx，方便在 PowerPoint 里放映看效果（图表按类别出现会简化成整张图一次出现，少数效果按淡入写）。

第一轮提示词（`prompt.txt`）在"检查调用"里点名了 `preview_animation`，有引导作用，A 和 B 几乎每页都有动画，比不出差别。第二轮（`prompt2.txt`）去掉了这处，并加了不装 skill 的对照。

## 第二轮结果（技术分享 + 季度复盘，两份相加）

| 指标 | A0 无 skill·旧说明 | B0 无 skill·新说明 | A 旧 skill | B 新 skill |
|---|---|---|---|---|
| 有动画的页 | 14/18 | 16/18 | 16/17 | 18/18 |
| 有列表/图表/多块却整页一次出现的页 | 4 | 0 | 1 | 0 |
| 按段落出现的列表 | 2 | 8 | 0 | 1 |
| 按类别/系列出现的图表 | 6 | 8 | 3 | 2 |
| 用了 Morph 的页 | 1 | 0 | 2 | 5 |
| 备注里有点击提示的页 | 10 | 16 | 13 | 18 |
| 花哨效果（轮子等） | 1 | 1 | 0 | 0 |
| 用 `com_invoke` 绕路做动画 | 0 | 0 | 1 | 0 |

第一轮（有引导，四个题目）：A 和 B 都是几乎每页有动画；B 四份稿全部带点击提示（A 只有两份），没有 `com_invoke` 绕路（A 共 9 次），章节之间用推入切换，A 的物理课用了花哨的轮子效果。

## 怎么读这些数字

- 这个环境里，连不装 skill 的模型也给大部分页加了动画，所以"完全不加"的现象没有重现。实际使用时差别可能更大：真实客户端里模型更省事、skill 可能没被加载、工具来回调用时注意力在排版上。
- 新的工具说明单独就有效：B0 比 A0 少了 4 页"该分步却一次出现"的页，按段落出现的列表从 2 处变成 8 处。
- 新 skill 的作用主要在"会用"：Morph 从 2 页变成 5 页，每页备注都有点击提示，没有绕路和花哨效果。
- 样本很小（每格两份稿），只能看方向。

## 第三轮：高级手法（发布会 + 技术分享 + 季度复盘）

用户反馈："平滑只是最基础的"。查了设计师常用的做法（Microsoft 的 Morph 技巧、BrightCarbon、xelplus、少数派等），整理成 15 个"招牌镜头"，写进 `skills/ppt-motion/references/signature-moves.md`；同时把原来只能靠 `com_invoke` 做的几项变成动画参数：`ease`、`after`（讲完变暗/隐藏）、`textUnit`（逐词/逐字）、`autoReverse`、`repeat`。

- B：第一轮的 skill 和工具说明（提交 f1b8311）。
- C：现在的 skill 和工具说明（含新参数、招牌镜头菜单）。
- 同一个中性提示（`prompt2.txt`），三个题目各跑一份，计划在 `plans/batch3/`。用 `techniques.py` 统计。

| 指标（三份相加） | B | C |
|---|---|---|
| 带缓动的动画 | 28 | 58 |
| 讲完变暗 / 隐藏 | 4 | 20 |
| 与上一步重叠播放（withPrevious + delay） | 20 | 90 |
| 动作路径 | 18 | 17 |
| Morph 页 | 12 | 8 |
| 镜头推近 / 平移的 Morph 页 | 7 / 9 | 7 / 6 |
| 靠下标猜 `MainSequence(n)` 的 com_invoke | 57 | 0 |
| 计划报错 | 1 | 0 |

读法：

- B 的模型其实也想做高级动画，但只能用 `com_invoke` 按下标去改第几个效果，57 次调用全靠猜顺序，任何一次插错位置都会改到别的形状上，而且没有报错。C 用参数做到同样的事，一次都没绕路。
- C 用缓动、讲完变暗、重叠播放明显更多，这几项是"像设计师做的"和"像默认动画"的主要差别。
- Morph 页没有变多，发布会那份反而从 7 页降到 2 页。招牌镜头菜单还没把 Morph 镜头推得够狠，下一步可以在节拍表里要求每章至少一个 Morph 镜头。
- 每格只有一份稿，只能看方向。新参数的 C# 代码没在这里编译，冒烟测试要在 Windows 上跑。

## 还要在 Windows 上验证

- 编译并跑冒烟测试（`FeatureRegressions` 里新加了 after / ease / autoReverse / repeat / textUnit 的检查）。
- 编译并跑 `score_design`，确认新的节奏提示能触发、不误报。
- 用真实 PowerPoint 按 B 条件做几份稿，放映看动画顺序、Morph 是否对上。
- 打开 `to_pptx.py` 生成的稿子放映，对比 A0 和 B 的观感。

## 复现

```bash
python3 extract_tools.py ../../src/PptMcp tools.md
EXP_DIR=/path/to/exp python3 make_prompt.py B tech > prompt_B_tech.txt   # 交给模型跑，产出 runs/B_tech.json
python3 sim.py plans/batch2/*.json
python3 techniques.py plans/batch3/*.json
python3 to_pptx.py plans/batch2/B_tech.json B_tech.pptx                    # 需要 python-pptx、lxml
```
