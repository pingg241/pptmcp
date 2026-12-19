"""Replay a dry-run plan (pptmcp tool calls) into a static .pptx that looks close to what PowerPoint would draw:
theme colors and fonts, slide backgrounds, solid / linear / radial / pattern fills with transparency,
soft edges, elevation shadows, rotation, adjustments, light-markdown text, charts and tables.
Pictures are drawn as neutral placeholders (the dry run has no real images), the same way for every condition.
Animations and transitions are ignored: this renderer is for comparing the static look.

Usage: python3 render.py PLAN.json OUT.pptx [--old-shadow] [--default-outline]
  --old-shadow       draw `shadow: true` the way the tools did before `elevation` existed (hard shadow, no blur).
  --default-outline  give shapes without lineColor/lineWidth/lineDash PowerPoint's default theme outline
                     (accent1 at 50% shade, 1pt), the way add_element drew them before this change."""
import copy, json, re, sys
from lxml import etree
from pptx import Presentation
from pptx.util import Pt, Emu
from pptx.dml.color import RGBColor
from pptx.enum.shapes import MSO_SHAPE, MSO_CONNECTOR
from pptx.chart.data import CategoryChartData
from pptx.enum.chart import XL_CHART_TYPE, XL_LEGEND_POSITION

A = "http://schemas.openxmlformats.org/drawingml/2006/main"
PNS = "http://schemas.openxmlformats.org/presentationml/2006/main"
NS = 'xmlns:a="%s"' % A
EMU = 12700

SLOT = {"dark1": "dk1", "light1": "lt1", "dark2": "dk2", "light2": "lt2", "text1": "dk1", "background1": "lt1",
        "text2": "dk2", "background2": "lt2", **{f"accent{i}": f"accent{i}" for i in range(1, 7)}}
DEFAULT_THEME = {"dark1": "000000", "light1": "FFFFFF", "dark2": "44546A", "light2": "E7E6E6", "accent1": "4472C4",
                 "accent2": "ED7D31", "accent3": "A5A5A5", "accent4": "FFC000", "accent5": "5B9BD5", "accent6": "70AD47"}
PATTERNS = {"5percent": "pct5", "10percent": "pct10", "20percent": "pct20", "25percent": "pct25", "smallgrid": "smGrid",
            "largegrid": "lgGrid", "dottedgrid": "dotGrid", "dotteddiamond": "dotDmnd", "lighthorizontal": "ltHorz",
            "narrowhorizontal": "narHorz", "lightvertical": "ltVert", "narrowvertical": "narVert",
            "lightupwarddiagonal": "ltUpDiag", "lightdownwarddiagonal": "ltDnDiag", "smallcheckerboard": "smCheck",
            "smallconfetti": "smConfetti", "horizontal": "horz", "vertical": "vert", "cross": "cross"}
SHAPES = {m.name.replace("_", "").lower(): m for m in MSO_SHAPE}
SHAPES.update({"ellipse": MSO_SHAPE.OVAL, "can": MSO_SHAPE.CAN, "pentagonarrow": MSO_SHAPE.PENTAGON, "triangle": MSO_SHAPE.ISOSCELES_TRIANGLE,
               "parallelogram": MSO_SHAPE.PARALLELOGRAM, "blockarc": MSO_SHAPE.BLOCK_ARC, "roundedrectangle": MSO_SHAPE.ROUNDED_RECTANGLE,
               "star": MSO_SHAPE.STAR_5_POINT, "callout": MSO_SHAPE.RECTANGULAR_CALLOUT, "rightarrow": MSO_SHAPE.RIGHT_ARROW})
CHARTS = {"column": XL_CHART_TYPE.COLUMN_CLUSTERED, "bar": XL_CHART_TYPE.BAR_CLUSTERED, "line": XL_CHART_TYPE.LINE_MARKERS,
          "pie": XL_CHART_TYPE.PIE, "doughnut": XL_CHART_TYPE.DOUGHNUT, "area": XL_CHART_TYPE.AREA,
          "stackedcolumn": XL_CHART_TYPE.COLUMN_STACKED, "stackedbar": XL_CHART_TYPE.BAR_STACKED,
          "stackedbar100": XL_CHART_TYPE.BAR_STACKED_100, "stackedcolumn100": XL_CHART_TYPE.COLUMN_STACKED_100}
