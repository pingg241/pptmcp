"""Render a dry-run plan (pptmcp tool calls) into a .pptx with real p:timing animations and transitions,
so the result can be opened and played in PowerPoint.  Approximations are listed in the returned notes.
Usage: python3 to_pptx.py PLAN.json OUT.pptx"""
import json, re, sys
from lxml import etree
from pptx import Presentation
from pptx.util import Pt, Emu
from pptx.dml.color import RGBColor
from pptx.enum.shapes import MSO_SHAPE, MSO_CONNECTOR
from pptx.chart.data import CategoryChartData
from pptx.enum.chart import XL_CHART_TYPE
sys.path.insert(0, __file__.rsplit('/', 1)[0])
import sim

P = "http://schemas.openxmlformats.org/presentationml/2006/main"
NSDECL = ('xmlns:p="%s" xmlns:a="http://schemas.openxmlformats.org/drawingml/2006/main" '
          'xmlns:r="http://schemas.openxmlformats.org/officeDocument/2006/relationships"' % P)

DEFAULT_THEME = {"dark1": "1F2329", "light1": "FFFFFF", "dark2": "4A5560", "light2": "E7EBEE",
                 "accent1": "2F6FDE", "accent2": "E0703A", "accent3": "3BA272", "accent4": "9AA4AC", "accent5": "7B61C9", "accent6": "C9A227"}
SHAPES = {"rectangle": MSO_SHAPE.RECTANGLE, "roundedrectangle": MSO_SHAPE.ROUNDED_RECTANGLE, "ellipse": MSO_SHAPE.OVAL, "oval": MSO_SHAPE.OVAL,
          "triangle": MSO_SHAPE.ISOSCELES_TRIANGLE, "diamond": MSO_SHAPE.DIAMOND, "hexagon": MSO_SHAPE.HEXAGON, "pentagonarrow": MSO_SHAPE.PENTAGON,
          "chevron": MSO_SHAPE.CHEVRON, "rightarrow": MSO_SHAPE.RIGHT_ARROW, "leftarrow": MSO_SHAPE.LEFT_ARROW, "uparrow": MSO_SHAPE.UP_ARROW,
          "downarrow": MSO_SHAPE.DOWN_ARROW, "star": MSO_SHAPE.STAR_5_POINT, "callout": MSO_SHAPE.RECTANGULAR_CALLOUT, "arc": MSO_SHAPE.ARC,
          "donut": MSO_SHAPE.DONUT, "pie": MSO_SHAPE.PIE, "cylinder": MSO_SHAPE.CAN, "can": MSO_SHAPE.CAN, "flowchartmagneticdisk": MSO_SHAPE.FLOWCHART_MAGNETIC_DISK}
CHARTS = {"column": XL_CHART_TYPE.COLUMN_CLUSTERED, "bar": XL_CHART_TYPE.BAR_CLUSTERED, "line": XL_CHART_TYPE.LINE_MARKERS,
          "pie": XL_CHART_TYPE.PIE, "doughnut": XL_CHART_TYPE.DOUGHNUT, "area": XL_CHART_TYPE.AREA,
          "stackedcolumn": XL_CHART_TYPE.COLUMN_STACKED, "stackedbar": XL_CHART_TYPE.BAR_STACKED, "radar": XL_CHART_TYPE.RADAR}


def plain(text):
    text = re.sub(r"\[([^\]]*)\]\{[^}]*\}", r"\1", text or "")
    text = re.sub(r"\[([^\]]*)\]\([^)]*\)", r"\1", text)
    return text.replace("**", "").replace("*", "")


