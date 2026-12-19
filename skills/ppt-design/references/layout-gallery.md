# 页型库：18 种有层次的页面骨架

`layout.md` 讲版心和分栏，这一篇给**整页骨架**：每种都写好了底层、中层、上层，坐标按 960 × 540 磅，颜色全用主题色名，换主题就换了气质。先在视觉系统卡（`visual-system.md`）里选出本稿要用的 6–10 种，再照着搭。

骨架是起点：坐标、颜色、母题都可以按系统卡改，但改的时候保持"三层"和"一个焦点"。

约定：

- 主题按 `styles.md` 分工：`light1` 底、`dark1` 字、`light2` 浅色面、`dark2` 次要字、`accent1` 主色。色场页上的字用 `light1`。
- 名字以 `Decor ` 开头的是背景层，放在 elements 最前面；需要跨页平滑移动的用 `!!Decor `。
- `elevation` 是卡片海拔（1 贴地、2 卡片、3 悬浮、4 弹层），会生成柔和的投影；写 `"shadow": true` 等于 2 档；5 是右下错开的硬投影，给贴纸、海报风卡片。深色底上柔和投影看不出来，改用比底亮一档的实心面板。
- 形状默认没有轮廓。这里所有的卡片、节点、标签都靠填充和海拔分层，不描边（`visual-system.md` 第 0 节）。
- 标题字体写 `"fontName": "+mj-lt|+mj-ea"`，跟着主题走。

## 先排节奏，再搭页

写一张页型序列表，检查节奏再开始搭：

```
页 | 页型 | 底层 | 焦点
1  | 色场封面 | 满版主色 | 标题大字
2  | 大数字压色带 | 浅底 + 色带 | 6×
3  | 面板图示 | 网格纹理 + 白面板 | 旧架构图
4  | 面板图示 | 同上 | 新架构图（和上一页平滑切换）
5  | 章节页 | 满版深色 | 超大编号 02
6  | 横穿流程 | 浅底 + 主色带 | 三个阶段
7  | 前后对比 | 左灰右主色分屏 | 4.2 秒 → 180 毫秒
8  | 色带跨层卡片 | 浅底 + 色带 | 两个坑
9  | 引言 / 结论 | 满版主色 | 一句话
10 | 结尾 | 满版深色 | —
```

- 同一页型最多连用两页（成组比较的案例除外，那时保持一样是对的）。
- 每页都有底层；满版色场、满版图这类"重"的页至少占三分之一。
- 每页写出它的主角（上表"焦点"一栏），主角要占到约三分之一的画面。
- 每 3–4 页有一个"重拍"：色场页、章节页、大数字、满版图。
- 标题不必每页都在顶上：分屏页标题在色场里，章节页没有常规标题，大数字页标题是一行小字。

## 1. 色场封面

满版主色或深色，标题超大，母题形状出血。

```json
{"tool": "build_slide", "layout": "空白", "background": "accent1", "elements": [
  {"type": "shape", "name": "Decor motif", "shapeType": "ellipse", "left": 560, "top": -120, "width": 560, "height": 560, "fillColor": "light1", "transparency": 0.88, "lineColor": "none"},
  {"type": "shape", "name": "Decor motif2", "shapeType": "ellipse", "left": 700, "top": 260, "width": 380, "height": 380, "fillColor": "dark1", "transparency": 0.8, "lineColor": "none"},
  {"type": "text", "left": 60, "top": 60, "width": 400, "height": 24, "text": "后端团队技术分享 · 2026.12", "fontSize": 14, "color": "light1", "margins": "0"},
  {"type": "text", "left": 60, "top": 170, "width": 620, "height": 200, "text": "订单服务\n从轮询到 Kafka", "fontSize": 64, "bold": true, "color": "light1", "fontName": "+mj-lt|+mj-ea", "lineSpacing": 1.05, "margins": "0"},
  {"type": "shape", "left": 60, "top": 400, "width": 80, "height": 8, "fillColor": "light1", "lineColor": "none"},
  {"type": "text", "left": 60, "top": 424, "width": 520, "height": 30, "text": "为什么改、怎么迁、踩了哪些坑", "fontSize": 20, "color": "light1", "margins": "0"}]}
```

变体：圆换成斜切色面（`parallelogram` 出血）、角框、超大字符；深色稿把 `accent1` 换成 `light1`（深色主题里它就是深色）。

## 2. 章节页：超大编号

