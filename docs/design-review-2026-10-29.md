# 既有设计方案审阅与定向实验

日期：2026-10-29。范围：对照当前实现和原研究记录审阅主要设计取舍，并对值得改进的路径做小范围实验；不是全功能验收，也没有修改产品源码。

实验项目：[architecture-review](../artifacts/research/architecture-review/Program.cs)。环境为 Windows 11 10.0.26300、PowerPoint 16.0.20527.20088、.NET 8.0.33，安装了 iSlide。上轮关于独立 X 值、替换时机和剪贴板的结论仍见[前一份报告](../artifacts/research/review-solutions/RESULTS.md)。

## 总体判断

不是每个已有方案都有明显更好的替代。多数底层路线是在解决真实的 Office 限制；本轮找到的改进主要是**保留原内容、统一读取依据、收紧副作用范围，以及调度上的小修正**。

| 现有方案 | 本轮判断 | 建议 |
|---|---|---|
| 单个 STA 串行访问 COM，注册 OLE 消息过滤器 | 保留 | 没有证据支持改成线程池并发访问同一 PowerPoint 实例 |
| 每次重新取得 Application，调用后两轮 GC | 暂时保留 | 先量化真实调用中的释放耗时，再考虑全面显式追踪 RCW；不要仅凭“强制 GC 不优雅”重写 |
| Excel 子对象先释放、工作簿延后释放 | 保留思路，修正调度 | 保留现有延迟阈值，在任务之间检查到期引用，避免只等队列空闲 |
| 新图表采用原生模板、缓存数据和 GVML | 保留 | 新图表没有要保留的辅助工作簿内容，无需额外生成 xlsx |
| 更新已有图表也删除原嵌入工作簿 | 有更保真的方案，已验证有限场景 | 对可识别的固定数据区域，同时修改缓存和原 xlsx，保留其他内容 |
| 跨页复制转换 GVML、沿用相对部件路径 | 保留总体路线，修正连线处理 | 只移除指向复制范围外的连接，保留组内连接 |
| SaveCopyAs 取得实时 XML | 保留 | 同一次工具调用内共享懒加载快照；不建议跨调用缓存，以免用户 UI 编辑后失效 |
| 图表逐步动画使用模板和动画刷 | 保留 | 原研究已排除直接设置构建级别；不重复尝试相同死路 |
| 动画模板每次隐藏打开、用完关闭 | 保留 | 常驻模板会进入 Presentations 并影响 PowerPoint 生命周期；目前不值得为少量打开成本换掉 |
| 动画分镜在隐藏副本上模拟并导出 | 保留总体路线，统一事实来源 | 是否返回图片不应改变动画构建方式的读取依据 |
| 新出现的模态框超过两秒就关闭 | 应收紧，已复现误关场景 | 新出现不等于由当前操作引发；监控应绑定正在执行的调用，自动关闭需更窄的策略 |
| 读取 Series.Formula 前加载工作簿 | 暂时保留 | 不绕过已有崩溃防护；局部修正 Saved 状态恢复范围即可，不宜把四种公式 API 全部重新实现一遍 |
| 依赖 PowerPoint 原生撤销合并 | 保留 | 原研究有测量依据；本轮没有证据需要引入通用撤销/事务框架 |

## 1. 已有图表：保留并修改原工作簿，比一律丢弃更好

