"""Pink Shoes (F-04-10-13, Limbus Company), traced from the game's sprite (pinkshoes_sprite_ref.png next to the model):
a glossy magenta Mary Jane pump, fully closed (toe box, low sides, a heel cup at the back), one strap across the instep,
a sole the whole length, a pointed toe turned up a little, and a short chunky block heel that flares at the floor.
Low-poly and flat-shaded, for the sprite's faceted, crystal-like look.

    blender -b --factory-startup -P blender_pinkshoes.py -- [out dir]

Builds one right shoe ("PinkShoe": toe towards +y, standing on z = 0, metres), renders the pair, saves pinkshoes.blend
(default: Z:\\ModelPlayground\\models\\pinkshoes). Export with:

    blender -b --factory-startup Z:\\ModelPlayground\\models\\pinkshoes\\pinkshoes.blend -P tools/export_mesh.py -- PinkShoe pinkshoe <assets dir>
    blender -b --factory-startup Z:\\ModelPlayground\\models\\pinkshoes\\pinkshoes.blend -P tools/export_glb.py -- PinkShoe Z:\\ModelPlayground\\models\\pinkshoes\\pinkshoes.glb
"""
import bpy, bmesh, math, os, sys
from mathutils import Vector

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
OUT = os.path.abspath(argv[0]) if argv else r"Z:\ModelPlayground\models\pinkshoes"     # CJ keeps model work in ModelPlayground
os.makedirs(OUT, exist_ok=True)

for o in list(bpy.data.objects): bpy.data.objects.remove(o)
sc = bpy.context.scene

def srgb(r, g, b):
    f = lambda v: (v / 255) / 12.92 if v / 255 <= 0.04045 else ((v / 255 + 0.055) / 1.055) ** 2.4
    return (f(r), f(g), f(b), 1)

def mat(name, rgb, rough=0.5):
    m = bpy.data.materials.new(name); m.use_nodes = True
    b = m.node_tree.nodes.get("Principled BSDF")
    b.inputs["Base Color"].default_value = srgb(*rgb); b.inputs["Roughness"].default_value = rough
    m.diffuse_color = srgb(*rgb)
    return m

# The sprite: a hot magenta, darker purple shading, a dark inside. In game the saturated ones are glossy (red - green > 80).
M = {
    "pink": mat("pink", (224, 32, 192), 0.12),      # patent magenta: upper, heel, strap
    "lining": mat("lining", (58, 14, 66), 0.9),     # the dark inside
    "insole": mat("insole", (84, 22, 92), 0.9),     # the footbed, a little lighter
    "sole": mat("sole", (150, 20, 136), 0.3),       # the sole, a deeper magenta
    "tip": mat("tip", (46, 12, 46), 0.8),           # the heel's tip
    "floor": mat("floor", (70, 72, 76), 0.9),
}

L = 0.24            # length
HEEL = 0.060        # how high the heel lifts the back of the foot (short and chunky)
SOLE = 0.007

def smooth(e0, e1, x):
    x = min(max((x - e0) / (e1 - e0), 0.0), 1.0)
    return x * x * (3 - 2 * x)

def half_width(t):
    """The footprint at t (0 heel .. 1 toe): a narrow round heel, widest at the ball, narrowing to a point."""
    w = 0.025 + (0.040 - 0.025) * smooth(0.12, 0.64, t)
    w *= 1 - 0.75 * smooth(0.68, 1.0, t) ** 1.3
    return w

def ends(t):
    if t < 0.09: return math.sqrt(max(0.0, 1 - ((0.09 - t) / 0.09) ** 2))
    if t > 0.93: return math.sqrt(max(0.0, 1 - ((t - 0.93) / 0.07) ** 2))
    return 1.0

def lift(t):
    """Bottom of the sole: up on the heel, down under the arch, flat at the ball, the toe turned up a little."""
    return HEEL * (1 - smooth(0.20, 0.60, t)) + 0.003 * smooth(0.86, 1.0, t) ** 2     # only a slight toe spring (ping A8)

