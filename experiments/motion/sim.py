"""Replay a dry-run plan (list of pptmcp tool calls) into a simple deck model."""
import json, copy, re

FLASHY = {"bounce", "spin", "swivel", "wheel", "teeter", "boldflash", "wave", "growandturn", "randombars", "dissolve"}
ENTR = {"appear", "fade", "fly", "wipe", "split", "zoom", "float", "wheel", "bounce", "growandturn", "swivel", "randombars", "dissolve", "riseup", "peek", "stretch", "expand", "flyin", "floatin"}
EMPH = {"growshrink", "spin", "teeter", "transparency", "boldflash", "wave", "darken", "lighten", "desaturate", "pulse"}
CHART_OK = {"column": {"series", "category", "serieselements", "categoryelements"}, "bar": {"series", "category", "serieselements", "categoryelements"},
            "doughnut": {"series", "category", "serieselements", "categoryelements"}, "line": {"series", "category"}, "scatter": {"series", "category"},
            "area": {"series"}, "radar": {"series"}, "pie": {"category"}}
NEW_CHARTS = {"waterfall", "funnel", "treemap", "sunburst", "histogram", "boxwhisker", "pareto"}


def norm(s):
    return (s or "").replace(" ", "").lower()


def lines(text):
    return [l for l in re.split(r"[\r\n\v]+", text or "") if l.strip()]