```json
{"tool": "build_slide", "layout": "空白", "background": "dark1", "elements": [
  {"type": "text", "name": "Decor bignum", "left": 440, "top": 40, "width": 560, "height": 460, "text": "02", "fontSize": 340, "bold": true, "color": "dark2", "align": "right", "margins": "0"},
  {"type": "shape", "left": 60, "top": 236, "width": 60, "height": 6, "fillColor": "accent1", "lineColor": "none"},
  {"type": "text", "left": 60, "top": 256, "width": 480, "height": 120, "text": "新架构怎么工作", "fontSize": 44, "bold": true, "color": "light1", "fontName": "+mj-lt|+mj-ea", "margins": "0"},
  {"type": "text", "left": 60, "top": 330, "width": 420, "height": 60, "text": "事件驱动：订单一变化就发消息，下游各自订阅", "fontSize": 18, "color": "light2", "margins": "0"}]}
```

文字颜色不带透明度，背景大字靠选色压低存在感：深底上用 `dark2`（中灰），浅底上用 `light2`。章节编号也可以出血到页外一半。

## 3. 分屏结论

左 38% 主色色场放结论或大数字，右边浅底放证据。汇报、复盘最常用的"有面积感"的页。

```json
{"tool": "build_slide", "layout": "空白", "elements": [
  {"type": "shape", "name": "Decor field", "shapeType": "rectangle", "left": 0, "top": 0, "width": 364, "height": 540, "fillColor": "accent1", "lineColor": "none"},
  {"type": "text", "left": 48, "top": 56, "width": 280, "height": 24, "text": "Q3 总销售额", "fontSize": 16, "color": "light1", "margins": "0"},
  {"type": "text", "left": 48, "top": 90, "width": 300, "height": 130, "text": "[4,860]{size=88} [万]{size=28}", "bold": true, "color": "light1", "margins": "0"},
  {"type": "text", "left": 48, "top": 250, "width": 280, "height": 200, "text": "同比 +12%\n目标完成 97%，差 150 万", "fontSize": 20, "color": "light1", "lineSpacing": 1.4, "margins": "0"},
  {"type": "text", "left": 412, "top": 56, "width": 500, "height": 60, "text": "逐月走高，9 月比 7 月多 23%", "fontSize": 28, "bold": true, "color": "dark1", "fontName": "+mj-lt|+mj-ea", "margins": "0"},
  {"type": "chart", "left": 404, "top": 140, "width": 516, "height": 340, "chartType": "column", "categories": ["7 月", "8 月", "9 月"],
   "series": [{"name": "销售额", "values": [1480, 1560, 1820], "color": "light2", "pointColors": [null, null, "accent1"]}],
   "legend": "none", "dataLabels": true, "gridlines": false, "valueAxis": false, "gapWidth": 50, "chartTitle": "", "fontSize": 16}]}
```

## 4. 大数字压色带

一条横穿的色带，大数字压在色带的边上（一半在带里、一半在带外），产生前后关系。

```json
{"tool": "build_slide", "layout": "空白", "elements": [
  {"type": "shape", "name": "Decor band", "shapeType": "rectangle", "left": 0, "top": 250, "width": 960, "height": 190, "fillColor": "light2", "lineColor": "none"},
  {"type": "text", "left": 60, "top": 56, "width": 840, "height": 40, "text": "高峰时，轮询 QPS 是业务 QPS 的", "fontSize": 28, "bold": true, "color": "dark1", "fontName": "+mj-lt|+mj-ea", "margins": "0"},
  {"type": "text", "left": 52, "top": 120, "width": 420, "height": 260, "text": "6×", "fontSize": 220, "bold": true, "color": "accent1", "margins": "0"},
  {"type": "text", "left": 520, "top": 290, "width": 380, "height": 120, "text": "每个下游都定时扫订单表\n没有新订单时也在查\n数据库 CPU 被压到 78%", "fontSize": 20, "color": "dark1", "lineSpacing": 1.45, "margins": "0"}]}
```

## 5. 色带跨层卡片

浅底上一条主色或浅色带，2–4 张白卡片跨在带的下沿，带 `elevation`。比"白底上一排灰框"多出两层。

