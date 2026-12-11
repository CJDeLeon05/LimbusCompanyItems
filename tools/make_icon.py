"""The mod icon: CJ's emblem, its white surround swapped for black, at 256 x 256.

    python make_icon.py <emblem.png> <out icon.png>

The surround is found by flooding in from the edges over near-white pixels; the light fringe along the emblem's edge
is darkened by how white it is, so no white halo is left.
"""
import sys
from collections import deque
from PIL import Image

src, out = sys.argv[1], sys.argv[2]
im = Image.open(src).convert("RGB")
W, H = im.size
px = im.load()
light = lambda c: min(c) > 170
bg = [[False] * W for _ in range(H)]
q = deque((x, y) for x in range(W) for y in (0, H - 1))
q.extend((x, y) for y in range(H) for x in (0, W - 1))
while q:
    x, y = q.popleft()
    if not (0 <= x < W and 0 <= y < H) or bg[y][x] or not light(px[x, y]): continue
    bg[y][x] = True
    q.extend(((x + 1, y), (x - 1, y), (x, y + 1), (x, y - 1)))
res = Image.new("RGB", (W, H))
rp = res.load()
for y in range(H):
    for x in range(W):
        if bg[y][x]: rp[x, y] = (0, 0, 0); continue
        r, g, b = px[x, y]
        near = any(0 <= x + dx < W and 0 <= y + dy < H and bg[y + dy][x + dx] for dx in (-2, -1, 0, 1, 2) for dy in (-2, -1, 0, 1, 2))
        if near:
            k = 1 - min(r, g, b) / 255          # how far from white this fringe pixel is
            r, g, b = int(r * k), int(g * k), int(b * k)
        rp[x, y] = (r, g, b)
side = int(max(W, H) * 1.06)                      # a little black margin round it
canvas = Image.new("RGB", (side, side))
canvas.paste(res, ((side - W) // 2, (side - H) // 2))
canvas.resize((256, 256), Image.LANCZOS).save(out)
print("wrote", out)