位置：[ChartBuilder.cs:267](../src/PptMcp/Builders/ChartBuilder.cs#L267)。当前更新路径改写图表缓存后，删除 `/package` 关系。原研究已经知道此操作会丢失工作簿中其他工作表、公式等内容，但以旧写法也会清空区域为理由接受了这个代价。这不代表该代价不可避免。

### 实验

在临时图表的嵌入工作簿中添加：

- `Sheet1!B2:B3`：原图表数据 `[10,20]`。
- `Auxiliary!A1`：`KEEP AUXILIARY DATA`。
- `Auxiliary!B1`：`=SUM(Sheet1!B2:B3)`。

候选方案直接在保存副本的包中，将图表缓存和工作簿对应单元格同时更新为 `[70,80]`，保留嵌入工作簿关系、其他工作表和公式，并设置工作簿重新计算标记，再走原有 GVML 粘贴。

| 检查 | 结果 |
|---|---|
| 候选图表粘贴 | 约 130 ms，前后没有新增 Excel 进程 |
| 图表 COM 读回 | `[70,80]` |
| 当前产品更新路径作为对照 | 原嵌入工作簿关系消失 |
| 保存重开后打开“编辑数据” | 辅助工作表和文本仍在 |
| 辅助公式 | 仍是 `=SUM(Sheet1!B2:B3)`，计算结果为 150 |
| 工作簿数据 | 与图表缓存一致 |

建议只对**能明确定位、形状不变的普通 xlsx 数据区域**先采用此路径。新图表仍可使用纯缓存方案。遇到命名区域、外部数据源、数据区域扩张、公式源单元格、xlsb/xls 或复杂组合数据时，需要单独处理；不应把这个固定范围原型当成通用 Excel 编辑器，也不应默默回退到丢弃整个工作簿。

证据：[workbook.log](../artifacts/research/architecture-review/workbook.log)、[实验文稿](../artifacts/research/architecture-review/output/workbook-preservation.pptx)、原型中的 `WorkbookTest` / `PatchWorkbook`。

## 2. 跨页复制：只断开外部连接，不要断开组内连接

位置：[ShapeConverter.cs:131](../src/PptMcp/Gvml/ShapeConverter.cs#L131)。现实现无条件移除 `a:stCxn` 和 `a:endCxn`，其注释假定被连接的形状不在包内。复制一个同时包含连线和两端形状的组合时，这个假定不成立。

实验创建两个矩形及连接它们的连接线，将三者组合后跨页复制：

- 当前转换结果：连接线外观还在，但 `BeginConnected` 为 false，连接关系丢失。
- 候选转换：先收集复制子树内的形状 ID，只保留端点指向该集合的连接。
- 在目标页预先创建八个形状，故意造成原始 ID 冲突；粘贴后两端仍正确连接到新组合内部的形状，说明 PowerPoint 能处理相应 ID 重映射。

这项改进不需要换复制机制或引入新依赖，只需修正转换规则。证据：[connectors.log](../artifacts/research/architecture-review/connectors.log)、[实验文稿](../artifacts/research/architecture-review/output/connector-preservation.pptx)。本次没有验证嵌套组合和外部连接混合的所有变体。

## 3. 动画预览：图片只是输出选项，不应决定数据依据

位置：[AnimationTools.cs:68](../src/PptMcp/Tools/AnimationTools.cs#L68)。当前只有 `images=true` 才创建 XML 副本；`images=false` 时 `AnimationTimeline` 依赖 `PPTMCP_CHART_BUILD` 标签。用户通过 PowerPoint UI 修改动画后，该标签不会自动同步。

实验使用两个系列、两个类别的柱形图：先设置按系列构建，再把实际构建方式改为按类别，并保留旧标签，模拟 UI 修改后的状态。两种构建方式的效果数量相同，单靠数量无法区别。

- 保存 XML 的实际方式：`category`。
- 不提供 XML 的编译结果：`series`。
- 提供 XML 的编译结果：`category`。

更好的方式是让所有需要解释图表构建的路径共享同一份权威读取结果，`images` 只控制渲染和返回图片。可按是否存在图表动画懒加载 XML，避免无必要的全稿复制。`check_slide` 也直接调用不带 XML 的 Compile，接入时应一起考虑数据依据的一致性。

证据：[animation.log](../artifacts/research/architecture-review/animation.log)、[标签推断输出](../artifacts/research/architecture-review/output/animation-without-xml.json)、[XML 依据输出](../artifacts/research/architecture-review/output/animation-with-xml.json)。

## 4. 对话框：时间先后不能证明因果

位置：[PowerPointSession.cs:37](../src/PptMcp/PowerPointSession.cs#L37)、[PowerPointSession.cs:73](../src/PptMcp/PowerPointSession.cs#L73)。有两个需要区分的问题：

1. 基线和监视从进入 RunAsync 时开始，而非从 STA 真正开始执行时开始。排队中的请求也可能监视、关闭别的请求遇到的窗口。这与原研究建议“出队时检查”不一致。
2. 即使请求已开始，期间出现的新窗口也可能属于用户或加载项的独立操作。

本轮实测了第二点：在一次不执行任何弹窗操作的工作回调运行期间，从另一个 STA 发起独立的 Office FileDialog 文件选择操作。监视器检测到该对话框，随后自动关闭它，FileDialog 返回取消。测试前确认没有用户文稿，仅使用自建临时文稿和自建选择框。

建议：

- 模态检查和基线采集绑定到实际开始执行的任务；等待中的任务不负责关闭窗口。
- 自动关闭仅用于明确允许、已经验证过的调用/对话框组合；不能只靠“新出现 + 两秒”作出判断。
- 无法确认归属的窗口报告给调用者，不承诺自动自愈。单纯移动基线位置不能解决用户在执行期间打开窗口的情况。

本轮验证了现有行为的风险，**没有实现或证明一套能可靠识别所有窗口归属的替代分类器**。这项应优先收紧策略，而不是继续堆窗口标题猜测。

证据：[modal.log](../artifacts/research/architecture-review/modal.log)、[ModalTest.cs](../artifacts/research/architecture-review/ModalTest.cs)。

## 5. 延后释放：到期不应等同于必须空闲

位置：[StaThread.cs:57](../src/PptMcp/Com/StaThread.cs#L57)。只有 `TryTake` 等待 500 ms 没取到任务时才调用 `DeferredRelease.ReleaseDue`。连续请求会不断推迟到期释放；有十秒 Dispose 等待并不能解决运行期间的调度问题。

实验在 STA 上创建真实 `Scripting.Dictionary` COM 对象并安排立即到期释放，然后连续排入 20 个任务：

- 队列持续有任务时，到期引用仍留在 Pending，数量为 1。
- 在任务边界调用已有 `ReleaseDue` 后，Pending 立即变为 0。

建议保留 Excel 工作簿原有延迟阈值，在任务完成后也检查到期引用。无需新增线程或改成线程池。这项实验验证了调度行为，没有证明 3.5 秒是所有 Excel 版本的最佳阈值。

证据：[queue.log](../artifacts/research/architecture-review/queue.log)。

## 6. 没有足够依据推翻的方案，以及仍需收紧的细节

### COM 获取和释放

原有“不缓存 Application”与“用户关闭 PowerPoint 后不留后台实例”的目标一致。12 次热身后的简单只读调用，耗时中位数约 23.8 ms、最大约 28.2 ms；产生 24 次 Gen2 GC，GC 统计暂停合计约 5.4 ms。

这里的 GC 暂停统计**不包括所有 Finalizer/COM 释放等待**，不能据此断言 GC 影响可以忽略；但这个小样本也不足以支持把整个项目改成手动管理每一个 RCW。应先测真实大文稿调用的分阶段耗时。证据：[profile.log](../artifacts/research/architecture-review/profile.log)。

### Excel 释放的解释与实测记录不一致

`DeferredRelease` 注释仍说数据交接需要三秒、期间任何调用都挂起；但 `docs/com-handoff-modal-research.md` 已记录：数据在 Close 返回时生效，“三秒内所有调用阻塞”未复现。保守延迟可以保留，解释应改成已观察到的生命周期/释放时序风险，不应继续把被实验否定的原因写成事实。

### 应用状态恢复要缩小作用范围

仅通过源码审阅，尚未故障注入验证：

- `ComInvoker.ReadSeriesFormula` 记录所有原本 Saved 的文稿，并在结束时全部设回 Saved。建议只处理确实受该操作影响的目标文稿，避免把无关文稿的修改状态改回去。
- `ChartBuild` 和 `AnimationPreview` 的 finally 先关闭临时文稿，再恢复 DisplayAlerts；若 Close 抛异常，恢复语句不会执行。用独立的 finally 保证恢复即可，无需通用状态事务框架。

### 模拟预览与 Morph 分析

使用隐藏副本比直接改变用户文稿或运行真实幻灯片放映更符合项目目标。当前 Morph 匹配仍是启发式，动画关键帧也不等于 PowerPoint 原生播放器的逐帧结果。更合适的改进是清楚区分“已读取的事实”和“模拟推断”，而非立即重写成放映截图系统。本轮没有验证所有动画类型和渲染兼容性。

## 优先级和验证范围

优先处理：对话框自动关闭范围、已有工作簿的内容保留；随后是动画事实来源和组内连接；任务边界释放属于较小的调度修正。

本轮新增独立研究项目和本报告，没有并入产品补丁，没有运行完整冒烟套件。五项定向实验最终检查通过，另有一项只读性能采样。创建的临时文稿已关闭，Excel 数据工作簿已关闭，剪贴板沿用项目备份恢复流程。

初次构建有 NU1900（无法访问 NuGet 漏洞信息端点），编译成功。实验搭建中修正过：紧凑数据窗口不能新增工作表，改用完整 Excel 激活；工作表文件名不能从显示名称推断，改为解析关系；文件选择框显示有启动延迟，检测改为有界等待。这些不是产品修复结果。

复现命令（PowerShell 7，从仓库根目录）：

```powershell
dotnet build artifacts/research/architecture-review/architecture-review.csproj
& artifacts/research/architecture-review/bin/Debug/net8.0-windows/architecture-review.exe workbook
& artifacts/research/architecture-review/bin/Debug/net8.0-windows/architecture-review.exe animation
& artifacts/research/architecture-review/bin/Debug/net8.0-windows/architecture-review.exe connectors
& artifacts/research/architecture-review/bin/Debug/net8.0-windows/architecture-review.exe queue
& artifacts/research/architecture-review/bin/Debug/net8.0-windows/architecture-review.exe modal
& artifacts/research/architecture-review/bin/Debug/net8.0-windows/architecture-review.exe profile
```

workbook 模式会短暂打开 Excel；modal 模式会打开并自动取消实验文件选择框，且有“没有既有文稿”的前置检查。不要把这些研究程序用于用户的工作文稿。

## 处理结果（2026-10-29 并入产品）

本报告和[前一份报告](../artifacts/research/review-solutions/RESULTS.md)的建议逐条核对后都已处理。多数照建议做；有几条换成了更完整的做法，下面写明差别。

| 建议 | 处理 |
|---|---|
| 1. 改已有图表时保留并修改原工作簿 | **扩展后采用**。原型只改固定单元格；产品里改成通用的写回（`Gvml/ChartWorkbook.cs`）：比较改前改后的图表缓存，逐格写回图表引用的、值变了的单元格，引用随点数伸缩、新系列接在前一个系列旁边。实测发现 PowerPoint 插入的图表工作簿里有一张"表1"，系列名就在它的标题行，所以同时同步表格列名，表格正好是原数据区时随数据伸缩。覆盖了普通公式时删掉计算链、设成打开时重算。共享公式、数组公式、列名会重复或为空、引用解析不了时不硬改：普通图表退回经 Excel 原地修改并注明原因，新式图表报错。新式图表（chartex）的 `cx:f` 引用同样保留并写回。 |
| 2. 跨页复制只断开外部连接 | 采用。只保留两端都在复制范围内的 `stCxn` / `endCxn`；冒烟测试验证复制后两端仍连着复制出的形状。 |
| 3. 动画预览的图表构建方式不应取决于要不要图片 | **扩展后采用**。不只预览：`get_slide`、`add_animation` 的返回、`check_slide` 都以幻灯片 XML 为准，形状标签整个去掉了（报告的实验说明按效果个数也分不清）。`ChartXmlReader` 懒加载，只有图表带多步动画时才另存副本，同一次调用共用。 |
| 4. 对话框监控绑定到实际执行的调用，不要凭"新出现 + 两秒"自动关闭 | **采用，并去掉自动关闭**。基线改在调用真正开始执行时采集；执行中出现并停留 2 秒的对话框只报告给调用方，不再发 `WM_CLOSE`。已知会弹报错的情况（另存 / 导出到只读或被占用的文件）在调用前检查，直接返回错误。 |
| 5. 到期的延后释放在任务之间也要处理 | 采用。STA 线程每个任务结束后都检查到期的引用。 |
| 6a. 延后释放的注释与实测不符 | 采用。注释改成实测到的时序（Close 时数据已交回，Excel 停留 2–3 秒才退出）。 |
| 6b. `ReadSeriesFormula` 只恢复受影响文稿的保存状态 | 采用。从图表沿 `Parent` 找到它所在的文稿，只恢复这一份。 |
| 6c. `DisplayAlerts` 的恢复不能被 `Close` 的异常跳过 | 采用。`ChartBuild` 和 `AnimationPreview` 都改成独立的 `finally`。 |
| 6d. 预览区分"读到的事实"和"模拟推断" | 暂不改。目前没有具体的错误例子；构建方式改为只用 XML 之后，主要的推断来源已经去掉。 |
| 前一份报告 1：改数据时不压扁没要求修改的部分 | 采用。只给 `series` 时各系列原有的类别 / x 值子树不动，只给 `categories` 时系列名和值不动；直接写在图表里的系列名（`c:tx/c:v`）按原写法保留。用报告的散点样例离线验证：第二个系列的 x 仍是 `[100,200]`。 |
| 前一份报告 2：删除旧图表作为最后的提交动作 | 采用。`ShapeReplacer` 先配置新图表、复制属性和动画，把每个新效果挪到对应旧效果前面，最后才删旧图表；中途失败只删新图表。冒烟测试验证无效图例时原图表、数据和动画都在。 |
| 前一份报告 3：剪贴板用临时窗口作所有者，比较序号后再恢复 | 采用。备份和写入在同一次打开里完成，临时纯消息窗口用完即毁，恢复前核对序号，被别人改过就保留新内容；原生 API 的返回值都检查，恢复失败会写进工具结果。 |

**验证**：冒烟测试新增了这些情况的用例（共 186 项），Debug 版和发布版各完整跑过一遍，全部通过。更早的一轮里，经 Excel 新建曲面图失败过一次（读回的数据不对），同一文稿之后的数据编辑都正常，单独复现 4 次都没再出现。原来的报错说"整份文稿在重开前都写不进数据"，这个结论下得太死，现在改成附上读回的内容、请调用方先重试一次，再失败才是数据网格卡住了。

另外，你们的研究项目直接编译 `src/PptMcp` 的源文件。下面这些接口已经变了，重新编译研究项目时要相应调整：

- **本轮的功能改动**：
  - 删除了 `ChartBuild.TagName` 和 `AnimationPreview.ReadChartBuilds`，构建方式改用 `ChartXmlReader.ChartBuilds`；
  - `AnimationTimeline.Compile` 多了 `charts` 参数；
  - `ChartXml.SetData` 改成分别传 `categories`、`series`、`palette` 和 `hasWorkbook`。
- **之后整理代码结构时的改名**（行为不变）：

  | 原来 | 现在 |
  |---|---|
  | `SourcePackage.P / A / R / Resolve / RelsPath / Extension`、`GvmlPackage.ToBytes` | `OpenXml` |
  | `ChartBuilder.Describe / ResolveType / TypeName / ChartTypeDescription` | `ChartReader.Describe`、`ChartTypes.Resolve / Name / Description` |
  | `Ppt.DescribeShape`、`Ppt.ParseColor / FormatColor`、`Ppt.ApplyFill / DescribeFill`、`Ppt.SetClickAction` | `ShapeDescriber.Describe`、`Colors`、`Fills`、`ClickActions` |
  | `RichText.Parse` | `MarkdownDocument.Parse` |
  | `ShapeTools.Done` | `ShapeResult.Of` |
  | `DeferredRelease.Add(com, delay)` | `DeferredRelease.Add(workbook)`（延迟固定为 3.5 秒） |
