# 图表和表格

图表要回答标题里的那句结论，其他东西能删就删。

## 通用

- 用原生图表（`build_slide` 的 chart 元素或 `add_chart`），用户之后还能编辑数据。
- 单图且页标题已说明内容时可用 `"chartTitle": ""`；多图或独立阅读时保留必要的图题与上下文。
- 单系列不要图例（`"legend": "none"`）；多系列优先在线条末端或柱子旁边直接标名字，而不是放图例。
- 字号 13–16（`"fontSize"`），坐标轴文字颜色自动取 `dark2` 一类的主题色。
- 精确比较优先用二维图，避免透视扭曲数值；扇区多、差异小时改用更易比较的条形图。渐变只有在不干扰数值辨认时采用。
- 数据来源写在图下方或右侧说明里，12pt `dark2`。
- 讲解时要一根根、一组组地说，就让图表逐步出现（`animation.md` 的表格）；一眼就能看懂的图不加动画。
- 纵轴是相对值、没有实际单位时（"相对通量""指数"），隐藏数值轴（`"valueAxis": false`），不要留一排没有意义的 0、1、2……
- 图表里的文字不支持 markdown 上标。对数刻度的类别直接写指数（9、10、11……），轴标题写"粒子能量（10 的 n 次方 eV）"；不要写成 `10^15`。

## 配方

### 比较大小：条形图 / 柱形图

```json
{"type": "chart", "left": 52, "top": 140, "width": 560, "height": 320, "chartType": "bar",
 "categories": ["电子", "更重的原子核", "氦核", "质子"],
 "series": [{"name": "占比", "values": [1, 1, 9, 89], "color": "accent4", "pointColors": [null, null, null, "accent1"]}],
 "legend": "none", "dataLabels": true, "labelFormat": "0\"%\"", "gridlines": false, "valueAxis": false, "gapWidth": 60, "chartTitle": "", "fontSize": 16}
```

- 有数据标签就隐藏数值轴（`"valueAxis": false`）和网格线（`"gridlines": false`），数字只出现一次。
- 要突出单项时可用中性色系列配 `accent1` 重点；类别同等重要时可用稳定的分类色。
- `gapWidth` 50–80：柱子比空隙宽，看起来扎实。
- 条形图（bar）的类别是从下往上画的：想让第一项在最上面，`categories` 和 `values` 都倒过来传。
- 类别名太长时用条形图（横向），不要用柱形图把文字挤斜。

### 趋势：折线图

- 单一重点可用 `accent1` 配中性色；多系列同等重要时用可区分的颜色，保持跨页含义一致。
- 保留数值轴，去掉网格线或只留很淡的。
- 纵轴是相对值、隐藏了数值轴时，PowerPoint 自动定的范围常常从 0 开始，线条只占绘图区中间一截，上面空一大片。用 `com_invoke` 把 `Axes(2).MinimumScale` / `MaximumScale` 设成略小于最小值、略大于最大值，让线条占满绘图区（写法同下面散点图的坐标轴范围）。要加标注的话，先设好范围再读坐标。
- 在每条线末端放一个文字框写系列名（颜色和线一致），`"legend": "none"`。

### 连续数据、对数数据：散点连线

- `"chartType": "XYScatterLinesNoMarkers"`，`categories` 写 x 值，`values` 写 y 值。
- 坐标轴范围用 `com_invoke` 设（图表名在 elements 里用 `name` 起好）：

```json
{"tool": "com_invoke", "path": "Slides(5).Shapes(\"Spectrum\").Chart.Axes(1).MinimumScale", "action": "set", "value": 10}
{"tool": "com_invoke", "path": "Slides(5).Shapes(\"Spectrum\").Chart.Axes(1).MaximumScale", "action": "set", "value": 20}
{"tool": "com_invoke", "path": "Slides(5).Shapes(\"Spectrum\").Chart.Axes(1).MajorUnit", "action": "set", "value": 2}
```

`Axes(1)` 是横轴，`Axes(2)` 是纵轴。

### 构成

- 少于 5 项：条形图按大小排序，加百分比标签。
- 随时间变化的构成：100% 堆积柱形图（`stackedColumn100`），重点那一类用 `accent1`，其余用灰的深浅区分。

