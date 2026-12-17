# 图片：生成和使用

本机装了 Codex CLI（OpenAI 的 `codex`，已登录）时，`generate_images` 能按方向卡生成图片：照片、版画、插画、3D，纸和布的材质，现有图片的淡化版、改色版、扩图，透明底的抠图。一次调用最多 8 张，并行生成，通常 40–90 秒。

生成的图不只是插在页面上。同一幅画可以整页铺在封面上，淡化后垫在内容页底下，抠出一枝叶子散在大数字页的角上。需要系列感时，共用风格句；不同媒介也可通过色彩、光线、裁切和内容角色建立联系。

## 没有图时

没装 codex 时工具会报 "needs the Codex CLI"；有些题材也本来不需要图。这时画面可以靠：

- 字：字号、字重、字形的对比，竖排，有分量的标题；
- 证据：原生图表、表格，按数据比例算出来的时间轴、范围图、流程（`charts.md` 的"自己画的示意图"）；
- 色面：分区、出血的色块、满版强调色的转折页（`backgrounds.md`）；
- 光和材质：主角背后的柔光、同色系渐变色场、纸纹和点阵（`visual-system.md` 第 7 节）；
- 背景大字：只给有大片留白、需要平衡的那几页。

可以用实心形状拼系统示意（服务器是叠起来的圆角块，消息是胶囊），但不要拼小人、卡通和假图标。柔光、巨大数字是给主角用的：光打在一样东西背后，大数字是这页真正要记住的数。

图片是稿子丰富感最大的来源（`visual-system.md` 的"为什么会像手绘线条"）。没装 codex 时，先问用户有没有照片、截图、产品图，再考虑原生的替代。

## 1. 先定要不要图

方向卡加一行：

```
图像：不用 / 生成（媒介 + 风格句 + 用在哪几页）/ 用户的图
```

以下是媒介示例，不由题材限定；用能支持当前内容和气质的图像。

| 风格来源 | 图像 |
|---|---|
| 线装书、茶、非遗 | 双色木刻、水墨；封面、章节页、淡化底 |
| 野外笔记、自然、户外 | 博物画（铅笔线 + 淡水彩）或纪实照片，自然光 |
| 科普杂志 | 纪实照片或科学插画，每页一张主图 |
| 报纸 | 黑白纪实照片，粗颗粒，配图号图注 |
| 发布会、作品集（暗场） | 棚拍静物，单色背景，大片留白 |
| 课程、课本 | 两色单线插画 |
| 小票、菜单 | 实物俯拍、菜品特写或手绘图 |
| 年报、商业、咨询 | 实际业务、人物、产品或场所的图像 |
| 图纸、导视、学术 | 实物、实验、场所照片或准确的示意图 |
| 任何来源的纸面 | 纸、布、木、石的平拍材质，低对比 |

- 图片数量由素材和任务决定：可以没有图，也可以以图像为主。
- 借用某种媒介的视觉风格，不必照搬它是否配图的习惯。

## 2. 用法

### 照片：整页和半页

- **整页**：960 × 540，放在 elements 第一个。文字放在画面本来平静的区域，或者压在一层透明渐变遮罩上（`backgrounds.md` 的"照片上的遮罩"）。也可以用硬边色块衬底，看哪种更符合这份稿的视觉语言。
- **半页**：x 480–960（或 0–480），y 0–540，出血到上、下和外侧三边，比例 `480:540`。照片有清楚的直边，看起来就是一张照片，不会像贴歪的纸。这一页的标题和正文都放在另一半里：顶题版心的标题框宽 384，30pt 一行约 12 个字，标题要短，长了会伸进图片底下（`check_slide` 报 "hidden under"）。
- 侧栏 `336:540`、网格方图 1:1 可放照片或插画，选择适合裁切的素材。

### 画在纸上的图

水彩、铅笔、木刻、水墨、博物画这类媒介，画纸有自己的颜色。只切半页放，画纸和页面底色差一点，页面中间就是一道像贴歪了纸的缝。

