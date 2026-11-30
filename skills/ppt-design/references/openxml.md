# Open XML 片段

pptmcp 走 COM，平时用不到这一页。它用在三种情况：读一份别人做的 .pptx 想知道某个效果是怎么存的；生成端不是 PowerPoint（python-pptx、Open XML SDK）；对象模型没有接口、只能改 XML 的效果（艺术效果的结果图、某些切换）。

`scripts/openxml_samples.py` 按这一页的片段逐页生成一份测试稿（15 页）。下面的"状态"一列：**LO 渲染** = LibreOffice 24.2 里画出了预期效果；**LO 部分** = 画出一部分；**待实测** = LibreOffice 不画，结构按规范写，要在 PowerPoint 里打开确认。来源编号见 `sources.md`。

## 单位

| 量 | 单位 | 换算 |
|---|---|---|
| 长度（位置、尺寸、模糊、距离、线宽） | EMU | 1pt = 12700，1 英寸 = 914400，1cm = 360000 |
| 角度（`ang`、`dir`、`rot`） | 1/60000 度 | 90° = 5400000 |
| 百分比（`pos`、`alpha`、`amt`、`adj`、`srcRect`） | 1/1000 % | 100% = 100000 |

- `a:alpha val` 是**不透明度**：100000 不透明，0 全透明。和 COM 的 `Transparency`（0 不透明、1 全透明）方向相反。
- `a:lin ang`：0 = 从左到右，5400000 = 从上到下，2700000 = 左上到右下（屏幕坐标里顺时针，LO 渲染核对；两个第三方来源说法相反，见 `sources.md`）。
- 子元素顺序有要求，顺序错了 PowerPoint 会报文件损坏。`spPr` 里：`a:xfrm` › 几何（`prstGeom` / `custGeom`）› 填充 › `a:ln` › `a:effectLst` › `a:scene3d` › `a:sp3d`。文字 `a:rPr` 里：`a:ln` › 填充 › `a:effectLst` › ……

## 填充

| 页 | 片段 | 状态 | 卡 |
|---|---|---|---|
| 1 | 三光圈渐变，末端透明 | LO 渲染 | V07、V09 |
| 2 | 硬边渐变（两个光圈同位于 62000） | LO 渲染 | V08 |
| 3 | 射线渐变 `path="circle"`，中心不透明边缘透明 | LO 渲染 | V07 |
| 5 | 图案 `pct10` / `dkUpDiag` / `smGrid` | LO 渲染 | V11 |
| 9 | `useBgFill="1"`（幻灯片背景填充） | LO 渲染 | V12 |
| 15 | 纹理平铺 `a:tile` 30% + `alphaModFix` 50% | LO 部分：平铺正常，淡化不明显 | V11 |

```xml
<!-- 线性渐变：gsLst 在前，lin 或 path 在后 -->
<a:gradFill rotWithShape="1">
  <a:gsLst>
    <a:gs pos="0"><a:srgbClr val="1F4E79"/></a:gs>
    <a:gs pos="50000"><a:srgbClr val="2E75B6"/></a:gs>
    <a:gs pos="100000"><a:srgbClr val="2E75B6"><a:alpha val="0"/></a:srgbClr></a:gs>
  </a:gsLst>
  <a:lin ang="0" scaled="0"/>
</a:gradFill>

<!-- 射线：fillToRect 四边 50000 = 从中心开始 -->
<a:gradFill>
  <a:gsLst>
    <a:gs pos="0"><a:srgbClr val="FF6A00"><a:alpha val="80000"/></a:srgbClr></a:gs>
    <a:gs pos="100000"><a:srgbClr val="FF6A00"><a:alpha val="0"/></a:srgbClr></a:gs>
  </a:gsLst>
  <a:path path="circle"><a:fillToRect l="50000" t="50000" r="50000" b="50000"/></a:path>
</a:gradFill>

<!-- 图案：prst 名和 COM 的 MsoPatternType 名不同 -->
<a:pattFill prst="dkUpDiag">
  <a:fgClr><a:srgbClr val="1F4E79"/></a:fgClr>
  <a:bgClr><a:srgbClr val="FFFFFF"/></a:bgClr>
</a:pattFill>

<!-- 纹理平铺：sx/sy 是缩放百分比，algn 对齐 -->
<a:blipFill dpi="0" rotWithShape="0">
  <a:blip r:embed="rId3"><a:alphaModFix amt="50000"/></a:blip>
  <a:srcRect/>
  <a:tile tx="0" ty="0" sx="30000" sy="30000" flip="none" algn="tl"/>
</a:blipFill>
```

幻灯片背景填充写在 `p:sp` 元素上，`spPr` 里不写填充：