class Renderer:
    def __init__(self, deck, theme):
        self.deck, self.theme, self.notes = deck, theme, []

    def color(self, c):
        if not c or not isinstance(c, str) or c == "none":
            return None
        c = c.split("@")[0].split(",")[0].replace("radial:", "")
        if c.startswith("#") and len(c) == 7:
            return RGBColor.from_string(c[1:].upper())
        return RGBColor.from_string(self.theme.get(c, "888888"))

    def render(self, out):
        prs = Presentation()
        prs.slide_width, prs.slide_height = Emu(12192000), Emu(6858000)
        for s in self.deck.slides:
            slide = prs.slides.add_slide(prs.slide_layouts[6])
            ids = {}
            bg = self.color(s.get("background"))
            if bg is not None:
                slide.background.fill.solid(); slide.background.fill.fore_color.rgb = bg
            for x in s["shapes"]:
                sh = self.shape(slide, x)
                if sh is not None:
                    ids[x.get("name")] = (sh.shape_id, x, sh)
            if s.get("notes"):
                slide.notes_slide.notes_text_frame.text = s["notes"]
            self.transition(slide, s)
            self.timing(slide, s, ids)
        prs.save(out)

    def shape(self, slide, x):
        t = x.get("type")
        L, T = x.get("left", 60), x.get("top", 40 if x.get("isTitle") else 140)
        W, H = x.get("width", 840), x.get("height", 60 if x.get("isTitle") else 80)
        if x.get("isTitle"):
            L, T, W, H = 60, 30, 840, 70
        try:
            if t in ("line", "arrow"):
                sh = slide.shapes.add_connector(MSO_CONNECTOR.STRAIGHT, Pt(L), Pt(T), Pt(L + W), Pt(T + H))
                lc = self.color(x.get("lineColor") or x.get("color") or "dark2")
                if lc is not None: sh.line.color.rgb = lc
                sh.line.width = Pt(x.get("lineWidth", 2))
                if t == "arrow":
                    ln = sh.line._get_or_add_ln()
                    ln.append(etree.fromstring('<a:tailEnd xmlns:a="http://schemas.openxmlformats.org/drawingml/2006/main" type="triangle"/>'))
            elif t == "chart":
                ct = sim.norm(x.get("chartType"))
                data = CategoryChartData()
                data.categories = x.get("categories") or ["A"]
                for ser in x.get("series") or [{"name": "S", "values": [1]}]:
                    data.add_series(ser.get("name", "S"), [v if v is not None else 0 for v in ser.get("values", [])])
                if ct not in CHARTS: self.notes.append(f"chart type {ct} drawn as column")
                sh = slide.shapes.add_chart(CHARTS.get(ct, XL_CHART_TYPE.COLUMN_CLUSTERED), Pt(L), Pt(T), Pt(W), Pt(H), data).chart
                sh = slide.shapes[-1]
            elif t == "table" and x.get("rows"):
                rows = x["rows"]; cols = max(len(r) for r in rows)
                sh = slide.shapes.add_table(len(rows), cols, Pt(L), Pt(T), Pt(W), Pt(H))
                for i, r in enumerate(rows):
                    for j, v in enumerate(r):
                        sh.table.cell(i, j).text = plain(str(v))
            else:
                kind = MSO_SHAPE.RECTANGLE
                if t == "shape":
                    kind = SHAPES.get(sim.norm(x.get("shapeType")) or "rectangle", MSO_SHAPE.RECTANGLE)
                if t in ("text", "title", "body"):
                    sh = slide.shapes.add_textbox(Pt(L), Pt(T), Pt(W), Pt(H))
                else:
                    sh = slide.shapes.add_shape(kind, Pt(L), Pt(T), Pt(W), Pt(H))
                    fc = self.color(x.get("fillColor") or ("light2" if t in ("image", "media", "smartart") else None))
                    if fc is not None:
                        sh.fill.solid(); sh.fill.fore_color.rgb = fc
                    elif x.get("fillColor") == "none" or t == "shape" and not x.get("fillColor"):
                        sh.fill.background() if x.get("fillColor") == "none" else None
                    lc = self.color(x.get("lineColor"))
                    if lc is not None: sh.line.color.rgb = lc
                    elif x.get("lineColor") == "none" or t != "shape": sh.line.fill.background()
                text = x.get("text") or ("[图片] " + x.get("path", "") if t == "image" else "[" + t + "]" if t in ("media", "smartart") else "")
                if text:
                    tf = sh.text_frame; tf.word_wrap = True
                    for i, line in enumerate(sim.lines(plain(text)) or [""]):
                        para = tf.paragraphs[0] if i == 0 else tf.add_paragraph()
                        run = para.add_run(); run.text = re.sub(r"^\s*(?:- |\d+\. )", "", line)
                        run.font.size = Pt(x.get("fontSize", 36 if x.get("isTitle") else 18))
                        if x.get("bold") or x.get("isTitle"): run.font.bold = True
                        col = self.color(x.get("color") or "dark1")
                        if col is not None: run.font.color.rgb = col
            if x.get("name"): sh.name = str(x["name"])
            if x.get("rotation"): sh.rotation = x["rotation"]
            return sh
        except Exception as e:
            self.notes.append(f"shape {x.get('name')}: {e}")
            return None

    def transition(self, slide, s):
        tr = sim.norm(s.get("transition"))
        if not tr or tr == "none":
            return
        dur = int(1000 * (s.get("dur") or (1.0 if tr.startswith("morph") else 0.5)))
        spd = "fast" if dur <= 500 else "med" if dur <= 750 else "slow"
        adv = ""
        if s.get("advanceAfter") is not None and s["advanceAfter"] >= 0:
            adv = ' advTm="%d"' % int(s["advanceAfter"] * 1000)
        if tr.startswith("morph"):
            opt = {"morphwords": "byWord", "morphchars": "byChar"}.get(tr, "byObject")
            xml = ('<mc:AlternateContent xmlns:mc="http://schemas.openxmlformats.org/markup-compatibility/2006" %s>'
                   '<mc:Choice xmlns:p159="http://schemas.microsoft.com/office/powerpoint/2015/09/main" '
                   'xmlns:p14="http://schemas.microsoft.com/office/powerpoint/2010/main" Requires="p159">'
                   '<p:transition spd="slow" p14:dur="%d"%s><p159:morph option="%s"/></p:transition></mc:Choice>'
                   '<mc:Fallback><p:transition spd="slow"%s><p:fade/></p:transition></mc:Fallback></mc:AlternateContent>') % (NSDECL, dur, adv, opt, adv)
        else:
            inner = {"push": '<p:push dir="u"/>', "wipe": '<p:wipe dir="r"/>', "cut": '<p:cut/>', "split": '<p:split orient="vert" dir="out"/>',
                     "cover": '<p:cover dir="l"/>', "zoom": '<p:zoom/>', "randombars": '<p:randomBar/>', "circle": '<p:circle/>'}.get(re.sub(r"(left|right|up|down)$", "", tr) or tr, None)
            if inner is None:
                inner = {"pushleft": '<p:push dir="l"/>', "pushup": '<p:push dir="u"/>'}.get(tr, '<p:fade/>')
                if tr not in ("fade", "pushleft", "pushup"): self.notes.append(f"transition {tr} written as fade")
            xml = '<p:transition %s spd="%s"%s>%s</p:transition>' % (NSDECL, spd, adv, inner)
        el = etree.fromstring(xml)
        clr = slide._element.find("{%s}clrMapOvr" % P)
        clr.addnext(el)

    # ---------------- animations
    def steps(self, s, ids):
        out = []
        for a in s["anims"]:
            if a.get("triggerShapeName") or a.get("triggerShapeId"):
                self.notes.append("interactive trigger animation skipped"); continue
            if a["shape"] not in ids:
                continue
            spid, el, sh = ids[a["shape"]]
            trig = sim.norm(a.get("trigger")) or "onclick"
            dur = float(a.get("duration") or 0.5)
            delay = float(a.get("delay") or 0)
            by = sim.norm(a.get("animateBy"))
            paras = [None]
            if by == "paragraph" and el.get("type") in ("text", "shape", "body", "title"):
                paras = list(range(len(sim.lines(plain(el.get("text"))) or [""])))
            elif by in ("category", "series", "categoryelements", "serieselements"):
                self.notes.append(f"chart build by {by} written as one whole-chart step")
            for i, p in enumerate(paras):
                if i == 0:
                    t = trig
                    d = delay
                elif a.get("stagger"):
                    t, d = "withprevious", delay + i * float(a["stagger"])
                else:
                    t, d = ("onclick" if trig == "onclick" else "afterprevious"), 0
                out.append(dict(spid=spid, el=el, para=p, trig=t, delay=d, dur=dur, a=a))
        return out

    def timing(self, slide, s, ids):
        steps = self.steps(s, ids)
        if not steps:
            return
        self.nid = 2
        clicks = []  # each: list of subgroups; subgroup: list of steps
        for st in steps:
            if st["trig"] == "onclick" or not clicks:
                clicks.append({"auto": st["trig"] != "onclick", "groups": [[st]]})
            elif st["trig"] == "afterprevious":
                clicks[-1]["groups"].append([st])
            else:
                clicks[-1]["groups"][-1].append(st)
        body = []
        for c in clicks:
            groups_xml, t0 = [], 0
            for gi, g in enumerate(c["groups"]):
                effs = []
                for ei, st in enumerate(g):
                    node = ("clickEffect" if not c["auto"] else "afterEffect") if gi == 0 and ei == 0 else ("withEffect" if ei > 0 else "afterEffect")
                    effs.append(self.effect(st, node))
                length = max(int(1000 * (st["delay"] + st["dur"])) for st in g)
                groups_xml.append('<p:par><p:cTn id="%d" fill="hold"><p:stCondLst><p:cond delay="%d"/></p:stCondLst><p:childTnLst>%s</p:childTnLst></p:cTn></p:par>'
                                  % (self.next(), t0, "".join(effs)))
                t0 += length
            cond = '<p:cond delay="indefinite"/>' + ('<p:cond evt="onBegin" delay="0"><p:tn val="2"/></p:cond>' if c["auto"] and c is clicks[0] else "")
            body.append('<p:par><p:cTn id="%d" fill="hold"><p:stCondLst>%s</p:stCondLst><p:childTnLst>%s</p:childTnLst></p:cTn></p:par>'
                        % (self.next(), cond, "".join(groups_xml)))
        # renumber ids in document order so they increase monotonically
        bld = []
        seen = {}
        for st in steps:
            kind = st["el"].get("type")
            if kind in ("line", "arrow", "image"):
                pass
            seen.setdefault(st["spid"], (st["el"], set()))[1].add(st["para"] is not None)
        for spid, (el, paras) in seen.items():
            if el.get("type") == "chart":
                bld.append('<p:bldGraphic spid="%d" grpId="0"><p:bldAsOne/></p:bldGraphic>' % spid)
            elif el.get("type") in ("text", "shape", "body", "title", "image", "media", "smartart"):
                bld.append('<p:bldP spid="%d" grpId="0"%s/>' % (spid, ' build="p"' if True in paras else (' animBg="1"' if el.get("type") != "text" else "")))
        xml = ('<p:timing %s><p:tnLst><p:par><p:cTn id="1" dur="indefinite" restart="never" nodeType="tmRoot"><p:childTnLst>'
               '<p:seq concurrent="1" nextAc="seek"><p:cTn id="2" dur="indefinite" nodeType="mainSeq"><p:childTnLst>%s</p:childTnLst></p:cTn>'
               '<p:prevCondLst><p:cond evt="onPrev" delay="0"><p:tgtEl><p:sldTgt/></p:tgtEl></p:cond></p:prevCondLst>'
               '<p:nextCondLst><p:cond evt="onNext" delay="0"><p:tgtEl><p:sldTgt/></p:tgtEl></p:cond></p:nextCondLst></p:seq>'
               '</p:childTnLst></p:cTn></p:par></p:tnLst>%s</p:timing>') % (NSDECL, "".join(body), ("<p:bldLst>%s</p:bldLst>" % "".join(bld)) if bld else "")
        el = etree.fromstring(xml)
        n = 0
        for ctn in el.iter("{%s}cTn" % P):
            n += 1; ctn.set("id", str(n))
        anchor = slide._element.find("{%s}clrMapOvr" % P)
        nxt = anchor.getnext()
        if nxt is not None and (nxt.tag.endswith("transition") or nxt.tag.endswith("AlternateContent")):
            anchor = nxt
        anchor.addnext(el)

    def next(self):
        self.nid += 1
        return self.nid

    def tgt(self, st):
        if st["para"] is None:
            return '<p:tgtEl><p:spTgt spid="%d"/></p:tgtEl>' % st["spid"]
        return '<p:tgtEl><p:spTgt spid="%d"><p:txEl><p:pRg st="%d" end="%d"/></p:txEl></p:spTgt></p:tgtEl>' % (st["spid"], st["para"], st["para"])

    def bhvr(self, st, dur, extra=""):
        return '<p:cBhvr%s><p:cTn id="%d" dur="%s" fill="hold"/>%s' % (extra, self.next(), dur, self.tgt(st))

    def effect(self, st, node):
        a, ms = st["a"], max(1, int(st["dur"] * 1000))
        eff = sim.norm(a.get("effect"))
        exit_ = bool(a.get("exit"))
        d = (a.get("direction") or "").lower()
        vis = lambda val, delay=0: ('<p:set><p:cBhvr><p:cTn id="%d" dur="1" fill="hold"><p:stCondLst><p:cond delay="%d"/></p:stCondLst></p:cTn>%s'
                                    '<p:attrNameLst><p:attrName>style.visibility</p:attrName></p:attrNameLst></p:cBhvr><p:to><p:strVal val="%s"/></p:to></p:set>'
                                    % (self.next(), delay, self.tgt(st), val))
        if eff.startswith("path"):
            cls, pid, sub = "path", 0, 0
            dx = a.get("dx"); dy = a.get("dy")
            if dx is None and dy is None:
                dx, dy = {"pathright": (240, 0), "pathleft": (-240, 0), "pathup": (0, -135), "pathdown": (0, 135)}.get(eff, (240, 0))
                if eff not in ("pathright", "pathleft", "pathup", "pathdown"): self.notes.append(f"{eff} drawn as a straight path")
            path = "M 0 0 L %.4f %.4f E" % ((dx or 0) / 960, (dy or 0) / 540)
            inner = ('<p:animMotion origin="layout" path="%s" pathEditMode="relative" ptsTypes="">%s'
                     '<p:attrNameLst><p:attrName>ppt_x</p:attrName><p:attrName>ppt_y</p:attrName></p:attrNameLst></p:cBhvr></p:animMotion>') % (path, self.bhvr(st, ms))
        elif eff in sim.EMPH:
            cls, sub = "emph", 0
            if eff == "growshrink":
                pid = 6; sc = int(float(a.get("scale") or 1.1) * 100000)
                inner = '<p:animScale>%s</p:cBhvr><p:by x="%d" y="%d"/></p:animScale>' % (self.bhvr(st, ms), sc, sc)
            else:
                pid = 9
                if eff != "transparency": self.notes.append(f"emphasis {eff} written as transparency")
                inner = ('<p:set>%s<p:attrNameLst><p:attrName>style.opacity</p:attrName></p:attrNameLst></p:cBhvr><p:to><p:strVal val="0.5"/></p:to></p:set>'
                         % self.bhvr(st, ms))
        elif exit_:
            cls, pid, sub = "exit", 10, 0
            if eff != "fade": self.notes.append(f"exit {eff} written as fade")
            inner = '<p:animEffect transition="out" filter="fade">%s</p:cBhvr></p:animEffect>' % self.bhvr(st, ms) + vis("hidden", ms - 1)
        else:
            cls = "entr"
            if eff == "appear":
                pid, sub, inner = 1, 0, vis("visible")
            elif eff == "wipe":
                sub, filt = {"bottom": (4, "up"), "up": (4, "up"), "left": (8, "right"), "right": (2, "left"), "top": (1, "down"), "down": (1, "down")}.get(d, (4, "up"))
                pid = 22
                inner = vis("visible") + '<p:animEffect transition="in" filter="wipe(%s)">%s</p:cBhvr></p:animEffect>' % (filt, self.bhvr(st, ms))
            elif eff == "zoom":
                pid, sub = 53, 16
                inner = vis("visible") + "".join(
                    '<p:anim calcmode="lin" valueType="num">%s<p:attrNameLst><p:attrName>%s</p:attrName></p:attrNameLst></p:cBhvr>'
                    '<p:tavLst><p:tav tm="0"><p:val><p:fltVal val="0"/></p:val></p:tav><p:tav tm="100000"><p:val><p:strVal val="#%s"/></p:val></p:tav></p:tavLst></p:anim>'
                    % (self.bhvr(st, ms), at, at) for at in ("ppt_w", "ppt_h")) + \
                    '<p:animEffect transition="in" filter="fade">%s</p:cBhvr></p:animEffect>' % self.bhvr(st, ms)
            elif eff in ("fly", "float", "flyin", "floatin", "riseup"):
                fly = eff in ("fly", "flyin")
                pid, sub = (2, 4) if fly else (42, 0)
                y0 = "1+#ppt_h/2" if fly else "#ppt_y+.1"
                inner = vis("visible") + ('<p:anim calcmode="lin" valueType="num">%s<p:attrNameLst><p:attrName>ppt_y</p:attrName></p:attrNameLst></p:cBhvr>'
                                          '<p:tavLst><p:tav tm="0"><p:val><p:strVal val="%s"/></p:val></p:tav><p:tav tm="100000"><p:val><p:strVal val="#ppt_y"/></p:val></p:tav></p:tavLst></p:anim>'
                                          % (self.bhvr(st, ms), y0))
                if not fly:
                    inner += '<p:animEffect transition="in" filter="fade">%s</p:cBhvr></p:animEffect>' % self.bhvr(st, ms)
            else:
                pid, sub = 10, 0
                if eff != "fade": self.notes.append(f"entrance {eff} written as fade")
                inner = vis("visible") + '<p:animEffect transition="in" filter="fade">%s</p:cBhvr></p:animEffect>' % self.bhvr(st, ms)
        return ('<p:par><p:cTn id="%d" presetID="%d" presetClass="%s" presetSubtype="%d" fill="hold" grpId="0" nodeType="%s">'
                '<p:stCondLst><p:cond delay="%d"/></p:stCondLst><p:childTnLst>%s</p:childTnLst></p:cTn></p:par>'
                % (self.next(), pid, cls, sub, node, int(st["delay"] * 1000), inner))


def render(plan_path, out):
    plan = json.load(open(plan_path))
    deck = sim.Deck()
    theme = dict(DEFAULT_THEME)
    for c in plan:
        if c.get("tool") == "set_theme" and isinstance(c.get("colors"), dict):
            theme.update({k: v.lstrip("#") for k, v in c["colors"].items() if isinstance(v, str)})
        deck.apply(c)
    r = Renderer(deck, theme)
    r.render(out)
    return sorted(set(r.notes))


if __name__ == "__main__":
    print(render(sys.argv[1], sys.argv[2]))