## 标注

关键的点直接标在图上，比放在旁边的说明更清楚：

1. 先把坐标轴范围、图表大小都定下来，之后再改的话标注就全错位了。
2. 读出绘图区内框和纵轴范围（图表名在 elements 里用 `name` 起好）：

```json
{"tool": "com_invoke", "path": "Slides(5).Shapes(\"Spectrum\").Chart.PlotArea.InsideLeft"}
{"tool": "com_invoke", "path": "Slides(5).Shapes(\"Spectrum\").Chart.PlotArea.InsideTop"}
{"tool": "com_invoke", "path": "Slides(5).Shapes(\"Spectrum\").Chart.PlotArea.InsideWidth"}
{"tool": "com_invoke", "path": "Slides(5).Shapes(\"Spectrum\").Chart.PlotArea.InsideHeight"}
{"tool": "com_invoke", "path": "Slides(5).Shapes(\"Spectrum\").Chart.Axes(2).MinimumScale"}
{"tool": "com_invoke", "path": "Slides(5).Shapes(\"Spectrum\").Chart.Axes(2).MaximumScale"}
```

3. 算出数据点在页面上的位置（图表的 left、top 是它在页面上的位置）：
   - 折线图、柱形图（第 i 个类别，从 0 数，共 n 个）：x = left + InsideLeft + (i + 0.5) × InsideWidth ÷ n
   - 散点图（横轴也是数值）：x = left + InsideLeft + (x 值 − 横轴最小值) ÷ (横轴最大值 − 横轴最小值) × InsideWidth
   - 纵向都一样：y = top + InsideTop + (纵轴最大值 − y 值) ÷ (纵轴最大值 − 纵轴最小值) × InsideHeight
4. 在 (x − 3.5, y − 3.5) 放一个 7 × 7 的 `ellipse`（`fillColor` 填 `accent1`、`lineColor` 填 `none`），标注文字放在点的上方或旁边，14–16pt。标注文字要留在绘图区里，不压线、不压坐标轴刻度（`check_slide` 会报出压住刻度的文字框）。
5. `render_slide` 核对。实测算出的位置和图上的点相差 2–3 磅以内，偏得多就是公式里哪个数代错了。

## 表格

PowerPoint 默认的表格样式（中度样式 2）会把表头涂满强调色、隔行上色，很扎眼。改成三线表：顶线、表头下一条线、底线，没有竖线和底色。

1. 建表：`{"type": "table", "name": "Detectors", "left": 52.8, "top": 150, "width": 847.2, "rows": [[...表头...], [...], ...], "fontSize": 16}`。单元格左右各有 7.2 的内边距，所以 left 写 52.8，文字才对齐到 60。
2. 套用"浅色样式 1 - 强调 2"（线条颜色取 `accent2`，各套色板里都是中性色）：

```json
{"tool": "com_invoke", "path": "Slides(4).Shapes(\"Detectors\").Table.ApplyStyle(\"{0E3FDE45-AF77-4B5C-9715-49D594BDF05E}\")"}
```

3. 去掉隔行底色：`{"tool": "update_table", "slide": 4, "shapeId": <表格 id>, "bandedRows": false}`。
4. 数字列右对齐：`update_table` 的 `cells` 里给这一列每个单元格写 `"align": "right"`。

- 不要手动设行高（`Rows(n).Height`）：文字贴在行顶，每行下面空一截。行太挤就加大字号（16–20），行高会跟着撑开；表格下面空得多，就把表格放大一档字号，或在下面加一句结论。
- 表格超过 6 行或 5 列，先想想能不能拆，或者只留和结论有关的行。
- 要突出某一行或某个数，只改那几个单元格的文字颜色为 `accent1`（`cells` 里的 `fontColor`），不要涂底色。

## 自己画的示意图

时间轴、能量范围、流程这类原生图表做不好的，可以用形状画，但位置必须按数据算出来：

- 先定刻度：例如对数轴 10³–10²¹ 映射到 x 268–900，每个数量级 (900 − 268) / 18 磅。
- 每个形状的 left、width 由数据换算，不靠目测。
- 刻度线和刻度文字也要画出来，让读者知道比例。
- 颜色按类别、状态或强调作用分配，含义在全篇保持一致。
