# 起手系统：10 套写好的视觉系统

写视觉系统卡（`visual-system.md` 第 1 节）时，可以从这里挑一套最接近的，按用户的素材、品牌和内容改，而不是从空白开始。每套都写清了**底层、主角、容器、图示、母题、人味手法**，并给一页"签名页"的 `build_slide`，先做这一页渲染确认，再延展到全篇。

这些系统共同遵守 `visual-system.md` 第 0 节的硬规则：填充不描边，每页一个主角，每页有底层，细线有预算。

| 系统 | 适合 | 色板（`styles.md`） | 一眼认出的东西 |
|---|---|---|---|
| 1. 杂志编辑 | 人文、科普、品牌故事、案例 | 纸本 / 年报 | 半页出血照片、粗宋大标题、引语 |
| 2. 发布会暗场 | 新品发布、主题演讲 | 暗场 | 黑底上打光的产品、巨大的价格 |
| 3. 色场海报 | 品牌、活动、招募、短发布 | 色场 / 明快 | 整页品牌色、巨字、硬投影贴纸 |
| 4. 清爽产品 | 产品介绍、运营、内部汇报 | 白底 / 明快 | 浅灰底上的白色浮卡、一块主色大卡 |
| 5. 咨询汇报 | 管理层汇报、方案、复盘 | 年报 / 学术 | 左侧结论色场、右侧证据、深色结论条 |
| 6. 技术深色 | 技术分享、架构、研发 | 下面的"夜间"色板 | 点阵深底、实心节点、粗亮连线、柔光 |
| 7. 课堂明快 | 课程、培训、科普讲座 | 明快 | 大圆角色块、现象照片、便签式提问 |
| 8. 新中式 | 文化、非遗、茶、节庆 | 宣纸 | 水墨图、竖排标题、朱红印章 |
| 9. 剪贴本 | 团队复盘、年会、活动回顾、招聘 | 牛皮纸 / 纸本 | 拍立得、胶带、色纸、贴纸 |
| 10. 数据 Bento | 季度数据、仪表盘式汇报 | 白底 / 年报 | 大小不等的拼格，主角格是主色 |

"夜间"色板（技术深色用）：

```json
{"dark1": "#E8EEF5", "light1": "#0E1420", "dark2": "#93A1B5", "light2": "#1C2636", "accent1": "#3DD6B5", "accent2": "#C9D3E0", "accent3": "#6B7A90", "accent4": "#3A4658", "accent5": "#F2A65A", "accent6": "#8FA0B8"}
```

---

## 1. 杂志编辑

| 项 | 写法 |
|---|---|
| 底层 | 纸纹 `pattern:5Percent,light2,light1`（母版）；章节页满版照片或满版 `dark1` |
| 主角 | 半页出血照片；没有照片时 160pt 以上的粗宋数字或一句引语 |
| 容器 | 基本不用卡片：用栏、留白和粗横线（6pt 高的主色矩形）分组 |
| 图示 | 编号段落 + 大号编号；数据用一根高亮的原生柱形图 |
| 母题 | 粗横线；超大字符 |
| 字 | 标题 书宋 / 粗宋，正文 等线；标题 36–44，大字 160+ |
| 人味 | 引语页、照片色纸垫底、图注像杂志一样小而具体 |

```json
{"tool": "build_slide", "layout": "空白", "elements": [
  {"type": "image", "name": "Decor photo", "path": "C:/assets/workshop.jpg", "left": 480, "top": 0, "width": 480, "height": 540},
  {"type": "shape", "name": "Decor rule", "shapeType": "rectangle", "left": 60, "top": 96, "width": 80, "height": 6, "fillColor": "accent1"},
  {"type": "text", "left": 60, "top": 124, "width": 380, "height": 180, "text": "一间 40 平米的工坊，\n做出了全国三成的竹编", "fontSize": 38, "color": "dark1", "fontName": "+mj-lt|+mj-ea", "lineSpacing": 1.2, "margins": "0"},
  {"type": "text", "left": 60, "top": 330, "width": 360, "height": 120, "text": "老师傅带 12 个徒弟，一年编 3 万件。订单排到了明年春天。", "fontSize": 18, "color": "dark2", "lineSpacing": 1.5, "margins": "0"},
  {"type": "text", "left": 60, "top": 486, "width": 380, "height": 24, "text": "图：浙江安吉，2025 年 4 月", "fontSize": 12, "color": "dark2", "margins": "0"}]}
```

## 2. 发布会暗场

