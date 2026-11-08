# 问题 7 / 8 研究结论:图表逐步动画的收尾 与 撤销粒度的真相

**状态:实验完成,结论明确,未并入产品代码。**
研究日期:2026-10-24,环境同前(Win11 + Office 2021 16.0.20430,.NET 8)。
材料:`artifacts/research/probe14/`(动画:readback/moveto/events 三个 phase 的 log-*.txt)与 `artifacts/research/probe15/`(撤销:log.txt)。探测代码同目录。

---

## 问题 7:图表逐步动画的三个遗留点,全部有了实测答案

### 1. 构建方式读不回 → COM 确认死路,XML 是权威源

对全部 8 种变体(4 模式 × 是否含背景步)注入 ground-truth 动画 XML 后穷尽读取 COM 面:

| COM 信号 | 实测 |
|---|---|
| `EffectInformation.BuildByLevelEffect` | 恒 0,与模式无关 |
| `EffectInformation.ChartUnitEffect` | 接口上不存在(dispmember 缺失) |
| `EffectInformation.AnimateBackground` | 恒 0,**即使有背景步** |
| `Effect.Behaviors` | 全部单一 behavior,type=8,无差别 |
| `Effect.EffectType` | 全部 =1(appear) |
| `Effect.DisplayName` | 可读("图表: 背景/系列 1/分类 1")但由步骤名派生,不能当模式判据 |

**幻灯片 XML 签名**(SaveCopyAs 往返完整保留):

```
<p:bldLst><p:bldGraphic spid="X" grpId="0"><p:bldSub>
  <a:bldChart bld="series|category|seriesEl|categoryEl" [animBg="0"]/>
</p:bldSub></p:bldGraphic></p:bldLst>
```

- `bld` 区分四种模式;`animBg` 缺省 = 有背景步(存在 `bldStep="gridLegend"`、`seriesIdx="-3" categoryIdx="-3"` 的第一步),`animBg="0"` = 无;
- 每步的 `bldStep`(series/category/ptInSeries/ptInCategory)与 `seriesIdx/categoryIdx`(-4 表示整维)完整描述展开方式;
- 用户在 PowerPoint 界面里改动画,保存的就是这套 XML——**读它就是真相**,`PPTMCP_CHART_BUILD` 标签过期的问题就此闭环。

**落地建议**:`get_slide` 保留标签作快速路径,动画列表里带图表效果时用 SaveCopyAs(约 100 ms)读 `bldChart` 签名校验/兜底;`remove_animation`/UI 修改后以 XML 为准。

### 2. `Effect.MoveTo` 可用,顺序问题可修

完整复刻生产动画刷流程(隐藏打开注入了动画 XML 的模板 → `PickupAnimation` → `ApplyAnimation`)后实测:

- 刷前序列 `[T1, T2, T3]`,刷后图表的 4 个效果(背景+3 系列)排在 **4–7 位**;
- 对 4 个新效果依次 `MoveTo(3..6)` 后序列变为 `[T1, T2, Chart×4, T3]` —— **精确回到原位置区间**;
- `bldChart` 等动画定义在 MoveTo 前后保持不变(顺序调整不影响构建方式)。

**落地建议**:`ChartBuild.Apply` 记录图表首个效果的原 Index(有动画时),刷完把新效果逐个 `MoveTo` 回去;无原动画时维持追加在末尾。顺带:`Effect.Index` 1-based,`MoveTo(0)` 非法。

### 3. 隐藏打开模板的加载项可见性

订阅 Application 事件实测各操作:

| 操作 | 触发的事件 |
|---|---|
| `Presentations.Add(true)`(有窗口) | WindowActivate |
| `SaveCopyAs` | 无 |
| 图表数据窗口开合 | 无 PowerPoint 事件(只拉起 Excel 进程) |
| **隐藏打开(WithWindow:=false)** | **PresentationOpen** |
| 关闭隐藏文稿 | **PresentationClose** |
| 关闭主文稿 | PresentationClose + WindowDeactivate |

即:**加载项会看到隐藏模板的打开/关闭(文档的猜测属实),但看不到任何窗口事件**(不抢焦点、不闪窗)。

**落地建议**:把"每次写临时文件 + 隐藏打开"改为**按(模式×背景)预生成 ≤8 个模板、服务器启动时一次性隐藏打开常驻**,`PickupAnimation` 随用随取——运行期零打开/关闭事件、零临时文件。模板文稿不进最近列表(DisplayAlerts 已处理)、不占窗口(实测无窗口事件),常驻代价可忽略。

---

## 问题 8:撤销粒度——前提不成立,担忧可撤销

### 实测(撤销计数 = `CommandBars.ExecuteMso("Undo")` 逐次执行直到页面形状清空;该命令与 Ctrl+Z 同源)

| 操作 | COM 调用数 | 实测撤销单元 |
|---|---|---|
| 单个 AddTextbox | 1 | **1** |
| 10 个 AddTextbox | 10 | **1** |
| GVML 合成粘贴 10 个形状 | 1 | **1** |
| 图表创建 + 数据工作簿写入全流程 | ~10 | **1** |
| build_slide 模拟(标题+3 文本框+2 自选图形+图表,约 25 个调用) | ~25 | **2**(形状批 + 图表) |

**PowerPoint 会把程序化操作按命令类型合并成撤销单元**——"一次 build_slide 要按几十次 Ctrl+Z"在这个 Office 构建上不成立(实际 1–3 次)。GVML 粘贴天然是 1 条,即使将来整页构建走单粘贴路线,撤销粒度也是最优。

### 撤销栈不会被清空

marker 实验三组全部通过:图表数据工作簿开合、隐藏打开+关闭模板文稿、`SaveCopyAs` 之后,marker 操作仍可正常撤销(栈存活)。

### 方法学与边界

- 计数以"形状数归零"为终点,对纯格式修改类撤销可能漏计(所有场景均为新增类,影响可忽略);
- 未测:不同 Office 版本的合并策略;跨多次工具调用、中间夹用户手动操作时的分组边界;`ExecuteMso("Undo")` 与键盘 Ctrl+Z 在合并行为上的差异(同一 Ribbon 命令,预期一致)。

**落地建议**:问题 8 无需工程动作;文档里"似乎没有 UndoRecord"的疑问可以结案——PowerPoint 用自己的合并机制已经把粒度控制在 1–3 条。

---

## 探测材料

- `probe14/`:Program.cs(base/inject/readback/moveto/events 五相位)、mode-*.pptx(注入产物)、log-*.txt;修正记录:子代理初版编译错误(TryS 签名/using)已修。
- `probe15/`:Program.cs + log.txt;`Shapes.Add` 本身占一条撤销(计数要止于"页清空"而非"回基线"),这是探测过程中发现的唯一方法学陷阱,已规避。
