# 问题 2 研究结论:跨幻灯片复制形状 —— 合成 GVML/表格剪贴板,不再让 PowerPoint 写剪贴板

**状态:方案已实测可行,未并入产品代码。**
研究日期:2026-10-24。环境同 [chartex-gvml-research.md](chartex-gvml-research.md)(Win11 + Office 2021 16.0.20430,.NET 8)。

## 一句话结论

`duplicate_shape` 跨页复制不再调用 `shape.Copy()`,而是:`SaveCopyAs` 取一份文稿副本(实测 98–137 ms)→ 从副本的幻灯片 XML 里取出目标形状,转成 GVML 剪贴板包(**自己写剪贴板,附"不进历史"排除格式**)→ 目标页 `Shapes.Paste()` → 恢复用户原剪贴板。PowerPoint 自始至终没有写过剪贴板,所以**从构造上**不存在"被记录进 Win+V 历史"的中间状态——不需要和剪贴板历史服务赛跑。

## 实测覆盖(七类形状全部通过)

| 形状 | 粘贴结果(全部合成自 SaveCopyAs XML) | 耗时 |
|---|---|---|
| 文本框(带 20pt 粗体文本) | type=17,`text='styled text' sz=20 bold=-1` 格式完整 | 47–217 ms |
| 自选图形(圆角矩形、旋转) | type=1 | 47–106 ms |
| 图片(嵌入+外部链接两种 rel) | type=11,媒体二进制随包搬运 | 44–81 ms |
| 表格 3×3 | type=19,行列表数一致,**两种载体均可**(见下) | 50–155 ms |
| 组合(文本框+椭圆) | type=6,子形状完整 | 45–76 ms |
| 传统图表(簇状柱形) | type=3,chartType=51,活图表 | 74–134 ms |
| SmartArt(基本列表) | type=24,`SmartArt.Nodes.Count=5`,存盘后 diagram 五件套部件完整 | 46–91 ms |

粘贴位置默认在页面中间,随后用 COM 设 Left/Top(与现有 `duplicate_shape` 行为一致)。源位置超出页面的形状(测试里 SmartArt 放在 y=640pt)也会忠实还原,需要调用方自行摆位。

## 机制:p:→GVML 转换映射(全部实测得出)

`Art::GVML ClipFormat` 是 Open XML 风格的 ZIP,通用形状包结构:

```
[Content_Types].xml
_rels/.rels                              → clipboard/drawings/drawing1.xml
clipboard/drawings/drawing1.xml          a:graphic > graphicData(lockedCanvas) > 形状
clipboard/drawings/_rels/drawing1.xml.rels   图片/图表/图示/主题关系
clipboard/media/imageN.ext               图片二进制(有图片时)
clipboard/charts/ + clipboard/embeddings/    传统图表 + 嵌入 xlsx
clipboard/diagrams/                      SmartArt 五件套(data/layout/quickStyle/colors/drawing)
clipboard/theme/theme1.xml               固定的 clipboardTheme
```

从 SaveCopyAs 的 `ppt/slides/slideN.xml` 提取形状子树,转换规则:

1. **元素改名** `p:`→`a:`:`sp pic grpSp graphicFrame cxnSp nvSpPr nvPicPr nvGrpSpPr nvGraphicFramePr nvCxnSpPr cNvPr cNvSpPr cNvPicPr cNvGrpSpPr cNvGraphicFramePr cNvCxnSpPr grpSpPr spPr style blipFill xfrm`(后两个容易漏:图片的 `p:blipFill`、graphicFrame 的 `p:xfrm`)。
2. **丢弃** `p:nvPr`(连同占位符 `p:ph`——跨页复制的占位符会变成普通形状,和界面行为一致)。
3. **文本体** `p:txBody` → `a:txSp(a:txBody(...), a:useSpRect)`。**`useSpRect` 不能漏**,漏了 PowerPoint 拒绝粘贴(实测)。表格单元格里的 `a:txBody` 保持原样(不包 txSp)。
4. **graphicFrame 子元素顺序必须是 `nvGraphicFramePr → graphic → xfrm`**(PowerPoint 自己的写法),schema 顺序(nv→xfrm→graphic)会被拒(实测)。这是解析器对顺序敏感,不是猜测。
5. **rels 重编号**:形状 XML 里的 `r:embed r:link r:id r:dm r:lo r:qs r:cs r:extDrawing` 指向 slide 的 rels;把引用部件搬进 GVML 包(media/charts/diagrams),在 drawing rels 里重新编号。外部链接图片(TargetMode=External)原样保留。
6. **图表部件**:`chart1.xml + 它自己的 rels + style/colors + ../embeddings/*.xlsx` 原样搬运,包内相对路径不变,rels 文件不用改。
7. **SmartArt**:四个 diagram 部件按类型搬运;预渲染图形(diagramDrawing 类型的 rel,`dataModelExt relId` 指向它)也要搬,并且**要把 `data1.xml` 里 `dataModelExt` 的 `relId` 属性改写成包内新编号**(PowerPoint 自己的 GVML 就是改写过的;实测不改就渲染不出)。
8. **canvas**:`lc:lockedCanvas` 的 `grpSpPr/xfrm`:off=(0,0),ext=形状 ext,chOff=形状 off,chExt=形状 ext(单形状;多形状取联合边界)。
9. **表格**有两种等价载体:GVML 里放 `graphicFrame(graphicData=table/a:tbl)`(**实测可粘贴**,虽然 PowerPoint 自己不这么写),或 `Art::Table ClipFormat`(同构 ZIP,`drawing1.xml` 是 `graphicData(table)` 直接包 `a:tbl`,无 canvas)。实现上任选;Art::Table 与 PowerPoint 自身行为一致度更高。

