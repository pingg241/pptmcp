# 来源与验证状态

技法卡（`cards-*.md`）和 `openxml.md` 里的 `S` 编号指这里。全部在 2026 年 11 月阅读。内容是归纳，不是转载；数字和步骤以这里列的页面为准，读不到或互相矛盾的地方在卡片里写明。

## 验证状态怎么读

| 标记 | 含义 | 能不能直接用 |
|---|---|---|
| 官方文档 | Microsoft 支持页或 VBA / Open XML 规范写明 | 可以；版本差异照卡片的"兼容"写 |
| 多源 | 两个以上独立的教程说法一致 | 可以，第一次用时看渲染 |
| 单源 | 只有一个教程这么写 | 当起点，`render_slide` 看了再定 |
| 视频单源 | 来自视频课程的文字稿或课程目录，没有第二个来源核对 | 只当思路，参数自己试 |
| 推断 | 由文档推出来，没有页面直接写 | 先 `get` 读回或在样本上试 |
| LO 渲染 | Open XML 片段在 LibreOffice 24.2 里渲染出了预期效果 | 结构可信；`openxml.md` 测试稿里的片段也在 PowerPoint 里看过（标"PPT 实测"） |
| 实测 | 在 PowerPoint 里用 pptmcp 跑过，读回或渲染核对 | 可以；仍按卡片的"兼容"注意版本 |
| 待实测、需实测 | 还没在 PowerPoint 里核对 | 先 `get` 读回或渲染确认 |

官方文档只说明出处，不说明在 pptmcp 里能跑：后期绑定的参数传递、可选参数、只能按名字取的集合都会让照抄官方示例的调用失败。

**实测范围**：2026 年 12 月，Windows 11 + PowerPoint（Microsoft 365，16.0 build 20625）。参考文件里的大部分 `com_invoke` 配方都跑过，写着"实测"的地方就是跑过的，没写的按出处标记看待；结果和文档不一致的以实测为准改了正文，例如艺术效果参数只能按名字取（`EffectParameters("Radius")`）、`ExportAsFixedFormat` 在后期绑定下不能用（改用 `export_presentation` 的 `content`）、SVG 不能 `Ungroup`、`SaveCopyAs(…, 37)` 写出的是 MP4。`scripts/openxml_samples.py` 的 15 页测试稿在同一台 PowerPoint 里打开渲染过（`openxml.md` 的"PPT 实测"）。一部分配方是服务器的回归测试（`tests/PptMcp.SmokeTest/RecipeRegressions.cs`），改服务器时会重跑。

**没有实测的**：只有界面的功能（缩放定位、Cameo、字幕等；`members` 里确认没有接口）、放映时的行为（展台模式、版式上的按钮、平滑切换的插值）、网页版、Mac 和旧版本的兼容、墨迹（没有样本）、地图图表。

## Microsoft 官方

