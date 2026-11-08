# pptmcp 尚未完美解决的问题

这份文档整理 pptmcp 目前绕不开、或者只能勉强绕开的问题，供进一步研究。每个问题都写了现象、已知原因、试过的办法、现在的处理方式和可以研究的方向。

"可研究的方向"里的想法**大多没有实测过**，只是思路；已经实测过的结论会明确写"实测"。

> **2026-10-24 更新**:问题 1 已找到实测可行的方案(合成 GVML 剪贴板粘贴,不碰 COM 数据写入,连续 20 次稳定),详见 [chartex-gvml-research.md](chartex-gvml-research.md),待并入产品代码。问题 3、4 对新式图表随之消失。问题 2 也有实测方案了(SaveCopyAs → 转换 GVML → 自写剪贴板粘贴,PowerPoint 的 Copy() 完全不发生),详见 [shape-gvml-research.md](shape-gvml-research.md)。问题 4、5 已实验查明并有明确落地方案([com-handoff-modal-research.md](com-handoff-modal-research.md)):4 的交接延迟真相(数据其实即时生效,3.5 s 释放足够)、5 的检测+WM_CLOSE 自愈。问题 7、8 也已实测结案([animation-undo-research.md](animation-undo-research.md)):7 的三个遗留点(XML 权威读回/MoveTo 修序/模板常驻)、8 的撤销粒度实际只有 1–3 条。问题 3 也已实测有解（[excel-flash-research.md](excel-flash-research.md)）：普通图表同样走只带缓存的 GVML 粘贴，不启动 Excel；顺带发现读 `Series.Formula` 会让 PowerPoint 崩溃。问题 6 已在产品里解决：新工具 `preview_animation` 给出文字分镜加关键帧（见下文问题 6）。`Series.Formula` 崩溃也已修好：`com_invoke` 先在后台加载数据工作簿再读。对图表相关的 20 类对象、415 个无参属性做了全量排查，没有别的属性会崩溃。另外发现设置 `AnimationSettings` 会把整页动画改写成旧格式，已默认拦截。

> **2026-10-24 并入产品**:问题 1、2、3、5、7 的方案都已并入并通过冒烟测试(157 项全过)。问题 4 随问题 1、3 基本消失:只剩曲面图、股价图和组合里的图表还经 Excel 写数据,3.5 s 的延后释放保留。问题 8 不需要处理。
>
> **按报告原样采用的**:
> - GVML 合成粘贴,包括三个排除格式、空 owner 打开剪贴板、用后恢复;
> - chartex 按维度写数据;
> - `Effect.MoveTo` 修动画顺序;
> - `a:bldChart` 作为构建方式的权威来源;
> - 模态对话框检测加 `WM_CLOSE` 自愈。
>
> **换成更简单做法的**:
> - **部件路径**:按原相对路径复制(`ppt/X` → `clipboard/X`),不再给关系重新编号,也不改写 SmartArt 的 dataModelExt。幻灯片和剪贴板绘图在包里目录深度相同,原来的关系 Id 和目标可以直接用。
> - **模板来源**:由 `tools/ChartTemplates` 让 PowerPoint 用 `AddChart2` 原生插入后取出,不手写 XML。一种图表一份文稿,因为同一文稿连建 14 个图表后,连 `AddChart2` 也会撞上"图表数据网格已打开"。
> - **模板常驻**:没有采用。隐藏常驻的文稿会让 PowerPoint 在用户关掉所有窗口后留在后台,而每次打开、关闭只多一对加载项事件。
>
> **并入时新发现的问题(都已处理)**:
> - 粘贴会把形状改成默认名称(还会本地化,如"文本框 1"),之后要把原名设回去。
> - 读副本 XML 必须保留空白,否则只含一个空格的文字段会丢。
> - 带填充的形状按段落出现时,PowerPoint 会多加一个"空框"效果;现在让第一段与它同时出现,分镜里也会提示。
> - 新式图表的占位标题"图表标题"要从模板里去掉。
> - 用户开着"编辑数据"窗口时读 `Series.Formula`,原来的代码会替用户关掉工作簿,实测偶尔让 PowerPoint 在 chart.dll 里崩溃;现在保持原样不关。
>
> **已人工确认（2026-10-24）**：按 Win+V 看过，剪贴板历史里没有 pptmcp 留下的记录。
>
> **2026-10-29 第二轮审阅**：建议和处理结果见 [design-review-2026-10-29.md](design-review-2026-10-29.md) 末尾的"处理结果"。主要改动：改已有图表的数据时保留并写回嵌入工作簿；对话框不再自动关闭；图表构建方式一律以 XML 为准；剪贴板恢复前核对序号；替换图表时最后才删旧图表。