| 项 | 写法 |
|---|---|
| 底层 | `light1` 近黑；主角背后一团柔光（椭圆，主角本身的颜色，透明 0.8，`softEdge` 60） |
| 主角 | 产品照片（棚拍、单色底、生成或用户给）占 40–60%；参数页是一个巨大的数字 |
| 容器 | 几乎不用；必要时用比底亮一档的实心面板（`light2`），不描边 |
| 图示 | 一页一个参数，大数字 + 一行说明 |
| 母题 | 光；圆环（`donut` 实心环，不是细线圆） |
| 字 | 黑体粗；大数字 120–200 |
| 人味 | 价格贴纸（硬投影、微歪）；一页真实的使用场景照片 |

```json
{"tool": "build_slide", "layout": "空白", "elements": [
  {"type": "shape", "name": "Decor glow", "shapeType": "ellipse", "left": 470, "top": 40, "width": 460, "height": 460, "fillColor": "accent1", "transparency": 0.8, "softEdge": 70},
  {"type": "image", "name": "Product", "path": "C:/assets/cup-front.png", "left": 560, "top": 60, "width": 280, "height": 420},
  {"type": "text", "left": 60, "top": 150, "width": 460, "height": 60, "text": "12 小时后，还是", "fontSize": 28, "color": "dark2", "margins": "0"},
  {"type": "text", "left": 56, "top": 200, "width": 460, "height": 190, "text": "[55]{size=180}[°C]{size=56}", "bold": true, "color": "dark1", "margins": "0"},
  {"type": "text", "left": 60, "top": 400, "width": 420, "height": 30, "text": "钛合金内胆 · 真空双层 · 280 克", "fontSize": 18, "color": "dark2", "margins": "0"}]}
```

## 3. 色场海报

| 项 | 写法 |
|---|---|
| 底层 | 整页 `light1`（色场色板里是钴蓝）；内容页可以换成白底 + 半屏色场 |
| 主角 | 巨字（100–240pt，可出血）；照片抠图压在字上 |
| 容器 | 白色或明黄实心卡片，`elevation: 5` 硬投影，微歪 2–4° |
| 图示 | 编号贴纸（圆形实心 + 硬投影）代替项目符号 |
| 母题 | 硬投影；大圆 |
| 字 | 黑体最粗；只用两三个字号，差距极大 |
| 人味 | 贴纸、歪卡片、一句口语化的大标题 |

```json
{"tool": "build_slide", "layout": "空白", "elements": [
  {"type": "text", "name": "Decor big", "left": -20, "top": 40, "width": 1000, "height": 300, "text": "300 人", "fontSize": 240, "bold": true, "color": "light2", "margins": "0"},
  {"type": "shape", "name": "Card", "shapeType": "rectangle", "left": 90, "top": 250, "width": 520, "height": 200, "fillColor": "#FFFFFF", "elevation": 5, "rotation": -2,
   "text": "**下个月 18 号**\n我们在上海发布一只会说话的杯子", "fontSize": 26, "color": "#1F3FD1", "align": "left", "margins": "28"},
  {"type": "shape", "name": "Sticker", "shapeType": "ellipse", "left": 640, "top": 300, "width": 160, "height": 160, "fillColor": "accent1", "elevation": 5, "rotation": 10,
   "text": "免费\n报名", "fontSize": 28, "bold": true, "color": "#1F3FD1"}]}
```

## 4. 清爽产品

| 项 | 写法 |
|---|---|
| 底层 | 整页 `light2` 极浅灰（或 `"background": "light1,light2,90"` 微渐变）；页角一团主色柔光 |
| 主角 | 一块主色实心大卡（放结论或核心数字），或一张产品截图放在白卡里 |
| 容器 | 白色圆角卡片，`elevation: 2`，**不描边**；卡片里顶部放一个主色实心圆底的编号 |
| 图示 | 实心色块节点 + 3pt 主色连线；步骤用 `chevron` |
| 母题 | 统一圆角 16pt；实心小圆 |
| 字 | 黑体；标题 32，卡片标题 20，正文 18 |
| 人味 | 真实界面截图；一句用户原话卡片 |