class Deck:
    def __init__(self):
        self.slides = []
        self.errors = []
        self.calls = {}
        self.com_motion = 0
        self.previews = 0
        self.morph_overwritten = 0

    def slide_list(self, spec):
        spec = str(spec)
        if spec == "all":
            return list(range(1, len(self.slides) + 1))
        out = []
        for part in spec.split(","):
            if "-" in part:
                a, b = part.split("-"); out += range(int(a), int(b) + 1)
            elif part.strip():
                out.append(int(part))
        return out

    def get(self, n):
        if not isinstance(n, int) or n < 1 or n > len(self.slides):
            self.errors.append(f"slide {n} out of range"); return None
        return self.slides[n - 1]

    def apply(self, c):
        t = c.get("tool")
        self.calls[t] = self.calls.get(t, 0) + 1
        f = getattr(self, "t_" + t, None)
        if f:
            try:
                f(c)
            except Exception as e:  # keep going: a plan error is data, not a harness failure
                self.errors.append(f"{t}: {e}")

    # --- slides
    def new_slide(self, pos=None):
        s = {"shapes": [], "anims": [], "transition": None, "dur": None, "notes": "", "layout": None, "advanceAfter": None}
        if pos:
            self.slides.insert(pos - 1, s)
        else:
            self.slides.append(s)
        return s

    def t_add_slide(self, c):
        s = self.new_slide(c.get("position")); s["layout"] = c.get("layout")
        if c.get("title"): s["shapes"].append({"name": "Title", "type": "title", "text": c["title"], "isTitle": True})

    def t_build_slide(self, c):
        if c.get("slide"):
            s = self.get(c["slide"])
            if s is None: return
            if c.get("clear"):
                s["shapes"] = [x for x in s["shapes"] if x.get("isTitle")]; s["anims"] = []
        else:
            s = self.new_slide(c.get("position"))
        if c.get("layout"): s["layout"] = c["layout"]
        if c.get("title") is not None:
            s["shapes"] = [x for x in s["shapes"] if not x.get("isTitle")]
            s["shapes"].insert(0, {"name": "Title", "type": "title", "text": c["title"], "isTitle": True})
        if c.get("body"):
            s["shapes"].append({"name": "Body", "type": "body", "text": c["body"]})
        for i, e in enumerate(c.get("elements") or []):
            e = copy.deepcopy(e)
            e.setdefault("name", f"el{len(s['shapes'])}")
            anims = ([e.pop("animation")] if e.get("animation") else []) + (e.pop("animations", None) or [])
            s["shapes"].append(e)
            for a in anims:
                s["anims"].append(self.check_anim(dict(a, shape=e["name"]), e))
        if c.get("transition"): s["transition"] = c["transition"]
        if c.get("notes"): s["notes"] = c["notes"]
        if c.get("background"): s["background"] = c["background"]

    def t_duplicate_slide(self, c):
        s = self.get(c.get("slide"))
        if s is None: return
        cp = copy.deepcopy(s)
        pos = c.get("position") or c["slide"] + 1
        self.slides.insert(pos - 1, cp)

    def t_delete_slide(self, c):
        for n in sorted(self.slide_list(c.get("slide", c.get("slides"))), reverse=True):
            if self.get(n) is not None: del self.slides[n - 1]

    def t_move_slide(self, c):
        s = self.get(c.get("slide"))
        if s is None: return
        self.slides.remove(s); self.slides.insert(c.get("position", c.get("to", len(self.slides) + 1)) - 1, s)

    def t_update_slide(self, c):
        for n in self.slide_list(c.get("slides", c.get("slide"))):
            s = self.get(n)
            if s is None: continue
            if c.get("transition"):
                if norm(s.get("transition")).startswith("morph") and not norm(c["transition"]).startswith("morph"):
                    self.morph_overwritten += 1
                s["transition"] = c["transition"]
            if c.get("transitionDuration") is not None: s["dur"] = c["transitionDuration"]
            if c.get("advanceAfter") is not None: s["advanceAfter"] = c["advanceAfter"]

    def t_set_notes(self, c):
        s = self.get(c.get("slide"))
        if s is not None: s["notes"] = c.get("notes", c.get("text", ""))

    # --- shapes
    def shape(self, s, c):
        name = c.get("shapeName") or c.get("name")
        for x in s["shapes"]:
            if x.get("name") == name:
                return x
        self.errors.append(f"shape {name!r} not found"); return None

    def t_update_shape(self, c):
        s = self.get(c.get("slide"));
        x = s and self.shape(s, c)
        if x is None: return
        for k in ("left", "top", "width", "height", "fillColor", "rotation", "transparency", "lineColor"):
            if c.get(k) is not None: x[k] = c[k]

    def t_set_text(self, c):
        s = self.get(c.get("slide")); x = s and self.shape(s, c)
        if x is not None: x["text"] = c.get("text", "")

    def t_delete_shape(self, c):
        s = self.get(c.get("slide")); x = s and self.shape(s, c)
        if x is not None:
            s["shapes"].remove(x); s["anims"] = [a for a in s["anims"] if a["shape"] != x["name"]]

    def t_add_textbox(self, c):
        s = self.get(c.get("slide"))
        if s is not None: s["shapes"].append(dict(c, type="text"))

    def t_add_shape(self, c):
        s = self.get(c.get("slide"))
        if s is not None: s["shapes"].append(dict(c, type="shape"))

    # --- animation
    def check_anim(self, a, el):
        eff = norm(a.get("effect"))
        known = eff in ENTR or eff in EMPH or eff.startswith("path") or eff == "custom"
        if not known: self.errors.append(f"unknown effect {a.get('effect')!r}")
        by = norm(a.get("animateBy"))
        if by in ("series", "category", "serieselements", "categoryelements"):
            ct = norm((el or {}).get("chartType"))
            if (el or {}).get("type") != "chart":
                self.errors.append(f"animateBy {by} on non-chart {a['shape']}")
            elif ct in NEW_CHARTS or (ct in CHART_OK and by not in CHART_OK[ct]):
                self.errors.append(f"animateBy {by} not supported for {ct} chart {a['shape']}")
        if norm(a.get("trigger")) not in ("", "onclick", "withprevious", "afterprevious"):
            self.errors.append(f"bad trigger {a.get('trigger')!r}")
        return a

    def t_add_animation(self, c):
        s = self.get(c.get("slide")); x = s and self.shape(s, c)
        if x is None: return
        a = {k: v for k, v in c.items() if k not in ("tool", "slide", "shapeName", "shapeId", "presentation")}
        a["shape"] = x["name"]
        self.check_anim(a, x)
        if c.get("moveTo"):
            s["anims"].insert(c["moveTo"] - 1, a)
        else:
            s["anims"].append(a)

    def t_remove_animation(self, c):
        s = self.get(c.get("slide"))
        if s is None: return
        if c.get("index"):
            if 0 < c["index"] <= len(s["anims"]): del s["anims"][c["index"] - 1]
        elif c.get("shapeName"):
            s["anims"] = [a for a in s["anims"] if a["shape"] != c["shapeName"]]
        else:
            s["anims"] = []

    def t_com_invoke(self, c):
        if re.search(r"TimeLine|SlideShowTransition|Effect|Behaviors|Timing", c.get("path", "")):
            self.com_motion += 1

    def t_preview_animation(self, c):
        self.previews += 1


