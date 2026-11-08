# 问题 3 研究结论：普通图表也可以完全不经过 Excel

**状态：创建图表的方案已实测可行，修改数据的方案已有设计，均未并入产品代码。**

研究日期：2026-10-24，环境同 [open-problems.md](open-problems.md)。

探测代码在 `artifacts/research/probe16/`。用法是 `dotnet run -- <变体> [formula]`，变体有 `cache`、`xlsx`、`native`、`open`、`values`。日志是同目录下的 `log-*.txt`，渲染图是 `render-*.png`。

## 一句话结论

普通图表也走问题 1 的 GVML 粘贴路线，而且**可以不带嵌入的 Excel 文件**，只在图表 XML 的缓存里写数据。粘贴时完全不启动 Excel，也就没有窗口闪现。之后用户或工具第一次"编辑数据"时，PowerPoint 会从缓存重建出一个内容一致的工作簿；保存时再自动补上嵌入的 xlsx。

## 实测结果

### 只带缓存的普通图表（`cache` 变体）

做法：以 PowerPoint 自己复制出的簇状柱形图 GVML（`gvml-shapes/chart.gvml.zip`）为模板，做三处改动：

1. 用新数据重写 `chart1.xml` 里的全部 `c:ser`（`c:tx`、`c:cat`、`c:val` 的缓存值，引用保持 `Sheet1!$B$1` 这种形式）；
2. 删掉 `c:externalData`；
3. 删掉指向 xlsx 的关系和 xlsx 文件本身。

| 验证项 | 结果 |
|---|---|
| 粘贴 | 成功，类型 3（图表）、`ChartType` 51；PowerPoint 刚启动时约 1–1.6 秒（含图表引擎加载），之后几十到 300 毫秒 |
| 是否启动 Excel | 否，粘贴前后 EXCEL.EXE 进程都是 0 个 |
| 数据读回 | 3 个系列 × 5 个类别，名称、数值、类别和写入的完全一致（`render-cache-1.png`） |
| 编辑数据 | `ActivateChartDataWindow` 用 2.2 秒建出工作簿，`Sheet1!A1:D6` 和缓存完全一致 |
| 编辑后改数据 | 把 B2 改成 99，`Refresh` 再 `Close` 后立即生效（`render-cache-2.png`） |
| 保存 | `SaveCopyAs` 后文件里有 `ppt/embeddings/Microsoft_Excel_Worksheet.xlsx`，和普通图表一样 |
| 剪贴板 | 粘贴后恢复原内容，写入和恢复时都带"不进历史"的格式 |
| 残留 | 无 Excel 进程 |

另外测了 `xlsx` 变体（换成程序自己生成的最小 xlsx），也能粘贴，但没有带来额外好处，所以不需要生成 xlsx。

### 修改数据：直接给系列赋值不可行（`values` 变体）

`Series.Values`、`XValues`、`Name` 直接赋值可以成功，用时 62 毫秒，也不启动 Excel。但这样会把系列变成和工作簿脱钩的字面数组，而且随后读 `Series.Formula` 时 PowerPoint 崩溃了。**不采用。**

### 重要的附带发现：读 `Series.Formula` 会让 PowerPoint 崩溃

| 场景 | 读 `Series.Formula` |
|---|---|
| `AddChart2` 新建的图表（Excel 一直在后台挂着它的工作簿） | 正常，返回 `=SERIES(Sheet1!$B$1,...)` |
| GVML 粘贴、只带缓存 | **PowerPoint 崩溃** |
| GVML 粘贴、带 xlsx | **PowerPoint 崩溃** |
| **从文件打开的普通文稿里的普通图表** | **PowerPoint 崩溃** |

崩溃模块都是 `chart.dll`（事件 ID 1000）。也就是说，**只要图表的数据工作簿没有加载，读 `Formula` 就会崩溃**。这是 PowerPoint 本身的缺陷，和粘贴路线无关：用户从文件打开的任何文稿都处在这种状态。

pptmcp 现有代码不读 `Formula`，但模型可以通过 `com_invoke` 读到。**建议在 `com_invoke` 的拦截名单里加上 `Formula`、`FormulaLocal`、`FormulaR1C1`、`FormulaR1C1Local`**，路径经过 `SeriesCollection` / `FullSeriesCollection` 时才拦截。这样不会误伤 Excel 单元格的 `Range.Formula`。