```json
{"tool": "build_slide", "layout": "空白", "background": "light2", "elements": [
  {"type": "shape", "name": "Decor glow", "shapeType": "ellipse", "left": 640, "top": -160, "width": 480, "height": 400, "fillColor": "accent1", "transparency": 0.85, "softEdge": 80},
  {"type": "text", "left": 60, "top": 44, "width": 760, "height": 50, "text": "三件事，让新用户第一周留下来", "fontSize": 32, "bold": true, "color": "dark1", "fontName": "+mj-lt|+mj-ea", "margins": "0"},
  {"type": "shape", "shapeType": "roundedRectangle", "adjustments": [0.06], "left": 60, "top": 130, "width": 360, "height": 360, "fillColor": "accent1", "elevation": 3,
   "text": "[+38%]{size=88}\n\n第 7 天留存\n改版前 21% → 改版后 29%", "fontSize": 20, "bold": true, "color": "light1", "align": "left", "verticalAnchor": "bottom", "margins": "28"},
  {"type": "shape", "shapeType": "roundedRectangle", "adjustments": [0.15], "left": 444, "top": 130, "width": 456, "height": 108, "fillColor": "#FFFFFF", "elevation": 2,
   "text": "**1  注册后直接进模板页**\n不再先填 6 项资料", "fontSize": 18, "color": "dark1", "align": "left", "margins": "24"},
  {"type": "shape", "shapeType": "roundedRectangle", "adjustments": [0.15], "left": 444, "top": 256, "width": 456, "height": 108, "fillColor": "#FFFFFF", "elevation": 2,
   "text": "**2  第一份文档 3 分钟做完**\n模板里预填了示例内容", "fontSize": 18, "color": "dark1", "align": "left", "margins": "24"},
  {"type": "shape", "shapeType": "roundedRectangle", "adjustments": [0.15], "left": 444, "top": 382, "width": 456, "height": 108, "fillColor": "#FFFFFF", "elevation": 2,
   "text": "**3  第二天收到一封有用的邮件**\n而不是“欢迎使用”", "fontSize": 18, "color": "dark1", "align": "left", "margins": "24"}]}
```

## 5. 咨询汇报

| 项 | 写法 |
|---|---|
| 底层 | 内容页白底 + 左侧 36–40% 主色（深）色场；章节页满版主色 |
| 主角 | 色场里的结论大字或核心数字；右侧一张高亮的原生图表 |
| 容器 | 深色结论条（`dark1` 实心，白字一句话）；不用卡片网格 |
| 图示 | 图表直接标注；对比用左右分屏的色块 |
| 母题 | 分屏；深色结论条 |
| 字 | 黑体；标题是一句完整结论 |
| 人味 | 只用"有口吻的标题"和"图表旁一句注释"（严肃场合） |

```json
{"tool": "build_slide", "layout": "空白", "elements": [
  {"type": "shape", "name": "Decor field", "shapeType": "rectangle", "left": 0, "top": 0, "width": 360, "height": 540, "fillColor": "accent1"},
  {"type": "text", "left": 48, "top": 64, "width": 280, "height": 30, "text": "华北", "fontSize": 18, "color": "light1", "margins": "0"},
  {"type": "text", "left": 44, "top": 100, "width": 300, "height": 140, "text": "[+3%]{size=110}", "bold": true, "color": "light1", "margins": "0"},
  {"type": "text", "left": 48, "top": 260, "width": 270, "height": 160, "text": "四个区域里最慢。\n两个大客户续约推迟到 Q4，占华北缺口的八成。", "fontSize": 18, "color": "light1", "lineSpacing": 1.5, "margins": "0"},
  {"type": "chart", "left": 400, "top": 60, "width": 500, "height": 330, "chartType": "bar", "categories": ["华北", "华南", "华东", "西部"],
   "series": [{"name": "同比", "values": [3, 9, 18, 21], "color": "accent3", "pointColors": ["accent1", null, null, null]}],
   "legend": "none", "dataLabels": true, "labelFormat": "+0\"%\"", "gridlines": false, "valueAxis": false, "gapWidth": 50, "chartTitle": "", "fontSize": 16},
  {"type": "shape", "shapeType": "rectangle", "left": 400, "top": 420, "width": 500, "height": 64, "fillColor": "dark1",
   "text": "Q4 把这两单签回来，华北就能回到 +12%", "fontSize": 20, "bold": true, "color": "light1", "align": "left", "margins": "20"}]}
```

## 6. 技术深色

| 项 | 写法 |
|---|---|
| 底层 | "夜间"色板；`"background": "pattern:DottedGrid,#1A2332,light1"` 点阵；主角背后一团主色柔光 |
| 主角 | 架构图本身（占 60% 以上），或者一个巨大的指标 |
| 容器 | 实心面板 `light2`（比底亮一档），不描边；关键节点用主色实心 |
| 图示 | 节点是实心圆角块，普通节点 `light2`、关键节点 `accent1`；连线 3–4pt，只连真正的数据流；同类节点挨着放，不用线连 |
| 母题 | 点阵；实心圆角节点；等宽字体的代码条 |
| 字 | 标题黑体粗，代码 Consolas / Cascadia Mono |
| 人味 | 一张真实监控曲线截图；"踩坑"页用便签式的主色贴纸写一句话 |

