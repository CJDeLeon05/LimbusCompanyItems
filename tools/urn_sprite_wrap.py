"""The Golden Urn's texture from its own gift sprite, enhanced: the sprite upscaled x16 with Real-ESRGAN (anime model,
Z:/Tools/realesrgan, run twice at x4), its black side outline and side shading taken off (filled from the gold next to
it), then wrapped round the turned urn: each texel (u round, v down the outline by distance) takes the sprite's pixel
at column cx + r cos(angle), the way a round pot shows its front, so the art sits on the curve un-squashed; the back is
the front's mirror, which meets it exactly at the sides (no seam).
    python urn_sprite_wrap.py <model folder>     (needs work/sprite_x16.png and work/shape.npz)
Writes tex/goldenurn_wrap.png (colour, 2048x1024), tex/goldenurn_height.png (relief: the gold motif raised, the dark
swirl level, the black strokes cut in) and work/sprite_clean.png (the cleaned sprite, to check)."""
import sys, os
import numpy as np
from PIL import Image
from scipy import ndimage as nd

D = sys.argv[1]
src = np.array(Image.open(os.path.join(D, "work", "sprite_x16.png")).convert("RGBA")).astype(np.float32)
rgb, al = src[..., :3], src[..., 3]
M = nd.binary_fill_holes(al > 128)
inside = nd.distance_transform_edt(M)
black = rgb.max(-1) < 55
# the side outline and the black side shading: black reaching in from the silhouette (a band), plus any black blob
# joined to it that is thick (strokes are thin: an opening of 9 px keeps only the thick parts)
band = M & black & (inside < 70)
thick = nd.binary_opening(M & black, iterations=9)
lab, n = nd.label(M & black)
touch = np.unique(lab[band | (thick & (inside < 220))]); touch = touch[touch > 0]
remove = M & (np.isin(lab, touch) & (thick | (inside < 70)))
remove = nd.binary_dilation(remove, iterations=3) & M
keep = M & ~remove
_, (iy, ix) = nd.distance_transform_edt(~keep, return_indices=True)
filled = rgb[iy, ix]
# smooth the filled parts so they read as gold shading, not smears
w = keep.astype(np.float32)
blur = np.stack([nd.gaussian_filter(filled[..., c], 18) for c in range(3)], -1)
fillmix = np.where(keep[..., None], filled, blur)
Image.fromarray(np.clip(np.concatenate([fillmix, (M * 255)[..., None]], -1), 0, 255).astype(np.uint8)).save(os.path.join(D, "work", "sprite_clean.png"))

# relief from the cleaned art: bright gold motif up, the dark swirl level, black strokes cut in
lum = fillmix @ np.array([0.3, 0.55, 0.15], np.float32)
strokes = (fillmix.max(-1) < 70) & M
gold = np.clip((lum - 110) / 90, 0, 1)
h = 0.35 + 0.45 * nd.gaussian_filter(gold, 6) - 0.35 * nd.gaussian_filter(strokes.astype(np.float32), 3)
h = np.clip(h, 0, 1)

S = np.load(os.path.join(D, "work", "shape.npz"))
prof = S["profile"].astype(np.float64); cx = float(S["cx"])
K = 16 / 4                                  # shape.npz is in x4 pixels, the art in x16
rad = np.convolve(np.pad(prof[:, 1], 6, mode="edge"), np.ones(13) / 13, mode="valid")
zz = -prof[:, 0]
seg = np.hypot(np.diff(rad), np.diff(zz)); arc = np.concatenate([[0], np.cumsum(seg)]); arc /= arc[-1]
W, H = 2048, 1024
t = (np.arange(H) + 0.5) / H
row = np.interp(t, arc, prof[:, 0]) * K
R = np.interp(t, arc, rad) * K * 0.97      # a touch inside the silhouette, clear of its rim
u = (np.arange(W) + 0.5) / W
col = cx * K + R[:, None] * np.cos(2 * np.pi * u)[None, :]
rr = np.repeat(row[:, None], W, 1)
def sample(img):
    if img.ndim == 2: return nd.map_coordinates(img, [rr, col], order=1, mode="nearest")
    return np.stack([nd.map_coordinates(img[..., c], [rr, col], order=1, mode="nearest") for c in range(img.shape[-1])], -1)
# outside the silhouette bleed the nearest body colour in, so the rim never samples background
_, (by, bx) = nd.distance_transform_edt(~M, return_indices=True)
bled = fillmix[by, bx]
wrap = sample(bled)
Image.fromarray(np.clip(wrap, 0, 255).astype(np.uint8)).save(os.path.join(D, "tex", "goldenurn_wrap.png"))
hh = sample(h[by, bx])
Image.fromarray((np.clip(hh, 0, 1) * 255).astype(np.uint8)).save(os.path.join(D, "tex", "goldenurn_height.png"))
print("WRAP", wrap.shape, "removed px", int(remove.sum()))