```json
{"tool": "build_slide", "layout": "空白", "elements": [
  {"type": "shape", "name": "Decor band", "shapeType": "rectangle", "left": 0, "top": 0, "width": 960, "height": 250, "fillColor": "dark1", "lineColor": "none"},
  {"type": "text", "left": 60, "top": 52, "width": 840, "height": 50, "text": "踩过的两个坑", "fontSize": 32, "bold": true, "color": "light1", "fontName": "+mj-lt|+mj-ea", "margins": "0"},
  {"type": "text", "left": 60, "top": 104, "width": 840, "height": 30, "text": "都出在\"消息不是恰好一次、也不保证顺序\"", "fontSize": 18, "color": "light2", "margins": "0"},
  {"type": "shape", "name": "Card1", "shapeType": "roundedRectangle", "adjustments": [0.05], "left": 60, "top": 170, "width": 408, "height": 300, "fillColor": "light1", "lineColor": "none", "elevation": 3},
  {"type": "text", "left": 92, "top": 196, "width": 60, "height": 50, "text": "01", "fontSize": 36, "bold": true, "color": "accent1", "margins": "0"},
  {"type": "text", "left": 92, "top": 256, "width": 344, "height": 190, "text": "**同一条消息被消费多次**\n生产端重试、消费端 rebalance 都会重发\n→ 消费端按事件 ID 幂等", "fontSize": 18, "color": "dark1", "lineSpacing": 1.4, "margins": "0"},
  {"type": "shape", "name": "Card2", "shapeType": "roundedRectangle", "adjustments": [0.05], "left": 492, "top": 170, "width": 408, "height": 300, "fillColor": "light1", "lineColor": "none", "elevation": 3},
  {"type": "text", "left": 524, "top": 196, "width": 60, "height": 50, "text": "02", "fontSize": 36, "bold": true, "color": "accent1", "margins": "0"},
  {"type": "text", "left": 524, "top": 256, "width": 344, "height": 190, "text": "**同一订单的消息乱序**\n不同分区并行消费\n→ 按订单号分区 + 状态版本号", "fontSize": 18, "color": "dark1", "lineSpacing": 1.4, "margins": "0"}]}
```

## 6. 面板图示（架构、流程、关系图）

底层纹理或渐变，中层一块大白面板（`elevation` 2），图画在面板里。节点全是实心块：普通节点浅色、核心节点主色或深色，不描边。连线 4pt 主色，只画有方向的数据流；三个并列的下游挨着叠放，共用一根箭头。

```json
{"tool": "build_slide", "layout": "仅标题", "title": "现在：订单一变化就发事件，下游订阅", "background": "pattern:SmallGrid,light2,light1", "elements": [
  {"type": "shape", "name": "Decor panel", "shapeType": "roundedRectangle", "adjustments": [0.03], "left": 60, "top": 130, "width": 840, "height": 360, "fillColor": "light1", "lineColor": "none", "elevation": 2},
  {"type": "shape", "name": "Svc", "shapeType": "roundedRectangle", "adjustments": [0.12], "left": 100, "top": 270, "width": 150, "height": 70, "fillColor": "light2", "text": "订单服务", "fontSize": 18, "color": "dark1"},
  {"type": "arrow", "left": 250, "top": 305, "width": 110, "height": 0, "lineColor": "accent1", "lineWidth": 4},
  {"type": "arrow", "left": 560, "top": 305, "width": 120, "height": 0, "lineColor": "accent1", "lineWidth": 4},
  {"type": "shape", "name": "Topic", "shapeType": "roundedRectangle", "adjustments": [0.12], "left": 360, "top": 255, "width": 200, "height": 100, "fillColor": "dark1", "lineColor": "none", "text": "Kafka\n订单事件", "fontSize": 18, "color": "light1"},
  {"type": "shape", "shapeType": "roundedRectangle", "adjustments": [0.5], "left": 680, "top": 170, "width": 180, "height": 50, "fillColor": "light2", "lineColor": "none", "text": "下游 A", "fontSize": 16, "color": "dark1"},
  {"type": "shape", "shapeType": "roundedRectangle", "adjustments": [0.5], "left": 680, "top": 280, "width": 180, "height": 50, "fillColor": "light2", "lineColor": "none", "text": "下游 B", "fontSize": 16, "color": "dark1"},
  {"type": "shape", "shapeType": "roundedRectangle", "adjustments": [0.5], "left": 680, "top": 390, "width": 180, "height": 50, "fillColor": "light2", "lineColor": "none", "text": "下游 C", "fontSize": 16, "color": "dark1"}]}
```

