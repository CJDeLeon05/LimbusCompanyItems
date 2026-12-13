"""Érlì (而立), the wrapped staff from CJ's Limbus sprite (Z:\\ModelPlayground\\models\\erli\\ref\\sprite.png).

    blender -b --factory-startup -P blender_erli.py -- [out dir]

What the sprite shows: a long crooked wooden staff, its wood split into faceted shards, wound with strips of red paper
printed with gold flame strokes and a gold stripe down each side. The strips sit in groups, each tilted a little, with
bare wood between; both ends are splintered. The staff was cut out of the sprite, turned level (ref/band_c.png) and
measured there: it is 1382 px long, so 1 px = 1.6 m / 1382. Strip positions and the thickness come from that strip;
the paper texture (erli_wrap.png) is two of the sprite's own strips, Real-ESRGAN upscaled and sheared straight.

Builds "Erli" (one object): the staff along +y (Unity: forward), the butt at y = 0, metres. Cloth faces get one of the
sprite's five browns each (flat shading, like the drawing's facets); the strips use erli_wrap.png.
"""
import bpy, bmesh, math, os, random, sys
from mathutils import Vector

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
OUT = os.path.abspath(argv[0]) if argv else r"Z:\ModelPlayground\models\erli"
os.makedirs(OUT, exist_ok=True)
random.seed(7)

for o in list(bpy.data.objects): bpy.data.objects.remove(o)
for m in list(bpy.data.meshes): bpy.data.meshes.remove(m)

LEN_PX, LEN = 1382.0, 1.6
S = LEN / LEN_PX                      # metres per sprite pixel
X0 = 20                               # the butt's x in band_c.png

def y_of(px): return (px - X0) * S

# thickness (diameter, px) along the staff, read off the strip: a bit thicker at both ends than in the middle
def core_r(y):
    t = y / LEN
    d = 47 - 9 * math.sin(math.pi * t) ** 2
    return d * S / 2

# the staff is not quite straight: a gentle crook, up a little in the middle, off to one side near the tip
def centre(y):
    t = y / LEN
    return Vector((0.012 * math.sin(math.pi * t * 1.6), y, 0.014 * math.sin(math.pi * t)))

# the paper strips (x range on band_c.png) and their tilt in degrees (+: top edge leans to the butt, as most do)
WRAPS = [(72, 137, 18), (137, 205, 16), (257, 320, 14), (322, 372, 4), (385, 445, -12), (530, 595, 10), (620, 678, 3),
         (805, 850, 2), (850, 885, 4), (885, 935, 12), (1005, 1068, 14), (1137, 1198, 15), (1198, 1265, 8),
         (1265, 1328, 14), (1328, 1388, 10)]

SIDES = 9
BROWNS = [(58, 37, 24), (87, 53, 32), (127, 78, 49), (164, 102, 50), (209, 132, 57)]

def srgb(c): return tuple(((v / 255) ** 2.2) for v in c) + (1,)

def flat_mat(name, rgb):
    m = bpy.data.materials.new(name); m.use_nodes = True
    b = m.node_tree.nodes["Principled BSDF"]
    b.inputs["Base Color"].default_value = srgb(rgb); b.inputs["Roughness"].default_value = 0.85
    return m

def tex_mat(name, path):
    m = bpy.data.materials.new(name); m.use_nodes = True
    nt = m.node_tree; b = nt.nodes["Principled BSDF"]
    t = nt.nodes.new("ShaderNodeTexImage"); t.image = bpy.data.images.load(path)
    nt.links.new(t.outputs["Color"], b.inputs["Base Color"]); b.inputs["Roughness"].default_value = 0.7
    return m

wood_mats = [flat_mat(f"Cloth{i}", c) for i, c in enumerate(BROWNS)]
paper = tex_mat("Paper", os.path.join(OUT, "erli_wrap.png"))

me = bpy.data.meshes.new("Erli"); ob = bpy.data.objects.new("Erli", me)
bpy.context.scene.collection.objects.link(ob)
for m in wood_mats + [paper]: me.materials.append(m)
PAPER = len(wood_mats)
bm = bmesh.new(); uvl = bm.loops.layers.uv.new()

