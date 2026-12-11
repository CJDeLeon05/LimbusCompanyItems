"""Masks, profiles and textures for gift-sprite models (the Golden Urn and the Ancient Effigy), from Limbus Company's
120 px E.G.O gift sprites in each model's ref/ folder.
    python gift_prep.py <goldenurn|ancienteffigy> <model folder>
Writes work/shape.npz (the sprite's mask, upsampled x4 and smoothed, plus per-kind data) and tex/<kind>_tex.png:
the sprite upscaled x4 with its colours bled past the outline, so the model's rim never samples the background."""
import sys, os
import numpy as np
from PIL import Image
from scipy import ndimage

kind, D = sys.argv[1], sys.argv[2]
src = [f for f in os.listdir(os.path.join(D, "ref")) if f.endswith(".webp")][0]
im = Image.open(os.path.join(D, "ref", src)).convert("RGBA")
UP = 4
big = im.resize((im.width * UP, im.height * UP), Image.LANCZOS)
a = np.asarray(big).astype(float)
alpha = ndimage.gaussian_filter(a[..., 3] / 255, 1.5)
mask = alpha > 0.5
lab, n = ndimage.label(mask); sz = ndimage.sum(mask, lab, range(1, n + 1)); mask = lab == (np.argmax(sz) + 1)
mask = ndimage.binary_fill_holes(mask)
# texture: bleed the drawn colours outward (nearest drawn pixel) so the rim samples colour, not the background
solid = a[..., 3] > 200
idx = ndimage.distance_transform_edt(~solid, return_distances=False, return_indices=True)
rgb = a[..., :3][idx[0], idx[1]]
os.makedirs(os.path.join(D, "tex"), exist_ok=True); os.makedirs(os.path.join(D, "work"), exist_ok=True)
Image.fromarray(rgb.clip(0, 255).astype(np.uint8)).save(os.path.join(D, "tex", kind + "_tex.png"))
H, W = mask.shape
rows = np.nonzero(mask.any(1))[0]
extra = {}
if kind == "goldenurn":
    # the lathe profile: per row, the drawn half-width about the urn's axis
    cx = np.mean([np.nonzero(mask[r])[0].mean() for r in rows])
    prof = []
    for r in rows:
        cs = np.nonzero(mask[r])[0]
        prof.append((r, (cs.max() - cs.min() + 1) / 2))
    extra = dict(profile=np.array(prof, float), cx=cx)
else:
    # the plinth: the bottom rows where the outline jumps out wide; the figure above
    widths = np.array([mask[r].sum() for r in range(H)])
    body = np.median(widths[int(H * 0.55):int(H * 0.7)])
    top_of_plinth = next(r for r in range(int(H * 0.7), H) if widths[r] > 1.5 * body)
    fig = mask.copy(); fig[top_of_plinth:] = False
    lab, n = ndimage.label(fig); sz = ndimage.sum(fig, lab, range(1, n + 1)); fig = lab == (np.argmax(sz) + 1)
    dist = ndimage.distance_transform_edt(fig)
    loc = ndimage.maximum_filter(dist, size=41)                       # the local half-thickness drawn
    h = np.sqrt(np.clip(2 * dist * loc - dist ** 2, 0, None))         # round sections
    cs = np.nonzero(fig[int(H * 0.45)])[0]; cx = (cs.min() + cs.max()) / 2   # the body's centre line
    # wings (out beyond the torso) stay slabs, not puffed out as thick as they are wide
    torso = np.abs(np.arange(W)[None, :] - cx) < (cs.max() - cs.min()) / 2 + 6
    h = np.where(torso, h * 0.75, np.minimum(h, 0.035 * H) )
    plinth = []
    for r in range(top_of_plinth, rows[-1] + 1):
        c2 = np.nonzero(mask[r])[0]
        if len(c2): plinth.append((r, c2.min(), c2.max()))
    extra = dict(fig=fig, h=h, cx=cx, plinth=np.array(plinth, float), top_of_plinth=top_of_plinth)
np.savez(os.path.join(D, "work", "shape.npz"), mask=mask, H=H, W=W, **extra)
print("PREP", kind, mask.shape, {k: np.shape(v) for k, v in extra.items()})