```json
{"tool": "build_slide", "layout": "空白", "background": "pattern:DottedGrid,#1A2332,light1", "elements": [
  {"type": "shape", "name": "Decor glow", "shapeType": "ellipse", "left": 330, "top": 140, "width": 300, "height": 300, "fillColor": "accent1", "transparency": 0.82, "softEdge": 60},
  {"type": "text", "left": 60, "top": 40, "width": 840, "height": 50, "text": "订单一变化就发事件，下游各自订阅", "fontSize": 30, "bold": true, "color": "dark1", "fontName": "+mj-lt|+mj-ea", "margins": "0"},
  {"type": "shape", "shapeType": "roundedRectangle", "adjustments": [0.14], "left": 60, "top": 240, "width": 190, "height": 100, "fillColor": "light2", "text": "**订单服务**\n写库 + 发事件", "fontSize": 17, "color": "dark1"},
  {"type": "arrow", "left": 250, "top": 290, "width": 120, "height": 0, "lineColor": "accent1", "lineWidth": 4},
  {"type": "shape", "name": "Kafka", "shapeType": "roundedRectangle", "adjustments": [0.12], "left": 370, "top": 210, "width": 220, "height": 160, "fillColor": "accent1", "elevation": 3,
   "text": "**Kafka**\norder-events\n12 分区", "fontSize": 20, "color": "light1"},
  {"type": "arrow", "left": 590, "top": 290, "width": 100, "height": 0, "lineColor": "accent1", "lineWidth": 4},
  {"type": "shape", "shapeType": "roundedRectangle", "adjustments": [0.2], "left": 690, "top": 150, "width": 210, "height": 70, "fillColor": "light2", "text": "库存", "fontSize": 18, "color": "dark1"},
  {"type": "shape", "shapeType": "roundedRectangle", "adjustments": [0.2], "left": 690, "top": 255, "width": 210, "height": 70, "fillColor": "light2", "text": "物流", "fontSize": 18, "color": "dark1"},
  {"type": "shape", "shapeType": "roundedRectangle", "adjustments": [0.2], "left": 690, "top": 360, "width": 210, "height": 70, "fillColor": "light2", "text": "积分", "fontSize": 18, "color": "dark1"}]}
```

一个消费组扇出到三个下游，三个下游挨着叠放、共用一根箭头，不需要三根线。

## 7. 课堂明快

| 项 | 写法 |
|---|---|
| 底层 | 白底或 `light2`；每个环节一个主色（引入橙、概念蓝、练习绿），用大色块占页面一侧 |
| 主角 | 现象的照片（筷子在水里、池底）或生成的科学插画；没有就用大号实心色块拼出的示意图 |
| 容器 | 大圆角实心色块，不描边；问题写在微歪的"便签"上（浅黄实心 + `elevation: 3`） |
| 图示 | 光路这类必须用线的图：线 4–6pt、主色，界面用实心色块（水是浅蓝矩形），不用细线画界面 |
| 母题 | 大圆角；便签 |
| 字 | 黑体；正文 24 以上（教室后排） |
| 人味 | 便签提问、圈出关键结论、真实生活照片 |

```json
{"tool": "build_slide", "layout": "空白", "elements": [
  {"type": "shape", "name": "Decor water", "shapeType": "rectangle", "left": 0, "top": 300, "width": 600, "height": 240, "fillColor": "#BFE3F5"},
  {"type": "text", "left": 60, "top": 40, "width": 520, "height": 50, "text": "光从空气斜射入水中", "fontSize": 32, "bold": true, "color": "dark1", "fontName": "+mj-lt|+mj-ea", "margins": "0"},
  {"type": "line", "name": "Ray in", "left": 120, "top": 120, "width": 180, "height": 180, "lineColor": "accent1", "lineWidth": 5},
  {"type": "arrow", "name": "Ray out", "left": 300, "top": 300, "width": 110, "height": 200, "lineColor": "accent1", "lineWidth": 5},
  {"type": "text", "left": 330, "top": 330, "width": 220, "height": 40, "text": "折射角 < 入射角", "fontSize": 22, "bold": true, "color": "dark1", "margins": "0"},
  {"type": "shape", "name": "Note", "shapeType": "rectangle", "left": 640, "top": 120, "width": 260, "height": 220, "fillColor": "#FFE98A", "elevation": 3, "rotation": 3,
   "text": "**想一想**\n如果光从水里射向空气，\n角度会怎么变？", "fontSize": 22, "color": "#3A3000", "align": "left", "verticalAnchor": "top", "margins": "22"}]}
```

## 8. 新中式