面板里只放图，说明放面板外或面板底部一行。图里超过三根线时，先想能不能用相邻、分组的色块或第 15 节的箭头块代替。

## 7. 满版图 + 渐变遮罩

```json
{"tool": "build_slide", "layout": "空白", "elements": [
  {"type": "image", "name": "Decor photo", "path": "C:/assets/stage.jpg", "left": 0, "top": 0, "width": 960, "height": 540},
  {"type": "shape", "name": "Decor scrim", "shapeType": "rectangle", "left": 0, "top": 0, "width": 960, "height": 540, "fillColor": "dark1@0.1,dark1@0.85,90", "lineColor": "none"},
  {"type": "text", "left": 60, "top": 360, "width": 700, "height": 70, "text": "一杯水，12 小时还是 55°C", "fontSize": 44, "bold": true, "color": "light1", "fontName": "+mj-lt|+mj-ea", "margins": "0"},
  {"type": "text", "left": 60, "top": 440, "width": 600, "height": 30, "text": "钛合金内胆 · 真空双层", "fontSize": 18, "color": "light2", "margins": "0"}]}
```

遮罩方向跟着文字走：文字在下就从上往下加深（角度 90）。浅色稿的遮罩用 `light1`。

## 8. 斜切图文

图片（或色块）裁成平行四边形出血到左边，右侧文字。母题是斜切的稿子，用它代替普通的"左图右文"。

```json
{"tool": "build_slide", "layout": "空白", "elements": [
  {"type": "shape", "name": "Decor cut", "shapeType": "parallelogram", "adjustments": [0.22], "left": -120, "top": 0, "width": 600, "height": 540, "fillColor": "C:/assets/factory.jpg", "lineColor": "none"},
  {"type": "shape", "name": "Decor cut2", "shapeType": "parallelogram", "adjustments": [0.22], "left": 400, "top": 0, "width": 90, "height": 540, "fillColor": "accent1", "lineColor": "none"},
  {"type": "text", "left": 540, "top": 120, "width": 360, "height": 110, "text": "迁移：先双写兜底，\n再灰度 3 周", "fontSize": 32, "bold": true, "color": "dark1", "fontName": "+mj-lt|+mj-ea", "margins": "0"},
  {"type": "text", "left": 540, "top": 260, "width": 360, "height": 200, "text": "第 1 周：新旧链路同时写\n第 2–3 周：下游逐个切到 Kafka\n第 4 周：下线轮询", "fontSize": 18, "color": "dark1", "lineSpacing": 1.6, "margins": "0"}]}
```

没有图片时，平行四边形填主色或渐变，里面放一个大数字或图标形状。

## 9. 前后对比分屏

左边"之前"用中性灰，右边"之后"用主色，中间可以有一个箭头或斜切的分界。

```json
{"tool": "build_slide", "layout": "空白", "elements": [
  {"type": "shape", "name": "Decor before", "shapeType": "rectangle", "left": 0, "top": 0, "width": 480, "height": 540, "fillColor": "light2", "lineColor": "none"},
  {"type": "shape", "name": "Decor after", "shapeType": "rectangle", "left": 480, "top": 0, "width": 480, "height": 540, "fillColor": "accent1", "lineColor": "none"},
  {"type": "text", "left": 60, "top": 60, "width": 380, "height": 30, "text": "改造前", "fontSize": 18, "color": "dark2", "margins": "0"},
  {"type": "text", "left": 60, "top": 150, "width": 380, "height": 140, "text": "[4.2]{size=110} [秒]{size=30}", "bold": true, "color": "dark2", "margins": "0"},
  {"type": "text", "left": 60, "top": 300, "width": 380, "height": 30, "text": "P99 延迟", "fontSize": 20, "color": "dark2", "margins": "0"},
  {"type": "text", "left": 540, "top": 60, "width": 380, "height": 30, "text": "改造后", "fontSize": 18, "color": "light1", "margins": "0"},
  {"type": "text", "left": 540, "top": 150, "width": 380, "height": 140, "text": "[180]{size=110} [毫秒]{size=30}", "bold": true, "color": "light1", "margins": "0"},
  {"type": "text", "left": 540, "top": 300, "width": 380, "height": 30, "text": "P99 延迟，约为原来的 1/23", "fontSize": 20, "color": "light1", "margins": "0"},
  {"type": "shape", "shapeType": "ellipse", "left": 444, "top": 234, "width": 72, "height": 72, "fillColor": "light1", "lineColor": "none", "elevation": 2, "text": "→", "fontSize": 28, "color": "accent1"}]}
```

