"""Traces Laevateinn's parts off CJ's side-view sheet (ref/laevateinn_ref_sheet.png, the four forms, hilt on the
left) and makes its textures. Writes tex/laevateinn_parts.json (per part: columns of (u, top v, bottom v) in sheet
pixels, the hilt's centre line, thickness) for tools/blender_laevateinn.py, and three textures in tex/:
laevateinn_sheet.png (the sheet as drawn: the hot look), laevateinn_dark.png (the same with its orange cooled to
dark metal: the sealed look) and laevateinn_emit.png (only the glowing paint, for emission).

    python laevateinn_trace.py [model dir]
"""
import json, os, sys
import numpy as np
from PIL import Image

D = sys.argv[1] if len(sys.argv) > 1 else r"Z:\ModelPlayground\models\laevateinn"
src = Image.open(os.path.join(D, "ref", "laevateinn_ref_sheet.png")).convert("RGB")
a = np.asarray(src).astype(np.float32)
H, W = a.shape[:2]
ink = a.min(axis=2) < 225                         # anything that isn't the white paper

def column(u, r0, r1):
    rows = np.nonzero(ink[r0:r1, u])[0]
    return (r0 + rows[0], r0 + rows[-1]) if len(rows) else None

def profile(u0, u1, r0, r1, step=3, smooth=2):
    cols = []
    for u in range(u0, u1 + 1, step):
        c = column(u, r0, r1)
        if c: cols.append([u, float(c[0]), float(c[1])])
    if u1 not in [c[0] for c in cols]:
        c = column(u1, r0, r1)
        if c: cols.append([u1, float(c[0]), float(c[1])])
    t = np.array(cols)
    for k in (1, 2):                              # a little smoothing (median of neighbours)
        v = t[:, k].copy()
        for i in range(len(v)):
            t[i, k] = np.median(v[max(0, i - smooth): i + smooth + 1])
    return t.tolist()

def line(p, q):
    return lambda u: p[1] + (q[1] - p[1]) * (u - p[0]) / (q[0] - p[0])

def clip(cols, top=None, bot=None):
    out = []
    for u, t, b in cols:
        if top: t = max(t, top(u))
        if bot: b = min(b, bot(u))
        if b - t > 1: out.append([u, t, b])
    return out

parts = {}
def part(name, cols, vc, half, form, glow=False):
    parts[name] = {"cols": cols, "vc": vc, "half": half, "form": form, "glow": glow}

# form 2's rows (the case without chains): 375-610, hilt centre line v 500
F2, F3, F4 = (375, 610), (690, 880), (1020, 1110)
L2 = line((345, 437), (1045, 455))          # the case's main top edge (the raised block sits above it)
S2 = line((347, 500), (1045, 492))          # where the hot top plate meets the dark lower plate
hilt = profile(86, 292, *F2, step=2, smooth=1)       # (past 292 the case's collar starts below it)
hilt += [[u, hilt[-1][1], hilt[-1][2]] for u in (298, 304)]    # run it on a little, into the collar / the blade's base
part("Hilt", hilt, 500, "hilt", 0)
part("Case_Collar", profile(296, 348, *F2), 500, 0.056, 2)
part("Case_TopBlock", clip(profile(362, 617, *F2), bot=L2), 500, 0.042, 2, True)
part("Case_TopPlate", clip(profile(347, 1045, *F2), top=L2, bot=S2), 500, 0.050, 2, True)
lower = clip(profile(347, 1045, *F2), top=S2)
cuts = [347, 520, 700, 870, 1045]
def at(cols, u):                            # a column at exactly u, interpolated, so neighbouring pieces meet with no gap
    for (ua, ta, ba), (ub, tb, bb) in zip(cols, cols[1:]):
        if ua <= u <= ub:
            f = (u - ua) / (ub - ua); return [u, ta + (tb - ta) * f, ba + (bb - ba) * f]
for i in range(4):
    inner = [c for c in lower if cuts[i] < c[0] < cuts[i + 1]]
    part(f"Case_Lower_{i + 1}", [at(lower, cuts[i])] + inner + [at(lower, cuts[i + 1])], 500, 0.055, 2)
part("Case_EndCap", profile(1045, 1078, *F2), 500, 0.060, 2)
# form 3 (the trimmed lower casing and the glowing core above it): rows 690-880, centre v 795
S3 = line((372, 782), (885, 803))
part("Core_FrontPlate", profile(296, 372, *F3), 795, 0.047, 3)
part("Core_GlowTop", clip(profile(372, 885, *F3), bot=S3), 795, 0.036, 3, True)
part("Core_Lower", clip(profile(372, 885, *F3), top=S3), 795, 0.044, 3)
part("Core_EndCap", profile(885, 956, *F3), 795, 0.046, 3)
# form 4: the bare blade, rows 1020-1110, centre v 1075
blade = profile(312, 921, *F4, step=3, smooth=1)
blade = [[u, blade[0][1], blade[0][2]] for u in (300, 306)] + blade      # back to the hilt: no gap at its base
part("Blade", blade, 1075, "blade", 4, True)

