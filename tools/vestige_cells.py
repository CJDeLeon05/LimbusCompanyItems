"""The Vestiges' fill: a packed mosaic of big interlocking angular shards with dark outlines, as an index map
(512 x 256, wraps left to right): red = shard colour index x 40 (0..160, five colours), 255 = the dark outline.
The mod colours it per tier. Also writes a preview texture per tier for the viewer.
    python vestige_cells.py <tex folder>"""
import sys, os
import numpy as np
from PIL import Image

W, H = 512, 256
rng = np.random.default_rng(11)
n = 140
P = np.stack([rng.uniform(0, W, n), rng.uniform(0, H, n)], 1)
P = np.concatenate([P, P + [W, 0], P - [W, 0]])                      # wrap round the jar
idx = np.tile(rng.integers(0, 5, n), 3)
yy, xx = np.mgrid[0:H, 0:W]
pts = np.stack([xx.ravel(), yy.ravel()], 1).astype(float)
# angular shards: Chebyshev-ish distance, stretched a little at a random angle per shard, gives straight jagged edges
d = np.empty((len(pts), len(P)))
ang = np.tile(rng.uniform(0, np.pi, n), 3)
for k in range(len(P)):
    v = pts - P[k]; c, s = np.cos(ang[k]), np.sin(ang[k])
    a, b = v[:, 0] * c + v[:, 1] * s, -v[:, 0] * s + v[:, 1] * c
    d[:, k] = np.maximum(np.abs(a) * 0.8, np.abs(b) * 1.25) + 0.35 * np.abs(a + b)
o = np.argsort(d, 1)[:, :2]
d1 = d[np.arange(len(pts)), o[:, 0]]; d2 = d[np.arange(len(pts)), o[:, 1]]
cell = idx[o[:, 0]]
edge = (d2 - d1) < 2.2
r = np.where(edge, 255, cell * 40).reshape(H, W).astype(np.uint8)
out = sys.argv[1]
Image.fromarray(np.stack([r, r, r], 2)).save(os.path.join(out, "vestige_cells.png"))
TIERS = {"Dark": [(20,20,22),(45,45,48),(70,70,74),(30,30,34),(90,90,95)],
 "Faint": [(110,110,112),(140,140,142),(165,165,168),(95,95,98),(185,185,188)],
 "Twinkling": [(235,228,205),(215,205,180),(245,240,225),(200,188,160),(225,215,190)],
 "Brilliant": [(190,150,90),(160,120,60),(215,180,110),(130,95,45),(230,200,140)],
 "Lunar": [(240,90,160),(80,150,240),(250,220,70),(230,60,60),(250,250,250)]}
for t, cols in TIERS.items():
    lut = np.zeros((256, 3), np.uint8); lut[:] = (12, 10, 12)
    for i, c in enumerate(cols): lut[i * 40] = c
    Image.fromarray(lut[r]).save(os.path.join(out, f"vestige_{t}.png"))
print("CELLS", r.shape)