---

## 0. 背景

### 项目是什么

pptmcp 是一个 C# / .NET 8 写的 MCP 服务器（stdio），通过 COM 控制用户本机**正在运行的** PowerPoint。模型的每一步修改，用户都能在 PowerPoint 窗口里实时看到。

- 全部 COM 调用排到一个专用 STA 线程上串行执行（`src/PptMcp/Com/StaThread.cs`），并注册了 OLE 消息过滤器：PowerPoint 忙时拒绝的调用会每 100 ms 重试一次，最多重试 30 秒（`Com/OleMessageFilter.cs`）。
- 单次工具调用的超时是 60 秒（`PowerPointSession.cs`）。
- 不缓存 `Application`。每次调用重新获取，结束时由 GC 释放引用。
- 图表数据存放在嵌入的 Excel 工作簿里，通过后期绑定访问（`Com/Late.cs`），不引用 Excel PIA。

### 测试环境

- Windows 11 Home China 10.0.26300
- Office Home & Student 2021 零售版，16.0.20430.20182，x64
- .NET 8，Office PIA 编译时引用、互操作类型嵌入

### 任何解决方案都要满足的约束

按重要性排序：

1. **不能让用户的 PowerPoint 崩溃或丢失内容。** 服务器操作的是用户正在用的实例，里面可能有没保存的文稿。
2. **不能关闭再重新打开用户的文稿。** 实时可见是这个项目的核心体验，而且重开会丢掉撤销记录。
3. **不能有可见的副作用**，包括：
   - 覆盖剪贴板，或者往 Win+V 剪贴板历史里写东西；
   - 弹出或闪现窗口、抢焦点；
   - 污染"最近使用的文件"列表；
   - 留下后台进程或临时文件。
4. **性能**：单次工具调用最好在 2 秒以内。

### 已经排除的路线（不必再查）

| 路线 | 结论 |
|---|---|
| Office.js（PowerPoint JavaScript API 1.10，2026 年 1 月，含预览版） | 没有图表、动画、SmartArt、切换效果的接口；而且必须做成 PowerPoint 内的网页加载项 |
| Microsoft Graph | 只能管理 OneDrive 上的文件，不能编辑幻灯片内容 |
| `Sequence.AddEffect` / `ConvertToBuildLevel` 设置图表的构建级别 | 实测所有图表类型都拒绝 |
| `AnimationSettings.ChartUnitEffect` | 实测报"不能对非图表对象设置图表效果"，只认 Office 2003 的 MS Graph 图表 |
| 把普通图表的 `ChartType` 改成新式类型 | 实测 E_FAIL |
| 在无窗口文稿（`Presentations.Add(msoFalse)`）里 `AddChart2` | 实测 E_FAIL |

---

## 1. 新式图表无法支持（优先级最高）【已找到可行方案,见 [chartex-gvml-research.md](chartex-gvml-research.md)】

涉及的类型：瀑布图、漏斗图、树状图、旭日图、直方图、箱形图、帕累托图，以及地图。

