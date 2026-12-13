"""Érlì (而立), the wrapped staff from CJ's Limbus sprite (Z:\\ModelPlayground\\models\\erli\\ref\\sprite.png).

    blender -b --factory-startup -P blender_erli.py -- [out dir]

Built from measurements of the sprite, written down in Z:\\ModelPlayground\\models\\erli\\ref\\measurements.md:
the staff was cut out, turned level (ref/band_c.png: x from the butt to the tip, y down), and every talisman's two
edges, the outline's thickness and the centre line were read off a 3x gridded copy.

  * The pole: a rod whose wrapped thickness follows the sprite's outline (bulky at the butt pair, half that through the
    middle, thickest under the last four talismans), its centre bowing the way the sprite's does. The butt shows a
    darker stepped wooden end with a collar.
  * The bandage: wide brown cloth strips wound diagonally, layered, each with a dark edge line like the drawing's ink;
    the winding direction per stretch is the sprite's, and both ways (an X) where the sprite crosses them. The butt has
    a few wide torn tails, the tip a ragged blunt point of cloth. No strands.
  * The 16 talismans: paper sleeves over the bandage. Each edge leans like it does in the sprite (so neighbours meet in
    V's), the paper stands a little proud, and its edges lift and tear into uneven points. Texture: erli_wrap.png, two
    of the sprite's own talismans, Real-ESRGAN upscaled and sheared straight.

Builds "Erli" (one object) along +y from the butt (y = 0), metres, and renders it the way the sprite shows it.
"""
import bpy, bmesh, math, os, random, sys
from mathutils import Vector

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
OUT = os.path.abspath(argv[0]) if argv else r"Z:\ModelPlayground\models\erli"
os.makedirs(OUT, exist_ok=True)
random.seed(11)

for o in list(bpy.data.objects): bpy.data.objects.remove(o)
for m in list(bpy.data.meshes): bpy.data.meshes.remove(m)

X_BUTT, X_TIP, LEN = 15.0, 1405.0, 1.6
S = LEN / (X_TIP - X_BUTT)                 # metres per sprite pixel

def interp(table, x):
    if x <= table[0][0]: return table[0][1]
    for (x0, v0), (x1, v1) in zip(table, table[1:]):
        if x <= x1: return v0 + (v1 - v0) * (x - x0) / (x1 - x0)
    return table[-1][1]

# the wrapped thickness (px) and the centre line (px, y down) along the sprite
THICK = [(15, 55), (40, 75), (90, 80), (160, 90), (250, 70), (330, 68), (420, 70), (500, 58), (560, 46), (650, 46),
         (760, 44), (850, 45), (900, 50), (1000, 55), (1100, 66), (1150, 82), (1240, 84), (1300, 98), (1350, 100),
         (1385, 80), (1405, 30)]
CY = [(15, 86), (80, 84), (160, 80), (300, 80), (420, 80), (560, 75), (650, 74), (850, 70), (1030, 68), (1150, 62),
      (1240, 60), (1300, 58), (1350, 64), (1405, 60)]

def ax(x): return (x - X_BUTT) * S                        # sprite x -> metres along the staff
def R(x): return interp(THICK, x) * S / 2                  # outer radius of the wrapping
def C(x): return Vector((0.0, ax(x), (80 - interp(CY, x)) * S))   # centre (z up)

# talismans: (left edge x at the centre line, its lean in degrees, right edge x, its lean); + = top leans to the butt
TAL = [(88, 27, 133, 27), (148, -23, 202, -18), (274, 27, 319, 7), (327, 6, 373, 1), (387, -8, 444, -12),
       (539, 22, 590, 22), (626, -11, 676, -11), (804, -5, 848, 4), (855, 9, 885, 11), (889, 11, 928, -20),
       (1009, -18, 1058, -22), (1146, 20, 1193, 27), (1195, 9, 1218, 6), (1220, 4, 1267, 4), (1275, 18, 1329, 15),
       (1330, -19, 1377, -23)]
# the bandage's winding by stretch: +1 strips lean "\" in the sprite, -1 "/", 0 both (crossing in an X)
BAND = [(15, 140, +1), (140, 270, -1), (270, 540, +1), (540, 700, +1), (700, 1000, -1), (1000, 1140, -1),
        (1140, 1280, 0), (1280, 1400, -1)]

