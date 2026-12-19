"""Count which advanced motion techniques a dry-run plan uses.

Usage: python3 techniques.py plan.json [plan.json ...]

A technique counts whether it was reached with a native parameter (ease, after, textUnit,
autoReverse, repeat) or through com_invoke. com_invoke calls that touch an animation by
sequence index are also counted as "fragile": they depend on guessing MainSequence(n).
"""
import json, re, sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from sim import Deck, norm

EXITS = {"fadeout", "flyout", "wipeout", "zoomout", "disappear", "exit"}


def anims_of(a):
    return a


def detect(plan):
    d = Deck()
    for c in plan:
        d.apply(c)
    t = dict(ease=0, after_dim=0, hide=0, text_unit=0, auto_reverse=0, repeat=0, keyframes=0,
             motion_path=0, exit=0, stagger=0, overlap=0, interactive=0, links=0,
             morph=0, morph_words=0, bang_names=0, camera_zoom=0, group_pan=0, focus_shift=0,
             com_anim_fragile=0, anchor=0, mask_frame=0, counter=0, offslide=0, setup_slide=0,
             flip=0, rise=0, converge=0, slow_push=0, typewriter=0)
    for c in plan:
        if c.get("tool") != "com_invoke":
            if c.get("link") or c.get("hoverLink") or any((e.get("link") or e.get("hoverLink")) for e in c.get("elements") or []):
                t["links"] += 1
            continue
        p = c.get("path", "")
        if not re.search(r"TimeLine|Effect|Timing|Behaviors", p):
            continue
        if re.search(r"MainSequence\(\d+\)|Item\(\d+\)", p):
            t["com_anim_fragile"] += 1
        if re.search(r"Smooth(Start|End)|Decelerate|Accelerate|BounceEnd", p): t["ease"] += 1
        if "ConvertToAfterEffect" in p: t["after_dim"] += 1
        if "ConvertToTextUnitEffect" in p: t["text_unit"] += 1
        if "AutoReverse" in p: t["auto_reverse"] += 1
        if "RepeatCount" in p: t["repeat"] += 1
        if re.search(r"PropertyEffect|Points|Behaviors\.Add", p): t["keyframes"] += 1
        if "MotionEffect" in p: t["motion_path"] += 1
    prev = None
    for s in d.slides:
        for a in s["anims"]:
            eff = norm(a.get("effect"))
            if a.get("ease") and norm(a["ease"]) != "none": t["ease"] += 1
            after = norm(a.get("after"))
            if after.startswith("dim"): t["after_dim"] += 1
            elif after in ("hide", "hideonnextclick"): t["hide"] += 1
            if a.get("textUnit"): t["text_unit"] += 1
            if a.get("autoReverse"): t["auto_reverse"] += 1
            if (a.get("repeat") or 0) > 1: t["repeat"] += 1
            if eff.startswith("path") or eff == "custom": t["motion_path"] += 1
            if a.get("exit") or eff in EXITS: t["exit"] += 1
            if a.get("stagger"): t["stagger"] += 1
            if norm(a.get("trigger")) == "withprevious" and (a.get("delay") or 0) > 0: t["overlap"] += 1
            if a.get("triggerShapeName") or a.get("triggerShapeId"): t["interactive"] += 1
            if eff == "pathup": t["rise"] += 1
            if eff == "growshrink" and (a.get("duration") or 0) >= 5: t["slow_push"] += 1
            if norm(a.get("textUnit")) == "letter": t["typewriter"] += 1
        flies = {norm(a.get("direction")) for a in s["anims"] if norm(a.get("effect")) == "fly" and norm(a.get("trigger")) == "withprevious"}
        if {"left", "right"} <= flies: t["converge"] += 1
        if sum(1 for x in s["shapes"] if str(x.get("name", "")).lower().startswith("!!mask")) >= 3: t["mask_frame"] += 1
        for x in s["shapes"]:
            ls = [l.strip() for l in str(x.get("text") or "").split("\n") if l.strip()]
            if len(ls) >= 5 and all(l.isdigit() and len(l) == 1 for l in ls): t["counter"] += 1
        t["bang_names"] += sum(1 for x in s["shapes"] if str(x.get("name", "")).startswith("!!"))
        tr = norm(s["transition"])
        if tr.startswith("morph"):
            t["morph"] += 1
            if tr in ("morphwords", "morphchars", "morphcharacters"): t["morph_words"] += 1
            if prev:
                before = {x.get("name"): x for x in prev["shapes"] if x.get("name")}
                zoom = pan = focus = 0
                offslide_hit = flip_hit = False
                for x in s["shapes"]:
                    y = before.get(x.get("name"))
                    if not y: continue
                    w0, w1 = y.get("width") or 0, x.get("width") or 0
                    if w0 and w1 and (w1 / w0 >= 1.4 or w0 / w1 >= 1.4): zoom += 1
                    if y.get("left") is not None and x.get("left") is not None and abs(x["left"] - y["left"]) >= 200: pan += 1
                    if (y.get("transparency") or 0) != (x.get("transparency") or 0): focus += 1
                    yl, xl = y.get("left"), x.get("left")
                    if yl is not None and xl is not None:
                        yw = y.get("width") or 0
                        if (yl >= 950 or yl + yw <= 10) and 0 <= xl < 950: offslide_hit = True
                    if (x.get("width") or 99) <= 10 and (y.get("width") or 0) > 40: flip_hit = True
                t["camera_zoom"] += zoom > 0
                t["group_pan"] += pan > 0
                t["focus_shift"] += focus > 0
                t["offslide"] += offslide_hit
                t["flip"] += flip_hit
                if prev.get("advanceAfter") == 0: t["setup_slide"] += 1
        prev = s
    from collections import Counter
    names = Counter(n for s in d.slides for n in {str(x.get("name", "")) for x in s["shapes"]} if n.startswith("!!"))
    t["anchor"] = int(bool(d.slides) and any(v >= max(3, 0.6 * len(d.slides)) for v in names.values()))
    t["morph_share"] = round(t["morph"] / max(1, len(d.slides) - 1), 2)
    kinds = ["ease", "after_dim", "hide", "text_unit", "auto_reverse", "repeat", "keyframes", "motion_path", "exit",
             "stagger", "overlap", "interactive", "links", "morph_words", "bang_names", "camera_zoom", "group_pan", "focus_shift",
             "anchor", "mask_frame", "counter", "offslide", "setup_slide", "flip", "rise", "converge", "slow_push", "typewriter"]
    t["distinct"] = sum(1 for k in kinds if t[k])
    t["errors"] = len(d.errors)
    return t


if __name__ == "__main__":
    rows = {os.path.basename(f)[:-5]: detect(json.load(open(f))) for f in sys.argv[1:]}
    keys = list(next(iter(rows.values())).keys())
    print("metric".ljust(18) + "".join(n.rjust(11) for n in rows))
    for k in keys:
        print(k.ljust(18) + "".join(str(r[k]).rjust(11) for r in rows.values()))