def foot_h(t):
    """Height over the footbed of the shoe's top if it were closed all the way (the foot inside)."""
    return 0.060 - 0.012 * smooth(0.25, 0.5, t) - 0.026 * smooth(0.55, 0.95, t)

def topline(t):
    """The opening's edge over the footbed: a heel cup at the back, low sides, closed over the toes from about 0.66."""
    return 0.048 - 0.026 * smooth(0.06, 0.36, t) + 0.10 * smooth(0.54, 0.68, t)

def section(phi, w, h):
    """The cross-section: phi 0 at the top centre round to pi under the sole. A flat bottom, walls, a dome on top."""
    sx, cz = math.sin(phi), math.cos(phi)
    if cz >= 0: return w * math.copysign(abs(sx) ** 0.85, sx), h * cz ** 0.7
    return w * math.copysign(abs(sx) ** 0.3, sx), -0.004 * abs(cz) ** 0.5

def obj(name, bm, mats, flat=True):
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-6)
    bad = [f for f in bm.faces if f.calc_area() < 1e-12]
    if bad: bmesh.ops.delete(bm, geom=bad, context="FACES")
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    o = bpy.data.objects.new(name, me); sc.collection.objects.link(o)
    for m in mats: o.data.materials.append(M[m])
    for p in o.data.polygons: p.use_smooth = not flat
    return o

def opening(t, w, h):
    """The angle (from the top) where the section reaches the opening's edge; 0 where the shoe is closed over."""
    top = topline(t)
    if top >= h: return 0.0
    lo, hi = 0.0, math.pi / 2
    for _ in range(40):
        mid = (lo + hi) / 2
        if section(mid, w, h)[1] > top: lo = mid
        else: hi = mid
    return lo

def upper():
    """Rings across the foot, each an arc from the opening's edge on one side, under the sole, up to the other; over
    the toe box the arc closes over the top. Few rings and flat faces: the sprite's facets."""
    bm = bmesh.new()
    N, R = 40, 24
    rings = []
    for i in range(N + 1):
        t = 0.5 - 0.5 * math.cos(math.pi * i / N)
        w, h, e = half_width(t) + 0.002, foot_h(t), ends(t)
        p0 = opening(t, w, h)
        ring = []
        for j in range(R + 1):
            phi = p0 + (2 * math.pi - 2 * p0) * j / R
            x, z = section(phi, w, h)
            if t > 0.5 and z > 0: z *= 0.35 + 0.65 * e                   # the toe rounds off in profile too
            ring.append(bm.verts.new((x * e, (t - 0.5) * L, z + lift(t) + SOLE)))
        rings.append(ring)
    for a, b in zip(rings, rings[1:]):
        for j in range(R):
            bm.faces.new((a[j], a[j + 1], b[j + 1], b[j]))
    o = obj("PinkShoe", bm, ["pink", "lining"])
    low = min(o.data.polygons, key=lambda p: p.center.z)
    if low.normal.z > 0:
        for p in o.data.polygons: p.flip()
    bpy.context.view_layer.objects.active = o
    s = o.modifiers.new("leather", "SOLIDIFY"); s.thickness = 0.0025; s.offset = -1
    s.material_offset = 1; s.use_rim = True; s.material_offset_rim = 0
    bpy.ops.object.modifier_apply(modifier="leather")
    return o

shoe = upper()

