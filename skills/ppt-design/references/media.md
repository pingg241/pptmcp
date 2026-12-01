# 视频和音频

视频适合展示过程、产品在动、真实场景和情绪；不适合承载要读的信息（会抢注意力，导出 PDF 只剩一帧）。先问：这页如果没有视频，听众会少看到什么？说不出来就用图片。

## 插入和格式

- `add_media` 插入（默认嵌入），`autoPlay: true` 进页自动播放（加一个"与上一动画同时"的播放效果并移到序列最前），`loop: true` 循环。
- 素材统一转成 **MP4（H.264 视频 + AAC 音频）**，音频用 .m4a。1080p、30fps；循环背景 4–6 Mbps 够了。
- Windows 版从 2505 起移除了 DirectShow：WMV、AVI、MPG 等老格式插入时会被转换或无法播放；HEVC 在没装扩展的电脑上可能黑屏。拿不准就转 H.264。
- 嵌入还是链接见 `delivery.md`。在线视频（YouTube 等）依赖网络，不能剪裁、打书签、设海报帧，会场网络不可控时别用。
- 体检：`Shapes("V").MediaFormat` 的 `Length`（毫秒）、`SampleWidth`、`SampleHeight`、`VideoFrameRate`、`VideoCompressionType`、`IsEmbedded`。

插入后先给媒体起名（`update_shape` 的 `name`），后面的路径都靠名字。

## 播放设置

`MediaFormat` 上的属性都能直接 `set`（下表全部实测，Microsoft 365，2026-12）：

| 需要 | 成员 | 说明 |
|---|---|---|
| 剪裁 | `StartPoint`、`EndPoint` | 毫秒（6 秒的片子 `Length` = 6068，`EndPoint` 默认等于它）；起点必须早于终点 |
| 淡入淡出 | `FadeInDuration`、`FadeOutDuration` | 毫秒；循环接缝用 500–1000 |
| 静音 | `Muted` | -1；背景视频一律静音 |
| 音量 | `Volume` | 0–1，默认 0.8 |
| 海报帧 | `SetDisplayPicture(3500)`、`SetDisplayPictureFromFile("D:\\m\\poster.png")` | 没播放时、缩略图、PDF 里显示的那一帧 |
| 书签 | `MediaBookmarks.Add(12500, "point2")` | 名字唯一，最多 512 个 |
| 压缩 | `ResampleFromProfile(2)` | 见 `delivery.md` |

```json
{"tool": "com_invoke", "path": "Slides(2).Shapes(\"bgVideo\").MediaFormat.FadeInDuration", "action": "set", "value": 800}
{"tool": "com_invoke", "path": "Slides(2).Shapes(\"bgVideo\").MediaFormat.SetDisplayPicture(3500)"}
```

**不要碰 `AnimationSettings.PlaySettings`**（除了 `LoopUntilStopped`）：给它赋值会把整页动画改写成旧格式，强调、路径、退出效果全部丢失，`com_invoke` 也会拒绝。播放、暂停、停止、自动开始一律用动画效果做（下一节）。这意味着"播完倒回""不播放时隐藏""跨 N 页播放"这几项只能请用户在"播放"选项卡里勾。

**海报帧一定要设**：默认第一帧常是黑屏或人闭眼。要同时出 PDF 的稿子，把海报帧做成能独立说明内容的画面（静帧 + 标题 + "▶ 2:15"）。海报图比例要和视频框一致。

## 播放控制：用动画效果

播放、暂停、停止是三个动画效果：MediaPlay 83、MediaPause 84、MediaStop 85。

- **进页自动播放**：`add_media` 的 `autoPlay`；已有的视频用 `add_animation`，`effect: "MediaPlay"`、`trigger: "withPrevious"`、`moveTo: 1`。
- **插入后自带一个触发器**：PowerPoint 给视频加了"单击视频本身 = 播放 / 暂停"（`get_slide` 里是 `MediaPause`、`triggerShapeId` 是视频自己）。这是正常的，别当成多余动画删掉。
- **点按钮播放 / 暂停**（自制品牌播放器）：`add_animation` 的 `effect: "MediaPlay"` 或 `"MediaPause"`，`triggerShapeId` 设为按钮的 id（实测：两个效果进同一个按钮的交互序列，按第 1、2 次单击执行）。或者直接用对象模型，`"=路径"` 传形状：

