"""Lævateinn: finds every chain link drawn on form 1 of the reference sheet and writes where each one is.

The gold of the links is masked, each separate patch of gold is a link (long patches, where links touch end to end,
are cut into link-sized pieces), and its centre, direction, length and width are measured. Links close together and
pointing the same way are merged (both long sides of one link can come out as two patches).
Writes tex/laevateinn_chain_links.json (sheet pixels: u along the sword, v down; angle in degrees, image axes) and
work/links_detect.png (the links found, drawn over the sheet)."""
import json, os, sys
import numpy as np
from PIL import Image, ImageDraw
from scipy import ndimage

D = sys.argv[1] if len(sys.argv) > 1 else "Z:/ModelPlayground/models/laevateinn"
a = np.asarray(Image.open(os.path.join(D, "ref", "laevateinn_ref_sheet.png")).convert("RGB")).astype(int)
r, g, b = a[..., 0], a[..., 1], a[..., 2]
gold = (r > 120) & (r - b > 25) & (g > 90)
gold[330:] = False                                   # form 1 only
gold = ndimage.binary_opening(gold, iterations=1)
lab, n = ndimage.label(gold)
links = []
for i in range(1, n + 1):
    ys, xs = np.nonzero(lab == i)
    if len(xs) < 25: continue
    P = np.stack([xs, ys], 1).astype(float); c = P.mean(0)
    w, V = np.linalg.eigh(np.cov((P - c).T)); ax = V[:, 1]
    pr, pw = (P - c) @ ax, (P - c) @ V[:, 0]
    L, W = pr.max() - pr.min(), pw.max() - pw.min()
    k = max(1, int(round(L / 30)))
    for j in range(k):
        lo, hi = pr.min() + L * j / k, pr.min() + L * (j + 1) / k
        cc = P[(pr >= lo) & (pr <= hi)].mean(0)
        links.append(dict(u=float(cc[0]), v=float(cc[1]), ang=float(np.degrees(np.arctan2(ax[1], ax[0]))) % 180,
                          len=float(L / k), wid=float(W)))
merged = []
for l in sorted(links, key=lambda l: -l["len"]):
    for m in merged:
        da = abs((l["ang"] - m["ang"] + 90) % 180 - 90)
        if (l["u"] - m["u"]) ** 2 + (l["v"] - m["v"]) ** 2 < 10 ** 2 and da < 25:
            m["wid"] = max(m["wid"], l["wid"] + 6); break
    else: merged.append(dict(l))
# short scraps (a corner of a link that's partly hidden) next to a whole link are the same link
merged = [l for l in merged if l["len"] >= 13 or
          not any(m is not l and m["len"] >= 13 and (l["u"] - m["u"]) ** 2 + (l["v"] - m["v"]) ** 2 < 16 ** 2 for m in merged)]
print(len(links), "patches ->", len(merged), "links")
json.dump(merged, open(os.path.join(D, "tex", "laevateinn_chain_links.json"), "w"), indent=0)
im = Image.open(os.path.join(D, "ref", "laevateinn_ref_sheet.png")).convert("RGB").crop((360, 50, 1110, 320)).resize((2250, 810))
d = ImageDraw.Draw(im)
for l in merged:
    t = np.radians(l["ang"]); dx, dy = np.cos(t) * l["len"] * 1.5, np.sin(t) * l["len"] * 1.5
    x, y = (l["u"] - 360) * 3, (l["v"] - 50) * 3
    d.line([(x - dx, y - dy), (x + dx, y + dy)], fill=(0, 255, 255) if l["wid"] < 10 else (255, 0, 255), width=5)
im.save(os.path.join(D, "work", "links_detect.png"))