BROWNS = [(58, 37, 24), (87, 53, 32), (127, 78, 49), (164, 102, 50), (209, 132, 57)]
INK = (28, 18, 12)

def srgb(c): return tuple(((v / 255) ** 2.2) for v in c) + (1,)
def flat_mat(name, rgb):
    m = bpy.data.materials.new(name); m.use_nodes = True
    b = m.node_tree.nodes["Principled BSDF"]
    b.inputs["Base Color"].default_value = srgb(rgb); b.inputs["Roughness"].default_value = 0.9
    return m
# the talisman paper goes 2.5 times round each sleeve. The game's texture can't repeat (it shares an atlas), so the
# paper is pre-tiled 2.5 times in erli_wrap_tiled.png (made from erli_wrap.png by tools/erli_wrap_tile.py).
WRAP = os.path.join(OUT, "erli_wrap_tiled.png")

def tex_mat(name, path):
    m = bpy.data.materials.new(name); m.use_nodes = True
    nt = m.node_tree; b = nt.nodes["Principled BSDF"]
    t = nt.nodes.new("ShaderNodeTexImage"); t.image = bpy.data.images.load(path)
    nt.links.new(t.outputs["Color"], b.inputs["Base Color"]); b.inputs["Roughness"].default_value = 0.75
    return m

mats = [flat_mat(f"Cloth{i}", c) for i, c in enumerate(BROWNS)] + [flat_mat("Ink", INK), flat_mat("Wood", (70, 44, 26)),
        tex_mat("Paper", WRAP)]
M_INK, M_WOOD, M_PAPER = 5, 6, 7
me = bpy.data.meshes.new("Erli"); ob = bpy.data.objects.new("Erli", me)
bpy.context.scene.collection.objects.link(ob)
for m in mats: me.materials.append(m)
bm = bmesh.new(); uvl = bm.loops.layers.uv.new()

def face(vs, mat, smooth=False, uvs=None):
    f = bm.faces.new(vs); f.material_index = mat; f.smooth = smooth
    if uvs:
        for l, uv in zip(f.loops, uvs): l[uvl].uv = uv
    return f

# a = 90 deg points up (+z); a = 0 points at the camera (+x), the side the sprite shows
def around(a): return Vector((math.cos(a), 0.0, math.sin(a)))

# ---- the pole: a plain rod under everything --------------------------------------------------------------------------
N = 20
rings = []
for i in range(0, 141):
    x = X_BUTT + (X_TIP - X_BUTT) * i / 140
    rings.append([bm.verts.new(C(x) + around(2 * math.pi * k / N) * R(x) * 0.7) for k in range(N)])
for a, b in zip(rings, rings[1:]):
    for k in range(N):
        face([a[k], a[(k + 1) % N], b[(k + 1) % N], b[k]], 1, True)

# the butt: a short darker wooden end with a collar, inside the cloth's last turns (nothing sticks out past x 15)
def disc(x0, x1, r0, r1, mat, n=14):
    p = [bm.verts.new(C(x0) + around(2 * math.pi * k / n) * r0) for k in range(n)]
    q = [bm.verts.new(C(x1) + around(2 * math.pi * k / n) * r1) for k in range(n)]
    for k in range(n):
        face([p[k], q[k], q[(k + 1) % n], p[(k + 1) % n]], mat)
    hub = bm.verts.new(C(x0))
    for k in range(n): face([p[(k + 1) % n], hub, p[k]], mat)
disc(15, 20, R(20) * 0.5, R(20) * 0.55, M_WOOD)
disc(20, 26, R(22) * 0.66, R(22) * 0.7, M_WOOD)
disc(26, 31, R(28) * 0.8, R(28) * 0.82, M_INK)            # the collar