想让画和页面融成一张纸时，按整页构图生成：画面只占一侧，其余是空纸，并在提示词里写出纸色（`light1` 的色值）：

```json
{"prompt": "a misty larch forest on rolling hills, painted only in the right 45% of the frame; the left 55% is blank paper #F6F1E7 with nothing on it, the painting fading softly into the paper", "path": "E:/deck/images/forest.png", "aspect": "16:9"}
```

`{"type": "image", "path": …, "left": 0, "top": 0, "width": 960, "height": 540}` 放在 elements 第一个，标题和正文写在空纸上。整篇的画都按同一个纸色生成（见"系列感"），翻页时纸面也接得上。

想保留图幅边界时，就明确安排边框、留白或拼贴，让边界看起来是有意的。

### 纸面

一张材质图铺满母版，整篇稿都印在这张纸上：

```json
{"tool": "generate_images", "images": [{"prompt": "flat, evenly lit texture of handmade washi paper with faint long fibers, color #F8E6C8, very low contrast, nothing else", "path": "E:/deck/images/paper.png", "aspect": "16:9"}]}
{"tool": "decorate_master", "background": "E:/deck/images/paper.png"}
```

材质图也按 16:9 生成。1:1 的图拉成 16:9，纤维会变形。深色舞台也可以用材质：暗色的木、石、拉丝金属，同样要低对比、光照均匀。

### 淡化背景

内容页、引言页垫一张淡到几乎看不见的画面，字压在上面照样清楚。有两种做法：

- 讲究：用 `source` 让模型重印一张淡化版。构图不变，墨色只比纸深一点，色调和纸一致：

  ```json
  {"prompt": "the same scene and composition, but printed so faintly that the ink is only slightly darker than the paper (ink about #EBD5B0 on paper #F8E6C8), very low contrast, so dark text anywhere on it stays easy to read", "source": "E:/deck/images/cover.png", "path": "E:/deck/images/cover-pale.png", "aspect": "16:9"}
  ```

  单页用：`build_slide` / `update_slide` 的 `"background": "E:/deck/images/cover-pale.png"`。一类页都用：`decorate_master` 的 `layout` 写那个版式，`background` 写这张图。
- 快：不生成，用一个整页矩形做图片填充，加透明度：

  ```json
  {"type": "shape", "name": "Decor wash", "shapeType": "rectangle", "left": 0, "top": 0, "width": 960, "height": 540, "fillColor": "E:/deck/images/cover.png", "transparency": 0.86, "lineColor": "none"}
  ```

  透明度 0.85–0.9。比生成的淡化版偏灰，色调没那么暖。

封面用原图，内容页用同一张图的淡化版，翻页时像同一幅画淡了下去。淡化背景只给一类字少的页用（引言、列表、时间线），不要每页换一张；图表、表格页底下不垫画面。

### 抠图点缀

`"transparent": true` 生成透明底的单个物件：一枝叶子、一块石头、一件工具、一枚印。物件散在页角，出血到页边，比画面里的同一样东西更像"印上去的"。

```json
{"prompt": "a single sprig of tea, one bud and three leaves on a short stem, two-color woodcut print look in deep indigo ink #14305A", "path": "E:/deck/images/sprig.png", "aspect": "1:1", "transparent": true}
```

```json
{"type": "image", "name": "Decor sprig", "path": "E:/deck/images/sprig.png", "left": 610, "top": 210, "width": 400}
```

- 只抠单个、轮廓清楚的物件。带晕染边的小场景（一小片林子、一角山水）抠出来边缘发黄发脏，像贴纸；要场景就用整页构图。
- 抠图只给 `width`，高度按原图比例（透明底的图不一定正好是要的比例）。
- 名字以 "Decor" 开头，`check_slide` 不把它当内容查。
- 放在大数字页、章节页、引言页这些字少的页，一页 1–2 个，压在页边，不进内容区。要全篇每页都有，就放到母版或版式上（`decorate_master` 的 elements），而且要小、要淡。
- 要转一个角度，用 `update_shape` 的 `rotation`（-20–20 度）。

