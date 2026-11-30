# 技法索引

按"想要什么效果"找技法和它在哪个文件。同一个效果常有几条路，先列最稳的。技法是手段，用不用、用几处由 `direction.md` 和内容决定。

找到技法后，要具体操作步骤就看技法卡：每张卡写了界面路径、参数、图层顺序、pptmcp / VBA / Open XML 写法、常见错误、版本兼容、验收办法和来源可靠度。

| 卡片文件 | 内容 |
|---|---|
| `cards-vector.md` | V01–V15：合并形状、文字转矢量、编辑顶点、任意多边形、坐标画路径、统一圆角、多光圈渐变、硬边渐变、渐隐蒙版、透明度规则、图案纹理、背景填充、带洞遮罩、镂空字、色彩光环 |
| `cards-effects.md` | E01–E15：外阴影、内阴影五用、发光柔化、倒影、光泽、毛玻璃三法、液态玻璃、新拟态、金属、剪纸、三维格式、三维旋转、等距、水坑、3D 模型 |
| `cards-picture-text.md` | P01–P13：裁剪、图片填充、删除背景、穿插、聚焦放大、双色调、艺术效果编号、文字填图和描边、文字变形、参考线网格、像素级复制、视觉层级、格式刷动画刷 |
| `cards-motion.md` | M01–M22：平滑规则和版本、页外进场、取景框拼块、遮罩揭示、滑动变焦、三维转台、形状变形、自动连播、缩放定位、动作路径、叠加动画、触发器、书签触发、探照灯、拼图、超链接、App 式菜单、自定义放映、背景视频、图表改造、母版和 Cameo、招牌组合 |
| `openxml.md` | 上面技法的 XML 写法和渲染核对状态 |
| `sources.md` | 来源编号、验证标记、读不到的来源、仍有冲突的地方 |

## 形状和矢量

| 想要 | 技法 | 文件 |
|---|---|---|
| 做出预设里没有的形状 | 合并形状（联合、组合、相交、剪除、拆分） | `shapes.md` |
| 镂空字、拆字、断字、笔画级变形 | 文字和矩形合并 → 矢量字形 | `shapes.md`、`effects.md` |
| 任意曲线、波浪、地图轮廓 | `AddPolyline` / `AddCurve` 按坐标画；编辑顶点 | `shapes.md` |
| 分段环、进度环、扇形 | `donut` / `blockArc` + adjustments；刀形拆分 | `shapes.md`、`infographics.md` |
| 统一圆角 | 圆角 adj = 半径 ÷ 短边，逐个算 | `shapes.md`、`style-recipes.md` |
| SVG 图标改色、拆开 | 着色；转成形状；EMF 取消编组 | `icons.md` |
| 导出矢量 | `Shape.Export(路径, 6)` SVG | `icons.md`、`delivery.md` |

## 填充、光和材质

| 想要 | 技法 | 文件 |
|---|---|---|
| 多色渐变、透明渐变、径向光 | `fillColor` 渐变语法、`GradientStops` | `shapes.md`、`backgrounds.md` |
| 弥散光、极光背景 | 柔化边缘色团 / 径向透明渐变 / 栅格模糊 | `shapes.md`、`style-recipes.md` |
| 纸纹、方格纸、点阵 | 原生图案 `pattern:`；纹理平铺 | `backgrounds.md`、`shapes.md` |
| 伪镂空，形状"挖穿"到背景 | 幻灯片背景填充 `Fill.Background()` | `shapes.md`、`pictures.md` |
| 自然的阴影、海拔层次 | 光源统一 + 阴影档位 + 双层阴影 | `effects.md` |
| 发光、倒影、柔化、棱台 | 各自参数和坑 | `effects.md` |
| 金属、玻璃、塑料质感 | 三维材质 + 光源；渐变模拟 | `effects.md` |
| 新拟态 | 双层阴影 | `effects.md` |
| 等距 2.5D、透视贴面 | 统一相机预设 + 深度 | `effects.md`、`style-recipes.md` |
| 产品转台 | 3D 模型 + 平滑切换 | `effects.md`、`pro-features.md` |
| 渐变字、描边字、长投影字、立体字 | 文字特效 | `effects.md` |

## 图片