def slab(name, below, above, scale, m, t0=0.0, t1=1.0, N=30, follow=True):
    """A footprint-shaped slab following the sole's bend (or flat on the floor)."""
    bm = bmesh.new()
    top, bot = [], []
    for i in range(N + 1):
        t = t0 + (t1 - t0) * (0.5 - 0.5 * math.cos(math.pi * i / N))
        y = (t - 0.5) * L; w = max(half_width(t) * ends(t) * scale, 0.0005); z = lift(t) if follow else 0.0
        top.append((bm.verts.new((w, y, z + above)), bm.verts.new((-w, y, z + above))))
        bot.append((bm.verts.new((w, y, z + below)), bm.verts.new((-w, y, z + below))))
    for i in range(N):
        bm.faces.new((top[i][1], top[i][0], top[i + 1][0], top[i + 1][1]))
        bm.faces.new((bot[i][0], bot[i][1], bot[i + 1][1], bot[i + 1][0]))
        bm.faces.new((bot[i][0], bot[i + 1][0], top[i + 1][0], top[i][0]))
        bm.faces.new((bot[i + 1][1], bot[i][1], top[i][1], top[i + 1][1]))
    bm.faces.new((top[0][0], top[0][1], bot[0][1], bot[0][0]))
    bm.faces.new((top[-1][1], top[-1][0], bot[-1][0], bot[-1][1]))
    return obj(name, bm, [m])

# The sole, the whole length, a little proud of the upper all round; the footbed inside.
sole = slab("sole", 0.0, SOLE, 1.06, "sole")
insole = slab("insole", SOLE + 0.0005, SOLE + 0.0016, 0.92, "insole", 0.03, 0.95)

def heel():
    """The block heel: under the heel cup down to the floor, its front face slanting back, narrowing then flaring a
    little at the floor (as drawn)."""
    bm = bmesh.new()
    S, rings = 16, []
    T_FRONT = 0.21
    y_back = (0.0 - 0.5) * L
    for k in range(6):
        f = k / 5
        z = (lift(0.06) + 0.002) * (1 - f)
        scale = 1.0 - 0.26 * f + 0.20 * f ** 3          # narrows, then flares at the floor
        reach = 1.0 - 0.32 * f                           # the front face slants back
        ring = []
        for s in range(S):
            a = 2 * math.pi * s / S
            tt = max(0.004, (T_FRONT * reach) * (0.5 - 0.5 * math.cos(a)))
            tt = min(tt, T_FRONT * reach * 0.94)          # flat across the front
            w = half_width(tt) * ends(max(tt, 0.02)) * scale * math.sin(a)
            y = y_back + 0.004 + tt * L
            ring.append(bm.verts.new((w, y, z)))
        rings.append(ring)
    for a, b in zip(rings, rings[1:]):
        for s in range(S): bm.faces.new((a[s], a[(s + 1) % S], b[(s + 1) % S], b[s]))
    bm.faces.new(list(reversed(rings[-1]))); bm.faces.new(rings[0])
    return obj("heel", bm, ["pink"])

heel_o = heel()

# CJ's pings A3/A4: the strap leans with the instep's slope (in a plane tilted forward at the top) and sits further
# back, through (y -0.021, z 0.059) on the side.
SP_Y, SP_Z, SP_SLOPE = -0.021, 0.059, 0.731          # y = SP_Y + SP_SLOPE * (z - SP_Z)
SP_N = Vector((0, -0.807, 0.59)).normalized()        # the plane's normal: the strap's width runs along it

def strap(width=0.012, off=0.0012, thick=0.0026):
    """The Mary Jane strap: across the instep from one side's edge, over the opening, to the other side's, lying in
    the tilted plane: each point's t is found from its height."""
    bm = bmesh.new()
    R = 14
    def at(phi, t):
        w, h = half_width(t) + 0.002, foot_h(t)
        x, z = section(phi, w + off, h + off)
        return x, z + lift(t) + SOLE
    def settle(phi):
        t = 0.5 + SP_Y / L
        for _ in range(8):
            x, z = at(phi, t)
            t = 0.5 + (SP_Y + SP_SLOPE * (z - SP_Z)) / L
        return t, x, z
    t_e = 0.5 + SP_Y / L
    for _ in range(8):                                     # the side ends: where the strap meets the opening's edge
        p_edge = opening(t_e, half_width(t_e) + 0.002, foot_h(t_e)) + 0.32     # well down over the side: no gap (pings A6, A7)
        t_e, _, _ = settle(p_edge)
    rows = []
    for j in range(R + 1):
        phi = -p_edge + 2 * p_edge * j / R
        t, x, z = settle(phi)
        n = Vector((math.sin(phi), 0, math.cos(phi)))
        n = (n - SP_N * n.dot(SP_N)).normalized()          # outwards, within the plane
        base = Vector((x, (t - 0.5) * L, z))
        rows.append([bm.verts.new(base + SP_N * dw + n * dn) for dw in (-width / 2, width / 2) for dn in (0.0, thick)])
    for a, b in zip(rows, rows[1:]):
        for i0, i1 in ((0, 1), (1, 3), (3, 2), (2, 0)):
            bm.faces.new((a[i0], a[i1], b[i1], b[i0]))
    bm.faces.new((rows[0][0], rows[0][2], rows[0][3], rows[0][1]))
    bm.faces.new((rows[-1][1], rows[-1][3], rows[-1][2], rows[-1][0]))
    return obj("strap", bm, ["pink"])