```xml
<p:sp useBgFill="1"> … <p:spPr><a:xfrm>…</a:xfrm><a:prstGeom prst="roundRect"><a:avLst/></a:prstGeom><a:ln><a:noFill/></a:ln></p:spPr> … </p:sp>
```

图片背景写在 `p:cSld` 的第一个子元素：`<p:bg><p:bgPr><a:blipFill><a:blip r:embed="rId2"/><a:stretch><a:fillRect/></a:stretch></a:blipFill><a:effectLst/></p:bgPr></p:bg>`。

## 几何

| 页 | 片段 | 状态 | 卡 |
|---|---|---|---|
| 6 | `custGeom` 贝塞尔波浪 | LO 渲染 | V05 |
| 7 | `roundRect` 的 `adj`：300×200 上 12000 = 24pt 圆角 | LO 渲染 | V06 |

```xml
<a:prstGeom prst="roundRect"><a:avLst><a:gd name="adj" fmla="val 12000"/></a:avLst></a:prstGeom>
```

圆角半径 = `adj` ÷ 100000 × 短边。`custGeom` 的写法见 `cards-vector.md` V05。

## 效果

| 页 | 片段 | 状态 | 卡 |
|---|---|---|---|
| 4 | `softEdge` | LO 渲染 | E03 |
| 4 | `glow` | LO 渲染 | E03 |
| 4 | `outerShdw` | LO 渲染 | E01 |
| 4 | `innerShdw` | 待实测 | E02 |
| 4 | `reflection` | 待实测 | E04 |
| 12 | 图片上的 `a:blur` | 待实测 | E06 |
| 14 | 线条渐变 `a:ln/a:gradFill`（白 0% → 100% 透明） | LO 部分：描边画出，透明渐变没画 | E06、E07 |

```xml
<a:effectLst>
  <a:glow rad="152400"><a:srgbClr val="00B0F0"><a:alpha val="60000"/></a:srgbClr></a:glow>
  <a:innerShdw blurRad="114300" dist="38100" dir="13500000"><a:srgbClr val="000000"><a:alpha val="50000"/></a:srgbClr></a:innerShdw>
  <a:outerShdw blurRad="304800" dist="127000" dir="5400000" algn="t" rotWithShape="0"><a:srgbClr val="000000"><a:alpha val="25000"/></a:srgbClr></a:outerShdw>
  <a:reflection blurRad="6350" stA="50000" endA="300" endPos="55000" dir="5400000" sy="-100000" algn="bl" rotWithShape="0"/>
  <a:softEdge rad="254000"/>
</a:effectLst>
```

`effectLst` 里各效果的先后顺序按规范是 blur、fillOverlay、glow、innerShdw、outerShdw、prstShdw、reflection、softEdge（推断自 ECMA-376 的 `CT_EffectList`，未逐条核对）。

```xml
<!-- 渐变描边 -->
<a:ln w="38100">
  <a:gradFill>
    <a:gsLst>
      <a:gs pos="0"><a:srgbClr val="FFFFFF"/></a:gs>
      <a:gs pos="60000"><a:srgbClr val="FFFFFF"><a:alpha val="0"/></a:srgbClr></a:gs>
    </a:gsLst>
    <a:lin ang="2700000" scaled="0"/>
  </a:gradFill>
</a:ln>
```

## 图片

| 页 | 片段 | 状态 | 卡 |
|---|---|---|---|
| 8 | `alphaModFix amt="40000"` | LO 渲染 | V10 |
| 8 | `grayscl` | LO 渲染 | P06 |
| 8 | `duotone` | LO 渲染 | P06 |
| 8 | `srcRect` + `prstGeom prst="ellipse"`（裁成圆） | LO 渲染 | P01 |
| — | 艺术效果 `a14:imgProps` | 待实测（S30 的示例） | P07 |

```xml
<p:blipFill>
  <a:blip r:embed="rId2">
    <a:duotone><a:srgbClr val="1F1F1F"/><a:srgbClr val="FF6A00"/></a:duotone>
  </a:blip>
  <a:srcRect l="20000" t="0" r="20000" b="0"/>
  <a:stretch><a:fillRect/></a:stretch>
</p:blipFill>
<p:spPr>…<a:prstGeom prst="ellipse"><a:avLst/></a:prstGeom></p:spPr>
```

艺术效果（S30，Microsoft 规范示例的结构）：

```xml
<a:blip r:embed="rId2">
  <a:extLst>
    <a:ext uri="{BEBA8EAE-BF5A-486c-A8C5-ECC9F3942E4B}">
      <a14:imgProps xmlns:a14="http://schemas.microsoft.com/office/drawing/2010/main">
        <a14:imgLayer r:embed="rId3">
          <a14:imgEffect><a14:artisticLineDrawing trans="75000" pencilSize="15"/></a14:imgEffect>
          <a14:imgEffect><a14:saturation sat="200000"/></a14:imgEffect>
        </a14:imgLayer>
      </a14:imgProps>
    </a:ext>
  </a:extLst>
</a:blip>
```