**结论(2026-10-24 实测)**:不走 COM `ChartData`,改合成 `Art::GVML ClipFormat` 剪贴板包(数据写进 chartex 缓存,无嵌入 xlsx)→ `Shapes.Paste()` 到目标幻灯片。瀑布/漏斗/树状图(含双系列两级层级)全部验证通过,颜色自动跟随目标文稿主题,标题/图例/位置可继续用 COM 设置,粘贴后"编辑数据"会从缓存合成工作簿、保存后与原生图表完全等价。连续 20 次合成+粘贴零崩溃、无 Excel 残留,单次 6–100 ms。附带解决了可见副作用:操作前后快照/恢复剪贴板,写入端带不进历史的排除格式。剩余:Win+V 排除效果需人工确认;旭日/直方/箱线/帕累托取各自模板即可;地图维持不支持。以下原文保留作背景。

### 现象

这些是 Office 2016 引入的 chartex 图表。它们和传统图表是两套实现，COM 的 `Chart` / `ChartData` 对它们只有很浅的支持。

第一轮探测看起来能做（实测）：

- 要用 `ChartData.Activate()`（打开完整的 Excel 窗口）。`ActivateChartDataWindow()` 对这些图表拿不到 `Workbook`。
- 不能调 `SetSourceData`，一调就 E_FAIL。只能直接覆盖默认的数据区域，靠插入行、删除行来增减类别数量。
- 瀑布图的"设为汇总"（`Point.IsTotal`）必须在数据工作簿打开时设置，关闭后再设会报错。
- 每个文稿里第一个新建的新式图表写不进数据，之后还会卡住。第一轮里删掉重建一次就成功了。
- 地图图表的数据能写进去，但地图没有渲染出来。推测是需要联网做地理编码，没有验证。

第二轮严格测试时很不稳定（实测）：

- 新建后延迟一会儿再 `Activate` 反而报 E_FAIL。
- 用数据窗口方式第一次能成功，第二次就拿不到工作簿。
- 同一个图表第二次 `Activate` 常常 E_FAIL，看起来反复 `Activate` 会把图表弄坏。
- 标题、图例等选项时灵时不灵。
- 写入失败的图表保持默认状态：第一个系列名还是"系列 1"，点数是 8。所以写入失败可以检测出来，但无法修复。
- 测试结束后残留了 Excel 进程。
- **PowerPoint 因此崩溃了 3 次**，事件日志里的崩溃模块指向 `chart.dll`。

### 现在的处理

不支持这些类型。`add_chart` 的参数说明里写明了它们无法通过自动化填充数据（`Builders/ChartBuilder.cs` 中的 `ChartTypeDescription`）。

### 可研究的方向

1. **用 Open XML 生成图表，再插入到正在运行的文稿里。** 图表本身可以完全按 PowerPoint 自己保存的样例生成：
   - chartex 部件，内容类型 `application/vnd.ms-office.chartex+xml`；
   - 嵌入的 xlsx；
   - `graphicFrame` 里 `mc:AlternateContent` 包着的 `cx:chart`，`a:graphicData uri="http://schemas.microsoft.com/office/drawing/2014/chartex"`；
   - 旧版本用的回退图片。

   这些名称以 PowerPoint 实际保存的文件为准。难点在"插入"这一步：
   - `Slides.InsertFromFile` 不经过剪贴板，但只能插入**新的幻灯片**。图表放在新页上时可以直接用。
   - 要放到**已有的幻灯片**上，就回到了问题 2：COM 没有不经过剪贴板、把形状移到另一页的办法。
   - 如果走剪贴板，数据由我们自己放，就能加上不进剪贴板历史的格式（见问题 2 的方向 1）。还需要确认的是：PowerPoint 粘贴时认哪种格式？`Art::GVML ClipFormat` 能不能承载 chartex？
2. **整页替换**：`SaveCopyAs` 导出副本，用 Open XML 改目标页，`InsertFromFile` 插回来，再删掉原页。

   代价：幻灯片 ID 会变（pptmcp 用 ID 定位形状），批注、节归属、其他形状的动画都要一起处理，撤销记录也会断。
3. **继续找让 COM 路线变稳定的条件**。成功率低、风险高，不推荐；如果要做，必须在隔离的 PowerPoint 实例上测试。

### 验收标准