转换器原型:`artifacts/research/Probe9/Program.cs`(约 450 行,含全部规则与注释),就是可搬进 pptmcp 的实现。

## 与约束的对照

- **剪贴板**:全程只有我们自己写(合成包 + 排除格式),粘贴后恢复用户原剪贴板(恢复时同样附排除格式,恢复动作本身也不进历史——机制见 chartex 报告的 ClipboardGate)。PowerPoint 的 `Copy()` 从不发生,不存在"先落历史再抢改"的竞态窗口。快照/恢复的边界(延迟渲染、GDI 句柄类格式)见问题 1 报告的"遗留"一节。
- **Win+V 历史**:构造性不进入。排除格式(`CanIncludeInClipboardHistory` 等 DWORD 0)是文档化行为;本机 HistoryData 不落盘、无法程序化验证,**需人工按一次 Win+V 确认**(见文末)。
- **保真度**:七类形状类型、文本格式、表格行列、图表类型、SmartArt 节点与存盘部件全部验证;动画不随复制(与 PowerPoint 剪贴板行为一致,验收标准也只要求"动画以外的属性")。
- **性能**:SaveCopyAs 98–137 ms(小文稿;大文稿线性变慢,待集成时用真实文稿再测)+ 转换 0–12 ms + 粘贴 45–217 ms ≈ **0.15–0.4 s**。
- **撤销**:粘贴是一条正常撤销记录;SaveCopyAs 不改文稿状态、不触撤销栈(待集成回归时顺手验证)。
- **临时文件**:SaveCopyAs 需要一个临时路径(如 `%TEMP%`),读完即删;或研究 `%TEMP%` 外的内存方案(没有现成 API,接受临时文件 + 即删)。

## 已排除 / 已知边界

- **`Slide.Export` 不渲染 SmartArt**(重要副发现):本机 Office 2021 16.0.20430 上,原生 SmartArt 用 `Slide.Export` 导出也是空白(带窗口/无窗口、存盘重开都一样)。即 pptmcp 现有 `render_slide` 对 SmartArt 也一样"看不见",与本次粘贴方案无关;粘贴出的 SmartArt 在 PowerPoint 窗口里正常、存盘部件完整。
- PowerPoint `Copy()` 写剪贴板**是异步的**(返回时格式可能还没写完,实测探测时曾只枚举到 2 个格式)。这对现有 `Copy()+Paste()` 路径意味着偶发的格式竞争风险;新方案不依赖它。
- 连接线(`p:cxnSp`)、OLE 嵌入对象、墨迹、视频未测:规则相同(改名表已含 cxnSp),集成时补测;不行就对这些类型回落 `Copy()` 路径(代价:竞态窗口)。
- 一个页面上多个 SmartArt 的 diagramDrawing rel 匹配:当前按类型扫描 slide rels,多个 SmartArt 时需按 `dataModelExt relId` 精确对应(集成时实现,数据已具备)。

## 落地建议(pptmcp)

1. `Builders/GvmlBuilder.cs`:Probe9 的转换器搬入,加"多形状联合边界"和"按 dataModelExt 精确匹配 diagramDrawing"两个补全。
2. `duplicate_shape` 跨页分支改为:`SaveCopyAs` → 转换 → `ClipboardGate.SetGvml` → `Paste` → 设位 → `ClipboardGate.Restore` → 删临时文件。同页分支维持 `Shape.Duplicate()` 不变。
3. 问题 1 的 chartex 创建、问题 2 的跨页复制从此共用同一套 `ClipboardGate` + 包组装设施。

## 人工验证项(唯一)

按 Win+V 检查历史列表:今天探测产生的正常复制(probe7 的 7 次形状复制、两条 `OBSERVATORY-MARKER-*` 文本)会**在**历史里(它们走的是 PowerPoint 自己的 Copy/普通文本复制);确认**没有** GVML 合成粘贴对应的条目(它们带排除格式)。验证后清一下历史即可。

## 探测材料

`artifacts/research/`:`probe7*.ps1`(地面真相 dump)、`Probe9/`(转换器 + 粘贴测试)、`Probe9b/9c/9d/9e`(二分定位记录:useSpRect、blipFill/xfrm 改名、graphicFrame 顺序、dataModelExt 改写、Export 不渲染 SmartArt 的对照)、`gvml-shapes/`(PowerPoint 原版七类 GVML)、`gvml-frompptx-*.zip`(合成产物)、`shapes-native.pptx` / `sa9e.pptx`(验证用文稿)。