# ---- the bandage ------------------------------------------------------------------------------------------------------
# In the sprite the cloth reads as overlapping flat pieces: each a wide strip crossing the pole at a slant, light or dark
# brown, ringed in ink, and where a piece passes the outline its end stands off the pole in a point. So each piece here
# is a part-turn of strip (most of the way round, so the back is covered too), leaning the stretch's way, lying on
# the pieces before it, tapering at both ends, with the ends lifted off the pole.
def piece(x, hand, layer):
    w = random.uniform(16, 26)                          # width, px
    lean = math.radians(random.uniform(12, 34))         # slant off upright, as seen
    span = math.radians(random.uniform(220, 330))       # how far round it goes
    a0 = math.radians(random.uniform(0, 360))
    seg = 18
    mat = random.choice([0, 1, 1, 1, 2, 2, 2, 3])          # mostly the sprite's dark and mid browns
    lo, hi, ilo, ihi = [], [], [], []
    for i in range(seg + 1):
        u = i / seg
        a = a0 - span * u * hand
        # the strip's centre line: x moves with height on the pole, so it leans as seen from the side
        z_px = math.sin(a) * interp(THICK, x) / 2
        xc = x - math.tan(lean) * z_px * hand
        end = min(u, 1 - u)                             # 0 at both ends
        r = interp(THICK, xc) / 2 * (0.86 + 0.03 * layer + random.uniform(-0.015, 0.02))
        if end < 0.12: r *= 1.0 + (0.12 - end) * 1.6    # the end stands off the pole
        ww = w * (0.35 + 0.65 * min(1.0, end / 0.15))   # and tapers to a point
        d = around(a)
        c = C(xc) + d * r * S
        h = Vector((0, ww * S / 2, 0))
        lo.append(bm.verts.new(c - h)); hi.append(bm.verts.new(c + h))
        ilo.append(bm.verts.new(c - h * 1.12 - d * 0.0025)); ihi.append(bm.verts.new(c + h * 1.12 - d * 0.0025))
    for i in range(seg):
        face([lo[i], hi[i], hi[i + 1], lo[i + 1]], mat)
        face([ilo[i], lo[i], lo[i + 1], ilo[i + 1]], M_INK)          # ink round the edges
        face([hi[i], ihi[i], ihi[i + 1], hi[i + 1]], M_INK)
    face([ilo[0], ihi[0], hi[0], lo[0]], M_INK)
    face([lo[seg], hi[seg], ihi[seg], ilo[seg]], M_INK)

for (x0, x1, hand) in BAND:
    x = x0 - 6
    layer = 0
    while x < x1 + 6:
        hd = hand if hand else random.choice([1, -1])
        if hand and random.random() < 0.2: hd = -hand   # a few cross the other way
        piece(x, hd, layer % 3)
        x += random.uniform(9, 14); layer += 1

# the butt's wide torn tails: three broad cloth pieces hanging down off the end, ragged where they tore
def tail(x, a, length, width, droop):
    d = around(a); base = C(x) + d * R(x) * 0.9
    side = Vector((0, 1, 0)).cross(d).normalized()
    rows = []
    for j in range(5):
        u = j / 4
        c = base + Vector((0, -length * u, 0)) + d * droop * u + Vector((0, 0, -droop * 0.8 * u * u))
        ww = width * (1 - 0.2 * u)
        rag = random.uniform(-0.35, 0.35) * width if j == 4 else 0.0
        rows.append((c - side * ww / 2 + Vector((0, rag, 0)), c + side * ww / 2 - Vector((0, rag, 0))))
    mat = random.choice([2, 3])
    for off, flip in ((0.0012, False), (-0.0012, True)):
        vs = [(bm.verts.new(p + d * off), bm.verts.new(q + d * off)) for p, q in rows]
        for j in range(4):
            (a0, b0), (a1, b1) = vs[j], vs[j + 1]
            face([a1, b1, b0, a0] if flip else [a0, b0, b1, a1], mat)
tail(40, math.radians(-60), 0.016, 0.026, 0.012)
tail(36, math.radians(-120), 0.018, 0.022, 0.016)
tail(44, math.radians(200), 0.02, 0.024, 0.012)

# the tip: the cloth drawn to a blunt, ragged point past the last talisman
tipr = [bm.verts.new(C(1385) + around(2 * math.pi * k / 10) * R(1385) * 0.85) for k in range(10)]
tipp = [bm.verts.new(C(1402 + random.uniform(-6, 6)) + around(2 * math.pi * (k + 0.5) / 10) * R(1395) * random.uniform(0.15, 0.45)) for k in range(10)]
for k in range(10):
    face([tipr[k], tipr[(k + 1) % 10], tipp[k]], random.choice([1, 2]))
    face([tipp[k], tipr[(k + 1) % 10], tipp[(k + 1) % 10]], 1)
