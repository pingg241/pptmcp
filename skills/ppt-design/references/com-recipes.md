# com_invoke 配方

专用工具（`build_slide`、`update_shape`、`add_animation`……）覆盖不到的，都可以用 `com_invoke` 直接调 PowerPoint 对象模型，写法和 VBA 一样。这一页讲怎么写、怎么摸清一个不熟悉的成员、哪些坑会毁稿。

能用专用工具就用专用工具：它们会处理名字、坐标、主题引用和检查；`com_invoke` 什么都不替你兜底。

## 写法

参数：`path`（对象路径）、`action`（`get` 默认 / `set` / `members`）、`value`（`set` 用）。

- **路径从当前演示文稿开始**：`Slides(2).Shapes("Title 1").Left`、`SlideMaster.CustomLayouts(2).Name`、`PageSetup.SlideWidth`。从 `Application` 开始可以拿应用级对象：`Application.ActiveWindow.ViewType`。
- **方法写在路径里，`get` 时会被调用**：`Slides(1).Shapes.AddShape(1, 10, 10, 50, 50)`、`Slides(3).Shapes("Card").PickUp()`。没有单独的"调用"动作。
- **`set` 给路径最后一个属性赋值**：

```json
{"tool": "com_invoke", "path": "Slides(2).Shapes(\"Card\").Fill.Transparency", "action": "set", "value": 0.3}
```

- **`members` 列出对象的属性（带当前值）和方法**，不认识的对象先看它：

```json
{"tool": "com_invoke", "path": "Slides(2).Shapes(\"Card\").ThreeD", "action": "members"}
```

### 参数

| 要传 | 写法 | 例子 |
|---|---|---|
| 数字、字符串、布尔 | JSON 字面量 | `AddShape(5, 60, 120, 300, 180)` |
| 跳过可选参数 | `null` | `Shapes.AddOLEObject(60, 120, 300, 180, null, "D:\\q3.xlsx", false, null, null, null, true)` |
| 对象（形状、版式） | `"=路径"` 字符串 | `AddEffect("=Slides(3).Shapes(\"car\")", 149, 0, 3)` |
| 以 `=` 开头的普通文字 | `"=="` 转义 | `"==A+B"` 传字面的 `=A+B` |
| 数组 | JSON 数组；全是整数时按 Long 数组传 | `Shapes.Range(["A", "B"])`、`NamedSlideShows.Add("详情", [258, 259])` |
| 点坐标（二维数组） | 等长数字数组的数组 | `Shapes.AddPolyline([[0,0],[120,0],[60,90],[0,0]])` |

- **三态布尔用 -1 / 0**（`msoTrue` = -1），不是 `true` / `false`：`Decorative`、`Visible`、`Smallcaps`、`AdvanceOnTime` 都是。
- **枚举传数字**：`MergeShapes(4, "=Slides(3).Shapes(\"底板\")")`，不传名字。数值没把握时，先在 UI 里设好一个样本再 `get` 读出来。
- **对象类型的可选参数别省**：后期绑定下省掉它们常报类型不匹配。实测：`MergeShapes` 不给主形状就报错；`ExportAsFixedFormat` 怎么传都报错，改用 `export_presentation`。遇到 "type mismatch" 先补齐这类参数。
- 路径里的字符串用转义的双引号：`Shapes(\"Title 1\")`。Windows 路径写双反斜杠，在 JSON 里就是 `\\\\`。
- **路径里不能嵌套表达式**：`Shapes(Shapes.Count)` 不行。先 `get Slides(2).Shapes.Count` 拿到数字，再用数字。新加的形状排在最后。

### 颜色

- `RGB` 是整数 = R + 256 × G + 65536 × B（字节顺序是 BGR）。`#FF6A00` → 255 + 256 × 106 + 65536 × 0 = 27391。算错最常见的表现是红蓝对调。
- 能挂主题就挂主题：`ForeColor.ObjectThemeColor` 设 5–10（强调色 1–6）、13–16（文字 1、背景 1、文字 2、背景 2），再设 `Brightness`（-1 到 1）调深浅。换主题时跟着变（`masters.md`）。

## 先读，再改，再看

1. **`get` 或 `members` 读现状**：确认路径对、对象类型对、当前值是什么。
2. **`set` 一项**，改一项读一项；读回的值和设的不一样，说明被限制或换算了（例如角度、百分比、单位）。
3. **`render_slide` 看效果**。对象模型说成功不等于画面对。

### UI 设一次，读回来

文档没写清的数值（变形字编号、墨迹动画编号、某种渐变的停止点）最可靠的办法：请用户在 UI 里设好一个样本，或打开一份已有的样本稿，`get` 读出数值，再在别处 `set` 或 `AddEffect`。

```json
{"tool": "com_invoke", "path": "Slides(4).Shapes(\"Sample\").TextFrame2.WarpFormat"}
{"tool": "com_invoke", "path": "Slides(4).TimeLine.MainSequence(1).EffectType"}
{"tool": "com_invoke", "path": "Slides(4).Shapes(\"Photo\").Fill.PictureEffects(1).Type"}
```