- 7 种新式图表（地图可选）都能创建，并能修改数据和标题、图例、颜色。
- 连续创建、修改 20 次不崩溃，不残留 Excel 进程。
- 不影响剪贴板和剪贴板历史。

---

## 2. 跨幻灯片复制形状必须经过剪贴板【已找到可行方案,见 [shape-gvml-research.md](shape-gvml-research.md)】

**结论(2026-10-24 实测)**:不再让 PowerPoint 的 `Copy()` 碰剪贴板。用 `SaveCopyAs`(约 100 ms)拿到文稿副本,把目标形状的 XML 转成 `Art::GVML ClipFormat` 包(表格也可用 `Art::Table ClipFormat`),连同"不进剪贴板历史"的排除格式自己写上剪贴板,`Shapes.Paste()` 到目标页,再恢复用户原剪贴板。七类形状(文本/自选图形/图片/表格/组合/传统图表/SmartArt)全部实测粘贴成功、格式保真,单次合计 0.15–0.4 秒。因为无排除格式的中间状态从构造上不存在,不存在与剪贴板历史服务的竞态。转换映射(改名表、txSp/useSpRect、graphicFrame 顺序、SmartArt dataModelExt 改写等)和可搬进项目的转换器原型都在报告里。剩余:排除格式效果需人工按 Win+V 确认;连接线/OLE/墨迹/视频补测。以下原文保留作背景。

### 现象

`duplicate_shape` 把形状复制到另一页时，用的是 `shape.Copy()` 加 `target.Shapes.Paste()`（`Tools/ShapeTools.cs` 中 `DuplicateShape`）。副作用有两个：

- 用户原来的剪贴板内容被覆盖；
- **Win+V 剪贴板历史里多出一条**。用户实际看到了冒烟测试留下的三条记录。

同一页内复制用 `Shape.Duplicate()`，不经过剪贴板，没有这个问题。

### 已知原因

PowerPoint 对象模型里没有"把形状复制或移动到另一页"的方法，PowerPoint 自己的界面也是靠剪贴板实现的。

### 现在的处理

接受这个限制，README 的"已知限制"里写明了。用户表示可以接受，但如果有优雅的办法当然更好。

### 可研究的方向

1. **自己放剪贴板数据，并标记为不进历史。** Windows 有文档化的剪贴板格式：
   - `ExcludeClipboardContentFromMonitorProcessing`
   - `CanIncludeInClipboardHistory`（DWORD 0）
   - `CanUploadToCloudClipboard`（DWORD 0）

   数据带上这些格式，剪贴板历史和云剪贴板就会跳过它。问题在于 `shape.Copy()` 是 PowerPoint 自己写剪贴板，我们控制不了它写哪些格式。需要研究的点：
   - 在 `Copy()` 之后追加这些格式还来不来得及？剪贴板历史在什么时机读取内容？
   - 能否完全由我们生成 PowerPoint 认的格式（例如从 Open XML 生成 `Art::GVML ClipFormat`），再用这些标记格式自己写入剪贴板？
2. **保存并恢复剪贴板。** 复制前保存全部格式，粘贴后写回。延迟渲染的格式和 OLE 对象没法完整恢复，而且单靠这一步解决不了历史记录的问题，需要和方向 1 配合。
3. **用 Open XML 往返**：`SaveCopyAs` 得到副本，从里面读出形状的 XML，再按问题 1 的方式插入。比较重，但和问题 1 是同一套机制，可以一起做。
4. **只针对平滑切换（Morph）的场景**：常见需求是"下一页沿用这个形状"。`duplicate_slide`（`Slide.Duplicate()`）不经过剪贴板，可以复制整页后删掉不要的形状。这个工具已经有了，问题只剩下"复制到一个已经存在的页面"。

### 验收标准

- 跨页复制后，剪贴板内容和 Win+V 历史都和操作前一样。
- 复制出来的形状保留全部格式：组合、图片、图表、SmartArt、动画以外的属性。

---

## 3. 修改图表数据时会闪现 Excel 窗口【已找到可行方案，见 [excel-flash-research.md](excel-flash-research.md)】