tc = bm.verts.new(C(1408))
for k in range(10): face([tipp[k], tipp[(k + 1) % 10], tc], 0)

# ---- the talismans: paper sleeves, each edge leaning as in the sprite, standing proud, torn at the edges ------------
SEG = 28
for n, (xl, tl, xr, tr) in enumerate(TAL):
    lift = 1.05 + 0.015 * (n % 2)                     # neighbours overlap: alternate ones sit a hair higher
    rows = 5
    grid = []
    thick = interp(THICK, (xl + xr) / 2)
    for j in range(rows + 1):
        f = j / rows; row = []
        for k in range(SEG):
            a = 2 * math.pi * k / SEG
            z_px = math.sin(a) * thick / 2                                  # height on the pole, px (up +)
            el = xl - math.tan(math.radians(tl)) * z_px                      # "\" leans the top towards the butt
            er = xr - math.tan(math.radians(tr)) * z_px
            x = el + (er - el) * f
            if j in (0, rows): x += random.uniform(-3.5, 3.5)                # torn edge
            r = R(x) * lift
            if j in (0, rows): r *= 1.0 + random.uniform(0.03, 0.12)         # the stiff paper's edge lifts off
            row.append(bm.verts.new(C(x) + around(a) * r))
        grid.append(row)
    for j in range(rows):
        for k in range(SEG):
            k2 = (k + 1) % SEG
            u0, u1 = j / rows, (j + 1) / rows; v0, v1 = k / SEG, (k + 1) / SEG             # the paper, 2.5 times round (pre-tiled image)
            face([grid[j][k], grid[j][k2], grid[j + 1][k2], grid[j + 1][k]], M_PAPER, True,
                 [(u0, v0), (u0, v1), (u1, v1), (u1, v0)])
    for j, sgn in ((0, -1), (rows, 1)):                                      # the paper's edge, inked
        inner = []
        for v in grid[j]:
            c = C(v.co.y / S + X_BUTT)
            inner.append(bm.verts.new(c + (v.co - c) * 0.84))
        for k in range(SEG):
            k2 = (k + 1) % SEG
            vs = [grid[j][k], inner[k], inner[k2], grid[j][k2]]
            face(vs if sgn < 0 else vs[::-1], M_INK)

bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
bm.to_mesh(me); bm.free()

# ---- render it the way the sprite shows it (band_c.png's frame) -------------------------------------------------------
sc = bpy.context.scene
eng = [e.identifier for e in bpy.types.RenderSettings.bl_rna.properties["engine"].enum_items]
sc.render.engine = "BLENDER_EEVEE" if "BLENDER_EEVEE" in eng else "BLENDER_EEVEE_NEXT"
sc.render.film_transparent = True
sc.world = bpy.data.worlds.new("W"); sc.world.color = (0.55, 0.55, 0.55)
cam = bpy.data.objects.new("Cam", bpy.data.cameras.new("Cam")); sc.collection.objects.link(cam); sc.camera = cam
cam.data.type = "ORTHO"
sun = bpy.data.objects.new("Sun", bpy.data.lights.new("Sun", "SUN")); sc.collection.objects.link(sun)
sun.data.energy = 3.0; sun.rotation_euler = (math.radians(-35), math.radians(40), 0)
W_PX, H_PX = 1430, 140                                              # band_c.png
cam.data.ortho_scale = W_PX * S
cam.location = (2.0, (W_PX / 2 - X_BUTT) * S, (80 - H_PX / 2) * S)  # frame centre = band_c's centre
cam.rotation_euler = (math.radians(90), 0, math.radians(90))        # looking along -x, staff running left to right
sc.render.resolution_x, sc.render.resolution_y = W_PX * 2, H_PX * 2
sc.render.filepath = os.path.join(OUT, "preview_side.png"); bpy.ops.render.render(write_still=True)
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, "erli.blend"))
print("ERLI OK", len(me.vertices), "verts", len(me.polygons), "faces")