| 想要 | 技法 | 文件 |
|---|---|---|
| 图片裁成任意形状 | 裁剪为形状；图片做形状填充；合并相交 | `pictures.md` |
| 精确控制取景 | `Crop` 对象：窗口和画布 | `pictures.md` |
| 人在字前、主体出框 | 图片穿插：抠图副本叠在文字上 | `pictures.md` |
| 照片统一调性 | 灰度 + 主题色叠加；双色调 | `pictures.md`、`styles.md` |
| 毛玻璃卡片 | 裁图对位法；模糊背景 + `Fill.Background()` 免对位法 | `pictures.md` |
| 景深、局部模糊 | 模糊副本 + 裁剪 | `pictures.md` |
| 素描、胶片颗粒、水彩 | 艺术效果 `PictureEffects` | `pictures.md` |
| 图片墙、一图多格 | 切片与多图排版 | `pictures.md`、`composition.md` |
| 设备样机 | 样机 PNG + 屏幕区域 | `pictures.md` |

## 文字和排版

| 想要 | 技法 | 文件 |
|---|---|---|
| 中文避头尾、标点悬挂、不断英文单词 | 段落"中文版式"三开关 | `typography.md` |
| 两端对齐、分散对齐 | `Alignment` 4 / 5 | `typography.md` |
| 标题字距、英文标签 | `Font.Spacing` | `typography.md` |
| 竖排 | `Orientation` 4 | `typography.md` |
| 分栏、制表位、悬挂缩进 | 文本框细节 | `typography.md` |
| 大数字 + 上抬单位、划价、小型大写眉标 | 字符级格式 | `pro-features.md` |
| 马克笔划重点 | 字符荧光笔、半透明矩形 | `pro-features.md`、`style-recipes.md` |
| 公式 | 上下标；外部渲染 SVG | `pro-features.md` |
| 网格、版心、基线 | 模块网格、母版参考线、基线网格 | `composition.md`、`masters.md` |
| 纵深、动势、视觉重心 | 前中后景；对角线；环形排布公式 | `composition.md` |

## 配色和主题

| 想要 | 技法 | 文件 |
|---|---|---|
| 一键换肤 | 所有颜色挂主题色槽 + 亮度 | `masters.md` |
| 自己配一套色 | HSL 派生、和谐色、从照片取色 | `styles.md` |
| 对比度、色盲友好 | WCAG、Okabe–Ito | `styles.md`、`delivery.md` |
| 中国传统色、涨跌红绿 | 中文语境 | `styles.md` |
| 中文标题字体跟着主题 | `MajorFont(3)` 东亚槽 | `masters.md`、`typography.md` |
| 超链接颜色不跳蓝 | 主题槽 11、12 | `masters.md` |
| 深浅两套页面 | 背景样式自动反色、多母版 | `masters.md` |
| 品牌模板包 | 命名版式 + 占位符 + .potx / .thmx | `masters.md` |

## 数据和图示

| 想要 | 技法 | 文件 |
|---|---|---|
| 突出一根柱子、一个点 | `pointColors`；改造配方 | `charts.md`、`infographics.md` |
| 象形图、图片柱 | `PictureType` 堆叠 | `infographics.md` |
| 瀑布、甘特、子弹图、哑铃、斜率、蝴蝶、漏斗 | 图表改造配方 | `infographics.md` |
| 进度环、半圆仪表、哈维球 | 形状按数据画 | `infographics.md` |
| 图标阵列、Mekko、比例面积 | 形状公式 | `infographics.md` |
| 流程、层级、循环、韦恩 | 连接符、角度公式、合并形状 | `infographics.md` |
| SmartArt 转换和逐级出现 | `add_smartart`；构建级别 | `infographics.md` |
| 图表一项项讲 | 按类别 / 系列动画 | `animation.md` |

## 运动

| 想要 | 技法 | 文件 |
|---|---|---|
| 页间连续变化 | 平滑切换：名字配对、`!!`、三种模式 | `animation.md` |
| 镜头推拉、长图滚动、开门、轮播 | 平滑切换技法表 | `animation.md` |
| 图标变形、液态背景 | 合并形状 + 隐藏辅助形状 | `animation.md` |
| 无点击自动播放 | `AdvanceOnTime` 自动连播 | `animation.md` |
| 缓动、回弹、循环漂浮 | `Timing` 成员 | `animation.md` |
| 任意运动路径 | VML 路径字符串 | `animation.md` |
| 落叶、弹球、行星 | 叠加效果 | `animation.md` |
| 逐字出现、讲到哪亮到哪 | 文字单位、`AfterEffect` | `animation.md` |
| 线条画出来 | 擦除 + 方向 | `animation.md` |
| 手写出来 | 墨迹 + 重播 | `pro-features.md` |
| 局部动态照片 | Cinemagraph | `media.md` |
| 文字里播放视频 | 挖字遮罩板 | `media.md` |

