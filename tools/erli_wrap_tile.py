"""Tile Erli's talisman paper 2.5 times down (it goes 2.5 times round each sleeve; the game's atlas can't repeat it).

    python tools/erli_wrap_tile.py Z:/ModelPlayground/models/erli
"""
import os, sys
from PIL import Image
d = sys.argv[1]
w = Image.open(os.path.join(d, "erli_wrap.png")).convert("RGB")
t = Image.new("RGB", (w.width, int(w.height * 2.5)))
for k in range(3): t.paste(w, (0, k * w.height))
t.save(os.path.join(d, "erli_wrap_tiled.png")); print(t.size)
