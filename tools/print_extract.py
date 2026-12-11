import numpy as np
from PIL import Image
from scipy import ndimage as nd
OUT = r'Z:/ModelPlayground/models/leiheng/print_panels/'
im = np.asarray(Image.open(r'Z:/ModelPlayground/models/leiheng/print_panels/_ref_rotated.png').convert('RGB')).astype(float)
L = im.mean(2)
R, G, B = im[..., 0], im[..., 1], im[..., 2]
gold = (R > 150) & (G > 110) & (B < 0.85 * G + 40) & (R - B > 40)
X0, X1 = 1340, 285          # hilt-side start of the blade, tip
rows = []
dbg = im.copy()
for x in range(X1, X0 + 1):
    col = L[1080:1450, x]; dark = np.where(col < 90)[0]
    if not len(dark): rows.append(None); continue
    top = 1080 + dark.min()
    bot = 1080 + dark.max()
    # gold band: walk up from the bottom outline over black, then over gold (dark dashes inside it allowed)
    y = bot
    while y > top and L[y, x] < 90: y -= 1
    while y > top:
        if gold[y, x]: y -= 1; continue
        k = y
        while k > top and not gold[k, x] and y - k < 14: k -= 1
        if gold[k, x] and y - k < 14: y = k; continue
        break
    while y > top and L[y, x] < 90: y -= 1          # the band's black outline
    band = y
    t = top
    while t < band and L[t, x] < 90: t += 1
    yb = bot
    while yb > top and L[yb, x] < 90: yb -= 1
    rows.append((t, band, yb))
print("columns", len(rows))
T = np.array([r[0] for r in rows], float); Bn = np.array([r[1] for r in rows], float); YB = np.array([r[2] for r in rows], float)
T = nd.median_filter(T, 61)
th = YB - Bn; xs = np.arange(len(th)); ok = (th > 20) & (th < 90)
for it in range(5):
    c = np.polyfit(xs[ok], th[ok], 2); fit = np.polyval(c, xs)
    ok = ok & (np.abs(th - fit) < 8)
print("thickness fit", np.polyval(c, [0, 500, 1000]))
YB = nd.median_filter(YB, 21)
rows = [(int(t), int(yb - f)) for t, yb, f in zip(T, YB, np.polyval(c, xs))]
# rectified strip: s along the blade (0 = hilt), v from back (0) to band (1)
N, H = X0 - X1 + 1, 96
strip = np.zeros((H, N, 3)); mask = np.zeros((H, N), bool)
for i in range(N):
    x = X0 - i
    r = rows[x - X1]
    if r is None or r[1] - r[0] < 3: mask[:, i] = True; continue
    t, b = r
    ys = np.linspace(t + 1, b - 1, H)
    for c in range(3): strip[:, i, c] = nd.map_coordinates(im[..., c], [ys, np.full(H, x)], order=1)
    g = nd.map_coordinates(gold.astype(float), [ys, np.full(H, x)], order=0) > 0.5
    mask[:, i] |= g
Image.fromarray(strip.astype(np.uint8)).save(OUT + '_raw_strip.png')
np.save(OUT + '_mask.npy', mask)
print("strip", strip.shape, "gold frac", mask.mean())

# ---- clean up: mask chambers (gold plus their black outlines), the hilt end and the band leaking in at the tip
m = mask.copy()
colgold = m.mean(0) > 0.25
colgold = nd.binary_dilation(colgold, iterations=9)
m[:, colgold] = True
m[:, :10] = True
m = nd.binary_dilation(m, iterations=2)
blk = strip.mean(2) < 40                                   # chamber outlines: black touching the gaps
for it in range(3):
    m |= blk & nd.binary_dilation(m, iterations=6)
img = strip.copy()
img[m] = np.nan
# fill the gaps: repeated averaging from the edges (harmonic fill), so strokes run on into the hole
known = ~m
fill = np.where(known[..., None], strip, 0.0)
for c in range(3):
    ch = fill[..., c].copy()
    for it in range(1500):
        avg = (np.roll(ch, 1, 0) + np.roll(ch, -1, 0) + np.roll(ch, 1, 1) + np.roll(ch, -1, 1)) / 4
        avg[0, :] = (ch[1, :] + np.roll(ch, 1, 1)[0, :] + np.roll(ch, -1, 1)[0, :]) / 3
        avg[-1, :] = (ch[-2, :] + np.roll(ch, 1, 1)[-1, :] + np.roll(ch, -1, 1)[-1, :]) / 3
        ch = np.where(known, fill[..., c], avg)
    fill[..., c] = ch
fill = nd.median_filter(fill, size=(3, 3, 1))
Image.fromarray(np.clip(fill, 0, 255).astype(np.uint8)).save(OUT + '_filled_strip.png')
# upscale 4x
up = np.asarray(Image.fromarray(np.clip(fill, 0, 255).astype(np.uint8)).resize((N * 4, H * 4), Image.LANCZOS)).astype(float)
# palette from the print itself: k-means, 4 colours
px = fill[known].reshape(-1, 3)
rng = np.random.default_rng(0); C = px[rng.choice(len(px), 3, replace=False)]
for it in range(30):
    lab = np.argmin(((px[:, None, :] - C[None]) ** 2).sum(2), 1)
    C = np.array([px[lab == k].mean(0) if (lab == k).any() else C[k] for k in range(3)])
C = C[np.argsort(C.sum(1))]
print("palette", C.round())
d = ((up[..., None, :] - C[None, None]) ** 2).sum(3)
soft = np.stack([nd.gaussian_filter((np.argmin(d, 2) == k).astype(float), 2.2) for k in range(3)], 2)
lab = np.argmax(soft, 2)
# black left behind by the chamber and band outlines: back to the ground colour
gapcols = np.repeat(nd.binary_dilation(colgold, iterations=4), 4)
blk4 = lab == 0
blk_lab, n = nd.label(blk4)
touch = set(np.unique(blk_lab[:, gapcols])) | set(np.unique(blk_lab[-12:, :])) | set(np.unique(blk_lab[:6, :]))
touch.discard(0)
lab[np.isin(blk_lab, list(touch))] = 1
clean = C[lab]
Image.fromarray(clean.astype(np.uint8)).save(OUT + 'blade_print.png')
# panels, split at the chambers (strip x, 4x)
edges = np.where(np.diff(colgold.astype(int)) != 0)[0] + 1
cuts = [0] + list(edges) + [N]
k = 0
for a, b in zip(cuts[:-1], cuts[1:]):
    if colgold[a]: continue
    Image.fromarray(clean[:, a * 4:b * 4].astype(np.uint8)).save(OUT + 'panel%d.png' % k); k += 1
print("panels", k)