**结论（2026-10-24 实测）**：普通图表也走 GVML 粘贴，而且只在图表 XML 的缓存里写数据、不带 xlsx。粘贴时不启动 Excel，数据正确；之后"编辑数据"会从缓存重建出一致的工作簿，保存后与原生图表等价。修改数据的推荐做法是在同一位置重新粘贴，用动画刷和 `MoveTo` 保住原有动画，代价是形状 ID 会变。直接给 `Series.Values` 赋值不可行。

附带发现：**任何数据工作簿未加载的图表（包括从文件打开的普通文稿里的图表），读 `Series.Formula` 都会让 PowerPoint 崩溃**（`chart.dll`）。这是现有 `com_invoke` 就能触发的风险，应该加入拦截名单。以下原文保留作背景。

### 现象

创建图表或修改图表数据时，会先弹出一个小的 Excel 数据窗口，写完后关闭（`Builders/ChartBuilder.cs` 中 `EditData`）。每个图表操作都会闪一下。Excel 冷启动约 4 秒，之后每次约 1.1–1.2 秒。

### 已知原因

图表数据存放在嵌入的工作簿里。COM 访问它的唯一入口是 `ChartData.Activate` / `ActivateChartDataWindow`，而这两个方法都会把 Excel 显示出来。没有直接写数据而不打开 Excel 的接口。

### 可研究的方向（都未验证）

- 拿到工作簿之后，能否立刻隐藏它的窗口而不出问题？比如 `Workbook.Windows(1).Visible`、`Application.ScreenUpdating`，或者用 Win32 把窗口移到屏幕外。嵌入的 Excel 很脆弱，需要验证会不会崩溃、数据还能不能交回给 PowerPoint。
- 能否不打开 Excel，只改图表的缓存值（`Series.Values` / `XValues` 直接赋数组）？传统图表的 `Values` 可以写，但是否会和嵌入工作簿不同步、再次编辑时被覆盖，需要研究。
- Open XML 改图表部件里的 `c:numCache` / `c:strCache` 和嵌入的 xlsx：需要往返文件，代价同问题 1。

---

## 4. 图表数据交接依赖经验时间值【已实测查明,见 com-handoff-modal-research.md】

**结论(2026-10-24 实测)**:两个原假设都不成立——`Refresh()`+`Close(true)` 路径下数据在 Close 返回时(≤36 ms,15/15)就已进 PowerPoint 缓存,`WaitForData` 只是兜底;"Excel 3 秒不响应"未复现,Excel 滞留 2.2–2.8 s 且应答平凡调用,CPU 几乎全闲(在等 OLE 握手,不是在存数据)。3.5 s 延后释放足够且保守,保留即可。可落地:SeriesMatch 升级全量比对(≤20 ms,顺带修 Values 的非零下标坑)、WaitForData 收紧到 500 ms/50 ms。附带发现的"图表数据窗口泄漏"也已排查完毕(四轮实验):非确定性、可静默丢写、文稿级毒化且 240 秒不自愈,与建表时机/SetSourceData/消息过滤器均无关,属 PowerPoint 十年老 bug 家族;唯一可靠恢复是删图表走 GVML 重粘路线——详见 com-handoff-modal-research.md 附录。以下原文保留作背景。

### 现象

数据写入流程里有几个靠实测定出来的数字：

- `workbook.Close()` 之后，嵌入的 Excel 大约 **3 秒内不响应任何调用**。如果这段时间里释放引用，每个引用都要等到超时。之前每次图表调用因此多花 4–15 秒，嵌入的 Excel 还会频繁崩溃（1.5 小时内事件日志记录了 95 次 Excel 崩溃）。
- 关闭工作簿后，数据是**异步**交回 PowerPoint 的，立刻读图表读到的还是旧数据。

### 现在的处理

能工作，冒烟测试约 110 项全过，期间没有崩溃。但做法不优雅：