| 编号 | 页面 | 核实了什么 |
|---|---|---|
| S01 | [合并形状](https://support.microsoft.com/en-US/PowerPoint/draw-a-picture-by-combining-and-merging-shapes) | 合并形状的位置、悬停预览、选择顺序决定结果、网页版没有 |
| S02 | [绘制或编辑任意多边形](https://support.microsoft.com/en-us/office/graphics-visuals/draw-or-edit-a-freeform-shape) | 编辑顶点的进入方式、加删点、平滑/直线/角部点的快捷操作、开放/闭合路径 |
| S03 | [裁剪为形状](https://support.microsoft.com/en-us/office/graphics-visuals/crop-a-picture-to-fit-in-a-shape)、[裁剪图片](https://support.microsoft.com/en-us/office/graphics-visuals/crop-a-picture-in-office) | 裁剪为形状 / 纵横比 / 填充 / 适合；Ctrl 对称裁剪；裁掉的部分要压缩才删除 |
| S04 | [给形状加渐变](https://support.microsoft.com/en-us/office/graphics-visuals/add-a-gradient-color-to-a-shape) | 渐变光圈 2–10 个；每个光圈的位置、亮度、透明度；类型和方向 |
| S05 | [图片透明](https://support.microsoft.com/en-us/office/graphics-visuals/make-a-picture-transparent) | 透明度预设和自定义；版本；图案填充和背景没有透明度 |
| S06 | [三维格式](https://support.microsoft.com/en-us/office/graphics-visuals/make-a-picture-look-3-d) | 棱台、深度、轮廓、材料、光源的选项名；三维旋转的 X/Y/Z、透视 0–120、保持文字平面 |
| S07 | [3D 模型](https://support.microsoft.com/en-us/office/graphics-visuals/get-creative-with-3d-models)、[3D 动画](https://support.microsoft.com/en-US/PowerPoint/3d-animation-effects-in-powerpoint) | 插入、视图库、平移缩放；3D 动画的种类和版本 |
| S08 | [参考线](https://support.microsoft.com/en-US/PowerPoint/training/guides-for-arranging-things-on-a-slide)、[网格线与对齐](https://support.microsoft.com/en-US/PowerPoint/work-with-gridlines-and-use-snap-to-grid-in-powerpoint) | 参考线、网格、智能参考线、Alt 临时取消吸附、设为默认 |
| S09 | [平滑切换](https://support.microsoft.com/PowerPoint/training/use-the-morph-transition-in-powerpoint)、[平滑技巧](https://support.microsoft.com/en-US/PowerPoint/morph-transition-tips-and-tricks) | 效果选项；`!!` 命名规则和版本；多孔形状不变形；图表交叉淡化 |
| S10 | [缩放定位](https://support.microsoft.com/PowerPoint/use-zoom-for-powerpoint-to-bring-your-presentation-to-life) | 摘要 / 节 / 幻灯片缩放；缩放选项卡；各平台支持 |
| S11 | [触发动画](https://support.microsoft.com/en-US/PowerPoint/trigger-an-animation-effect) 及同站动画帮助 | 单击某对象触发、书签触发；只有"添加动画"能叠第二个效果；自定义路径 |
| S12 | [Cameo](https://support.microsoft.com/PowerPoint/presenting-with-cameo) | 插入方式、每页一个摄像头、母版占位符；仅 Microsoft 365 |
| S13 | [自定义放映](https://support.microsoft.com/en-US/PowerPoint/create-and-present-a-custom-show)、[SmartArt 转形状](https://support.microsoft.com/en-US/PowerPoint/convert-your-smartart-graphic-into-shapes) | 自定义放映、SmartArt 拆成形状 |

## VBA 和 Open XML 规范

| 编号 | 页面 | 核实了什么 |
|---|---|---|
| S20 | [ShapeRange.MergeShapes](https://learn.microsoft.com/en-us/office/vba/api/powerpoint.shaperange.mergeshapes)、[MsoMergeCmd](https://learn.microsoft.com/en-us/office/vba/api/office.msomergecmd) | `MergeShapes(MergeCmd, PrimaryShape)`；1 联合 2 组合 3 相交 4 剪除 5 拆分 |
| S21 | [PictureEffects.Insert](https://learn.microsoft.com/en-us/office/vba/api/office.pictureeffects.insert)、[MsoPictureEffectType](https://learn.microsoft.com/en-us/office/vba/api/office.msopictureeffecttype) | `Insert(EffectType, Position)` 返回 PictureEffect；类型 0–27 的完整编号 |
| S22 | [Sequence.AddEffect](https://learn.microsoft.com/en-us/office/vba/api/powerpoint.sequence.addeffect)、[AddTriggerEffect](https://learn.microsoft.com/en-us/office/vba/api/powerpoint.sequence.addtriggereffect)、[MsoAnimTriggerType](https://learn.microsoft.com/en-us/office/vba/api/powerpoint.msoanimtriggertype) | 参数顺序和默认值；触发类型 0–5 |
| S23 | [GradientStops.Insert](https://learn.microsoft.com/en-us/office/vba/api/office.gradientstops.insert) | `Insert(RGB, Position, Transparency, Index)`；页面说位置是"百分比"，示例却用 0.25，以示例为准（0–1） |
| S24 | [ShapeNode.EditingType](https://learn.microsoft.com/en-us/office/vba/api/PowerPoint.ShapeNode.EditingType)、[MsoEditingType](https://learn.microsoft.com/en-us/office/vba/api/office.msoeditingtype) | 只读，改用 `Nodes.SetEditingType`；名称 Auto / Corner / Smooth / Symmetric（数值见卡片，未在页面上核对） |
| S25 | [ThreeDFormat](https://learn.microsoft.com/en-us/office/vba/api/PowerPoint.ThreeDFormat) 及其成员页 | 通过 `Shape.ThreeD`；有些形状不能加三维；`Depth`、`ExtrusionColor`、相机、光源等成员 |
| S26 | [PpSaveAsFileType](https://learn.microsoft.com/en-us/office/vba/api/powerpoint.ppsaveasfiletype)、[PpSlideLayout](https://learn.microsoft.com/en-us/office/vba/api/powerpoint.ppslidelayout) | 导出格式和版式编号 |
| S27 | [VBA PowerPoint 概览](https://learn.microsoft.com/en-us/office/vba/api/overview/powerpoint)、[VBA-Docs 仓库](https://github.com/MicrosoftDocs/VBA-Docs) | 对象模型入口；页面源文件 |
| S28 | [Open XML 演示文稿概览](https://learn.microsoft.com/en-us/office/open-xml/presentation/overview)、[文档结构](https://learn.microsoft.com/en-us/office/open-xml/presentation/structure-of-a-presentationml-document)、[母版](https://learn.microsoft.com/en-us/office/open-xml/presentation/working-with-slide-masters)、[动画](https://learn.microsoft.com/en-us/office/open-xml/presentation/working-with-animation) | 包结构、母版/版式/页的关系、`p:timing` |
| S29 | [MS-PPTX morph](https://learn.microsoft.com/en-us/openspecs/office_standards/ms-pptx/68d26d78-f7f5-47ab-835d-4e6c82ff39f0)、[CT_MorphTransition](https://learn.microsoft.com/en-us/openspecs/office_standards/ms-pptx/41ca8fbf-efc8-49ac-8a32-7bd0856544bd)、[ST_TransitionMorphOption](https://learn.microsoft.com/en-us/openspecs/office_standards/ms-pptx/22e711ee-35a7-42cb-b87c-1c277ec11070)、[切换扩展](https://learn.microsoft.com/en-us/openspecs/office_standards/ms-pptx/22ebe6b5-2ade-43d9-977a-98fa194725c2)、[p14:dur](https://learn.microsoft.com/en-us/openspecs/office_standards/ms-pptx/9032bdb2-b273-470b-8ac4-c98a8c944494) | morph 在 `http://schemas.microsoft.com/office/powerpoint/2015/09/main`；`option` 必填，取 byObject / byWord / byChar；切换放在 `mc:AlternateContent` 里；`p14:dur` 是切换时长 |
| S30 | [MS-ODRAWXML 图片 3.3](https://learn.microsoft.com/en-us/openspecs/office_standards/ms-odrawxml/f10da8b6-40f3-4527-9c3d-9f5c2e9cff45)、[imgProps](https://learn.microsoft.com/en-us/openspecs/office_standards/ms-odrawxml/987a3a42-96d7-4aff-ad43-fb600752011e)、[CT_PictureEffect](https://learn.microsoft.com/en-us/openspecs/office_standards/ms-odrawxml/2b64c69f-53f9-4ffb-8efb-94acbde44df5) | 艺术效果的 a14 结构和元素名；扩展 URI |
| S31 | [装饰性标记 decorative](https://learn.microsoft.com/en-us/openspecs/office_standards/ms-odrawxml/6146d89f-9146-415b-99e2-39e694b5a980) | 命名空间 `http://schemas.microsoft.com/office/drawing/2017/decorative`，属性 `val`；承载它的扩展 URI 页面上没有，PowerPoint 存出的文件里是 `{C183D7F6-B498-43B3-948B-1728B52AA6E4}`（实测） |
| S32 | [python-pptx 渐变分析](https://python-pptx.readthedocs.io/en/latest/dev/analysis/dml-gradient.html)（第三方）、[ECMA-376 中文译本 填充](https://hellowac.github.io/ecma-376-zh-cn/ecma-part1/chapter20/main/shape_fill)（第三方） | `gradFill` 子元素顺序、`gs pos` 单位、`alphaModFix amt`。两处对 `lin ang` 方向说法相反，用 LibreOffice 渲染判定（见 `openxml.md`） |

## 教程站（优先来源）

| 编号 | 页面 | 用到的内容 |
|---|---|---|
| S40 | [BrightCarbon：蒙版（模板）效果](https://www.brightcarbon.com/blog/masking-effects-powerpoint-stencils) | 人群中的脸、色彩光环、镂空字（粘贴为 Office 图形对象再剪除） |
| S41 | [BrightCarbon：平滑切换](https://www.brightcarbon.com/blog/using-powerpoint-morph)、[多对象平滑](https://www.brightcarbon.com/blog/use-powerpoint-morph-multiple-objects) | 时长统一导致远处移动更快；页外进场；遮罩揭示；裁剪窗口；拼块要重叠；大图卡顿 |
| S42 | [BrightCarbon：滑动变焦](https://www.brightcarbon.com/blog/dolly-zoom-presentations-powerpoint) | 前景删除背景、背景擦除、两层反向缩放 + 平滑 |
| S43 | [BrightCarbon：网格和参考线](https://www.brightcarbon.com/blog/advanced-powerpoint-grids-guides)、[排版](https://www.brightcarbon.com/blog/advanced-typography-in-powerpoint-a-how-to-guide) | 母版参考线、版心、字距行距 |
| S44 | presentation-process：[特效总览](https://www.presentation-process.com/special-effects-powerpoint.html)、[三维棱台](https://www.presentation-process.com/3d-bevel-in-powerpoint.html)、[内阴影](https://www.presentation-process.com/inner-shadow-in-powerpoint.html)、[阴影效果](https://www.presentation-process.com/shadow-effects-in-powerpoint.html)、[轮廓阴影](https://www.presentation-process.com/contour-shadow-in-powerpoint.html)、[玻璃球](https://www.presentation-process.com/glossy-ball.html) | 棱台默认 6pt 太弱、从 12/7 起；内阴影做凹坑、相框、球体、撕纸、压印字；玻璃球高光 |
| S45 | presentation-process：[剪纸字](https://www.presentation-process.com/create-paper-cuttings-text-effect-powerpoint-2013)、[剪贴效果](https://www.presentation-process.com/cutout-effect-in-powerpoint.html)、[剪除](https://www.presentation-process.com/shape-subtract.html)、[任意多边形](https://www.presentation-process.com/freeform-tool.html)、[水坑等](https://www.presentation-process.com/effect-in-powerpoint.html) | 剪纸字母、剪贴轮廓、水坑（平滑点 + 透视 + 圆棱台） |
| S46 | presentation-process：[动画](https://www.presentation-process.com/powerpoint-animation.html)、[聚焦放大](https://www.presentation-process.com/zoom-effect-in-powerpoint.html)、[探照灯字](https://www.presentation-process.com/search-light-animation-effect-in-powerpoint)、[触发拼图](https://www.presentation-process.com/trigger-animation-in-powerpoint.html)、[聚光灯](https://www.presentation-process.com/2-ways-to-create-powerpoint-spotlight-animation-effect) | 轮辐 1 + 截图填充 + 放大 150%；探照灯；拼图触发先在选择窗格命名 |
| S47 | slidecow：[动态背景](https://www.slidecow.com/powerpoint-tutorials/animate-background-ppt)、[交互菜单](https://www.slidecow.com/powerpoint-tutorials/create-the-coolest-interactive-menu-in-powerpoint)、[页间链接](https://www.slidecow.com/powerpoint-tutorials/link-slides-ppt)、[切换](https://www.slidecow.com/powerpoint-tutorials/slick-way-to-transition-between-slides-in-powerpoint)、[图片页](https://www.slidecow.com/powerpoint-tutorials/design-compelling-image-slide-ppt) | 背景视频 + 合并形状前景；Ctrl+K 本文档中的位置；透明热区；返回链接 |
| S48 | powerpointschool：[教程](https://powerpointschool.com/powerpoint-tutorial)、[裁剪](https://powerpointschool.com/how-to-crop-picture-in-powerpoint)、[动画](https://powerpointschool.com/powerpoint-animation) | 裁剪各模式；动画模板拆解 |
| S49 | [pptskill](https://pptskill.com/free-lessons) | 课程目录（只读到目录和简介） |
| S50 | [ppt-master-skill](https://github.com/Offwhite-Del/ppt-master-skill)（MIT） | 70-25-5 配色、6:4 / 7:3 分栏、0.3–0.5 英寸间距、1.3–1.5 行距、动画 0.5–1 秒延迟 0.3 秒、拦腰式色带 |

## 其他教程和视频

| 编号 | 页面 | 用到的内容 |
|---|---|---|
| S60 | [CreativePro：合并形状](https://creativepro.com/understanding-the-merge-shapes-tool-in-powerpoint) | Shift / Ctrl 点选时先选的定格式；框选时最上层定格式 |
| S61 | [CreativePro：液态玻璃](https://creativepro.com/create-a-liquid-glass-effect-in-powerpoint/) | 幻灯片背景填充 + 模糊 + 渐变线 |
| S62 | [ZUM：玻璃拟态](https://zumcommunications.squarespace.com/blog/how-to-create-glassmorphism-in-powerpoint) | 新闻纸纹理 85%、白色渐变边框、深度圆盘、粘贴为图片再艺术模糊 |
| S63 | [slideuplift：新拟态](https://slideuplift.com/blog/how-to-create-neumorphic-powerpoint-presentation-to-dazzle-your-audience)、[pptminee：新拟态](https://pptminee.blogspot.com/2024/03/neumorphic-design-in-powerpoint-tutorial.html) | 45° 深色 / 225° 白色阴影、模糊约 13 磅；白色 35% 透明 + 柔边 16 磅 |
| S64 | thepowerpointblog：[金属字](https://thepowerpointblog.com/powerpoint-metallic-text/)、[金属形状](https://thepowerpointblog.com/metallic-shapes/)、[金属线](https://thepowerpointblog.com/powerpoint-metallic-lines/)；[PresenterMedia 渐变](https://presentermedia.com/blog/learn-how-to-use-gradients-in-microsoft-powerpoint) | 字 6 光圈 10°、形状 4 光圈 60°、线 0° 4 或 7 光圈；明暗交替光圈 |
| S65 | [PresenterMedia：等距形状](https://presentermedia.com/blog/isometric-shapes-what-are-they-and-how-do-you-use-them) | 摘要说等距线倾角约 33°（标准等距投影是 30°，只读到摘要） |
| S66 | Articulate 社区：[剪纸效果](https://community.articulate.com/articles/creating-the-paper-cutout-effect)、[自定义投影](https://community.articulate.com/articles/custom-drop-shadows-in-powerpoint)、[文字填图](https://community.articulate.com/articles/how-to-fill-text-with-an-image-in-powerpoint)、[玻璃拟态演示](https://community.articulate.com/discussions/discuss/glassmorphism-demo--powerpoint-tutorial/797686) | 剪纸：涂鸦抖动轮廓 + 纹理 + 阴影；投影形状 |
| S67 | [Envato Tuts+：放大镜](https://business.tutsplus.com/tutorials/create-magnifying-glass-effect-powerpoint--cms-93641) | 放大镜圆形 + 图片填充 |
| S68 | Skillshare 课程文字稿：[平滑动画](https://www.skillshare.com/en/classes/powerpoint-animation-with-morph/17134412)、[信息图](https://www.skillshare.com/en/classes/infographics-in-powerpoint-create-high-quality-infographics-in-powerpoint-quickly-and-easily/526763128) | 像素级复制（Ctrl+D 重复、方向键、Shift、Ctrl 中心缩放）；2016 用擦除代替平滑；SVG → EMF → 取消组合 |
| S69 | 数英网：[PPT 技巧合集](https://www.digitaling.com/articles/405412.html)、[合集二](https://www.digitaling.com/articles/867467.html) | 格式刷 / 动画刷双击连用；删除背景的标记保留/删除；撤销次数上限 150 |
| S70 | 哔哩哔哩课程：[av79454963](https://www.bilibili.com/video/av79454963)、[av67400471](https://www.bilibili.com/video/av67400471) 等 | 只读到分集标题：布尔运算、免抠图、文字穿插、做图标、改造字体、创意图表、SmartArt、组合动画、平滑动画、切换动画、片头动画、"动画之视频欺骗" |
| S71 | Class Central 收录的 YouTube 课程：[动画幻灯片设计](https://classcentral.com/course/youtube-animated-powerpoint-slide-design-tutorial-2022-117761)、[十大动画技巧](https://classcentral.com/course/youtube-top-10-powerpoint-animations-tips-tricks-117760)、[幻灯片缩放](https://classcentral.com/course/youtube-powerpoint-slide-zoom-tutorial-2025-free-template-364774) | 课程大纲（分段标题） |


## AI 生成演示稿的研究和设计方法（视觉系统一节用）

| 编号 | 页面 | 用到的内容 |
|---|---|---|
| S72 | Anthropic 博客：用 skill 改进前端设计（frontend-design skill） | "分布收敛"：没有明确方向时模型落到最常见的安全选择；给具名美学方向、主色加锐利强调色、字重字号拉开对比、分层背景、提醒不要收敛到同一套 |
| S73 | [PPTAgent（arXiv 2501.03936）](https://arxiv.org/abs/2501.03936) | 先分析参考稿的版式和功能再编辑生成；PPTEval 从内容、设计、连贯三方面打分，设计分高于从零生成的方法 |
| S74 | [AutoPresent / SlidesBench（arXiv 2501.00912）](https://arxiv.org/abs/2501.00912) | 生成代码画幻灯片；看渲染图再改能提升质量；和人做的稿仍有差距，图片对观感影响大 |
| S75 | SlideCoder（arXiv 论文） | 按参考图的版式分区检索例子再生成 |
| S76 | [DeepSlides（arXiv 2605.26451）](https://arxiv.org/abs/2605.26451) | 先定全局风格和每页版式说明，再写代码；背景、版式、内容三层；检查回路 |
| S77 | [SlidesWeaver（arXiv 2611.28010）](https://arxiv.org/abs/2611.28010) | 生成的视觉底图 + 可编辑文字；去掉生成图后版式多样性明显下降 |
| S78 | [AeSlides（arXiv 2604.22840）](https://arxiv.org/abs/2604.22840) | 可验证的美观指标：留白、重叠、失衡 |
| S79 | Beautiful.ai 博客：设计原则 | 层级、克制、一致、图像有用途、叙事 |
| S80 | Zoho Show 博客：模板结构 | 一套模板约十种版式；60-30-10 配色；一致靠系统，变化靠版式 |
| S81 | ethos3 博客：幻灯片的景深 | 前中后三层制造景深 |
| S82 | [少数派 51188](https://sspai.com/post/51188) | 文字一到三级；用间距表达层级；一个主色；装饰最后加 |
| S83 | 哔哩哔哩专栏、网易号的 PPT 设计文章 | 蒙版、渐变形状、形状承载内容、平行四边形和圆角竖条图片框加投影 |

### GitHub 上的 PPT skill 和样张（2026 年 12 月读，只读源码和示例图，没有运行）

| 编号 | 来源 | 用到的结论 |
|---|---|---|
| S84 | [hugohe3/ppt-master](https://github.com/hugohe3/ppt-master) | 风格卡必须写构图母题和质感 / 纵深；丰富感主要来自图片和插画层，模板 SVG 本身很克制；方向性蒙版；渲染后按硬性 / 软性条目自检 |
| S85 | [alchaincyf/huashu-design](https://github.com/alchaincyf/huashu-design) | 每页一个主角；实心卡片 + 零模糊硬阴影，不描边；截图自检连续的"字 + 框"页；它自己的细线雷达图样张是"扁"的反例 |
| S86 | [op7418/guizang-ppt-skill](https://github.com/op7418/guizang-ppt-skill) | 每页标深浅，封面满屏强调色；打包纸纹、网点渐变的背景图 |
| S87 | [oil-oil/oil-slide](https://github.com/oil-oil/oil-slide) | 设计图拆成无字背景、透明底插画、原生文字三层；主角占 40–60% |
| S88 | [anthropics/skills](https://github.com/anthropics/skills) 的 pptx | 卡片靠底色、阴影区分，不用描边；不画标题下划线和装饰细条 |
| S89 | [carnot-tech/jinba-consulting-pptx-skill](https://github.com/carnot-tech/jinba-consulting-pptx-skill) | 有填充就不描边，写成机器检查；箭头只表达顺序和因果，用实心 chevron |
| S90 | [hemu996/smart-ppt-designer](https://github.com/hemu996/smart-ppt-designer) | 把丰富量化：最大元素占页面三分之一、至少一对叠压、字号跨度；反面：靠细线、细框凑元素数，画面成了线稿 |
| S91 | [sunbigfly/ppt-agent-skills](https://github.com/sunbigfly/ppt-agent-skills)、[Akxan/ppt-agent-skill](https://github.com/Akxan/ppt-agent-skill) | 每页至少激活三层景深；背景结构（底色、渐变、纹理、光斑）写进风格；HTML 转 PPT 时投影丢失会变平 |
| S92 | [zarazhangrui/frontend-slides](https://github.com/zarazhangrui/frontend-slides)、[chuspeeism/dashi-ppt-skill](https://github.com/chuspeeism/dashi-ppt-skill)、[nicobailon/visual-explainer](https://github.com/nicobailon/visual-explainer)、[AIPMAndy/PPTskill](https://github.com/AIPMAndy/PPTskill) | 风格卡写"纵深来源"（偏心光斑、硬偏移阴影、水印巨字、微倾斜、纸纹）；示意图节点用填充实体而不是描边框；白卡浮在浅灰底上、不描边 |

## 读不到或已下线

算作已尝试，没有通过缓存、镜像或存档绕过：

- Microsoft "给文字或形状加阴影"页：取回的是首页。
- Microsoft "母版级参考线"、Zoom 的教程页：已标为下线。
- Articulate 的一篇剪纸长文、Skillshare 动态图形课的文字稿：取回失败。
- pptskill 付费课程正文：需要登录，没有登录。
- YouTube 视频本身：没有可读的文字稿，只用了 Class Central 的大纲。

## 仍有冲突或缺口

- `a:lin/@ang` 的方向：python-pptx 页说逆时针，ECMA 中文译本说顺时针。LibreOffice 渲染：`5400000` 是从上到下，`2700000` 是左上到右下，也就是在屏幕坐标里顺时针。和 PowerPoint 界面的"线性向下 = 90°"一致；测试稿第 1、14 页在 PowerPoint 里的方向也一样。
- `MsoEditingType` 的数值：页面只给名称。卡片沿用 0 自动、1 角部、2 平滑、3 对称；实测只确认了折线顶点读回 0（`shapes.md`）。
- 艺术效果子元素的属性：规范页没列。实测 `artisticBlur` 是 `radius`，背景删除是 `t` / `b` / `l` / `r`；其他效果在 PowerPoint 里加一次再存出来看。

已经实测解决的：`GradientStops.Insert` 的位置是 0–1（不是百分比），新光圈排在最后；`AddTriggerEffect` 的 `bookmark` 参数是书签名字符串；装饰性标记的扩展是 `<a:ext uri="{C183D7F6-B498-43B3-948B-1728B52AA6E4}"><adec:decorative val="1"/></a:ext>`。