def face(vs, mat, smooth=False):
    f = bm.faces.new(vs); f.material_index = mat; f.smooth = smooth
    return f

def tube_ring(y, r, sides, twist=0.0):
    c = centre(y)
    return [bm.verts.new(c + Vector((math.cos(2 * math.pi * k / sides + twist) * r, 0, math.sin(2 * math.pi * k / sides + twist) * r)))
            for k in range(sides)]

# ---- the pole: a plain round rod under everything (only seen in the gaps between bandage turns) ----------------------
CORE_SIDES = 16
prev = None
for i in range(0, 65):
    y = LEN * i / 64
    ring = tube_ring(y, core_r(y) * 0.72, CORE_SIDES)
    if prev:
        for k in range(CORE_SIDES):
            k2 = (k + 1) % CORE_SIDES
            face([prev[k], prev[k2], ring[k2], ring[k]], 0, True)
    prev = ring

# ---- the bandage: one long cloth strip wound round the pole in overlapping turns, each turn lying a little on the last.
# Where the turns bunch up they sit higher, which is what makes the drawing's lumpy outline. Each turn is a band with a
# thickness: its outer face, and a lip at its lower edge where it steps down onto the turn beneath. --------------------
PITCH, WIDTH, SEG = 0.042, 0.058, 18
turns = int((LEN - 0.02) / PITCH)
bunch = [0.0] * (turns + 1)
i = 0
while i <= turns:                                   # runs of 2-4 turns bunched up, then a few lying flat
    run = random.randint(2, 4); h = random.choice([0.0, 0.0, 0.1, 0.18, 0.25])
    for j in range(i, min(turns + 1, i + run)): bunch[j] = h * math.sin(math.pi * (j - i + 0.5) / run)
    i += run
for t in range(turns):
    mat = random.choice([1, 2, 2, 3, 3, 4])
    y_start = 0.008 + t * PITCH
    lift = 1.0 + bunch[t] + random.uniform(-0.03, 0.04)
    lo, hi, inner = [], [], []
    for s_ in range(SEG + 1):
        a = 2 * math.pi * s_ / SEG + t * 0.4
        yc = y_start + PITCH * s_ / SEG
        r = core_r(yc) * lift * (1 + random.uniform(-0.03, 0.03))
        d = Vector((math.cos(a), 0, math.sin(a)))
        lo.append(bm.verts.new(centre(yc - WIDTH / 2) + d * r))
        hi.append(bm.verts.new(centre(yc + WIDTH / 2) + d * r * 0.97))
        inner.append(bm.verts.new(centre(yc - WIDTH / 2) + d * core_r(yc) * 0.74))
    for s_ in range(SEG):
        face([lo[s_], hi[s_], hi[s_ + 1], lo[s_ + 1]], mat)
        face([inner[s_], lo[s_], lo[s_ + 1], inner[s_ + 1]], 0)

# ---- frayed ends: torn bandage flaps hanging loose past both ends and curling outwards --------------------------------
def flaps(y_end, out, count, length):
    for f in range(count):
        a = 2 * math.pi * f / count + random.uniform(-0.3, 0.3)
        d = Vector((math.cos(a), 0, math.sin(a)))
        side = Vector((-math.sin(a), 0, math.cos(a)))
        w = random.uniform(0.012, 0.022); L = length * random.uniform(0.5, 1.0); curl = random.uniform(0.2, 0.9)
        pts = []
        for j in range(5):
            u = j / 4
            c = centre(y_end) + Vector((0, out * (L * u - 0.03), 0)) + d * (core_r(y_end) * 0.95 + curl * L * u * u * 0.6)
            ww = w * (1 - 0.7 * u) * random.uniform(0.8, 1.1)
            pts.append((c - side * ww / 2, c + side * ww / 2))
        mat = random.choice([1, 2, 3, 4])
        for off, flip in ((0.0015, False), (-0.0015, True)):     # both sides of the cloth, a hair apart
            vs = [(bm.verts.new(p + d * off), bm.verts.new(q + d * off)) for p, q in pts]
            for j in range(4):
                (a0, b0), (a1, b1) = vs[j], vs[j + 1]
                face([a1, b1, b0, a0] if flip else [a0, b0, b1, a1], mat)