- 工作表、单元格的引用在 `Close` 之前立即释放（`Com/ComScope.cs`）。
- 工作簿的引用延后 3.5 秒，等 STA 线程空闲时再释放（`Com/DeferredRelease.cs`）。
- 每 100 ms 检查一次数据是否生效，最多等 2 秒；仍未生效就重写，最多 3 次（`ChartBuilder.WaitForData`）。
- "生效"的判断很弱：只比较系列数和第一个系列的名称。
- 服务器退出时最多等 10 秒，把延后的引用释放完。被强制结束的话，Excel 要等 COM 回收超时才会退出。

### 可研究的方向

- 那 3 秒里 Excel 在做什么？推测是把嵌入对象存回 PowerPoint（`IOleObject::Close` → `IAdviseSink::OnSave` / `OnClose`）。如果能拿到一个确定的"交接完成"信号，就能去掉固定延时和轮询。
- 有没有更可靠又便宜的校验方式，比如比较全部系列的名称和点数，或者比较图表缓存值的哈希？

---

## 5. 超时后 STA 线程仍被卡住【已找到优雅解,见 com-handoff-modal-research.md】

**结论(2026-10-24 实测)**:确定性复现 = `SaveAs` 到只读已存在文件(弹 `NUIDialog`、调用挂起)。检测:主窗口 `PPTFrameClass` 出现 WS_DISABLED(S1)+ 基线外新可见顶层窗口(S2),双信号 2/2 可靠,开销 0.19 ms(基线差量必须做,加载项有可见窗口)。打断:`CoCancelCall` 无效;**`WM_CLOSE` 关掉"调用期间新出现"的对话框,卡住的调用 0 ms 返回真实业务错误、文稿无损**。模态期排队调用阻塞但不丢失(丢弃排队工作无竞态)。接入:调用前检测拒绝 + 超时后只关自己引发的对话框 + 丢弃已取消调用方的排队项,最坏卡死窗口从 60 s 收缩到亚秒。以下原文保留作背景。

### 现象

PowerPoint 弹出模态对话框时，COM 调用可能一直不返回。工具调用 60 秒后会返回超时错误，但 STA 线程**仍卡在那次调用里**：

- 后面所有的工具调用都排在它后面，同样会超时；
- 对话框关掉以后，卡住的调用和排队的调用会**继续执行**，可能执行的是模型早已放弃的操作；
- `CancellationToken` 只能取消等待，取消不了已经发出的 COM 调用。

被拒绝的调用（`RPC_E_CALL_REJECTED`）会由消息过滤器重试 30 秒后失败，这种情况没有问题。问题只出在调用已经被 PowerPoint 接受、却阻塞在模态循环里的情况。

### 可研究的方向

- 能否检测 PowerPoint 当前有没有模态对话框（例如枚举 POWERPNT 进程的顶层窗口，看有没有对话框类的窗口），提前拒绝调用并告诉模型原因？
- 调用方已经超时或取消后，丢弃还在排队、尚未执行的工作（这一步不难）。
- 已经卡住的调用有没有办法中断？例如 `CoCancelCall` 或者重建 STA 线程。重建线程会留下一个卡住的线程和它持有的引用。

---

## 6. 模型看不到动画和切换效果【已解决：`preview_animation`】

### 现象

`render_slide` 用 `Slide.Export` 导出的是幻灯片的**静态最终状态**。模型因此无法验证：

- 动画的顺序、节奏，以及图表逐步出现的效果；
- 平滑切换（Morph）的形状配对是否正确，过渡是否自然；
- 进入动画之前页面是什么样子，比如先隐藏的元素有没有挡住别的内容。

`get_slide` 能读出动画列表，但"看起来对不对"只能靠用户自己放映。

### 可研究的方向

- 以窗口模式放映（`SlideShowSettings.ShowType = ppShowTypeWindow`），用 `SlideShowView.GotoSlide` / `Next` 逐步推进，每一步用 Windows.Graphics.Capture 或 `PrintWindow` 截图，拼成多帧返回。需要注意抢焦点、窗口闪现，以及放映窗口能否放在屏幕外。
- 不放映、直接算出每个点击步骤前后哪些形状可见，用 `Shape.Visible` 临时隐藏后逐帧 `Export`，最后恢复。不需要放映，但要正确解释动画序列（进入、退出、触发方式），而且临时修改会进入撤销记录。