## 10. Bento 总览

大小不等的卡片拼成规整矩形，主角格最大。每格只放一种信息。

```json
{"tool": "build_slide", "layout": "空白", "background": "light2", "elements": [
  {"type": "text", "left": 48, "top": 36, "width": 860, "height": 44, "text": "Q3 一页看完", "fontSize": 28, "bold": true, "color": "dark1", "fontName": "+mj-lt|+mj-ea", "margins": "0"},
  {"type": "shape", "shapeType": "roundedRectangle", "adjustments": [0.045], "left": 48, "top": 100, "width": 420, "height": 400, "fillColor": "accent1", "lineColor": "none", "elevation": 2},
  {"type": "text", "left": 76, "top": 124, "width": 360, "height": 30, "text": "总销售额", "fontSize": 16, "color": "light1", "margins": "0"},
  {"type": "text", "left": 76, "top": 330, "width": 380, "height": 140, "text": "[4,860]{size=96} [万]{size=28}", "bold": true, "color": "light1", "margins": "0"},
  {"type": "shape", "shapeType": "roundedRectangle", "adjustments": [0.1], "left": 488, "top": 100, "width": 202, "height": 190, "fillColor": "light1", "lineColor": "none", "elevation": 1},
  {"type": "text", "left": 512, "top": 120, "width": 160, "height": 150, "text": "同比\n[+12%]{size=44 color=accent1}", "fontSize": 16, "color": "dark2", "margins": "0"},
  {"type": "shape", "shapeType": "roundedRectangle", "adjustments": [0.1], "left": 710, "top": 100, "width": 202, "height": 190, "fillColor": "light1", "lineColor": "none", "elevation": 1},
  {"type": "text", "left": 734, "top": 120, "width": 160, "height": 150, "text": "目标完成\n[97%]{size=44}", "fontSize": 16, "color": "dark2", "margins": "0"},
  {"type": "shape", "shapeType": "roundedRectangle", "adjustments": [0.1], "left": 488, "top": 310, "width": 424, "height": 190, "fillColor": "light1", "lineColor": "none", "elevation": 1},
  {"type": "chart", "left": 500, "top": 320, "width": 400, "height": 170, "chartType": "bar", "categories": ["西部", "华北", "华南", "华东"],
   "series": [{"name": "销售额", "values": [580, 1050, 1310, 1920], "color": "light2", "pointColors": [null, "accent1", null, null]}],
   "legend": "none", "dataLabels": true, "gridlines": false, "valueAxis": false, "gapWidth": 40, "chartTitle": "", "fontSize": 13}]}
```

圆角按"同一半径"分别算 `adjustments`（大格 18/400 ≈ 0.045，小格 18/190 ≈ 0.095）。

## 11. 横穿流程 / 时间线

一条主色带横穿全宽，实心节点压在带上（已完成的用主色、未到的用白色加海拔），说明在带的上下交替。

```json
{"tool": "build_slide", "layout": "仅标题", "title": "迁移分三步，3 周灰度", "elements": [
  {"type": "shape", "name": "Decor rail", "shapeType": "rectangle", "left": 0, "top": 282, "width": 960, "height": 16, "fillColor": "accent1", "lineColor": "none"},
  {"type": "shape", "shapeType": "ellipse", "left": 126, "top": 254, "width": 72, "height": 72, "fillColor": "accent1", "elevation": 2, "text": "1", "fontSize": 26, "bold": true, "color": "light1"},
  {"type": "shape", "shapeType": "ellipse", "left": 444, "top": 254, "width": 72, "height": 72, "fillColor": "accent1", "elevation": 2, "text": "2", "fontSize": 26, "bold": true, "color": "light1"},
  {"type": "shape", "shapeType": "ellipse", "left": 762, "top": 254, "width": 72, "height": 72, "fillColor": "light1", "elevation": 3, "text": "3", "fontSize": 26, "bold": true, "color": "accent1"},
  {"type": "text", "left": 60, "top": 150, "width": 204, "height": 90, "text": "**双写**\n新旧链路同时写", "fontSize": 18, "color": "dark1", "align": "center", "lineSpacing": 1.35},
  {"type": "text", "left": 378, "top": 340, "width": 204, "height": 90, "text": "**灰度 3 周**\n下游逐个切到 Kafka", "fontSize": 18, "color": "dark1", "align": "center", "lineSpacing": 1.35},
  {"type": "text", "left": 696, "top": 150, "width": 204, "height": 90, "text": "**下线轮询**\n只剩事件驱动", "fontSize": 18, "color": "dark1", "align": "center", "lineSpacing": 1.35}]}
```