# elevation 0–4: (offsetY pt, blur pt, size %, transparency) — same table as src/PptMcp/Builders/Elevation.cs
ELEVATION = [None, (1, 3, 100, .80), (4, 10, 100, .82), (10, 24, 96, .85), (20, 40, 92, .86)]
BLANK = {"空白", "blank", "7", "仅标题空白"}
TITLE_ONLY = {"仅标题", "titleonly", "title only", "6"}


def norm(s):
    return str(s or "").replace(" ", "").replace("_", "").lower()


class Deck:
    def __init__(self):
        self.theme = dict(DEFAULT_THEME)
        self.fonts = {}
        self.slides, self.notes = [], []
        self.title_box = {"left": 60, "top": 30, "width": 840, "height": 70, "size": 36, "bold": True, "anchor": "bottom"}

    # ---------- replay
    def apply(self, c):
        f = getattr(self, "t_" + str(c.get("tool")), None)
        if f:
            try:
                f(c)
            except Exception as e:
                self.notes.append(f"{c.get('tool')}: {e!r}")

    def t_set_theme(self, c):
        for k, v in (c.get("colors") or {}).items():
            if k in DEFAULT_THEME and isinstance(v, str):
                self.theme[k] = v.lstrip("#").upper()
        self.fonts.update(c.get("fonts") or {})

    def slide(self, n):
        return self.slides[n - 1]

    def t_build_slide(self, c):
        if c.get("slide"):
            s = self.slide(c["slide"])
            if c.get("clear"):
                s["elements"] = []
        else:
            s = {"layout": None, "title": None, "body": None, "background": None, "elements": [], "title_over": {}}
            pos = c.get("position")
            self.slides.insert(pos - 1, s) if pos else self.slides.append(s)
        for k in ("layout", "title", "body", "background"):
            if c.get(k) is not None:
                s[k] = c[k]
        for e in c.get("elements") or []:
            s["elements"].append(copy.deepcopy(e))

    def t_add_slide(self, c):
        self.t_build_slide({"layout": c.get("layout"), "title": c.get("title"), "position": c.get("position")})

    def t_duplicate_slide(self, c):
        n = c["slide"]
        self.slides.insert(c.get("position") or n, copy.deepcopy(self.slide(n)))

    def t_delete_slide(self, c):
        del self.slides[c["slide"] - 1]

    def t_move_slide(self, c):
        s = self.slides.pop(c["slide"] - 1)
        self.slides.insert(c.get("position", c.get("to")) - 1, s)

    def t_update_slide(self, c):
        for n in str(c.get("slides", c.get("slide", ""))).split(","):
            if n.strip().isdigit() and c.get("background"):
                self.slide(int(n))["background"] = c["background"]

    def find(self, c):
        s = self.slide(c["slide"])
        for e in s["elements"]:
            if e.get("name") == c.get("shapeName"):
                return e
        self.notes.append(f"slide {c['slide']}: shape {c.get('shapeName')!r} not found")

    def t_update_shape(self, c):
        e = self.find(c)
        if e is not None:
            e.update({k: v for k, v in c.items() if k not in ("tool", "slide", "shapeName", "shapeId")})

    def t_set_text(self, c):
        self.t_update_shape(c)

    def t_add_shape(self, c):
        self.slide(c["slide"])["elements"].append({k: v for k, v in c.items() if k not in ("tool", "slide")})

    def t_arrange_shapes(self, c):
        if norm(c.get("action")) in ("aligncenter", "centerhorizontally") and c.get("relativeToSlide"):
            for name in c.get("shapeNames") or []:
                e = self.find(dict(c, shapeName=name))
                if e is not None:
                    e["left"] = (960 - e.get("width", 0)) / 2

    def t_com_invoke(self, c):
        path, v = c.get("path", ""), c.get("value")
        if c.get("action") != "set":
            return
        m = re.match(r"SlideMaster\.Shapes\.Placeholders\(1\)\.(.+)$", path)
        target = self.title_box
        if not m:
            m = re.match(r"Slides\((\d+)\)\.Shapes\.Title\.(.+)$", path)
            if m:
                target = self.slide(int(m.group(1)))["title_over"]
                key = m.group(2)
            else:
                self.notes.append("com_invoke not drawn: " + path)
                return
        else:
            key = m.group(1)
        k = {"Left": "left", "Top": "top", "Width": "width", "Height": "height", "TextFrame2.TextRange.Font.Size": "size",
             "TextFrame2.TextRange.Font.Bold": "bold", "TextFrame2.VerticalAnchor": "anchor"}.get(key)
        if k == "bold":
            v = v == -1
        elif k == "anchor":
            v = {1: "top", 3: "middle", 4: "bottom"}.get(v, "top")
        if k:
            target[k] = v

    # ---------- colors and fills
    def rgb(self, name):
        name = name.strip()
        if name.startswith("#"):
            return name[1:].upper()
        return self.theme.get(name, self.theme.get(SLOT.get(name, ""), "888888")) if name in self.theme else "888888"

    def clr(self, spec, alpha_extra=None):
        """spec like 'accent1@0.4' or '#112233' → <a:srgbClr> xml"""
        name, _, t = spec.partition("@")
        t = float(t) if t else (alpha_extra or 0)
        alpha = '<a:alpha val="%d"/>' % round((1 - t) * 100000) if t else ""
        return '<a:srgbClr val="%s">%s</a:srgbClr>' % (self.rgb(name), alpha)

    def fill_xml(self, spec, transparency=None):
        if spec is None:
            return None
        spec = str(spec).strip()
        if spec in ("none", ""):
            return "<a:noFill/>"
        if spec.lower().startswith("pattern:"):
            parts = spec[8:].split(",")
            prst = PATTERNS.get(norm(parts[0]), parts[0][:1].lower() + parts[0][1:])
            fg, bg = (parts + ["dark1", "light1"])[1:3]
            return '<a:pattFill prst="%s"><a:fgClr>%s</a:fgClr><a:bgClr>%s</a:bgClr></a:pattFill>' % (prst, self.clr(fg), self.clr(bg))
        if re.match(r"^[A-Za-z]:[/\\]|^/", spec):
            return self.picture_fill()
        radial = spec.lower().startswith("radial:")
        parts = [p.strip() for p in (spec[7:] if radial else spec).split(",") if p.strip()]
        angle = None
        if not radial and len(parts) > 2 and re.fullmatch(r"-?\d+(\.\d+)?", parts[-1]):
            angle = float(parts.pop())
        if len(parts) == 1:
            return "<a:solidFill>%s</a:solidFill>" % self.clr(parts[0], transparency)
        stops = "".join('<a:gs pos="%d">%s</a:gs>' % (round(i * 100000 / (len(parts) - 1)), self.clr(p, transparency)) for i, p in enumerate(parts))
        if radial:
            shade = '<a:path path="circle"><a:fillToRect l="50000" t="50000" r="50000" b="50000"/></a:path>'
        else:
            shade = '<a:lin ang="%d" scaled="0"/>' % round((angle if angle is not None else 90) * 60000)
        return '<a:gradFill rotWithShape="1"><a:gsLst>%s</a:gsLst>%s</a:gradFill>' % (stops, shade)

    def picture_fill(self):
        # stand-in for a photo: a soft two-tone gradient, identical for every condition
        return ('<a:gradFill rotWithShape="1"><a:gsLst><a:gs pos="0"><a:srgbClr val="8C96A0"/></a:gs>'
                '<a:gs pos="100000"><a:srgbClr val="C9CFD5"/></a:gs></a:gsLst><a:lin ang="5400000" scaled="0"/></a:gradFill>')


