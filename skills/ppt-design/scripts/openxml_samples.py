"""Build a test deck: one slide per DrawingML snippet in references/openxml.md.

PowerPoint (Microsoft 365, build 20625, 2026-12) renders all 15 slides as
expected; slide 13 reads back as Morph (EntryEffect 3954).
LibreOffice 24.2 renders slides 1-3 and 5-9 fully, 4, 10, 14 and 15 in part,
and ignores 11-12; slide 13 opens but LibreOffice cannot play morph.

Usage:  python3 openxml_samples.py OUT.pptx PHOTO.png
Needs:  pip install python-pptx lxml
"""
import sys, copy
from lxml import etree
from pptx import Presentation
from pptx.util import Pt, Emu
from pptx.enum.shapes import MSO_SHAPE

NS = {
    "a": "http://schemas.openxmlformats.org/drawingml/2006/main",
    "p": "http://schemas.openxmlformats.org/presentationml/2006/main",
    "r": "http://schemas.openxmlformats.org/officeDocument/2006/relationships",
}
A = "{%s}" % NS["a"]
NSDECL = 'xmlns:a="%s" xmlns:p="%s" xmlns:r="%s"' % (NS["a"], NS["p"], NS["r"])

out, img = sys.argv[1], sys.argv[2]
prs = Presentation()
prs.slide_width, prs.slide_height = Emu(12192000), Emu(6858000)
blank = prs.slide_layouts[6]


def frag(xml):
    return etree.fromstring('<wrap %s>%s</wrap>' % (NSDECL, xml))[0]


def set_sppr(shape, inner_xml):
    """Replace everything in spPr after a:xfrm/geometry with inner_xml children."""
    spPr = shape._element.spPr
    keep = {A + "xfrm", A + "prstGeom", A + "custGeom"}
    for child in list(spPr):
        if child.tag not in keep:
            spPr.remove(child)
    for el in etree.fromstring('<wrap %s>%s</wrap>' % (NSDECL, inner_xml)):
        spPr.append(el)


def set_geom(shape, geom_xml):
    spPr = shape._element.spPr
    for child in list(spPr):
        if child.tag in (A + "prstGeom", A + "custGeom"):
            spPr.replace(child, frag(geom_xml))
            return


def label(slide, text):
    tb = slide.shapes.add_textbox(Pt(30), Pt(10), Pt(800), Pt(30))
    tb.text_frame.text = text
    tb.text_frame.paragraphs[0].runs[0].font.size = Pt(18)


def new(text):
    s = prs.slides.add_slide(blank)
    label(s, text)
    return s


def box(slide, x=80, y=80, w=300, h=200, kind=MSO_SHAPE.RECTANGLE):
    return slide.shapes.add_shape(kind, Pt(x), Pt(y), Pt(w), Pt(h))


# 1 linear multi-stop gradient with alpha
s = new("01 gradFill: 3 stops, alpha on last, lin 0deg")
sh = box(s, w=600)
set_sppr(sh, '''<a:gradFill rotWithShape="1"><a:gsLst>
<a:gs pos="0"><a:srgbClr val="1F4E79"/></a:gs>
<a:gs pos="50000"><a:srgbClr val="2E75B6"/></a:gs>
<a:gs pos="100000"><a:srgbClr val="2E75B6"><a:alpha val="0"/></a:srgbClr></a:gs>
</a:gsLst><a:lin ang="0" scaled="0"/></a:gradFill><a:ln><a:noFill/></a:ln>''')

# 2 hard-edge gradient (two stops at the same pos) = 62% progress bar
s = new("02 hard-edge gradient at 62%")
sh = box(s, w=600, h=40)
set_sppr(sh, '''<a:gradFill><a:gsLst>
<a:gs pos="0"><a:schemeClr val="accent1"/></a:gs>
<a:gs pos="62000"><a:schemeClr val="accent1"/></a:gs>
<a:gs pos="62000"><a:srgbClr val="D9D9D9"/></a:gs>
<a:gs pos="100000"><a:srgbClr val="D9D9D9"/></a:gs>
</a:gsLst><a:lin ang="0" scaled="0"/></a:gradFill><a:ln><a:noFill/></a:ln>''')