### 加工用户的图

用户给了照片，但颜色、比例和稿子不搭时，用 `source` 改：

- 改色：`"recolor this photo as a two-tone print: deep indigo #14305A and paper #F8E6C8, keep every detail of the composition"`。
- 扩成 16:9：`"extend the scene to the left and right so it fills a 16:9 frame, matching the light and texture"`，`aspect` 写 16:9。
- 抠出主体：`"cut out the main subject"` 加 `"transparent": true`。
- 淡化做背景：同上一节。

原图不会被改动，新图写到 `path`。

### 系列感

需要同一视觉系列时，给这些图写同一句 `style`（工具参数，每张图都会加上）；不同角色的图可以分组生成。风格句里写媒介、两三个主题色的色值，还有纸色或底色（`light1` 的色值），图和页面才接得上，看不出接缝：

```
"style": "two-color woodcut print, deep indigo ink #14305A on smooth warm off-white paper of exactly #F8E6C8, flat even paper tone"
```

上面的例子都是暖色纸面上的版画，只是一种写法。棚拍、纪实、3D、冷色或深色底都按同样的方法写：媒介、主题色、底色。

## 3. 写提示词

每张图写清楚：

- 主体和场景，要具体（"一芽两叶""竹编背篓""雾里的梯田"），不写抽象概念（"希望""未来""创新""赋能"）。
- 构图和留白：写明字放在哪、画面放在哪，留白的颜色写成页面背景的色值，例如 "the whole upper-left third is empty pale sky for a title"、"subject on the right third, the left half is calm, plain background of #F4F1EA"。
- 光线：按任务选择自然光、棚拍、戏剧化逆光等，写明方向、强度和主体的可见部分。
- 用英文写更稳。不要写 "8K, masterpiece, ultra detailed" 这类咒语，也不要写 "科技感""梦幻"。

图里的字一律不要（工具已经替你加上了这条要求）。字放在幻灯片上，模型画的字会乱码。

## 4. 不要

- 仅凭"科技""自然"等关键词堆通用符号，没有具体主体或表达目的。霓虹、3D、黏土、渐变插画等风格都可用，前提是它们表达了具体的东西。
- 混合照片、3D、插画时缺少角色分工或共同视觉特征，导致画面像随机拼接。
- 生成真实的、可辨认的人，真实的品牌标志和产品，"新闻现场"照片。生成的图是假的，会被当成证据。
- 生成数据图、地图、流程图、图标。图表用原生图表，示意图用形状。
- 非预期拉伸导致主体变形。边框、圆角、阴影和相框可按用途使用，检查是否抢过主体。
- 局部插图的边界或纸色形成意外拼缝；改裁切、边距或采用有意的拼贴处理。
- 图片放在文字后面加（z 序在上）：会把字挡住，`check_slide` 会报 "hidden under"。图片放在 elements 第一个。

写实的照片如果画的是现实里存在的东西（某种动物、某个地方），在图注或出处里注明"示意图，AI 生成"。版画、插画一看就不是实拍，不用注。

## 5. 检查

- 生成后先看每一张图（读图片文件，或者放上页面后 `render_slide`）：手指、肢体、器物的结构对不对，有没有冒出字，留白在不在说好的位置。不对就改提示词重生。同名文件不会被覆盖，新图存成 `-2`，用新的那张。
- `render_slide` 看字压在图上清不清楚。`score_design` 不算图片上文字的对比度（图的颜色不确定），要自己看。不清楚就把字挪到留白里、裁切图片（`crop`），或者在字下面垫遮罩或色块。
- 图片按原尺寸嵌进文稿，每张 1–3 MB。稿子要发给别人时，提醒用户可以在 PowerPoint 里"压缩图片"。
- 图存在稿子旁边的 `images` 文件夹里。稿子还没保存时，先问用户存在哪，或者用当前工作目录。