图片艺术效果的参数**只能按名字取**，`EffectParameters(1)` 这种数字索引一律报"索引超出"（实测）。27 种效果的参数名见 `pictures.md` 第 5 节。

## 不要碰的和会被拦的

- **`AnimationSettings` 的属性**（除了 `LoopUntilStopped`）：赋值会把整页动画改写成旧格式，强调、路径、退出效果全部丢失，`com_invoke` 会拒绝。动画一律用 `add_animation` 或 `TimeLine.MainSequence`。这包括媒体的 `PlaySettings`（`media.md`）。
- **被拦截的成员**：`Run`、`VBE`、`VBProject`、`Quit`、`Follow`、`FollowHyperlink`、`COMAddIns`、`AddIns`（会运行宏、外部程序或退出 PowerPoint）。不要绕。
- **剪贴板**：`Copy` / `Paste` / `PasteSpecial` 会覆盖用户的剪贴板，而且依赖窗口状态。能不用就不用：复制形状用 `duplicate_shape` 或 `Shape.Duplicate()`；要"粘贴为图片"就 `Shape.Export(路径, 2)` 再 `add_image`；要矢量化（粘贴为 EMF 再取消编组）时先告诉用户会用到剪贴板。
- **`ExecuteMso`**：执行功能区命令，依赖活动窗口和选区，常弹对话框卡住，最后手段（`pro-features.md`）。
- **会影响用户其他文件的**：默认模板、用户模板目录、注册表——只建议，不替用户做。
- **删除**：`Delete()` 不可撤销（对象模型的改动不进撤销栈的情况也有）。删版式、删节里的页、删形状前先 `get` 确认对象就是要删的那个；删用户自己做的内容先问。
- `RemoveDocumentInformation` 会删备注，只在用户要求时用（`delivery.md`）。

## 常用枚举

只列这几页里反复用到的；其余在各自的参考文件里。

| 枚举 | 值 |
|---|---|
| 合并形状 `MergeShapes` | 1 联合、2 组合、3 相交、4 剪除、5 拆分 |
| 对齐 `Align(cmd, 相对页面)` | 0 左、1 水平居中、2 右、3 顶、4 垂直居中、5 底 |
| 分布 `Distribute(cmd, 相对页面)` | 0 水平、1 垂直 |
| 叠放 `ZOrder` | 0 置顶、1 置底、2 上移一层、3 下移一层 |
| 动画触发 `TriggerType` | 1 单击、2 与上一动画同时、3 上一动画之后、4 单击某形状、5 媒体书签 |
| 动画行为 `Behaviors.Add` | 1 路径、2 颜色、3 缩放、4 旋转、5 属性、6 命令、7 滤镜、8 设置 |
| 动画后 `AfterEffect` | 1 变暗、2 播放后隐藏、3 下次单击后隐藏 |
| 动作 `ActionSettings(1 单击 / 2 悬停).Action` | 1 下一页、5 上次查看、6 结束放映、7 超链接、10 自定义放映、12 播放 |
| 文字方向 `TextFrame2.Orientation` | 1 横排、4 东亚竖排、5 堆叠 |
| 自动调整 `TextFrame2.AutoSize` | 0 不调整、1 形状适应文字、2 文字适应形状 |
| 段落对齐 `ParagraphFormat.Alignment` | 1 左、2 居中、3 右、4 两端、5 分散 |
| 形状导出 `Shape.Export(路径, n)` | 0 GIF、1 JPG、2 PNG、3 BMP、4 WMF、5 EMF、6 SVG |
| 另存副本 `SaveCopyAs(路径, n)` | 26 .potx、31 .thmx、32 PDF、36 图片版、37 WMV、39 MP4、40 GIF |
| 主题色 `ObjectThemeColor` | 5–10 强调 1–6、11 超链接、12 已访问、13 文字 1、14 背景 1、15 文字 2、16 背景 2 |
| 占位符类型 | 1 标题、2 正文、3 居中标题、4 副标题、7 对象、10 媒体、18 图片 |
| 放映类型 `SlideShowSettings.ShowType` | 1 演讲者、2 窗口、3 展台 |

## 常见报错

| 报错 | 多半是 |
|---|---|
| 某个对象为 null | 路径里的名字不存在（形状名大小写、空格），或者索引超出 |
| 不允许进入指定汇编中的索引 | 集合只认名字不认序号（如 `EffectParameters`），或名字拼错（参数名里可能有空格：`"Grain Size"`） |
| expected 1D array of Integers, or Longs | 数组里混了非整数；SlideID 之类的列表只写整数 |
| 参数个数或类型不对 | 枚举传了名字；三态布尔传了 true；漏了必填参数（用 `null` 占可选位） |
| 438 不支持该属性或方法 | 版本没有这个成员（如 `Locked` 只在 Microsoft 365 Windows 上有）、对象类型不对（对图片设了只对自选图形有效的属性） |
| 值超出范围 | 读一下当前值和 UI 上的范围；有的属性单位和 UI 不同 |
| 设成功了但看不出变化 | 被别的属性覆盖（比如主题色覆盖了 RGB，或 `Visible` 是 0），或要先打开开关（`Shadow.Visible`、`ThreeD.Visible`）；渲染看 |
