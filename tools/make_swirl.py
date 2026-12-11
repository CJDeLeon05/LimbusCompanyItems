"""The pink swirl drawn over an entranced player's pupils: a two-armed spiral, pink on black (drawn additively).

    python make_swirl.py [out.png]
"""
import math, os, sys
from PIL import Image

OUT = os.path.abspath(sys.argv[1]) if len(sys.argv) > 1 else os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "assets", "pinkshoes_swirl.png")
N = 128
img = Image.new("RGBA", (N, N))
px = img.load()
for y in range(N):
    for x in range(N):
        dx, dy = (x + 0.5) / N * 2 - 1, (y + 0.5) / N * 2 - 1
        r = math.hypot(dx, dy)
        if r > 1: px[x, y] = (0, 0, 0, 0); continue
        a = math.atan2(dy, dx)
        # two arms: brightest where the angle lines up with the spiral (a = 3 pi r)
        arm = 0.5 + 0.5 * math.cos(2 * (a - 3.2 * math.pi * r))
        arm = arm ** 3
        edge = min(1.0, (1 - r) / 0.12)            # soft rim
        core = max(0.0, 1 - r / 0.18)               # a bright dot in the middle
        v = max(arm * edge, core)
        pink = (255, 80 + int(120 * core), 190)
        px[x, y] = (int(pink[0] * v), int(pink[1] * v), int(pink[2] * v), int(255 * v))
img.save(OUT)
print("wrote", OUT)