## 12. 引言 / 一句话结论

```json
{"tool": "build_slide", "layout": "空白", "background": "accent1", "elements": [
  {"type": "text", "name": "Decor quote", "left": 40, "top": -40, "width": 300, "height": 300, "text": "“", "fontSize": 300, "bold": true, "color": "light1", "margins": "0"},
  {"type": "text", "left": 120, "top": 170, "width": 720, "height": 200, "text": "有变化才推送，\n不要定时去问。", "fontSize": 54, "bold": true, "color": "light1", "fontName": "+mj-lt|+mj-ea", "lineSpacing": 1.15, "margins": "0"},
  {"type": "text", "left": 120, "top": 400, "width": 600, "height": 30, "text": "这次改造最重要的一条经验", "fontSize": 18, "color": "light1", "margins": "0"}]}
```

## 13. 图表 + 注释带

图表放在浮起的面板里，旁边一条窄的主色注释带写结论。比"顶题 + 图表"多出面板和注释两层。

```json
{"tool": "build_slide", "layout": "空白", "background": "light2", "elements": [
  {"type": "text", "left": 60, "top": 40, "width": 840, "height": 44, "text": "华北 +3%，四个区域里最慢", "fontSize": 30, "bold": true, "color": "dark1", "fontName": "+mj-lt|+mj-ea", "margins": "0"},
  {"type": "shape", "name": "Decor panel", "shapeType": "roundedRectangle", "adjustments": [0.04], "left": 60, "top": 110, "width": 600, "height": 380, "fillColor": "light1", "lineColor": "none", "elevation": 2},
  {"type": "chart", "left": 80, "top": 130, "width": 560, "height": 340, "chartType": "bar", "categories": ["华北", "华南", "华东", "西部"],
   "series": [{"name": "同比", "values": [3, 9, 18, 21], "color": "light2", "pointColors": ["accent1", null, null, null]}],
   "legend": "none", "dataLabels": true, "labelFormat": "+0\"%\"", "gridlines": false, "valueAxis": false, "gapWidth": 50, "chartTitle": "", "fontSize": 16},
  {"type": "shape", "name": "Decor note", "shapeType": "rectangle", "left": 690, "top": 110, "width": 6, "height": 380, "fillColor": "accent1", "lineColor": "none"},
  {"type": "text", "left": 716, "top": 110, "width": 184, "height": 380, "text": "**原因**\n两个大客户续约推迟\n\n**Q4 重点**\n把这两单签回来", "fontSize": 18, "color": "dark1", "lineSpacing": 1.4, "margins": "0"}]}
```

## 14. 结尾

和封面呼应：同一个母题、同一个底层，换成收束的一句话或联系方式。不需要"谢谢观看"时，用最后一个结论做结尾。

## 15. 箭头块流程

顺序关系用一排实心的 `chevron` 块，不用"框 + 细箭头 + 框"。块本身就是箭头，颜色由浅到深表示推进，最后一块是主色。

```json
{"tool": "build_slide", "layout": "仅标题", "title": "迁移分四步，每一步都能回退", "background": "light2", "elements": [
  {"type": "shape", "shapeType": "chevron", "adjustments": [0.28], "left": 40, "top": 170, "width": 250, "height": 130, "fillColor": "#FFFFFF", "elevation": 1, "text": "**双写**\n第 1 周", "fontSize": 18, "color": "dark1"},
  {"type": "shape", "shapeType": "chevron", "adjustments": [0.28], "left": 260, "top": 170, "width": 250, "height": 130, "fillColor": "accent3", "text": "**影子读**\n第 2 周", "fontSize": 18, "color": "light1"},
  {"type": "shape", "shapeType": "chevron", "adjustments": [0.28], "left": 480, "top": 170, "width": 250, "height": 130, "fillColor": "accent2", "text": "**灰度切流**\n第 3–4 周", "fontSize": 18, "color": "light1"},
  {"type": "shape", "shapeType": "chevron", "adjustments": [0.28], "left": 700, "top": 170, "width": 230, "height": 130, "fillColor": "accent1", "elevation": 2, "text": "**下线轮询**\n第 5 周", "fontSize": 18, "bold": true, "color": "light1"},
  {"type": "text", "left": 60, "top": 340, "width": 840, "height": 120, "text": "每一步都留着旧链路：对账不一致超过万分之一，就切回上一步。", "fontSize": 20, "color": "dark1", "lineSpacing": 1.4, "margins": "0"}]}
```