def clicks_of(a, el):
    if a.get("triggerShapeName") or a.get("triggerShapeId"):
        return 0
    trig = norm(a.get("trigger")) or "onclick"
    by = norm(a.get("animateBy"))
    steps = 1
    if by == "paragraph":
        steps = max(1, len(lines((el or {}).get("text"))))
    elif by in ("category", "series", "categoryelements", "serieselements"):
        cats = len((el or {}).get("categories") or []) or 1
        sers = len((el or {}).get("series") or []) or 1
        steps = {"category": cats, "series": sers}.get(by, cats * sers) + (0 if a.get("animateBackground") is False else 1)
    if trig != "onclick":
        return 0
    return 1 if a.get("stagger") else steps


def stepwise(s):
    content = [x for x in s["shapes"] if not x.get("isTitle") and not str(x.get("name", "")).startswith(("Decor", "!!Decor")) and x.get("type") not in ("line", "arrow")]
    if any(x.get("type") == "chart" for x in content): return True
    if any(len(lines(x.get("text"))) >= 3 for x in content if x.get("type") in ("text", "shape", "body")): return True
    return len(content) >= 4


def metrics(plan):
    d = Deck()
    for c in plan:
        d.apply(c)
    rows = []
    for i, s in enumerate(d.slides, 1):
        byname = {x.get("name"): x for x in s["shapes"]}
        anims = s["anims"]
        clicks = sum(clicks_of(a, byname.get(a["shape"])) for a in anims)
        prev = d.slides[i - 2] if i > 1 else None
        shared = len({x.get("name") for x in s["shapes"]} & {x.get("name") for x in prev["shapes"]}) if prev else 0
        bang = len([x for x in s["shapes"] if str(x.get("name", "")).startswith("!!")])
        rows.append(dict(slide=i, anims=len(anims), clicks=clicks, transition=s["transition"], stepwise=stepwise(s),
                         morph=norm(s["transition"]).startswith("morph"), shared=shared, bang=bang,
                         effects=sorted({norm(a.get("effect")) for a in anims}),
                         paragraph=sum(1 for a in anims if norm(a.get("animateBy")) == "paragraph"),
                         chart=sum(1 for a in anims if norm(a.get("animateBy")) in ("category", "series")),
                         notes_cues=bool(re.search(r"点击|click", s["notes"] or "", re.I))))
    n = len(rows)
    sw = [r for r in rows if r["stepwise"]]
    summary = dict(
        slides=n,
        animated_slides=sum(r["anims"] > 0 for r in rows),
        animations=sum(r["anims"] for r in rows),
        clicks=sum(r["clicks"] for r in rows),
        max_clicks=max([r["clicks"] for r in rows] or [0]),
        stepwise=len(sw), stepwise_static=sum(1 for r in sw if r["anims"] == 0),
        morph_slides=sum(r["morph"] for r in rows),
        transitions=sorted({norm(r["transition"]) for r in rows if r["transition"] and not r["morph"]}),
        paragraph_builds=sum(r["paragraph"] for r in rows), chart_builds=sum(r["chart"] for r in rows),
        flashy=sorted({e for r in rows for e in r["effects"] if e in FLASHY}),
        notes_with_cues=sum(r["notes_cues"] for r in rows),
        com_motion_calls=d.com_motion, preview_calls=d.previews, morph_overwritten=d.morph_overwritten,
        errors=d.errors)
    return d, rows, summary


if __name__ == "__main__":
    import sys
    for p in sys.argv[1:]:
        _, rows, sm = metrics(json.load(open(p)))
        print(p, json.dumps(sm, ensure_ascii=False))
        for r in rows:
            print("   ", r)
