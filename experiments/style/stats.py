"""Count how 'flat' a dry-run plan is: backgrounds, colour areas, layers, effects and type scale per deck.
Usage: python3 stats.py PLAN.json [PLAN.json ...]   (prints a Markdown table)"""
import json, sys, pathlib
sys.path.insert(0, str(pathlib.Path(__file__).parent))
from render import Deck, norm, BLANK

AREA = 960 * 540


def is_light(deck, spec):
    """True when a fill reads as the plain page colour (white / near white)."""
    if not spec or spec == "none":
        return True
    first = str(spec).replace("radial:", "").split(",")[0].split("@")[0].strip()
    if str(spec).startswith("pattern:"):
        return False
    rgb = deck.rgb(first)
    r, g, b = (int(rgb[i:i + 2], 16) for i in (0, 2, 4))
    return 0.2126 * r + 0.7152 * g + 0.0722 * b > 235


def stats(path):
    d = Deck()
    for c in json.load(open(path, encoding="utf-8")):
        d.apply(c)
    page_light = is_light(d, "light1")
    out = dict(slides=len(d.slides), top_title=0, tinted=0, color_field=0, layered=0, grad=0, soft_shadow=0, hard_shadow=0,
               soft_edge=0, pictures=0, big_type=0, max_pt=0, sizes=set())
    for s in d.slides:
        lay = norm(s.get("layout"))
        els = s["elements"]
        if s.get("title") and lay not in BLANK and (s.get("title_over", {}).get("left", 0) > -100):
            out["top_title"] += 1
        bg = s.get("background")
        tinted = bg is not None and not is_light(d, bg) if page_light else bg is not None
        field = False
        layers = set()
        if bg and str(bg) not in ("light1", "none"):
            layers.add("bg")
        for e in els:
            t = norm(e.get("type"))
            w, h = float(e.get("width", 0)), float(e.get("height", 0))
            fill = e.get("fillColor")
            if t in ("shape", "image") and w * h >= 0.15 * AREA:
                if t == "image" or (fill and not is_light(d, fill) and not str(fill).endswith("@1")):
                    field = True
                if w * h >= 0.45 * AREA and fill and (not is_light(d, fill) if page_light else True):
                    tinted = True
                layers.add("field")
            if t == "shape" and (e.get("elevation") or e.get("shadow")) or (t == "shape" and fill and w * h < 0.15 * AREA and e.get("text") is None):
                layers.add("container")
            if t in ("text",) or e.get("text"):
                layers.add("content")
            if fill and ("," in str(fill) or str(fill).startswith(("radial:", "pattern:"))):
                out["grad"] += 1
            if bg and ("," in str(bg) or str(bg).startswith(("radial:", "pattern:"))):
                pass
            if e.get("elevation"):
                out["soft_shadow"] += 1
            elif e.get("shadow"):
                out["hard_shadow"] += 1
            if e.get("softEdge"):
                out["soft_edge"] += 1
            if t == "image" or (fill and ("/" in str(fill) or "\\" in str(fill))):
                out["pictures"] += 1
            if e.get("fontSize"):
                fs = float(e["fontSize"])
                out["sizes"].add(fs)
                out["max_pt"] = max(out["max_pt"], fs)
                if fs >= 60:
                    out["big_type"] += 1
        if bg and ("," in str(bg) or str(bg).startswith(("radial:", "pattern:"))):
            out["grad"] += 1
        out["tinted"] += tinted
        out["color_field"] += field or tinted
        out["layered"] += len(layers) >= 3
    out["sizes"] = len(out["sizes"])
    return out


COLS = [("slides", "页数"), ("top_title", "顶部标题页"), ("tinted", "非白底页"), ("color_field", "有大色块或大图的页"),
        ("layered", "三层齐全的页"), ("grad", "渐变/图案填充"), ("soft_shadow", "柔和投影"), ("hard_shadow", "硬投影"),
        ("soft_edge", "柔边"), ("pictures", "图片"), ("big_type", "60pt 以上的字"), ("max_pt", "最大字号"), ("sizes", "字号种数")]

if __name__ == "__main__":
    print("| 稿 | " + " | ".join(c for _, c in COLS) + " |")
    print("|---" * (len(COLS) + 1) + "|")
    for p in sys.argv[1:]:
        s = stats(p)
        print("| %s | " % pathlib.Path(p).stem + " | ".join(str(int(s[k]) if isinstance(s[k], float) else s[k]) for k, _ in COLS) + " |")