```json
{"tool": "com_invoke", "path": "Slides(3).TimeLine.InteractiveSequences.Add().AddTriggerEffect(\"=Slides(3).Shapes(\\\"demo\\\")\", 83, 4, \"=Slides(3).Shapes(\\\"btnPlay\\\")\")"}
```

- **书签触发**：讲解视频说到某个要点时，旁边的要点自动淡入。先打书签，再给文字加触发类型 5（书签）的效果，第 5 个参数是书签名：

```json
{"tool": "com_invoke", "path": "Slides(3).Shapes(\"demo\").MediaFormat.MediaBookmarks.Add(12500, \"point2\")"}
{"tool": "com_invoke", "path": "Slides(3).TimeLine.InteractiveSequences.Add().AddTriggerEffect(\"=Slides(3).Shapes(\\\"Point 2\\\")\", 10, 5, \"=Slides(3).Shapes(\\\"demo\\\")\", \"point2\")"}
```

实测：触发类型读回是 5，`Timing.TriggerBookmark` 是书签名，保存的 XML 是 `evt="onMediaBookmark"`。`get_slide` 里这条动画是 `"trigger": "OnMediaBookmark", "bookmark": "point2"`，`preview_animation` 列在 `whenBookmark` 下；显示成单击视频就是没设对。放映时是否按时触发要在放映里看（`preview_animation` 不播放视频）。

- 触发器和书签在导出的视频里不生效；展台模式（`interaction.md`）下要隐藏原生控件时，请用户在"幻灯片放映 > 设置"里取消"显示媒体控件"。

## 全屏背景视频

PowerPoint 不能把视频设成幻灯片背景，只能放一个铺满页面、置于最底层的视频。

1. `add_media`，`left: 0, top: 0, width: 960, height: 540`，`autoPlay: true`、`loop: true`；比例不对时放大到盖满，再裁掉溢出部分（`PictureFormat.Crop*` 对视频可用，实测 320 宽的视频 `CropLeft = 60` 后左边右移 30、宽度变 290：裁剪量按视频原始尺寸计）。
2. 名字 `bgVideo`，`ZOrder(1)` 送到最底；`MediaFormat.Muted` -1；淡入淡出 800；设海报帧。
3. 上面盖一层遮罩保证文字对比度：全屏矩形黑色、透明度 0.4–0.6，或一端透明的线性渐变（`backgrounds.md` 的照片遮罩）。
4. 视频下面垫深色底（页面背景设深色）：淡入淡出是对黑场做的，下面露白会闪。

- 适合开场页、章节页、品牌片头、展台循环屏；数据页不要动态背景。
- 4K 背景在普通笔记本上会掉帧，压到 1080p。
- **换页视频会从头播**，哪怕下一页是同一段视频、哪怕用平滑切换。要"换页不断"：把要换的几组文字都放在同一页，用出现/消失按单击切换，视频一直在播。"跨幻灯片播放"会让视频盖在后续页面所有形状之上并忽略剪裁，只适合装饰角落，不适合全屏背景。
- 母版或版式里的视频每页都从头播。

## 让视频长成别的样子

视频框和图片一样能加线条、阴影、映像、柔化边缘、三维旋转（`effects.md`）：

- **三维旋转 + 映像**：放在桌面上的屏幕、产品视频的倒影。
- **柔化边缘 + 深色背景**：视频边缘溶进黑场。
- **放进设备样机**：样机 PNG 在上，视频在屏幕区域下面（`pictures.md` 的样机）。
- **圆形 / 圆角**：`AutoShapeType` 设 9 或 5（对视频实测可写入并读回，渲染出椭圆边）；失败就请用户在"视频格式 > 视频形状"里换。讲者头像、视频拼贴墙。
- **任意异形**（品牌轮廓、地图）：只有一条原生路线——版式里的媒体占位符（类型 10）换形状后编辑顶点，插进去的视频继承这个形状。占位符和编辑顶点都要在 UI 里做好（`masters.md`），agent 之后用这个版式加页。

**视频不能当填充**，形状和文字都不行，"合并形状"也不作用于视频。

### 文字里播放视频

反过来做：一块"挖掉了字"的遮罩板盖在视频上，视频从字缝里透出来。