# ---- one sword: every layer fits inside the next, on the same hilt and axis. The core casing (form 3) is clamped
#      inside the outer case (forms 1-2), the blade (form 4) inside the core, all measured from each form's hilt line,
#      with a few pixels' clearance. (The thickness nests too: blade 1 cm < core 3.6-4.7 cm < case 5-6 cm, half widths.)
GAP = 4
outer = profile(296, 1078, *F2)
core = profile(296, 956, *F3)
def env(cols, u):
    best = min(cols, key=lambda c: abs(c[0] - u)); return best
def nest(name, inner_vc, outer_cols, outer_vc):
    out = []
    for u, t, b in parts[name]["cols"]:
        _, ot, ob = env(outer_cols, u)
        lo, hi = ot - outer_vc + GAP, ob - outer_vc - GAP          # the outer layer's inside, relative to its hilt line
        rt, rb = max(t - inner_vc, lo), min(b - inner_vc, hi)
        if rb - rt < 3: rt, rb = (rt + rb) / 2 - 1.5, (rt + rb) / 2 + 1.5
        out.append([u, rt + inner_vc, rb + inner_vc])
    parts[name]["cols"] = out
for n in ("Core_FrontPlate", "Core_GlowTop", "Core_Lower", "Core_EndCap"): nest(n, 795, outer, 500)
nest("Blade", 1075, [[u, t, b] for u, t, b in core], 795)
# the core's own pieces: keep GlowTop above Core_Lower after clamping (they share the line S3)
with open(os.path.join(D, "tex", "laevateinn_parts.json"), "w") as f:
    json.dump({"W": W, "H": H, "parts": parts}, f)

# ---- swatches: two plain patches painted into a blank corner of every texture, for the faces that aren't seen in the
#      side view (tops, bottoms, ends): A is dark metal in every texture; B is the hot orange in the hot one and the
#      emission one, and dark metal in the cooled one. (u0, v0, u1, v1) in pixels.
SW = {"A": [4, 4, 44, 44], "B": [52, 4, 92, 44]}
# ---- textures. The paper round each drawing is filled with the nearest ink, so a part's top, bottom and ends (which
#      sample the outline's edge) come out dark metal, not white.
from scipy import ndimage
_, (iy, ix) = ndimage.distance_transform_edt(~ink, return_indices=True)
a = a[iy, ix]
r, g, b = a[..., 0], a[..., 1], a[..., 2]
mx, mn = a.max(axis=2), a.min(axis=2)
sat = (mx - mn) / np.maximum(mx, 1)
hot = (r > 120) & (r - b > 70) & (sat > 0.45) & ~((r > 200) & (g > 150) & (b > 90) & (abs(r - g) < 60))  # orange/red/yellow paint, not the gold chain
hot_f = hot.astype(np.float32)
lum = 0.3 * r + 0.59 * g + 0.11 * b
cool = 18 + (lum / 255.0) ** 1.6 * 120                         # the orange cooled: dark gunmetal, highlights kept as grey lines
warm = (r > 60) & (r - b > 35) & (sat > 0.3)                 # the orange plus its brown glow on nearby metal
dark = a.copy()
for k, tint in enumerate((1.0, 1.02, 1.08)):
    dark[..., k] = np.where(warm, cool * tint, a[..., k])
def swatch(img, key, rgb):
    u0, v0, u1, v1 = SW[key]; img[v0:v1, u0:u1] = rgb
METAL, HOT, COOL = (30, 30, 34), (238, 104, 34), (34, 34, 39)
swatch(dark, "A", METAL); swatch(dark, "B", COOL)
Image.fromarray(np.clip(dark, 0, 255).astype(np.uint8)).save(os.path.join(D, "tex", "laevateinn_dark.png"))
emit = a * hot_f[..., None]
swatch(emit, "A", (0, 0, 0)); swatch(emit, "B", HOT)
swatch(a, "A", METAL); swatch(a, "B", HOT)
Image.fromarray(np.clip(emit, 0, 255).astype(np.uint8)).save(os.path.join(D, "tex", "laevateinn_emit.png"))
Image.fromarray(np.clip(a, 0, 255).astype(np.uint8)).save(os.path.join(D, "tex", "laevateinn_sheet.png"))
for n, p in parts.items(): print(n, len(p["cols"]), "columns")
print("SWATCHES", json.dumps(SW))