第一块是 `pentagonArrow`（平头）也可以。块之间的重叠量 = 块宽 × 0.12 左右，让尖角嵌进下一块的凹口。

## 16. 照片拼贴

一到三张照片，色纸垫底、拍立得白边、微歪，旁边是一句话。团队、活动、案例、用户故事用它代替"图标 + 三行字"。

```json
{"tool": "build_slide", "layout": "空白", "background": "pattern:5Percent,light2,light1", "elements": [
  {"type": "shape", "name": "Decor paper", "shapeType": "rectangle", "left": 96, "top": 84, "width": 380, "height": 330, "fillColor": "accent1", "rotation": -3},
  {"type": "image", "name": "Photo A", "path": "C:/assets/onsite-1.jpg", "left": 80, "top": 70, "width": 380, "height": 330, "elevation": 2},
  {"type": "image", "name": "Photo B", "path": "C:/assets/onsite-2.jpg", "left": 400, "top": 300, "width": 220, "height": 180, "lineColor": "#FFFFFF", "lineWidth": 10, "elevation": 3, "rotation": 4},
  {"type": "text", "left": 650, "top": 120, "width": 260, "height": 200, "text": "**凌晨两点的机房**\n切流那晚，6 个人守到天亮，一单没丢。", "fontSize": 22, "color": "dark1", "lineSpacing": 1.4, "margins": "0"}]}
```

照片要真实（用户给的、现场拍的）；没有照片时不要用这一页，换成第 3 或第 4 节。

## 17. 柔光 + 主角物件（暗场）

深色底，主角是一件物件（产品照片、透明底的生成图、大图形），背后一团同色柔光，文字在另一侧。发布会、作品、硬件、品牌。

```json
{"tool": "build_slide", "layout": "空白", "elements": [
  {"type": "shape", "name": "Decor glow", "shapeType": "ellipse", "left": 470, "top": 30, "width": 480, "height": 480, "fillColor": "accent1", "transparency": 0.8, "softEdge": 80},
  {"type": "image", "name": "Hero", "path": "C:/assets/product-cutout.png", "left": 560, "top": 50, "width": 300, "height": 440},
  {"type": "text", "left": 60, "top": 170, "width": 440, "height": 120, "text": "杯盖就是\n一块触控屏", "fontSize": 48, "bold": true, "color": "dark1", "fontName": "+mj-lt|+mj-ea", "lineSpacing": 1.1, "margins": "0"},
  {"type": "text", "left": 60, "top": 320, "width": 400, "height": 60, "text": "抬手就看到水温，再也不用拧开试。", "fontSize": 20, "color": "dark2", "margins": "0"}]}
```

没有物件图时，主角可以是一个巨大的数字或一枚实心大圆环（`donut`），光照样打在它背后。

## 18. 巨字主角

一页只有一个字、一个数或一个词，大到出血，说明是一行小字。用在转折、口号、章节、"一句话总结"。

```json
{"tool": "build_slide", "layout": "空白", "background": "accent1", "elements": [
  {"type": "text", "name": "Decor giant", "left": -30, "top": 20, "width": 1020, "height": 420, "text": "6×", "fontSize": 360, "bold": true, "color": "light1", "margins": "0"},
  {"type": "text", "left": 60, "top": 440, "width": 840, "height": 60, "text": "高峰期，轮询打到数据库的请求是真实业务的 6 倍", "fontSize": 24, "bold": true, "color": "light1", "margins": "0"}]}
```

巨字用标题字体的最粗字重；数字比文字更适合出血。全篇用一两次，太多就不再是"重拍"。

## 组合时的检查

- 一份稿里页型多了以后，靠**同一套系统**把它们连起来：同一个母题、同一张字号表、同一组主题色、同一种卡片参数。页型变、系统不变。
- 同一种页型重复出现时，位置和尺寸完全一样（便于比较、也能做平滑切换）。
- 相邻两页底层都是满版色场时，至少换一下明暗（主色 → 深色），否则看起来像没翻页。