# ---------- rendering
class Renderer:
    def __init__(self, deck, old_shadow, default_outline=False):
        self.d, self.old_shadow, self.default_outline = deck, old_shadow, default_outline

    def render(self, out):
        prs = Presentation()
        prs.slide_width, prs.slide_height = Emu(960 * EMU), Emu(540 * EMU)
        self.patch_theme(prs)
        for s in self.d.slides:
            slide = prs.slides.add_slide(prs.slide_layouts[6])
            self.background(slide, s.get("background"))
            lay = norm(s.get("layout"))
            placeholders = []
            if s.get("title") and lay not in BLANK:
                placeholders.append(self.title(slide, s))
            if s.get("body") and lay not in BLANK and lay not in TITLE_ONLY:
                body = slide.shapes.add_textbox(Pt(60), Pt(130), Pt(840), Pt(370))
                self.text_shape(body, {"text": s["body"], "fontSize": 20})
                placeholders.append(body)
            for e in s["elements"]:
                try:
                    self.element(slide, e)
                except Exception as ex:
                    self.d.notes.append(f"element {e.get('name')}: {ex!r}")
                # like ElementBuilder: a Decor element sends the slide's placeholders back to the front
                if str(e.get("name", "")).startswith(("Decor ", "!!Decor ")):
                    tree = slide.shapes._spTree
                    for ph in placeholders:
                        if ph is not None:
                            tree.remove(ph._element); tree.append(ph._element)
        prs.save(out)

    def patch_theme(self, prs):
        master = prs.slide_masters[0]
        theme_part = [r.target_part for r in master.part.rels.values() if r.reltype.endswith("/theme")][0]
        root = etree.fromstring(theme_part.blob)
        cs = root.find(".//{%s}clrScheme" % A)
        for k, v in self.d.theme.items():
            el = cs.find("{%s}%s" % (A, SLOT[k]))
            if el is not None:
                for ch in list(el):
                    el.remove(ch)
                etree.SubElement(el, "{%s}srgbClr" % A, val=v)
        fs = root.find(".//{%s}fontScheme" % A)
        f = self.d.fonts
        for group, lat, ea in (("majorFont", "majorLatin", "majorEastAsian"), ("minorFont", "minorLatin", "minorEastAsian")):
            g = fs.find("{%s}%s" % (A, group))
            if f.get(lat):
                g.find("{%s}latin" % A).set("typeface", f[lat])
            if f.get(ea):
                g.find("{%s}ea" % A).set("typeface", f[ea])
        theme_part._blob = etree.tostring(root, xml_declaration=True, encoding="UTF-8", standalone=True)

    def background(self, slide, spec):
        if not spec:
            return
        fx = self.d.fill_xml(spec)
        cSld = slide._element.find("{%s}cSld" % PNS)
        bg = etree.fromstring('<p:bg xmlns:p="%s" %s><p:bgPr>%s<a:effectLst/></p:bgPr></p:bg>' % (PNS, NS, fx))
        cSld.insert(0, bg)

    def title(self, slide, s):
        b = dict(self.d.title_box, **s.get("title_over", {}))
        if b["left"] < -100:
            return
        tb = slide.shapes.add_textbox(Pt(b["left"]), Pt(b["top"]), Pt(b["width"]), Pt(b["height"]))
        self.text_shape(tb, {"text": s["title"], "fontSize": b["size"], "bold": b.get("bold", True), "verticalAnchor": b.get("anchor", "bottom"),
                             "margins": "0", "font": "major"})
        return tb

    def element(self, slide, e):
        t = norm(e.get("type"))
        L, T, W, H = (float(e.get(k, d)) for k, d in (("left", 60), ("top", 120), ("width", 300), ("height", 80)))
        if t in ("line", "arrow", "connector"):
            sh = slide.shapes.add_connector(MSO_CONNECTOR.STRAIGHT, Pt(L), Pt(T), Pt(L + W), Pt(T + H))
            ln = self.line_xml(e.get("lineColor") or e.get("color") or "dark2", e.get("lineWidth", 1.5), e.get("lineDash"),
                               head=norm(e.get("arrowheads")) in ("start", "both"),
                               tail=(t == "arrow" and norm(e.get("arrowheads")) not in ("start", "none")) or norm(e.get("arrowheads")) in ("end", "both"))
            spPr = sh._element.spPr
            for old in spPr.findall("{%s}ln" % A):
                spPr.remove(old)
            spPr.append(etree.fromstring(ln))
            return
        if t == "chart":
            return self.chart(slide, e, L, T, W, H)
        if t == "table":
            return self.table(slide, e, L, T, W, H)
        if t in ("text", "title", "body"):
            sh = slide.shapes.add_textbox(Pt(L), Pt(T), Pt(W), Pt(H))
            if e.get("fillColor") or e.get("lineColor") or e.get("elevation") or e.get("shadow"):
                self.paint(sh, e, default_fill=None)
            self.text_shape(sh, e)
        else:
            kind = MSO_SHAPE.RECTANGLE
            if t == "shape":
                kind = SHAPES.get(norm(e.get("shapeType")) or "rectangle", MSO_SHAPE.RECTANGLE)
                if norm(e.get("shapeType")) not in SHAPES and e.get("shapeType"):
                    self.d.notes.append(f"shapeType {e.get('shapeType')} drawn as rectangle")
            sh = slide.shapes.add_shape(kind, Pt(L), Pt(T), Pt(W), Pt(H))
            adj = e.get("adjustments")
            if isinstance(adj, list):
                for i, v in enumerate(adj):
                    if i < len(sh.adjustments):
                        sh.adjustments[i] = v
            if t == "image" or (t in ("media", "smartart", "icon")):
                e = dict(e, fillColor=e.get("fillColor") or "C:/placeholder.png")
            self.paint(sh, e, default_fill="accent1", theme_outline=self.default_outline and t == "shape")
            if e.get("text"):
                self.text_shape(sh, dict({"verticalAnchor": "middle", "align": "center"}, **e))
            elif t == "image":
                self.text_shape(sh, {"text": "图片：" + re.split(r"[/\\]", e.get("path", ""))[-1], "fontSize": 10, "color": "#FFFFFF",
                                     "verticalAnchor": "bottom", "align": "left"})
        if e.get("rotation"):
            sh.rotation = float(e["rotation"])

    def line_xml(self, color, width, dash=None, head=False, tail=False):
        if color == "none":
            return "<a:ln %s><a:noFill/></a:ln>" % NS
        d = {"dash": "dash", "dot": "sysDot", "rounddot": "sysDot", "longdash": "lgDash", "dashdot": "dashDot"}.get(norm(dash))
        return '<a:ln %s w="%d"><a:solidFill>%s</a:solidFill>%s%s%s</a:ln>' % (
            NS, round(float(width) * EMU), self.d.clr(color), '<a:prstDash val="%s"/>' % d if d else "",
            '<a:headEnd type="triangle"/>' if head else "", '<a:tailEnd type="triangle"/>' if tail else "")

    def paint(self, sh, e, default_fill, theme_outline=False):
        el = sh._element
        style = el.find("{%s}style" % PNS)
        if style is not None:
            el.remove(style)
        spPr = el.spPr
        for tag in ("noFill", "solidFill", "gradFill", "pattFill", "blipFill", "ln", "effectLst"):
            for old in spPr.findall("{%s}%s" % (A, tag)):
                spPr.remove(old)
        fill = e.get("fillColor", default_fill)
        fx = self.d.fill_xml(fill, e.get("transparency")) if fill is not None else "<a:noFill/>"
        spPr.append(etree.fromstring("<w %s>%s</w>" % (NS, fx))[0])
        lc = e.get("lineColor")
        if theme_outline and lc is None and e.get("lineWidth") is None and e.get("lineDash") is None:
            r, g, b = (int(self.d.rgb("accent1")[i:i + 2], 16) // 2 for i in (0, 2, 4))
            lc = "#%02X%02X%02X" % (r, g, b)
        if lc and lc != "none":
            spPr.append(etree.fromstring(self.line_xml(lc, e.get("lineWidth", 1), e.get("lineDash"))))
        else:
            spPr.append(etree.fromstring("<a:ln %s><a:noFill/></a:ln>" % NS))
        eff = []
        lvl = e.get("elevation")
        if lvl is None and e.get("shadow") is not None:
            lvl = "hard" if (e["shadow"] and self.old_shadow) else (2 if e["shadow"] else 0)
        if lvl is not None and str(lvl) == "5":
            eff.append('<a:outerShdw blurRad="0" dist="%d" dir="2700000" algn="tl" rotWithShape="0"><a:srgbClr val="000000"><a:alpha val="90000"/></a:srgbClr></a:outerShdw>' % round(6 * 1.4142 * EMU))
        elif lvl == "hard":
            eff.append('<a:outerShdw blurRad="0" dist="%d" dir="2700000" algn="tl" rotWithShape="0"><a:srgbClr val="000000"><a:alpha val="50000"/></a:srgbClr></a:outerShdw>' % (3 * EMU))
        elif lvl:
            oy, blur, size, tr = ELEVATION[int(lvl)]
            eff.append('<a:outerShdw blurRad="%d" dist="%d" dir="5400000" sx="%d" sy="%d" algn="t" rotWithShape="0"><a:srgbClr val="000000"><a:alpha val="%d"/></a:srgbClr></a:outerShdw>'
                       % (blur * EMU, oy * EMU, size * 1000, size * 1000, round((1 - tr) * 100000)))
        if e.get("softEdge"):
            eff.append('<a:softEdge rad="%d"/>' % round(float(e["softEdge"]) * EMU))
        if eff:
            spPr.append(etree.fromstring("<a:effectLst %s>%s</a:effectLst>" % (NS, "".join(eff))))

    # ---------- text
    def runs(self, text):
        """light markdown spans → [(text, {bold, italic, color, size, strike})]"""
        out = []

        def walk(s, attrs):
            i = 0
            buf = ""
            while i < len(s):
                if s.startswith("**", i):
                    if buf: out.append((buf, dict(attrs))); buf = ""
                    j = s.find("**", i + 2)
                    if j < 0: buf += s[i:]; break
                    walk(s[i + 2:j], dict(attrs, bold=True)); i = j + 2; continue
                if s[i] == "[":
                    depth, j = 0, i
                    while j < len(s):
                        depth += s[j] == "["; depth -= s[j] == "]"
                        if depth == 0: break
                        j += 1
                    if j < len(s) - 1 and s[j + 1] in "{(":
                        close = s.find("}" if s[j + 1] == "{" else ")", j)
                        if close > 0:
                            if buf: out.append((buf, dict(attrs))); buf = ""
                            a = dict(attrs)
                            if s[j + 1] == "{":
                                for tok in s[j + 2:close].split():
                                    k, _, v = tok.partition("=")
                                    if k == "color": a["color"] = v
                                    elif k == "size": a["size"] = float(v)
                                    elif k == "s": a["strike"] = True
                                    elif k in ("sup", "sub"): a["size"] = (a.get("size") or 0) * 0.6 or None
                            walk(s[i + 1:j], a); i = close + 1; continue
                if s[i] == "*" and s.find("*", i + 1) > 0:
                    if buf: out.append((buf, dict(attrs))); buf = ""
                    j = s.find("*", i + 1)
                    walk(s[i + 1:j], dict(attrs, italic=True)); i = j + 1; continue
                buf += s[i]; i += 1
            if buf: out.append((buf, dict(attrs)))

        walk(text, {})
        return out

    def text_shape(self, sh, e):
        tf = sh.text_frame
        tf.word_wrap = True
        bodyPr = tf._txBody.find("{%s}bodyPr" % A)
        m = str(e.get("margins", "")).replace(" ", "")
        if m:
            vals = [float(x) for x in m.split(",")]
            vals = vals * 4 if len(vals) == 1 else (vals + vals)[:4]
            for k, v in zip(("lIns", "tIns", "rIns", "bIns"), vals):
                bodyPr.set(k, str(round(v * EMU)))
        anchor = {"top": "t", "middle": "ctr", "center": "ctr", "bottom": "b"}.get(norm(e.get("verticalAnchor")))
        if anchor:
            bodyPr.set("anchor", anchor)
        size = float(e.get("fontSize") or 18)
        base_color = e.get("color") or "dark1"
        font = e.get("fontName")
        lines = [l for l in re.split(r"\r?\n|\v", str(e.get("text", "")))]
        for idx, line in enumerate(lines):
            p = tf.paragraphs[0] if idx == 0 else tf.add_paragraph()
            stripped = line.lstrip(" ")
            level = (len(line) - len(stripped)) // 2
            bullet = re.match(r"^(- |\d+\. )", stripped)
            if bullet:
                stripped = ("• " if bullet.group(1) == "- " else bullet.group(1)) + stripped[len(bullet.group(1)):]
            pPr = p._p.get_or_add_pPr()
            if level:
                pPr.set("marL", str(level * 18 * EMU))
            al = {"left": "l", "center": "ctr", "right": "r", "justify": "just"}.get(norm(e.get("align")))
            if al:
                pPr.set("algn", al)
            if e.get("lineSpacing"):
                ls = etree.SubElement(pPr, "{%s}lnSpc" % A)
                etree.SubElement(ls, "{%s}spcPct" % A, val=str(round(float(e["lineSpacing"]) * 100000)))
            if e.get("spaceAfter"):
                sa = etree.SubElement(pPr, "{%s}spcAft" % A)
                etree.SubElement(sa, "{%s}spcPts" % A, val=str(round(float(e["spaceAfter"]) * 100)))
            for text, a in self.runs(stripped) or [("", {})]:
                r = p.add_run()
                r.text = text
                f = r.font
                f.size = Pt(a.get("size") or size)
                f.bold = bool(a.get("bold") or e.get("bold"))
                if a.get("italic") or e.get("italic"):
                    f.italic = True
                f.color.rgb = RGBColor.from_string(self.d.rgb((a.get("color") or base_color).split("@")[0]))
                if font:
                    f.name = font
                    rPr = r._r.get_or_add_rPr()
                    etree.SubElement(rPr, "{%s}ea" % A, typeface=font)
                elif e.get("font") == "major":
                    rPr = r._r.get_or_add_rPr()
                    etree.SubElement(rPr, "{%s}latin" % A, typeface="+mj-lt")
                    etree.SubElement(rPr, "{%s}ea" % A, typeface="+mj-ea")
                if a.get("strike"):
                    r._r.get_or_add_rPr().set("strike", "sngStrike")

    # ---------- charts and tables
    def chart(self, slide, e, L, T, W, H):
        ct = norm(e.get("chartType"))
        data = CategoryChartData()
        data.categories = e.get("categories") or ["A"]
        for s in e.get("series") or []:
            data.add_series(s.get("name", ""), [v if v is not None else 0 for v in s.get("values", [])])
        gf = slide.shapes.add_chart(CHARTS.get(ct, XL_CHART_TYPE.COLUMN_CLUSTERED), Pt(L), Pt(T), Pt(W), Pt(H), data)
        ch = gf.chart
        ch.font.size = Pt(12)
        ch.font.color.rgb = RGBColor.from_string(self.d.rgb("dark2"))
        ch.has_title = bool(e.get("chartTitle"))
        if ch.has_title:
            ch.chart_title.text_frame.text = str(e["chartTitle"])
        leg = norm(e.get("legend"))
        ch.has_legend = leg not in ("none", "")
        if ch.has_legend:
            ch.legend.position = {"top": XL_LEGEND_POSITION.TOP, "right": XL_LEGEND_POSITION.RIGHT, "left": XL_LEGEND_POSITION.LEFT}.get(leg, XL_LEGEND_POSITION.BOTTOM)
            ch.legend.include_in_layout = False
        plot = ch.plots[0]
        if e.get("dataLabels"):
            plot.has_data_labels = True
            plot.data_labels.font.size = Pt(12)
        if e.get("gapWidth") is not None and hasattr(plot, "gap_width"):
            plot.gap_width = int(e["gapWidth"])
        try:
            va = ch.value_axis
            va.has_major_gridlines = bool(e.get("gridlines"))
            if norm(e.get("valueAxis")) in ("none", "hidden", "false"):
                va.visible = False
        except Exception:
            pass
        for s, spec in zip(plot.series, e.get("series") or []):
            if spec.get("color"):
                s.format.fill.solid(); s.format.fill.fore_color.rgb = RGBColor.from_string(self.d.rgb(spec["color"].split("@")[0]))
                if ct == "line":
                    s.format.line.color.rgb = RGBColor.from_string(self.d.rgb(spec["color"].split("@")[0]))
            for i, pc in enumerate(spec.get("pointColors") or []):
                if pc:
                    pt = s.points[i]
                    pt.format.fill.solid(); pt.format.fill.fore_color.rgb = RGBColor.from_string(self.d.rgb(pc.split("@")[0]))
        if ct in ("pie", "doughnut") and not any(s.get("pointColors") for s in e.get("series") or []):
            for i, pt in enumerate(plot.series[0].points):
                pt.format.fill.solid(); pt.format.fill.fore_color.rgb = RGBColor.from_string(self.d.rgb(f"accent{i % 6 + 1}"))

    def table(self, slide, e, L, T, W, H):
        rows = e.get("rows") or [[""]]
        cols = max(len(r) for r in rows)
        rh = float(e.get("fontSize", 16)) * 2.2
        gf = slide.shapes.add_table(len(rows), cols, Pt(L), Pt(T), Pt(W), Pt(rh * len(rows)))
        tbl = gf.table
        tblPr = tbl._tbl.tblPr
        for k in ("firstRow", "bandRow"):
            tblPr.set(k, "0")
        sid = tblPr.find("{%s}tableStyleId" % A)
        if sid is not None:
            sid.text = "{2D5ABB26-0587-4C30-8999-92F81FD0307C}"  # "No Style, No Grid"
        for j, w in enumerate(e.get("columnWidths") or []):
            if j < cols:
                tbl.columns[j].width = Pt(w)
        for i, r in enumerate(rows):
            for j in range(cols):
                cell = tbl.cell(i, j)
                cell.fill.background()
                self.text_shape_cell(cell, str(r[j]) if j < len(r) else "", e, header=(i == 0 and e.get("headerRow", True)),
                                     align=(e.get("columnAligns") or [None] * cols)[j] if j < len(e.get("columnAligns") or []) else None)

    def text_shape_cell(self, cell, text, e, header, align):
        tf = cell.text_frame
        p = tf.paragraphs[0]
        for t, a in self.runs(text) or [("", {})]:
            r = p.add_run(); r.text = t
            r.font.size = Pt(e.get("fontSize", 16)); r.font.bold = bool(header or a.get("bold"))
            r.font.color.rgb = RGBColor.from_string(self.d.rgb((a.get("color") or ("dark1" if header else "dark2")).split("@")[0]))
        if align:
            p._p.get_or_add_pPr().set("algn", {"left": "l", "center": "ctr", "right": "r"}.get(norm(align), "l"))


def main():
    plan, out = sys.argv[1], sys.argv[2]
    deck = Deck()
    for c in json.load(open(plan, encoding="utf-8")):
        deck.apply(c)
    Renderer(deck, "--old-shadow" in sys.argv, "--default-outline" in sys.argv).render(out)
    for n in deck.notes:
        print("note:", n)


if __name__ == "__main__":
    main()