# 3 radial gradient glow
s = new("03 radial path=circle, centre opaque -> edge transparent")
sh = box(s, w=400, h=400, kind=MSO_SHAPE.OVAL)
set_sppr(sh, '''<a:gradFill><a:gsLst>
<a:gs pos="0"><a:srgbClr val="FF6A00"><a:alpha val="80000"/></a:srgbClr></a:gs>
<a:gs pos="100000"><a:srgbClr val="FF6A00"><a:alpha val="0"/></a:srgbClr></a:gs>
</a:gsLst><a:path path="circle"><a:fillToRect l="50000" t="50000" r="50000" b="50000"/></a:path></a:gradFill><a:ln><a:noFill/></a:ln>''')

# 4 soft edge + glow + outer shadow + inner shadow + reflection
s = new("04 effectLst: softEdge | glow | outerShdw | innerShdw | reflection")
specs = [
    '<a:softEdge rad="254000"/>',
    '<a:glow rad="152400"><a:srgbClr val="00B0F0"><a:alpha val="60000"/></a:srgbClr></a:glow>',
    '<a:outerShdw blurRad="304800" dist="127000" dir="5400000" algn="t" rotWithShape="0"><a:srgbClr val="000000"><a:alpha val="25000"/></a:srgbClr></a:outerShdw>',
    '<a:innerShdw blurRad="114300" dist="38100" dir="13500000"><a:srgbClr val="000000"><a:alpha val="50000"/></a:srgbClr></a:innerShdw>',
    '<a:reflection blurRad="6350" stA="50000" endA="300" endPos="55000" dir="5400000" sy="-100000" algn="bl" rotWithShape="0"/>',
]
for i, eff in enumerate(specs):
    sh = box(s, x=40 + i * 175, y=120, w=140, h=140)
    set_sppr(sh, '<a:solidFill><a:srgbClr val="2E75B6"/></a:solidFill><a:ln><a:noFill/></a:ln><a:effectLst>%s</a:effectLst>' % eff)

# 5 pattern fill
s = new("05 pattFill prst=pct10 / dkUpDiag")
for i, prst in enumerate(["pct10", "dkUpDiag", "smGrid"]):
    sh = box(s, x=60 + i * 260, w=220)
    set_sppr(sh, '<a:pattFill prst="%s"><a:fgClr><a:srgbClr val="1F4E79"/></a:fgClr><a:bgClr><a:srgbClr val="FFFFFF"/></a:bgClr></a:pattFill>' % prst)

# 6 custom geometry: cubic bezier wave
s = new("06 custGeom with cubicBezTo")
sh = box(s, x=0, y=300, w=960, h=240)
set_geom(sh, '''<a:custGeom><a:avLst/><a:gdLst/><a:ahLst/><a:cxnLst/><a:rect l="0" t="0" r="r" b="b"/>
<a:pathLst><a:path w="960" h="240">
<a:moveTo><a:pt x="0" y="120"/></a:moveTo>
<a:cubicBezTo><a:pt x="240" y="0"/><a:pt x="480" y="240"/><a:pt x="960" y="80"/></a:cubicBezTo>
<a:lnTo><a:pt x="960" y="240"/></a:lnTo><a:lnTo><a:pt x="0" y="240"/></a:lnTo><a:close/>
</a:path></a:pathLst></a:custGeom>''')

# 7 rounded rectangle adj: radius 24pt on 300x200 -> adj = 24/200*100000 = 12000
s = new("07 roundRect adj: 24pt radius on 300x200 (12000) and 600x100 (24000)")
sh = box(s, w=300, h=200, kind=MSO_SHAPE.ROUNDED_RECTANGLE)
set_geom(sh, '<a:prstGeom prst="roundRect"><a:avLst><a:gd name="adj" fmla="val 12000"/></a:avLst></a:prstGeom>')
sh = box(s, x=420, w=480, h=100, kind=MSO_SHAPE.ROUNDED_RECTANGLE)
set_geom(sh, '<a:prstGeom prst="roundRect"><a:avLst><a:gd name="adj" fmla="val 24000"/></a:avLst></a:prstGeom>')