1. 超粗字体写大字（200pt 以上，字越粗透出越多）。
2. 全屏矩形，填充设为幻灯片背景（`Fill.Background()`），遮罩板和页面背景自动一致、看不出接缝。
3. 先矩形后文字 `MergeShapes(4, "=遮罩矩形")`（剪除，`shapes.md`），得到挖字的遮罩板。文字变成形状不能再改，原文字复制一份放页外，并给遮罩板写替代文字。
4. 视频放底层，自动、循环、静音。

**视频大字开场**：第 2 页复制第 1 页，把遮罩板放大到 2000%、对准一个字母的空腔，平滑切换 1.5 秒，镜头"穿过"字进入全屏视频。遮罩板外沿要远超页面，放大后才不露边；视频会从头播，素材开头不要有明显动作。

### Cinemagraph（局部动态照片）

整张画面静止，只有一小块在动（流水、蒸汽、旗帜），比整段视频高级、不打扰。

1. 选固定机位、动作能自然循环、没人穿过动态区的素材。
2. 剪裁起点，让起点那帧就是静帧；用 `SetDisplayPicture` 或渲染截图得到同一帧的静态图，作为底图放在同位置。
3. 原视频只裁出动态区域，精确叠在底图上；循环，"与上一动画同时"。
4. 裁剪边缘落在静止物体上，或加 2–4pt 柔化边缘，否则能看到"框"。剪得太短（不到 1 秒）的循环会卡。
5. 不稳时先在外部渲染成长一点的循环再插回来，或转成 GIF。

配大字标题 + 极简版面 = 杂志封面感；导出 PDF 时退化成精心挑选的那帧静帧。

## 背景音乐和音效

- **背景音乐**：只适合没人讲话的场合（展台循环、照片墙、自动播放的作品集）。"在后台播放"要改 PlaySettings，会毁掉动画：先把整页动画做完，再请用户在 UI 里点"播放 > 在后台播放"。音量压低，淡入淡出 2 秒。音乐要有授权。
- **音效**：自带的鼓掌、打字机是典型的业余感来源。克制地用一个品牌化的"whoosh"配一次平滑切换，能增加发布会的仪式感：`Slides(n).SlideShowTransition.SoundEffect.ImportFromFile("D:\\s\\whoosh.wav")`（只接受 WAV）。不要每页都加。

## 代替视频的东西

很多"想要视频"的场景，原生对象更轻、更清晰、可编辑：

- **平滑切换动画**：线条生长、数字变化、图形变形、产品在几页间移动——全是矢量，不糊（`animation.md`）。
- **3D 模型**：产品转台首选（`pro-features.md`）。
- **GIF / APNG**：小图标动效、loading，插入后自动循环；256 色，照片别用。
- **透明背景视频**：Windows 版通常显示黑底（只有 Mac 能导出和正确显示带透明通道的视频）。Windows 上用 GIF、"同色底"视频（视频底色和页面底色完全一致）或用动画重建。

## 录屏、录制、Cameo、字幕

都只有 UI，告诉用户在哪（实测核对过：`Shapes` 没有插入缩放定位、Cameo 的方法，`MediaFormat` 没有字幕成员）：

- **屏幕录制**（插入 > 屏幕录制）：软件演示；先关掉录音。agent 可以插入外部录好的视频，剪头尾、设海报帧、套样机。
- **录制**（录制 > 从头开始）：按页录旁白、墨迹、激光笔和摄像头，再导出视频（`delivery.md`）。
- **Cameo**：实时摄像头画面放进形状，能加边框、参与平滑切换（章节页全屏 → 内容页缩到角落 = 主播式演讲）。每页只能一路，没有对象模型；agent 能做的是在版式里预留位置，请用户插入 Cameo 占位符。
- **字幕**（播放 > 插入字幕，.vtt / .srt）：无障碍要求（`delivery.md`）。

## 检查

- [ ] 每段视频都说得出它比图片多给了什么
- [ ] 格式是 H.264 MP4；体积压过
- [ ] 背景视频静音、循环、淡入淡出，有遮罩保证对比度
- [ ] 海报帧不是黑屏；PDF 版里这一帧能独立成立
- [ ] 没给 PlaySettings 赋值（动画还在）；需要 UI 设置的项已经告诉用户
- [ ] 放映实测：播放、触发、循环接缝；会场电脑上再测一次