## 交互

| 想要 | 技法 | 文件 |
|---|---|---|
| 点一下出现 / 隐藏 | 触发器、透明热区 | `interaction.md` |
| 目录跳转、返回 | 链接、动作、上次查看 | `interaction.md` |
| App 式导航、标签页、悬停 | 菜单 + 平滑切换；状态页 | `interaction.md` |
| 一份文件讲给不同受众 | 自定义放映 + 返回 | `interaction.md` |
| 测验、分支 | 隐藏页 + 链接 | `interaction.md` |
| 展会自助屏 | 展台模式 + 循环 | `interaction.md` |
| 点按钮播放视频、说到要点自动出现 | 媒体效果 + 触发器 / 书签 | `media.md` |

## 页面、交付和工具

| 想要 | 技法 | 文件 |
|---|---|---|
| 竖版、方图、A4、海报 | 自定义页面尺寸 | `pro-features.md` |
| Prezi 式大画布 | 世界图 + 平滑切换 | `composition.md`、`pro-features.md` |
| 读屏可用、PDF 有书签 | 替代文字、装饰、叠放次序、每页标题 | `delivery.md` |
| MP4、GIF、4K PNG、备注 PDF、图片版 | 导出 | `delivery.md` |
| 文件太大 | 插入前缩图、压缩媒体、删版式 | `delivery.md` |
| 对方电脑字体不对 | 嵌入字体、换字体、交 PDF | `delivery.md` |
| 背景视频、海报帧、淡入淡出 | 媒体设置 | `media.md` |
| 格式刷、动画刷、默认形状、换形状 | 复制格式 | `pro-features.md` |
| 插件能做的事 | 原生对照表 | `pro-features.md` |
| 某种风格的做法 | 招牌动作 + 技法链 | `style-recipes.md` |
| 不熟悉的对象模型成员 | `members`、UI 设一次读回 | `com-recipes.md` |

## 还没在真机上核实的

这些来自文档或社区，各文件里标了 [需实测]。第一次用时 `get` 读回、`render_slide` 或 `preview_animation` 确认；结果和这里写的不一样，以真机为准，并修正对应文件。

- 墨迹重播动画没有公开编号，只能从 UI 样本读出 `EffectType` 再套用（`pro-features.md`）。
- 书签触发动画、按钮触发媒体播放的 `AddTriggerEffect` 调用（`media.md`、`interaction.md`）。
- `ExportAsFixedFormat` 导出备注页 PDF 在后期绑定下的参数传递（`delivery.md`）。
- `CreateVideo` 的 2160（4K）分辨率和质量上限；动画 GIF 的质量、透明背景参数没有对象模型入口。
- 媒体 `StartPoint`、`EndPoint`、书签位置的单位（推断为毫秒）；`Volume` 的范围。
- 对视频和图片设 `AutoShapeType`（换形状）、对视频用 `Crop`。
- `Font2.BaselineOffset` 的单位、`Highlight` 的写入和清除。
- `Shape.Locked` 只在 Windows Microsoft 365 上有；锁定后能否用对象模型移动。
- 改 `PageSetup` 尺寸时内容是否自动缩放（先定尺寸再建稿可以绕开）。
- `GridDistance`、`SnapToGrid` 的实际效果；智能参考线没有对象模型。
- 艺术效果 `EffectParameters` 各项的名称和范围（先读 `.Name`）。
- 缩放定位（Zoom）、素材库、Cameo、插入字幕、草绘线条、线条渐变、压缩图片、打包成 CD、兼容性检查器、辅助功能检查器结果：判断为没有对象模型，只能在 UI 里做。

研究时没能读到的来源：知乎、站酷、Behance 和国内 PPT 大赛作品页（抓取受限），国内拆解文章大多只给定性描述。风格配方里的效果数值是经验起点，不是从作品里量出来的。