**已在产品里解决（不是拦截）**：只访问 `Chart.ChartData.Workbook`、不调用 `Activate`，工作簿会在后台加载，不出现 Excel 窗口，用时约 1 秒。加载后读 `Formula` 安全，88 次压力测试没有崩溃。`com_invoke` 遇到 `Series` 的这四个成员时就这样处理：先加载工作簿，读完关闭，并恢复文稿原来的"已保存"状态。只带缓存、没有工作簿的图表，访问 `Workbook` 会报 E_FAIL，这时返回可读的错误。`members` 列成员时跳过这几个值。

另外对数据未加载的图表做了全量排查：Chart、Series、Point、DataLabel、Axis、Legend、ChartGroup 等 20 类对象，逐个读取全部 415 个无参属性（`artifacts/research/probe19`）。结果 0 次崩溃，所以会崩的只有 `Formula` 这一族。

这一轮的 3 次崩溃都发生在探测程序自己启动的 PowerPoint 实例里：探测前确认 PowerPoint 没有运行，程序里也加了检测，发现已有实例就不跑会崩溃的测试。

## 落地设计建议

### 创建图表（`add_chart`、`build_slide` 的图表元素）

走 GVML 粘贴，和问题 1 的新式图表、问题 2 的跨页复制共用 `ClipboardGate`：

1. 每种基础图表族各内置一个模板 GVML：柱形/条形、折线、饼图/圆环、面积、散点、雷达、气泡。也可以只内置柱形图一个，粘贴后再用 COM 改 `ChartType`。改 `ChartType` 不需要打开工作簿，现有代码已经这样用。
2. 运行时只重写 `c:ser` 的缓存值，去掉 `c:externalData` 和 xlsx。
3. 粘贴后用现有的 `ApplyOptions` 设置标题、图例、坐标轴标题、数据标签、系列颜色、次坐标轴和每个系列的图表类型。这些设置都不需要工作簿，但**要逐项回归**：粘贴出的图表是"工作簿未加载"状态，`Formula` 的例子说明不是所有成员在这种状态下都安全。

预期效果：创建图表从约 1.1 秒（冷启动约 4 秒）降到 0.1–0.3 秒，没有窗口闪现，也不会碰到问题 4 附录里的"数据网格卡死"。

### 修改数据（`update_chart` 传了 `categories` 或 `series`）

推荐"同位置重新粘贴"：

1. `SaveCopyAs` 取得文稿副本，读出这个图表的 `chart1.xml`，里面保留着用户做过的全部格式；
2. 重写缓存值，系列数变化时复制最后一个 `c:ser` 并顺延颜色，再去掉工作簿；
3. 粘贴到同一页；
4. 把旧形状的名称（平滑切换要用的 `!!` 名称）、标签、替代文字、位置、层次顺序搬到新形状上；
5. 如果旧形状有动画，用动画刷 `PickupAnimation` / `ApplyAnimation` 复制过来，再用 `MoveTo` 挪回原位置（问题 7 的研究已验证 `MoveTo` 可用）；
6. 删除旧形状。

代价，需要写进工具说明：

- **形状 ID 会变。** 工具要返回新 ID。
- **工作簿里图表数据以外的内容会丢失**，比如别的工作表、公式。不过现在的实现会先 `UsedRange.ClearContents()`，本来就会清掉数据区域里的内容，所以差别不大。
- **`SaveCopyAs` 的耗时随文稿大小增长。** 小文稿约 0.1 秒，大文稿（尤其带视频的）需要实测。

只改图表类型、标题、图例等选项时，维持现在不打开工作簿的做法。

保留现有的 Excel 写入路径作为备用：重新粘贴失败时，或者以后要支持保留工作簿里公式的场景时，再走这条路。

## 未覆盖

- 只实测了簇状柱形图。折线、饼图、散点等的缓存结构不同：散点的 x 值是 `c:xVal` 加 `c:numRef`，气泡多一个 `c:bubbleSize`，集成时要各测一次。
- 粘贴后各个 COM 选项的安全性还需要逐项回归，见上文"创建图表"第 3 步。
- Win+V 历史里确实不出现这些条目，仍需人工确认一次（和问题 1、2 一样）。
