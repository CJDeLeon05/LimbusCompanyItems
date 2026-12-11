"""The Golden Urn's wrap-around texture and relief, redrawn clean at 2048 x 1024 from its gift sprite's design:
glossy gold, warmer toward the foot, and twice round the belly the sprite's motif: a big dark swirling band (a tiger's
tail curling into a crescent) edged by a bright gold rim, with gold leafy curls drawn in dark strokes beside it.
u runs once round the urn (seamless), v down its outline by distance travelled (top of the lip 0, foot 1).
Writes tex/goldenurn_wrap.png (colour) and tex/goldenurn_height.png (the relief: the band, its rim and the curls raised).
    python urn_texture.py <tex folder>"""
import sys, os
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

W, H = 2048, 1024
T = W // 2                                   # one motif per half
col = Image.new("RGB", (W, H)); hgt = Image.new("L", (W, H), 0)
cd, hd = ImageDraw.Draw(col), ImageDraw.Draw(hgt)
# gold, lighter at the shoulder, deeper orange toward the foot
for y in range(H):
    t = y / H
    c = (int(245 - 40 * t), int(190 - 75 * t), int(60 - 40 * t))
    cd.line([(0, y), (W, y)], fill=c)
DARK, RIM, CURL = (58, 30, 8), (255, 222, 120), (70, 36, 10)
for k in range(2):
    ox = k * T
    # round the urn a pixel is shorter than down it (about 2/3), so circles are drawn half again as wide
    SX = 1.5
    def E(cx, cy, r):
        cy -= 80                              # the belly bulges highest above its middle
        return [ox + 512 + (cx - 512) * SX - r * SX, cy - r, ox + 512 + (cx - 512) * SX + r * SX, cy + r]
    # the crescent band: a big disc with a smaller one carved out of its upper right
    cd.ellipse(E(470, 560, 300), fill=DARK); hd.ellipse(E(470, 560, 300), fill=150)
    for y in range(H):                        # re-lay the gold gradient where the carve goes
        pass
    carve = Image.new("L", (W, H), 0); ImageDraw.Draw(carve).ellipse(E(570, 470, 255), fill=255)
    gold = Image.new("RGB", (W, H))
    gd = ImageDraw.Draw(gold)
    for y in range(H):
        t = y / H; gd.line([(0, y), (W, y)], fill=(int(245 - 40 * t), int(190 - 75 * t), int(60 - 40 * t)))
    col.paste(gold, (0, 0), carve); hgt.paste(0, (0, 0), carve)
    # the bright rim along the band's outer edge (the tail's edge), from its tip round the bottom
    cd.arc(E(470, 560, 292), 95, 330, fill=RIM, width=26); hd.arc(E(470, 560, 292), 95, 330, fill=255, width=26)
    # the tail's inner edge
    cd.arc(E(570, 470, 260), 128, 212, fill=RIM, width=14); hd.arc(E(570, 470, 260), 128, 212, fill=220, width=14)
    # the leafy curls: a frond of comma strokes curling out of the band's mouth, upper right
    for i in range(7):
        a = np.radians(200 + i * 20)
        cx, cy = 600 + 190 * np.cos(a) * 0.9, 470 + 190 * np.sin(a) * 0.9
        r = 70 - i * 5
        cd.arc(E(cx, cy, r), 200 + i * 20, 330 + i * 20, fill=CURL, width=16)
        hd.arc(E(cx, cy, r), 200 + i * 20, 330 + i * 20, fill=200, width=16)
    # a few small leaf flicks along the band, as in the sprite
    for i in range(5):
        a = np.radians(110 + i * 32)
        cx, cy = 470 + 235 * np.cos(a), 560 + 235 * np.sin(a)
        cd.arc(E(cx, cy, 34), 0, 160, fill=RIM, width=10); hd.arc(E(cx, cy, 34), 0, 160, fill=230, width=10)
# keep the lip and the foot plain gold (above and below the belly)
for y0, y1 in ((0, 150), (930, H)):
    for y in range(y0, y1):
        t = y / H; cd.line([(0, y), (W, y)], fill=(int(245 - 40 * t), int(190 - 75 * t), int(60 - 40 * t)))
    hd.rectangle([0, y0, W, y1], fill=0)
out = sys.argv[1]
col.filter(ImageFilter.GaussianBlur(1.2)).save(os.path.join(out, "goldenurn_wrap.png"))
hgt.filter(ImageFilter.GaussianBlur(6)).save(os.path.join(out, "goldenurn_height.png"))
print("URN TEXTURE", col.size)
