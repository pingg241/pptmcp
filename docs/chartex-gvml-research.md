# 问题 1 研究结论:新式图表(chartex)的可行方案 —— 合成 GVML 剪贴板粘贴

**状态:方案已实测可行,未并入产品代码。**
研究日期:2026-10-24。环境:Windows 11 Home China 10.0.26300,Office Home & Student 2021(16.0.20430.20182,x64),.NET 8。

## 一句话结论

新式图表不走 COM 的 `ChartData`(崩溃源),改走 **`Art::GVML ClipFormat` 剪贴板粘贴**:自己用 Open XML 约定合成一个携带 chartex 部件和**数据缓存**的 ZIP,用 Win32 API 放上剪贴板(附带"不进剪贴板历史"的排除格式,操作前后快照/恢复原剪贴板),再对目标幻灯片 `Shapes.Paste()`。全程不打开 Excel、不弹窗、单次约 0.1 秒。

## 机制(全部实测)

1. PowerPoint 复制新式图表时,剪贴板上的 `Art::GVML ClipFormat` 是一个 ZIP(Open XML 风格包),内容:
   ```
   [Content_Types].xml                     声明 chartex 部件类型
   _rels/.rels                             → clipboard/drawings/drawing1.xml
   clipboard/drawings/drawing1.xml         lockedCanvas 包着 graphicFrame(cx:chart 引用)
   clipboard/drawings/_rels/drawing1.xml.rels   → ../charts/chartEx1.xml, theme
   clipboard/charts/chartEx1.xml           完整 chartex 定义,数据在 cx:chartData 缓存里
   clipboard/charts/_rels/chartEx1.xml.rels     → style1.xml, colors1.xml
   clipboard/charts/style1.xml / colors1.xml
   clipboard/theme/theme1.xml
   ```
   **没有嵌入的 xlsx**——数据完全靠 `cx:chartData` 的缓存传递(`cx:externalData` 为空的自闭合元素)。
2. 把这个 ZIP 的数据缓存换成我们的(类别、数值、汇总点、系列),重新打包,原样放回剪贴板,`Shapes.Paste()` 就得到数据正确的新式图表。粘贴来源不需要 PowerPoint 自己复制过任何东西。
3. 剪贴板上**只有**这一个格式(+排除格式)也能粘:没有 `PowerPoint 12.0 Internal Shapes` 等 PowerPoint 私有格式时,PowerPoint 直接采用 GVML。
4. 粘贴出的图表最初是"纯缓存"状态(无嵌入工作簿)。用户或工具第一次"编辑数据"(`ChartData.ActivateChartDataWindow`)时,PowerPoint **从缓存合成工作簿**;之后保存,`cx:externalData` + `ppt/embeddings/*.xlsx` 会被自动补全,与界面手建的图表完全等价(实测,见下)。

## 实测矩阵

| 验证项 | 结果 |
|---|---|
| waterfall(119):合成粘贴、渲染(数据/汇总点/瀑布逻辑正确) | ✅ 首次约 0.1 s,后续 6–8 ms |
| funnel(123):从 native 保存的部件合成 | ✅ 27 ms,渲染正确 |
| treemap(117):**从零手写 chartEx XML**,双系列 + 两级层级 | ✅ 46 ms,两系列(2024/2025)落盘,渲染正确 |
| 粘贴到已有内容的幻灯片(与文本框共存) | ✅ |
| 主题映射:粘进 Ion 主题文稿 | ✅ 增加/减少/汇总柱自动用 Ion accent1/2/3(红/橙/黄),非默认蓝 |
| COM:Left/Top/Width/Height | ✅ |
| COM:HasTitle/ChartTitle.Text | ✅ |
| COM:HasLegend/Legend.Position | ✅(.NET 8 + dynamic;一次 PowerShell 探测中曾 E_FAIL,未复现) |
| COM:Chart.ChartType 读回 | ✅ 返回 119/123/117 |
| "编辑数据"可用性 | ✅ 合成工作簿,区域形状与缓存一致($A$1:$B$5 对应 4 类别) |
| COM 写数据(合成的工作簿) | ✅ 写入→Refresh→缓存更新→保存后 externalData+xlsx 补全(仅测 1 次;AddChart2 创建的图上此路径历史记录是崩溃,**不作推荐路线**) |
| 稳定性:连续 20 次合成+粘贴 | ✅ 20/20,无崩溃,无 Excel 残留 |
| 剪贴板:快照→粘贴→恢复 | ✅ 文本/格式完整还原(.NET 8 实测) |
| 剪贴板历史排除(`CanIncludeInClipboardHistory` 等 3 个 DWORD=0) | 格式随包写入成功、粘贴正常;**Win+V 是否真的不记录需人工确认**(文档化行为,见"遗留") |
| 撤销 | 粘贴是普通可撤销操作(粒度问题见问题 8) |

未逐一实测但机制相同、风险低:sunburst(120)、histogram(118)、boxwhisker(121)、pareto(122)。地图(140)维持不支持(渲染依赖联网地理编码,与本次机制无关)。

## 为什么它满足约束

