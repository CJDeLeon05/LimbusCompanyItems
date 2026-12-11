"""E.G.O-Gift-style README card: icon slot with hazard-stripe frame, red name banner, tag strip, description panel.
    python make_card.py <icon.png> <out.png> "<name>" "<tag>" "<description>" """
import sys, random, math
from PIL import Image, ImageDraw, ImageFont, ImageFilter, ImageChops
icon_p, out, name, tag, desc = sys.argv[1:6]
S = 2                                      # draw at 2x, scale down at the end
Wd, PAD = 700 * S, 18 * S
F = "C:/Windows/Fonts/"
def font(sz, bold=True):
    f = ImageFont.truetype(F + "bahnschrift.ttf", sz * S)
    try: f.set_variation_by_name("Bold" if bold else "SemiLight SemiCondensed")
    except Exception: pass
    return f
random.seed(name)

def grunge(w, h, base, amt=18, scratches=40):
    im = Image.new("RGB", (w, h), base); px = im.load()
    n = Image.effect_noise((w // 4, h // 4), 40).resize((w, h), Image.BICUBIC)
    im = Image.blend(im, Image.merge("RGB", [n] * 3), amt / 255)
    d = ImageDraw.Draw(im)
    for _ in range(scratches):
        x, y = random.randrange(w), random.randrange(h); l = random.randrange(10, 60) * S; a = random.uniform(-0.6, 0.6)
        c = tuple(min(255, v + random.randrange(10, 30)) for v in base)
        d.line((x, y, x + l * math.cos(a), y + l * math.sin(a)), fill=c, width=1)
    return im

def chamfer_mask(w, h, c):
    m = Image.new("L", (w, h), 0)
    ImageDraw.Draw(m).polygon([(c, 0), (w - c, 0), (w, c), (w, h - c), (w - c, h), (c, h), (0, h - c), (0, c)], fill=255)
    return m

def panel(card, box, base, edge, c=10 * S, bw=3 * S):
    x0, y0, x1, y1 = box; w, h = x1 - x0, y1 - y0
    card.paste(Image.new("RGB", (w, h), edge), (x0, y0), chamfer_mask(w, h, c))
    card.paste(grunge(w - 2 * bw, h - 2 * bw, base), (x0 + bw, y0 + bw), chamfer_mask(w - 2 * bw, h - 2 * bw, c - bw // 2))

def wrap(text, f, width, d):
    lines = []
    for para in text.split("\n"):
        cur = ""
        for word in para.split():
            t = (cur + " " + word).strip()
            if d.textlength(t, font=f) <= width: cur = t
            else: lines.append(cur); cur = word
        lines.append(cur)
    return lines

# layout
ICON = 210 * S
top = PAD + ICON + PAD
fd = font(19, False)
if any("\u2e80" <= ch <= "\u9fff" for ch in desc):   # Chinese characters: Bahnschrift has none, JhengHei has both
    fd = ImageFont.truetype(F + "msjh.ttc", 19 * S)
probe = ImageDraw.Draw(Image.new("RGB", (1, 1)))
lines = wrap(desc, fd, Wd - 2 * PAD - 70 * S, probe)
lh = 27 * S
descH = len(lines) * lh + 56 * S
H = top + descH + PAD
card = grunge(Wd, H, (44, 34, 27), 22, 120)
cd = ImageDraw.Draw(card)
# outer worn-metal rim with rivets
cd.rectangle((0, 0, Wd - 1, H - 1), outline=(92, 74, 58), width=4 * S)
cd.rectangle((6 * S, 6 * S, Wd - 7 * S, H - 7 * S), outline=(24, 18, 14), width=2 * S)
for x, y in ((12, 12), (Wd // S - 12, 12), (12, H // S - 12), (Wd // S - 12, H // S - 12)):
    cd.ellipse(((x - 4) * S, (y - 4) * S, (x + 4) * S, (y + 4) * S), fill=(120, 100, 80), outline=(30, 22, 16))

# icon slot: hazard-stripe frame
x0, y0 = PAD + 4 * S, PAD
slot = Image.new("RGB", (ICON, ICON), (20, 16, 13)); sd = ImageDraw.Draw(slot)
for k in range(-ICON, ICON * 2, 22 * S):
    sd.polygon([(k, 0), (k + 11 * S, 0), (k + 11 * S - ICON, ICON), (k - ICON, ICON)], fill=(214, 172, 40))
inner = 16 * S
slot.paste(grunge(ICON - 2 * inner, ICON - 2 * inner, (36, 30, 26), 16, 10), (inner, inner),
           chamfer_mask(ICON - 2 * inner, ICON - 2 * inner, 8 * S))
ic = Image.open(icon_p).convert("RGBA"); bb = ic.getbbox(); ic = ic.crop(bb)
fit = ICON - 2 * inner - 20 * S; sc = fit / max(ic.size); ic = ic.resize((max(1, int(ic.width * sc)), max(1, int(ic.height * sc))), Image.LANCZOS)
# black outline like the gift icons
a = ic.split()[3].filter(ImageFilter.MaxFilter(7))
outl = Image.new("RGBA", ic.size, (0, 0, 0, 255)); outl.putalpha(a)
ox, oy = (ICON - ic.width) // 2, (ICON - ic.height) // 2
slot.paste(outl, (ox, oy), outl); slot.paste(ic, (ox, oy), ic)
frame_edge = Image.new("RGB", (ICON + 8 * S, ICON + 8 * S), (14, 11, 9))
card.paste(frame_edge, (x0 - 4 * S, y0 - 4 * S), chamfer_mask(ICON + 8 * S, ICON + 8 * S, 22 * S))
card.paste(slot, (x0, y0), chamfer_mask(ICON, ICON, 20 * S))

# red name banner
bx0 = x0 + ICON + 22 * S; bx1 = Wd - PAD
by0, by1 = PAD + 4 * S, PAD + 4 * S + 100 * S
cd.rectangle((bx0 - 3 * S, by0 - 3 * S, bx1 + 3 * S, by1 + 3 * S), fill=(18, 12, 10))
red = Image.new("RGB", (bx1 - bx0, by1 - by0)); rd = ImageDraw.Draw(red)
for y in range(red.height):
    t = y / red.height; rd.line((0, y, red.width, y), fill=(int(250 - 40 * t), int(18 + 6 * (1 - t)), 14))
red = Image.blend(red, grunge(red.width, red.height, (200, 20, 14), 30, 30), 0.25)
card.paste(red, (bx0, by0), chamfer_mask(red.width, red.height, 8 * S))
nf = 40
while True:
    f = font(nf); 
    if cd.textlength(name, font=f) <= (bx1 - bx0) - 36 * S or nf <= 20: break
    nf -= 1
cy = (by0 + by1) // 2
cd.text(((bx0 + bx1) // 2 + 2 * S, cy + 3 * S), name, font=f, fill=(60, 0, 0), anchor="mm")
cd.text(((bx0 + bx1) // 2, cy), name, font=f, fill=(246, 232, 205), anchor="mm", stroke_width=2 * S, stroke_fill=(70, 8, 6))

# tag strip
ty0, ty1 = by1 + 18 * S, y0 + ICON
panel(card, (bx0, ty0, bx1, ty1), (78, 58, 42), (22, 16, 12), 8 * S)
cd.text((bx0 + 22 * S, (ty0 + ty1) // 2), tag, font=font(24), fill=(236, 222, 196), anchor="lm")

# description panel with chevrons
dx0, dy0, dx1, dy1 = PAD, top, Wd - PAD, H - PAD
panel(card, (dx0, dy0, dx1, dy1), (52, 38, 29), (22, 16, 12), 12 * S)
mx = (dx0 + dx1) // 2
cd.polygon([(mx - 9 * S, dy0 + 20 * S), (mx + 9 * S, dy0 + 20 * S), (mx, dy0 + 8 * S)], fill=(236, 222, 196))
cd.polygon([(mx - 9 * S, dy1 - 20 * S), (mx + 9 * S, dy1 - 20 * S), (mx, dy1 - 8 * S)], fill=(236, 222, 196))
y = dy0 + 30 * S
for ln in lines:
    cd.text((dx0 + 34 * S, y), ln, font=fd, fill=(238, 226, 206)); y += lh
card.resize((Wd // S, H // S), Image.LANCZOS).save(out)
print("CARD", out, Wd // S, H // S)