flaps(0.012, -1, 9, 0.09)
flaps(LEN - 0.012, 1, 7, 0.07)

# ---- paper strips: a band round the wood between two tilted cuts, a little proud of it, its edge torn --------------
for (x0, x1, tilt) in WRAPS:
    y0, y1 = y_of(x0), y_of(x1)
    tt = math.tan(math.radians(tilt))
    rows = 6
    grid = []
    for j in range(rows + 1):
        f = j / rows; row = []
        for k in range(SIDES * 2):
            a = 2 * math.pi * k / (SIDES * 2)
            y = y0 + (y1 - y0) * f
            r = core_r(y) * (1.36 + random.uniform(-0.03, 0.04))
            z = math.sin(a) * r
            yy = y - z * tt / max(r, 1e-6) * r * 0.9      # the tilted cut
            c = centre(yy)
            row.append(bm.verts.new(c + Vector((math.cos(a) * r, 0, z))))
        grid.append(row)
    for j in range(rows):
        for k in range(SIDES * 2):
            k2 = (k + 1) % (SIDES * 2)
            vs = [grid[j][k], grid[j][k2], grid[j + 1][k2], grid[j + 1][k]]
            f = face(vs, PAPER, True)
            u0, u1 = j / rows, (j + 1) / rows
            v0, v1 = k / (SIDES * 2), (k + 1) / (SIDES * 2)
            for l, (u, v) in zip(f.loops, [(u0, v0), (u0, v1), (u1, v1), (u1, v0)]):
                l[uvl].uv = (u, v)
    # the strip's two edges: a short lip down to the wood so it doesn't float
    for j, sgn in ((0, -1), (rows, 1)):
        inner = [bm.verts.new(centre(v.co.y) + (v.co - centre(v.co.y)) * 0.8) for v in grid[j]]
        for k in range(SIDES * 2):
            k2 = (k + 1) % (SIDES * 2)
            vs = [grid[j][k], inner[k], inner[k2], grid[j][k2]] if sgn < 0 else [grid[j][k2], inner[k2], inner[k], grid[j][k]]
            f = face(vs, PAPER)
            for l in f.loops: l[uvl].uv = (0.02 if sgn < 0 else 0.98, 0.5)

bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
bm.to_mesh(me); bm.free()

# ---- preview renders ----------------------------------------------------------------------------------------------
sc = bpy.context.scene
sc.render.engine = "BLENDER_EEVEE" if "BLENDER_EEVEE" in [e.identifier for e in bpy.types.RenderSettings.bl_rna.properties["engine"].enum_items] else "BLENDER_EEVEE_NEXT"
sc.render.resolution_x, sc.render.resolution_y = 1600, 500
sc.world = bpy.data.worlds.new("W"); sc.world.color = (0.05, 0.05, 0.05)
cam = bpy.data.objects.new("Cam", bpy.data.cameras.new("Cam")); sc.collection.objects.link(cam); sc.camera = cam
cam.data.type = "ORTHO"; cam.data.ortho_scale = 1.75
sun = bpy.data.objects.new("Sun", bpy.data.lights.new("Sun", "SUN")); sc.collection.objects.link(sun)
sun.data.energy = 3.5; sun.rotation_euler = (math.radians(50), 0, math.radians(30))
for name, loc, rot in (("side", (1.6, 0.8, 0.0), (math.radians(90), 0, math.radians(90))),
                       ("top", (0, 0.8, 1.6), (0, 0, 0))):
    cam.location = loc; cam.rotation_euler = rot
    sc.render.filepath = os.path.join(OUT, f"preview_{name}.png"); bpy.ops.render.render(write_still=True)
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, "erli.blend"))
print("ERLI OK", len(me.vertices), "verts", len(me.polygons), "faces")