# 8 picture: alphaModFix, grayscale, duotone, crop srcRect + ellipse geometry
s = new("08 pic: alphaModFix 40% | grayscl | duotone | srcRect + ellipse")
pics = []
for i in range(4):
    pics.append(s.shapes.add_picture(img, Pt(40 + i * 225), Pt(120), Pt(200), Pt(200)))
blip_mods = ['<a:alphaModFix amt="40000"/>', '<a:grayscl/>',
             '<a:duotone><a:srgbClr val="1F1F1F"/><a:srgbClr val="FF6A00"/></a:duotone>', None]
for pic, mod in zip(pics, blip_mods):
    blip = pic._element.blipFill.find(A + "blip")
    if mod:
        blip.append(frag(mod))
bf = pics[3]._element.blipFill
src = bf.find(A + "srcRect")
if src is None:
    src = etree.SubElement(bf, A + "srcRect")
    bf.remove(src)
    bf.insert(1, src)
src.set("l", "20000"); src.set("r", "20000"); src.set("t", "0"); src.set("b", "0")
geom = pics[3]._element.spPr.find(A + "prstGeom")
geom.set("prst", "ellipse")
pics[3].width = Pt(120)

# 9 shape with slide background fill (useBgFill) over a picture background
s = new("09 useBgFill=1 card shows the slide background")
cSld = s._element.find("{%s}cSld" % NS["p"])
rId = s.part.get_or_add_image_part(img)[1]
bgxml = frag('<p:bg><p:bgPr><a:blipFill dpi="0" rotWithShape="1"><a:blip r:embed="%s"/><a:srcRect/><a:stretch><a:fillRect/></a:stretch></a:blipFill><a:effectLst/></p:bgPr></p:bg>' % rId)
cSld.insert(0, bgxml)
under = s.shapes.add_shape(MSO_SHAPE.RECTANGLE, Pt(0), Pt(0), Pt(960), Pt(540))
set_sppr(under, '<a:solidFill><a:srgbClr val="FFFFFF"><a:alpha val="70000"/></a:srgbClr></a:solidFill><a:ln><a:noFill/></a:ln>')
card = box(s, x=300, y=150, w=360, h=240, kind=MSO_SHAPE.ROUNDED_RECTANGLE)
card._element.set("useBgFill", "1")
spPr = card._element.spPr
for c in list(spPr):
    if c.tag not in (A + "xfrm", A + "prstGeom"):
        spPr.remove(c)
spPr.append(frag('<a:ln><a:noFill/></a:ln>'))

# 10 text: gradient fill, outline-only, picture fill, warp
s = new("10 text: gradFill | outline only | blipFill | prstTxWarp textArchUp")
def textbox(slide, x, y, w, h, text, size=72):
    tb = slide.shapes.add_textbox(Pt(x), Pt(y), Pt(w), Pt(h))
    tb.text_frame.text = text
    r = tb.text_frame.paragraphs[0].runs[0]
    r.font.size = Pt(size); r.font.bold = True
    return tb, r
tb, r = textbox(s, 40, 80, 440, 120, "GRADIENT")
rPr = r._r.get_or_add_rPr()
rPr.append(frag('<a:gradFill><a:gsLst><a:gs pos="0"><a:srgbClr val="FFD966"/></a:gs><a:gs pos="50000"><a:srgbClr val="BF9000"/></a:gs><a:gs pos="100000"><a:srgbClr val="FFF2CC"/></a:gs></a:gsLst><a:lin ang="5400000" scaled="0"/></a:gradFill>'))
tb, r = textbox(s, 500, 80, 440, 120, "OUTLINE")
rPr = r._r.get_or_add_rPr()
rPr.insert(0, frag('<a:ln w="19050"><a:solidFill><a:srgbClr val="1F4E79"/></a:solidFill></a:ln>'))
rPr.insert(1, frag('<a:noFill/>'))
tb, r = textbox(s, 40, 250, 440, 120, "PHOTO", 96)
rId2 = s.part.get_or_add_image_part(img)[1]
rPr = r._r.get_or_add_rPr()
rPr.append(frag('<a:blipFill><a:blip r:embed="%s"/><a:stretch><a:fillRect/></a:stretch></a:blipFill>' % rId2))
tb, r = textbox(s, 500, 250, 400, 200, "ARCH TEXT", 48)
bodyPr = tb.text_frame._txBody.find(A + "bodyPr")
bodyPr.insert(0, frag('<a:prstTxWarp prst="textArchUp"><a:avLst/></a:prstTxWarp>'))  # must be bodyPr's first child