- `rId2` 是 PowerPoint 算好的结果图，`rId3` 是原图（S30 写原图是 JPEG XR）。手写时两张都要提供；只给原图，别的软件显示的是没处理的图。
- 可用的子元素名（S30）：`artisticBlur`、`artisticCement`、`artisticChalkSketch`、`artisticCrisscrossEtching`、`artisticCutout`、`artisticFilmGrain`、`artisticGlass`、`artisticGlowDiffused`、`artisticGlowEdges`、`artisticLightScreen`、`artisticLineDrawing`、`artisticMarker`、`artisticMosiaicBubbles`（规范原文拼写）、`artisticPaintStrokes`、`artisticPaintBrush`、`artisticPastelsSmooth`、`artisticPencilGrayscale`、`artisticPencilSketch`、`artisticPhotocopy`、`artisticPlasticWrap`、`artisticTexturizer`、`artisticWatercolorSponge`、`backgroundRemoval`、`brightnessContrast`、`colorTemperature`、`saturation`、`sharpenSoften`。各自的属性规范页没列，只有示例里那几个。
- 规范示例里的 `uri` 没有花括号；PowerPoint 保存的文件里通常带花括号（推断）。照抄前先看一份 PowerPoint 存出的文件。

## 文字

| 页 | 片段 | 状态 | 卡 |
|---|---|---|---|
| 10 | `a:rPr` 里 `a:gradFill`（渐变字） | LO 渲染 | P08 |
| 10 | `a:noFill` + `a:ln`（只有描边） | 待实测 | P08 |
| 10 | `a:blipFill`（图片填字） | 待实测 | P08 |
| 10 | `a:bodyPr/a:prstTxWarp prst="textArchUp"` | LO 渲染 | P09 |

```xml
<a:rPr lang="en-US" sz="7200" b="1">
  <a:ln w="19050"><a:solidFill><a:srgbClr val="1F4E79"/></a:solidFill></a:ln>
  <a:noFill/>
</a:rPr>
```

`sz` 是 1/100 磅（7200 = 72pt）。

## 三维

| 页 | 片段 | 状态 | 卡 |
|---|---|---|---|
| 11 | 等距相机 + 挤出 + 顶部棱台 | 待实测 | E11、E13 |

```xml
<a:scene3d>
  <a:camera prst="isometricOffAxis2Left"/>
  <a:lightRig rig="threePt" dir="t"/>
</a:scene3d>
<a:sp3d extrusionH="762000" prstMaterial="matte">
  <a:bevelT w="63500" h="25400"/>
  <a:extrusionClr><a:srgbClr val="1F4E79"/></a:extrusionClr>
</a:sp3d>
```

`extrusionH` 是深度（EMU），`bevelT` 的 `w`/`h` 是棱台宽高，`prst` 默认圆（`circle`）。

## 切换

| 页 | 片段 | 状态 | 卡 |
|---|---|---|---|
| 13 | 平滑切换，带淡出回退 | 结构按 S29；LibreOffice 能打开，PowerPoint 待实测 | M01 |

写法见 `cards-motion.md` M01：`mc:AlternateContent` 放在 `p:clrMapOvr` 之后；`mc:Choice` 上声明 `p159` 并 `Requires="p159"`；`option` 必填。

自动换片：`<p:transition advTm="0" advClick="0">`（`advTm` 毫秒）。

## 动画

动画在 `p:timing` 里，结构深（`p:tnLst` › `p:par` › `p:cTn` › `p:childTnLst` …），手写很容易错。生成端优先用 COM（`TimeLine.MainSequence.AddEffect`）或复制一份 PowerPoint 存出的样本再改参数。结构说明见 S28 的"动画"页。动作路径是 `p:animMotion` 的 `path` 属性，格式和 COM 的 `MotionEffect.Path` 一样（`animation.md`）。

## 母版和版式

`ppt/slideMasters/slideMasterN.xml` › `ppt/slideLayouts/slideLayoutN.xml` › `ppt/slides/slideN.xml`，每层用关系文件指向上一层；主题在 `ppt/theme/themeN.xml`，母版引用它（S28）。改主题色、字体在 theme 里改 `a:clrScheme`、`a:fontScheme`，不要逐页改。

## 读一个陌生效果

1. 在 PowerPoint 里做一个只有这个效果的样本，另存。
2. 改扩展名为 .zip，打开 `ppt/slides/slide1.xml`，找到对应的 `p:sp`。
3. 和不带效果的样本对比，差出来的就是这个效果的 XML。
4. 写进生成代码后，再用 `scripts/openxml_samples.py` 那样的单页测试打开确认。