| 项 | 写法 |
|---|---|
| 底层 | 宣纸色；生成的纸纹或水墨晕染图（整页构图，画只占一侧，其余留空纸） |
| 主角 | 水墨或木刻图（`generate_images`，风格句统一）；竖排的大标题 |
| 容器 | 不用卡片；用留白、竖排和一方朱红印章分组 |
| 图示 | 时间线用一条浓墨实心长条（8–12pt 高矩形），节点是朱红实心方块 |
| 母题 | 印章（朱红实心方块 + 白字）；竖排 |
| 字 | 标题 楷体 / 书宋，竖排 `"vertical": true` |
| 人味 | 印章、题跋式的小字注释 |

```json
{"tool": "build_slide", "layout": "空白", "elements": [
  {"type": "image", "name": "Decor ink", "path": "C:/assets/ink-mountain.png", "left": 0, "top": 0, "width": 960, "height": 540},
  {"type": "text", "left": 760, "top": 70, "width": 100, "height": 380, "text": "一片叶子的旅行", "vertical": true, "fontSize": 48, "color": "dark1", "fontName": "+mj-lt|+mj-ea", "margins": "0"},
  {"type": "shape", "name": "Seal", "shapeType": "rectangle", "left": 700, "top": 380, "width": 48, "height": 48, "fillColor": "accent1", "text": "茶", "fontSize": 24, "color": "light1"},
  {"type": "text", "left": 640, "top": 70, "width": 60, "height": 300, "text": "从武夷山到伦敦，一八六零年", "vertical": true, "fontSize": 16, "color": "dark2", "margins": "0"}]}
```

## 9. 剪贴本

| 项 | 写法 |
|---|---|
| 底层 | 牛皮纸或纸本色 + 纸纹 |
| 主角 | 一到三张照片：拍立得白边、胶带、微歪 |
| 容器 | 色纸（实心色块，错开垫在照片、文字下面）；便签 |
| 图示 | 时间线用实心色纸条串起来；数字写在贴纸上 |
| 母题 | 胶带；硬投影；微歪 |
| 字 | 标题粗黑或粗宋；一处手写感注释（楷体） |
| 人味 | 全套：照片、胶带、贴纸、原话 |

```json
{"tool": "build_slide", "layout": "空白", "background": "pattern:5Percent,light2,light1", "elements": [
  {"type": "text", "left": 60, "top": 50, "width": 420, "height": 120, "text": "这一年，\n我们一起搬了三次家", "fontSize": 36, "bold": true, "color": "dark1", "fontName": "+mj-lt|+mj-ea", "lineSpacing": 1.2, "margins": "0"},
  {"type": "shape", "name": "Decor paper", "shapeType": "rectangle", "left": 70, "top": 230, "width": 330, "height": 200, "fillColor": "accent1", "rotation": -2},
  {"type": "shape", "shapeType": "rectangle", "left": 60, "top": 220, "width": 330, "height": 200, "fillColor": "#FFFFFF", "elevation": 2,
   "text": "**3 月** 望京，8 个人\n**7 月** 酒仙桥，23 个人\n**11 月** 798，41 个人", "fontSize": 20, "color": "dark1", "align": "left", "lineSpacing": 1.6, "margins": "26"},
  {"type": "image", "name": "Polaroid", "path": "C:/assets/office-798.jpg", "left": 520, "top": 90, "width": 340, "height": 300, "lineColor": "#FFFFFF", "lineWidth": 12, "elevation": 3, "rotation": 3},
  {"type": "shape", "name": "Decor tape", "shapeType": "rectangle", "left": 640, "top": 70, "width": 100, "height": 26, "fillColor": "#F2DE9B", "transparency": 0.2, "rotation": -4},
  {"type": "shape", "name": "Sticker", "shapeType": "ellipse", "left": 790, "top": 360, "width": 120, "height": 120, "fillColor": "accent5", "elevation": 5, "rotation": -8,
   "text": "41", "fontSize": 44, "bold": true, "color": "#FFFFFF"}]}
```

## 10. 数据 Bento

见 `layout-gallery.md` 第 10 节的完整 JSON。要点：`light2` 底，白卡 `elevation: 1–2` 不描边，主角格最大且用主色实心，每格只放一种信息，图表去网格线、只高亮一根。

---

## 改一套系统

- **换色**：只换色板，系统的其余部分照用。品牌色替 `accent1`，按 `styles.md` 查对比度。
- **换严肃度**：去掉人味手法里的贴纸、歪的东西，保留具体的素材和有口吻的标题，就从"活动"变成"汇报"。
- **混两套**：只借另一套的一个招牌动作（例如咨询汇报 + 技术深色的点阵底），不要两套的母题一起上。