# 11 3D: isometric camera + extrusion + bevel
s = new("11 scene3d isometricOffAxis2Left + sp3d extrusion + bevelT")
sh = box(s, x=300, y=150, w=200, h=200)
set_sppr(sh, '''<a:solidFill><a:srgbClr val="2E75B6"/></a:solidFill><a:ln><a:noFill/></a:ln>
<a:scene3d><a:camera prst="isometricOffAxis2Left"/><a:lightRig rig="threePt" dir="t"/></a:scene3d>
<a:sp3d extrusionH="762000" prstMaterial="matte"><a:bevelT w="63500" h="25400"/><a:extrusionClr><a:srgbClr val="1F4E79"/></a:extrusionClr></a:sp3d>''')

# 12 blur effect on picture
s = new("12 a:blur rad on picture (effectLst)")
pic = s.shapes.add_picture(img, Pt(80), Pt(100), Pt(360), Pt(360))
pic._element.spPr.append(frag('<a:effectLst><a:blur rad="190500" grow="0"/></a:effectLst>'))

# 13 morph transition wrapped for compatibility
s = new("13 morph transition (mc:AlternateContent + p159:morph)")
MC = "http://schemas.openxmlformats.org/markup-compatibility/2006"
P159 = "http://schemas.microsoft.com/office/powerpoint/2015/09/main"
trans = etree.fromstring(
    '<mc:AlternateContent xmlns:mc="%s" xmlns:p="%s"><mc:Choice xmlns:p159="%s" Requires="p159">'
    '<p:transition spd="slow"><p159:morph option="byObject"/></p:transition></mc:Choice>'
    '<mc:Fallback><p:transition spd="slow"><p:fade/></p:transition></mc:Fallback></mc:AlternateContent>' % (MC, NS["p"], P159))
sld = s._element
clr = sld.find("{%s}clrMapOvr" % NS["p"])
clr.addnext(trans)


# 14 gradient outline (glass card edge): white 0% at 0 -> white 100% at 60%, lin 45deg
s = new("14 a:ln with gradFill (gradient outline)")
sh = box(s, x=200, y=120, w=500, h=300, kind=MSO_SHAPE.ROUNDED_RECTANGLE)
set_sppr(sh, '''<a:solidFill><a:srgbClr val="1F4E79"/></a:solidFill>
<a:ln w="38100"><a:gradFill><a:gsLst><a:gs pos="0"><a:srgbClr val="FFC000"/></a:gs><a:gs pos="60000"><a:srgbClr val="FFC000"><a:alpha val="0"/></a:srgbClr></a:gs></a:gsLst><a:lin ang="2700000" scaled="0"/></a:gradFill></a:ln>''')

# 15 tiled texture fill
s = new("15 blipFill with a:tile (texture tiling, 30% scale)")
rId3 = s.part.get_or_add_image_part(img)[1]
sh = box(s, x=100, y=100, w=700, h=380)
set_sppr(sh, '<a:blipFill dpi="0" rotWithShape="0"><a:blip r:embed="%s"><a:alphaModFix amt="50000"/></a:blip><a:srcRect/><a:tile tx="0" ty="0" sx="30000" sy="30000" flip="none" algn="tl"/></a:blipFill>' % rId3)

prs.save(out)
print("saved", out, len(prs.slides._sldIdLst), "slides")
