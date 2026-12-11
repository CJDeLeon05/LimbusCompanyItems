"""Chance & Choice's dial face (512 x 512), as its E.G.O gift sprite draws it seen straight on: a torn diagonal split,
blue on the left marked "150%" in yellow, yellow on the right marked "-50%" in blue, a dark outline.
    python chance_texture.py <out.png>"""
import sys, math
import numpy as np
from PIL import Image, ImageDraw, ImageFont

N = 512
BLUE, YELLOW, INK = (52, 176, 228), (250, 222, 84), (28, 20, 14)
img = Image.new("RGB", (N, N), YELLOW); d = ImageDraw.Draw(img)
# the torn split: from the top a little right of centre down to the bottom a little left, ragged
rng = np.random.default_rng(5)
pts = []
for i in range(25):
    t = i / 24; y = t * N
    x = N * (0.56 - 0.18 * t) + rng.normal(0, 9) + 14 * math.sin(t * 17)
    pts.append((x, y))
d.polygon([(0, 0)] + pts + [(0, N)], fill=BLUE)
d.line(pts, fill=(255, 245, 200), width=5)
try: font = ImageFont.truetype("C:/Windows/Fonts/arialbd.ttf", 70)
except OSError: font = ImageFont.load_default()
def text(s, cx, cy, col):
    b = d.textbbox((0, 0), s, font=font); w, h = b[2] - b[0], b[3] - b[1]
    tx = Image.new("RGBA", (w + 20, h + 30), (0, 0, 0, 0)); td = ImageDraw.Draw(tx)
    td.text((10 - b[0], 10 - b[1]), s, font=font, fill=col)
    tx = tx.rotate(12, expand=True, resample=Image.BICUBIC)
    img.paste(tx, (int(cx - tx.width / 2), int(cy - tx.height / 2)), tx)
text("150%", N * 0.24, N * 0.38, YELLOW)
text("-50%", N * 0.74, N * 0.60, BLUE)
# the rim's dark line round the face
m = Image.new("L", (N, N), 0); ImageDraw.Draw(m).ellipse((6, 6, N - 6, N - 6), fill=255)
out = Image.new("RGB", (N, N), INK); out.paste(img, (0, 0), m)
out.save(sys.argv[1]); print("TEXTURE", out.size)
