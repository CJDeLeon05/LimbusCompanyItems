"""The Book of Vengeance's texture atlas (512 x 256): left half the cover's purple marbling (darker purple and violet
flame-like swirls, faint thin light cracks), right half the mottled bronze of its rim, bands, medallion and chain
(light gold with dark brown patches), as in Limbus Company's gift render and sprite.
    python book_texture.py <out.png>"""
import sys
import numpy as np
from PIL import Image

rng = np.random.default_rng(7)
N = 256


def noise(n, octaves=5, seed=0, base=4):
    r = np.random.default_rng(seed); out = np.zeros((n, n)); amp = 1.0; tot = 0
    for o in range(octaves):
        s = base * 2 ** o
        g = r.random((s + 1, s + 1)); g[-1] = g[0]; g[:, -1] = g[:, 0]          # tiles
        x = np.linspace(0, s, n, endpoint=False); i = x.astype(int); f = x - i; f = f * f * (3 - 2 * f)
        a = g[i][:, i] * (1 - f)[None, :] + g[i][:, i + 1] * f[None, :]
        b = g[i + 1][:, i] * (1 - f)[None, :] + g[i + 1][:, i + 1] * f[None, :]
        out += amp * (a * (1 - f)[:, None] + b * f[:, None]); tot += amp; amp *= 0.5
    return out / tot


def warp(n, seed):
    wx, wy = noise(n, 4, seed + 1), noise(n, 4, seed + 2)
    base = noise(n, 5, seed)
    yy, xx = np.mgrid[0:n, 0:n]
    sx = ((xx + (wx - 0.5) * 90) % n).astype(int); sy = ((yy + (wy - 0.5) * 90) % n).astype(int)
    return base[sy, sx]


def lerp(c0, c1, t): return np.array(c0)[None, None] * (1 - t[..., None]) + np.array(c1)[None, None] * t[..., None]


# cover: flame-like marbling
m = warp(N, 3)
flames = np.clip((m - 0.42) * 5, 0, 1)                     # dark swirls
violet = np.clip((warp(N, 11) - 0.55) * 6, 0, 1)            # lighter violet veins
cover = lerp((88, 34, 120), (34, 12, 52), flames)
cover = cover * (1 - 0.6 * violet[..., None]) + np.array((150, 70, 190)) * 0.6 * violet[..., None]
c = warp(N, 23); cracks = np.exp(-((c - 0.5) / 0.006) ** 2) * (noise(N, 3, 31) > 0.55)
cover = cover * (1 - 0.5 * cracks[..., None]) + np.array((215, 170, 235)) * 0.5 * cracks[..., None]
# bronze: light gold with dark brown camo patches
b = noise(N, 4, 41, 16); b2 = noise(N, 4, 43, 12)
dark = np.clip((b - 0.56) * 14, 0, 1); mid = np.clip((b2 - 0.5) * 8, 0, 1)
bronze = lerp((214, 182, 112), (150, 118, 62), mid)
bronze = bronze * (1 - dark[..., None]) + np.array((74, 52, 24)) * dark[..., None]
img = np.concatenate([cover, bronze], axis=1).clip(0, 255).astype(np.uint8)
Image.fromarray(img).save(sys.argv[1])
print("TEXTURE", img.shape)