- **不崩溃**:完全绕开 `ChartData.Activate` 写数据这条崩溃路径(chart.dll);20 次连续操作零异常。
- **不重开文稿**:直接粘到正在编辑的幻灯片上,实时可见。
- **可见副作用**:
  - 不打开 Excel、不弹窗(问题 3、4 对新式图表自动消失);
  - 剪贴板:操作期间短暂替换(毫秒级),前后有快照/恢复;写入端带 3 个排除格式,按微软文档不进 Win+V 历史和云剪贴板;
  - 不产生临时文件(内存里打包 ZIP)、不污染最近文件列表、无残留进程。
- **性能**:粘贴本身 6–100 ms,含合成打包远低于 2 秒预算。

## 最小复现

完整可运行代码:`artifacts/research/Probe6/Program.cs`(.NET 8 控制台,STA,约 200 行,含 `ClipboardRaw` 快照/恢复/排除格式的 P/Invoke 封装,可直接搬进 pptmcp)。

步骤:
1. 取模板:PowerPoint 里 `AddChart2(-1, 119, …)` 建一个瀑布图,`shape.Copy()`,从剪贴板 dump `Art::GVML ClipFormat` 得到模板 ZIP(各类型各做一次,内置进程序集,同 `ChartBuild.cs` 内嵌模板的做法);
2. 改数据:重写 `clipboard/charts/chartEx1.xml` 的 `<cx:strDim>`/`<cx:numDim>`(类别/数值)和 `<cx:subtotals>`(瀑布汇总点)等;
3. `OpenClipboard → EmptyClipboard → SetClipboardData("Art::GVML ClipFormat", zip) → SetClipboardData(3 个排除格式, DWORD 0) → CloseClipboard`;
4. `slide.Shapes.Paste()`,然后 COM 设位置/尺寸/标题/图例;
5. `Restore(snapshot)` 恢复原剪贴板(恢复时同样附排除格式,避免恢复动作本身进历史)。

探测脚本与中间产物都在 `artifacts/research/`(probe1–probe6、各 native/synth ZIP、渲染 PNG),可复核。

## 落地设计建议(pptmcp)

1. **`Builders/ChartexBuilder.cs`**:每种类型内置模板 GVML(资源嵌入);运行时改 chartEx 数据段,`System.IO.Compression` 内存打包。
2. **`ClipboardGate`**(新增,P/Invoke 约 80 行):`Snapshot / SetGvml+Exclusions / Restore`。放在 STA 调用流程里,和 COM 调用同线程串行。
3. `add_chart` 增加 `waterfall / funnel / treemap / sunburst / histogram / boxwhisker / pareto` 类型,走 GVML 路线;传统类型维持 `AddChart2` 不动。树状图/旭日图多系列用多个 `<cx:data>`+`<cx:series>`(实测可行);层级类别(多 `cx:lvl`)第一版可不做。
4. `update_chart` 对 chartex 图:第一版用**删旧+同位置重粘**(注意:该形状的动画会丢,写进参数说明);ChartData 工作簿写入路线待单独做稳定性测试后再考虑。
5. 读取(`get_slide`/`Describe`):`ChartType` 可读;系列值读不到(旧 Series 接口对 chartex 返回空)——记录我们自己写入的数据,或标注 "data in chart, use edit"。
6. 系列颜色:chartex 的旧 COM Series 接口有限,颜色用合成时 chartEx XML 里的 `spPr` 控制(未实测,低风险)。

## 遗留 / 需人工确认

1. **Win+V 历史排除的实际效果**:3 个排除格式是微软文档化行为(`CanIncludeInClipboardHistory`、`CanUploadToCloudClipboard`、`ExcludeClipboardContentFromMonitorProcessing`),写入与粘贴已验证,但"历史里真的不出现"需要在真机按一次 Win+V 人工确认(探测环境无法自动化验证)。
2. **剪贴板快照/恢复的边界**:GDI 句柄格式(CF_BITMAP/EMF)和 PowerPoint 私有句柄格式(`PowerPoint 12.0 Internal Shapes` 等内容为 8 字节句柄的)**不快照、不恢复**;延迟渲染格式会被强制渲染为静态数据后恢复。文本、文件列表、HTML、序列化 OLE 流都能完整还原。粘贴窗口期内(毫秒级)剪贴板内容是我们的 GVML。
3. **多 Office 版本实测**:机制上 Office 2016+(chartex 引入)应该都可用,只在 2021(16.0.20430)实测过。
4. 其余 4 种类型(旭日/直方/箱线/帕累托)未逐一跑通,需要时各取一次模板即可。

## 与其他问题的关系

- **问题 2(跨页复制)**:`ClipboardGate` 的快照/恢复 + 排除格式正是它要的基础设施;`shape.Copy()` 本身不带排除格式(由 PowerPoint 写),所以问题 2 还差"阻止 Copy 自身进历史"或"自己合成普通形状的 GVML"这一步,另行研究。
- **问题 3/4(Excel 闪窗、交接延时)**:新式图表在这条路线下不再触碰 Excel,问题自动消失;传统图表不变。