### 采用的方案

走的是第二条路，但改的是**副本**：`SaveCopyAs` 到临时目录，隐藏打开后逐帧改副本、导出，再删掉副本。用户的文稿不动，也不进撤销记录。具体分两部分：

- **文字分镜**（模型主要读这个）：
  - 每个效果按行为分类：显示 → 入场、Exit 标志 → 退场、运动路径（解析 VML，换算成磅）、缩放百分比、旋转角度；
  - 按触发方式排出每一步里各动画的起止秒数；
  - 用目标的文字、段落、图表系列和类别名描述作用对象；
  - 列出开场时隐藏的内容和触发器动画。
- **状态模拟**：逐步推演每个形状的状态，检查出几类错误：
  - 已可见又入场、已隐藏又退场；
  - 隐藏时做强调或路径动画；
  - 动画指向已删除的形状；
  - 第一段自动播放、后面的段落却要单击（PowerPoint 的默认行为，demo 第 6 页就中了）。
- **Morph**：按 `!!名称`、同名、同类型同文字的顺序配对，描述每对的位移、缩放、旋转、填充、文字变化，以及淡出、淡入的形状。
- **关键帧**：开场一帧，每一步结束各一帧。帧数超过上限时，均匀抽取步骤中间的帧。
  - 图表逐步出现：从副本 XML 的 `a:bldChart` 读出构建方式，按步骤隐藏系列或数据点。
  - 位移、缩放、旋转直接改副本上形状的几何属性。
- **`check_slide` 改用时间线**：只有两个形状在同一帧里都可见时才算重叠。

---

## 7. 图表逐步动画的副作用【三个遗留点全部有实测答案,见 animation-undo-research.md】

**结论(2026-10-24 实测)**:① COM 穷尽确认读不回构建方式(BuildByLevelEffect 恒 0、ChartUnitEffect 接口不存在、AnimateBackground 不反映背景步),权威源是幻灯片 XML 的 `<a:bldChart bld="…">` 签名(SaveCopyAs 往返保留,签名表已拿全)——标签过期问题可闭环;② `Effect.MoveTo` 实测可用,动画刷后把新效果精确挪回原位置区间([T1,T2,Chart×4,T3] 验证);③ 隐藏打开触发 PresentationOpen/PresentationClose(加载项可见)但无任何窗口事件,建议按模式×背景预生成模板常驻,运行期零事件零临时文件。以下原文保留作背景。

### 背景

COM 不允许直接设置图表的构建级别，现在的做法是借用"动画刷"（`Builders/ChartBuild.cs`）：

1. 程序集里嵌了一个模板 pptx，只含一个柱形图。
2. 运行时把对应模式的动画 XML 写进模板，存到 `%TEMP%`。
3. `Presentations.Open(..., WithWindow: false)` 隐藏打开模板，期间临时把 `DisplayAlerts` 设为不提示。
4. `PickupAnimation` / `ApplyAnimation` 把动画刷到用户的图表上。
5. 关闭模板、删除临时文件，再用 COM 调整效果、时长和触发方式。

这套做法整体效果很好：单次约 0.1–0.15 秒，不经过剪贴板，不污染最近使用的文件列表。但还有这些不完美的地方：

- **会替换图表原有的动画。** 这和 PowerPoint 界面里动画刷的行为一致。新动画排在主序列末尾，而不是原来的位置，代码里没有挪回去。
- **读不回构建方式。** COM 读 `BuildByLevelEffect` 总是 0，所以用形状标签 `PPTMCP_CHART_BUILD` 记录。如果用户在 PowerPoint 界面里改了这个图表的动画，标签可能就过期了，`get_slide` 会报出错误的 `animateBy`。目前只在 `remove_animation` 时清理没有动画的形状上的标签。这一条是推断，没有实测。
- **会短暂打开一个隐藏文稿。** 加载项可能会收到 `PresentationOpen` 等事件。没有验证，也不清楚实际影响。
- PowerPoint 按图表类型限制可用的方式：柱形、条形、圆环四种都行；折线、散点只能按系列或类别；面积、雷达只能按系列；饼图只能按类别。不支持的组合会被 PowerPoint 悄悄退化成一步，现在会提前报错。这是 PowerPoint 本身的限制，不需要研究。