strap_o = strap()
parts = [shoe, sole, insole, heel_o, strap_o]
for o in parts[1:]: o.parent = shoe
tris = sum(sum(len(p.vertices) - 2 for p in o.data.polygons) for o in parts)
print("SHOE triangles %d" % tris)

# ---------------------------------------------------------------- preview: the pair
def pair_at(x):
    objs = []
    for side in (1, -1):
        for o in parts:
            c = o.copy(); c.data = o.data; sc.collection.objects.link(c)
            c.parent = None; c.matrix_world = o.matrix_world.copy()
            c.location.x += side * 0.055 + x; c.location.z += 0.0005
            if side < 0: c.scale.x = -1
            objs.append(c)
    return objs

pair = pair_at(0)
for o in parts: o.hide_render = True
bpy.ops.mesh.primitive_plane_add(size=6, location=(0, 0, 0)); fl = bpy.context.object; fl.data.materials.append(M["floor"])

sc.render.engine = "BLENDER_EEVEE" if "BLENDER_EEVEE" in [e.identifier for e in bpy.types.RenderSettings.bl_rna.properties["engine"].enum_items] else "BLENDER_EEVEE_NEXT"
sc.render.resolution_x, sc.render.resolution_y = 900, 900
sc.view_settings.view_transform = "Standard"
w = bpy.data.worlds.new("w"); sc.world = w; w.use_nodes = True
w.node_tree.nodes["Background"].inputs[0].default_value = (0.25, 0.25, 0.27, 1)
w.node_tree.nodes["Background"].inputs[1].default_value = 1.0

def light(loc, energy, size=1.0):
    l = bpy.data.objects.new("l", bpy.data.lights.new("l", "AREA")); sc.collection.objects.link(l)
    l.data.energy = energy; l.data.size = size; l.location = loc
    l.rotation_euler = (Vector((0, 0, 0.04)) - Vector(loc)).to_track_quat("-Z", "Y").to_euler()
light((0.6, -0.5, 0.9), 60); light((-0.7, 0.4, 0.6), 25); light((0, 0.8, 0.4), 15)

cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam")); sc.collection.objects.link(cam); sc.camera = cam
def shot(name, loc, target, lens):
    cam.location = loc; cam.data.lens = lens
    cam.rotation_euler = (Vector(target) - Vector(loc)).to_track_quat("-Z", "Y").to_euler()
    sc.render.filepath = os.path.join(OUT, name); bpy.ops.render.render(write_still=True)

shot("pinkshoes_angle.png", (-0.55, 0.55, 0.42), (0, 0.0, 0.035), 60)
shot("pinkshoes_side.png", (0.75, 0.0, 0.10), (0, 0, 0.045), 70)
shot("pinkshoes_top.png", (0.0, 0.05, 0.75), (0, 0.0, 0.0), 60)
shot("pinkshoes_back.png", (0.25, -0.6, 0.30), (0, 0, 0.05), 60)

for o in pair: bpy.data.objects.remove(o)
bpy.data.objects.remove(fl)
for o in parts: o.hide_render = False
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, "pinkshoes.blend"))
print("done")