### 可研究的方向

- 有没有办法从 COM 读出图表的构建方式？比如 `Effect.EffectInformation`、`Timeline` 的其他属性，或者 `Effect.Behaviors` 里的目标信息。
- 刷完动画后，用 `Effect.MoveTo` 把这组效果挪回原来的位置。这一步不难，只是还没做。

---

## 8. 撤销粒度（未验证）【实测:前提不成立,见 animation-undo-research.md】

**结论(2026-10-24 实测)**:PowerPoint 按命令类型把程序化操作合并成撤销单元——10 个 AddTextbox = 1 条、图表+数据全流程 = 1 条、约 25 个调用的 build_slide 模拟 = 2 条;GVML 粘贴 = 1 条。撤销栈不会被图表工作簿开合、隐藏打开模板、SaveCopyAs 清空。"要按很多次 Ctrl+Z"不成立,无需工程动作。未测不同 Office 版本的合并策略。以下原文保留作背景。

一次 `build_slide` 会产生几十个 COM 操作。用户想撤销模型的整次修改时，可能要按很多次 Ctrl+Z。Word 有 `UndoRecord` 可以把多个操作合成一条撤销记录；PowerPoint 的对象模型里似乎没有类似的东西。

还没有验证的几点：

- 一次工具调用实际会产生几条撤销记录？
- 打开、关闭图表数据工作簿，或者隐藏打开模板文稿，会不会清空撤销栈？
- 有没有任何办法把多条撤销记录合并？

---

## 不需要研究的事项

以下问题都能直接做，不算难题：

- 柔化边缘、发光、渐变文字、图表细节样式现在要通过 `com_invoke` 设置。可以补成专门的参数，属于功能还没做，不是做不到。
- `check_slide` 会把故意出界的装饰形状、故意重叠的设计当成问题报告出来。可以加一个"忽略"标记。

---

## 研究时的注意事项

- **探测代码直接跑在用户的 PowerPoint 上。** 开始之前提醒用户保存工作，并遵守以下几点：
  - 只在自己新建的文稿里测试，按引用关闭，不要按名称或"无路径"批量关闭；
  - 不要调用 `Application.Quit`，不要结束 POWERPNT 进程；
  - 要清理 Excel 进程时，先记下测试前已有的 PID，只结束测试中新增的。
- **新式图表的探测有崩溃风险。** 最好在单独的 Windows 用户或虚拟机里测试。
- **查崩溃**：Windows 事件日志 → 应用程序，事件 ID 1000（Application Error），看 POWERPNT.EXE / EXCEL.EXE 和出错模块。很多崩溃会被重试逻辑掩盖，表面上看不出来。
- **临时文件放在项目目录里**（例如 `E:\pptmcp\artifacts\`），用完删掉，不要散落到别处。
- **控制命令时长**：命令要有超时，长时间的实验拆成小段，过程中要有输出。
- **COM 里的颜色是 BGR**：`r + (g << 8) + (b << 16)`。
- **改完代码要回归**：
  - `dotnet build` 要求 0 警告 0 错误；
  - `dotnet run --project tests/PptMcp.SmokeTest` 约 110 项，大约 40 秒，结束时会检查有没有残留的 Excel 进程。

## 希望得到的产出

每个问题请给出：

- 可行的方案和最小复现代码（C# 或 PowerShell 都可以）；
- 实测的副作用：剪贴板、窗口、进程、撤销、崩溃；
- 耗时；
- 适用的 Office 版本范围。

只是思路、没有验证的部分请标明。
