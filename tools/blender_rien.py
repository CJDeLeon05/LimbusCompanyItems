"""Rien's ferrofluid weapon (Oracle Device [Caduceus]) for REPO. Run headless:
    blender -b --factory-startup -P blender_rien.py [-- <model folder>]
Needs work/hf_<Form>.npz from work/heights.py (the shapes of Limbus's own Rien weapon icons, laid along the handle).

One handle (the gold device, white sleeves, a chain D-guard, a black fluid spike as its pommel), the fluid welling out of the handle's
open end (the handle is the fluid's container), and the 8 rigid forms it takes, each a child named Form_<name>. The whip form is
REPO's own whip, so it isn't here. Item axes (Blender): the handle runs along +y, from the pommel at y = -0.21 to its
end at y = 0, where the fluid comes out and the form runs on along +y; the blades' flats face +-x.
Writes rien.blend; export "Rien" -> rien.glb (the viewer's: the handle with each form, side by side) and "Rien_Rig"
-> rien_rig.glb (the game's: one handle, the blob and every form on it, for the item to show one at a time)."""
import bpy, bmesh, math, os, sys, random
import numpy as np
from mathutils import Vector, Matrix

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
D = os.path.abspath(argv[0]) if argv else r"Z:\ModelPlayground\models\rien"
random.seed(7)
for o in list(bpy.data.objects): bpy.data.objects.remove(o)
FORMS = ["Hatchet", "Stiletto", "BastardSword", "Rapier", "Hammer", "Greatsword", "Lance", "Scythe", "Spork"]
HANDLE = 0.21

def mat(name, rgb, metal, rough, emit=None, es=0.0, coat=0.0):
    m = bpy.data.materials.new(name); m.use_nodes = True; p = m.node_tree.nodes["Principled BSDF"]
    p.inputs["Base Color"].default_value = (*rgb, 1); p.inputs["Metallic"].default_value = metal
    p.inputs["Roughness"].default_value = rough
    if coat: p.inputs["Coat Weight"].default_value = coat; p.inputs["Coat Roughness"].default_value = 0.03
    if emit: p.inputs["Emission Color"].default_value = (*emit, 1); p.inputs["Emission Strength"].default_value = es
    return m
M_FLUID = mat("Rien Fluid", (0.004, 0.004, 0.006), 0.0, 0.14)     # wet black
M_GOLD = mat("Rien Gold", (0.62, 0.48, 0.16), 1.0, 0.32)
M_WHITE = mat("Rien Sleeve", (0.86, 0.88, 0.92), 0.6, 0.3)
M_CHAIN = mat("Rien Chain", (0.72, 0.55, 0.24), 1.0, 0.35)
M_RING = mat("Rien Ring", (0.20, 0.15, 0.06), 1.0, 0.45)

def obj(name, bm, m):
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free(); me.materials.append(m)
    for p in me.polygons: p.use_smooth = True
    o = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(o); return o

def heightfield(n):
    z = np.load(os.path.join(D, "work", f"hf_{n}.npz")); ins, h = z["inside"], z["h"]
    a0, b0, st, mode = float(z["a0"]), float(z["b0"]), float(z["step"]), str(z["mode"])
    bm = bmesh.new(); R, C = ins.shape
    if mode == "lathe":                                   # the lance: the drawn width is its diameter, turned round
        bm.free(); bm = bmesh.new(); rings = []; K = 16
        rows = [r for r in range(R) if ins[r].any()]
        wid = {r: np.nonzero(ins[r])[0] for r in rows}
        for r in rows[::3] + [rows[-1]]:
            cs = np.concatenate([wid[q] for q in range(max(rows[0], r - 6), min(rows[-1], r + 6) + 1)]) if r != rows[-1] else wid[r]; rad = (cs.max() - cs.min() + 1) * st / 2 * 0.33;   # (a cone drawn flat: a bit slimmer turned round)
            bc = b0 + (cs.max() + cs.min()) / 2 * st
            y = a0 + r * st
            rings.append([bm.verts.new((rad * math.cos(2 * math.pi * k / K), y, rad * math.sin(2 * math.pi * k / K))) for k in range(K)])
        for A, B in zip(rings, rings[1:]):
            for k in range(K): bm.faces.new((A[k], A[(k + 1) % K], B[(k + 1) % K], B[k]))
        bm.faces.new(rings[0]); bm.faces.new(list(reversed(rings[-1])))
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces); return bm
    F, B = {}, {}
    def v(r, c, side):
        d = F if side > 0 else B
        if (r, c) not in d:
            x = side * float(h[r, c]); d[(r, c)] = bm.verts.new((x, a0 + r * st, b0 + c * st))
        return d[(r, c)]
    edges = {}
    for r in range(R - 1):
        for c in range(C - 1):
            if ins[r, c] and ins[r + 1, c] and ins[r, c + 1] and ins[r + 1, c + 1]:
                q = [(r, c), (r, c + 1), (r + 1, c + 1), (r + 1, c)]
                bm.faces.new([v(*p, 1) for p in q]); bm.faces.new([v(*p, -1) for p in reversed(q)])
                for i in range(4):
                    e = (q[i], q[(i + 1) % 4]); k = frozenset(e)
                    edges[k] = None if k in edges else e
    for k, e in edges.items():                            # the rim: join front and back round the outline
        if e is None: continue
        p, q = e; bm.faces.new((v(*q, 1), v(*p, 1), v(*p, -1), v(*q, -1)))
    if mode == "head":                                    # the hammer: its head on the end of a fluid haft
        ys = [vv.co.y for vv in bm.verts]; zs = [vv.co.z for vv in bm.verts]
        bmesh.ops.translate(bm, verts=bm.verts, vec=(0, HAFT - min(ys), -(min(zs) + max(zs)) / 2))
        cyl(bm, 0.024, -0.01, HAFT + 0.06, 12)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return bm

def finish(o, ratio, smooth=6):
    bpy.context.view_layer.objects.active = o
    sm = o.modifiers.new("smooth", "SMOOTH"); sm.factor = 0.5; sm.iterations = smooth
    dc = o.modifiers.new("dec", "DECIMATE"); dc.ratio = ratio
    for md in list(o.modifiers): bpy.ops.object.modifier_apply(modifier=md.name)
    return o

# ---------------------------------------------------------------- the forms
HAFT = 0.04          # the head sits right on the handle, as drawn (a long thin haft read as a gap)
def cyl(bm, r, y0, y1, k=20):
    a = [bm.verts.new((r * math.cos(2 * math.pi * i / k), y0, r * math.sin(2 * math.pi * i / k))) for i in range(k)]
    b = [bm.verts.new((r * math.cos(2 * math.pi * i / k), y1, r * math.sin(2 * math.pi * i / k))) for i in range(k)]
    for i in range(k): bm.faces.new((a[i], a[(i + 1) % k], b[(i + 1) % k], b[i]))
    bm.faces.new(list(reversed(a))); bm.faces.new(b)
def spork():
    """A spork, one piece: a neck tapering from the handle into a shallow dished bowl, its front third cut into four
    short tines (slots in the bowl itself). Built as a thin shell over a 1 mm grid of its outline, dished in -x."""
    R = 0.001; T = 0.0014                                  # grid step; half-thickness of the shell
    Ys, Zs = np.arange(0.0, 0.150, R), np.arange(-0.024, 0.0241, R)
    def inside(y, z):
        if y < 0.055:                                      # a short neck: 10 mm wide at the handle, 8 mm at the bowl
            return abs(z) <= 0.005 - 0.001 * y / 0.055
        u = (y - 0.100) / 0.046; v = z / 0.022                # the bowl: a broad oval, 92 x 44 mm, like a real spork's
        neck_join = y < 0.072 and abs(z) <= 0.004 + (y - 0.055) / 0.017 * 0.012
        if u * u + v * v > 1.0 and not neck_join: return False
        if y > 0.128:                                      # the tines: three short slots cut into the bowl's front
            for zc in (-0.0085, 0.0, 0.0085):
                if abs(z - zc) < 0.0012: return False
        return True
    ins = np.array([[inside(y, z) for z in Zs] for y in Ys])
    def dish(y, z):                                        # how far the bowl's surface sits back (-x): deepest mid-bowl
        u = (y - 0.100) / 0.046; v = z / 0.022; r2 = u * u + v * v
        return -0.006 * max(0.0, 1 - r2) if y > 0.05 else 0.0
    bm = bmesh.new(); F, B = {}, {}
    def v_(r, c, side):
        d = F if side > 0 else B
        if (r, c) not in d:
            y, z = float(Ys[r]), float(Zs[c]); d[(r, c)] = bm.verts.new((dish(y, z) + side * T, y, z))
        return d[(r, c)]
    edges = {}
    for r in range(len(Ys) - 1):
        for c in range(len(Zs) - 1):
            if ins[r, c] and ins[r + 1, c] and ins[r, c + 1] and ins[r + 1, c + 1]:
                q = [(r, c), (r, c + 1), (r + 1, c + 1), (r + 1, c)]
                bm.faces.new([v_(*p, 1) for p in q]); bm.faces.new([v_(*p, -1) for p in reversed(q)])
                for i in range(4):
                    e = (q[i], q[(i + 1) % 4]); k = frozenset(e); edges[k] = None if k in edges else e
    for k, e in edges.items():
        if e is None: continue
        p, q = e; bm.faces.new((v_(*q, 1), v_(*p, 1), v_(*p, -1), v_(*q, -1)))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return bm

# ---------------------------------------------------------------- the forms, as proper weapons
# (The first pass traced Limbus's 128 px icons; several didn't read as their weapon, so each is now modelled as a
#  recognisable one, in the icons' black fluid.) Every blade has a real edge: its cross-section is a flat with bevels
#  running to a sharp edge line, and its point closes to a tip.
X = Vector((1, 0, 0))
def loft(bm, path, sec, closed_tip=True, K=None):
    """path: list of (point, w, t, off): w = half-width across (edge to edge), t = half-thickness (flats on +-x),
    off = how far the section's middle sits from the path along the width direction. Sections: hexagons (bevelled
    edges); where t >= 0.7 w, a diamond (a spike)."""
    rings = []; spike = path[0][2] >= 0.7 * path[0][1]       # one section shape for the whole loft
    for i, (p, w, t, off) in enumerate(path):
        q = path[min(i + 1, len(path) - 1)][0] - path[max(i - 1, 0)][0]; T = q.normalized()
        Wd = T.cross(X).normalized() if abs(T.dot(X)) < 0.99 else Vector((0, 0, 1))
        b = min(w, max(w * 0.45, sec))
        if spike: pts = [(0, w), (t, 0), (0, -w), (-t, 0)]
        else: pts = [(0, w), (t, w - b), (t, -w + b), (0, -w), (-t, -w + b), (-t, w - b)]
        rings.append([bm.verts.new(p + X * x + Wd * (z + off)) for x, z in pts])
    for A, B in zip(rings, rings[1:]):
        if len(A) != len(B): continue
        n = len(A)
        for k in range(n): bm.faces.new((A[k], A[(k + 1) % n], B[(k + 1) % n], B[k]))
    bm.faces.new(list(reversed(rings[0])))
    if closed_tip: bm.faces.new(rings[-1])
    return rings

def rod(bm, y0, y1, r, k=12, z=0.0):
    cyl_ = [[bm.verts.new((r * math.cos(2 * math.pi * i / k), y, z + r * math.sin(2 * math.pi * i / k))) for i in range(k)] for y in (y0, y1)]
    for i in range(k): bm.faces.new((cyl_[0][i], cyl_[0][(i + 1) % k], cyl_[1][(i + 1) % k], cyl_[1][i]))
    bm.faces.new(list(reversed(cyl_[0]))); bm.faces.new(cyl_[1])

def box(bm, c, size):
    bmesh.ops.create_cube(bm, size=1.0, matrix=Matrix.Translation(c) @ Matrix.Diagonal((*size, 1)))

def straight_blade(bm, y0, L, w0, w1, t, tip, bevel):
    """A straight blade from y0, length L: half-width w0 at the base to w1 before the point; the point is the last
    `tip` of it, closing to nothing."""
    path = []
    for i in range(13):
        f = i / 12; y = y0 + (L - tip) * f; path.append((Vector((0, y, 0)), w0 + (w1 - w0) * f, t * (1 - 0.25 * f), 0.0))
    for i in range(1, 7):
        f = i / 6; y = y0 + L - tip + tip * f
        path.append((Vector((0, y, 0)), max(w1 * (1 - f) ** 1.1, 0.0004), max(t * 0.75 * (1 - f), 0.0003), 0.0))
    loft(bm, path, bevel)

def guard(bm, y, half, th=0.009, dep=0.012):
    """A cross-guard: a bar across the blade (along z), its ends tapered."""
    path = [(Vector((0, y, -half + half * 2 * i / 8)), dep * (0.6 + 0.4 * math.sin(math.pi * i / 8)), th, 0.0) for i in range(9)]
    rings = []
    for i, (p, w, t, off) in enumerate(path):
        rings.append([bm.verts.new(p + Vector((x, zz, 0))) for x, zz in ((t, w), (t, -w), (-t, -w), (-t, w))])
    for A, B in zip(rings, rings[1:]):
        for k in range(4): bm.faces.new((A[k], A[(k + 1) % 4], B[(k + 1) % 4], B[k]))
    bm.faces.new(list(reversed(rings[0]))); bm.faces.new(rings[-1])

def build_form(n):
    bm = bmesh.new()
    if n == "Stiletto":                                      # a thin triangular spike, a small guard
        guard(bm, 0.012, 0.035, 0.007, 0.008)
        straight_blade(bm, 0.02, 0.28, 0.010, 0.006, 0.0075, 0.10, 0.004)
    elif n == "BastardSword":                                # long, straight, double-edged, a plain cross-guard
        guard(bm, 0.014, 0.095)
        straight_blade(bm, 0.025, 0.92, 0.024, 0.019, 0.0045, 0.12, 0.010)
    elif n == "Greatsword":                                  # very long and broad, a wide guard
        guard(bm, 0.016, 0.15, 0.011, 0.016)
        straight_blade(bm, 0.03, 1.25, 0.042, 0.035, 0.0065, 0.16, 0.016)
    elif n == "Rapier":                                      # a thin long blade, a swept hilt: cup, quillons, knuckle bow
        cup = bmesh.ops.create_uvsphere(bm, u_segments=14, v_segments=6, radius=0.040)
        for v_ in cup["verts"]:
            if v_.co.y < 0: v_.co.y = 0.0
            v_.co.y = v_.co.y * 0.5 + 0.004
        guard(bm, 0.03, 0.075, 0.005, 0.005)
        # (no knuckle bow: the handle's chain already arches over the hand)
        straight_blade(bm, 0.03, 1.0, 0.009, 0.004, 0.0042, 0.25, 0.004)
    elif n == "Hatchet":                                     # a short haft, one bit (edge forward, +z), a little poll
        rod(bm, -0.005, 0.34, 0.012)
        path = []
        for i in range(10):                                  # the head, lofted from the eye out to the edge
            f = i / 9; z = 0.012 + 0.11 * f
            path.append((Vector((0, 0.30 + 0.012 * f, z)), 0.026 + 0.034 * f ** 1.6, max(0.011 * (1 - f) ** 0.8, 0.0004), 0.0))
        rings = []
        for i, (p_, h, t, off) in enumerate(path):          # sections across the haft: (x thickness, y height)
            b = min(h, 0.010)
            pts = [(t, h - b * 0.3), (t, -h + b * 0.3), (-t, -h + b * 0.3), (-t, h - b * 0.3)] if i < 9 else [(0.0004, h), (0.0004, -h), (-0.0004, -h), (-0.0004, h)]
            rings.append([bm.verts.new(p_ + Vector((x, y_, 0))) for x, y_ in pts])
        for A, B in zip(rings, rings[1:]):
            for k in range(4): bm.faces.new((A[k], A[(k + 1) % 4], B[(k + 1) % 4], B[k]))
        bm.faces.new(list(reversed(rings[0]))); bm.faces.new(rings[-1])
        box(bm, (0, 0.30, -0.018), (0.022, 0.045, 0.030))  # the eye and the poll
    elif n == "Hammer":                                      # a war hammer: square face one side, a pick the other, a top spike
        rod(bm, -0.005, 0.50, 0.014)
        box(bm, (0, 0.46, 0.0), (0.040, 0.050, 0.060))      # the head's body round the haft
        box(bm, (0, 0.46, -0.060), (0.058, 0.058, 0.070))   # the striking face
        path = [(Vector((0, 0.46 - 0.05 * f * f, 0.03 + 0.15 * f)), 0.022 * (1 - f) + 0.0006, 0.018 * (1 - f) + 0.0005, 0.0) for f in [i / 10 for i in range(11)]]
        loft(bm, path, 0.004)                                # the pick, curving down a little
        straight_blade(bm, 0.485, 0.09, 0.014, 0.012, 0.012, 0.05, 0.004)   # the top spike
    elif n == "Lance":                                       # a tournament lance: a vamplate, then a long cone to a point
        K = 20; rings = []
        prof = [(0.0, 0.020), (0.02, 0.095), (0.035, 0.100), (0.06, 0.040), (0.10, 0.040)] + \
               [(0.10 + 1.30 * f, 0.040 * (1 - f) ** 0.9 + 0.0006) for f in [i / 16 for i in range(1, 17)]]
        for y, r in prof:
            rings.append([bm.verts.new((r * math.cos(2 * math.pi * k / K), y, r * math.sin(2 * math.pi * k / K))) for k in range(K)])
        for A, B in zip(rings, rings[1:]):
            for k in range(K): bm.faces.new((A[k], A[(k + 1) % K], B[(k + 1) % K], B[k]))
        bm.faces.new(list(reversed(rings[0]))); bm.faces.new(rings[-1])
    elif n == "Scythe":                                      # a long shaft, the blade at right angles, curving, edge on its inside
        pts = [Vector((0, 0.95 * f, 0.03 * math.sin(math.pi * f))) for f in [i / 10 for i in range(11)]]
        loft(bm, [(p_, 0.013, 0.013, 0.0) for p_ in pts], 0.006)
        box(bm, (0, 0.93, 0.0), (0.030, 0.06, 0.04))        # the blade's tang on the shaft's end
        path = []
        for i in range(17):
            f = i / 16; z = -0.02 - 0.62 * f; y = 0.95 + 0.06 * math.sin(math.pi * f * 0.9) - 0.20 * f ** 2.2
            w = 0.048 * (1 - f) ** 0.7 + 0.0005
            path.append((Vector((0, y, z)), w, max(0.006 * (1 - f), 0.0004), 0.0))
        rings = loft(bm, path, 0.012)
    elif n == "Spork":
        bm.free(); return spork()
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-6)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return bm

TRACED = ("Hatchet", "Scythe", "Lance", "Stiletto", "BastardSword", "Rapier", "Greatsword", "Hammer")
# (hatchet, scythe, lance: traced from the icons; the rest: drawn outlines (work/proc.py) built the same way, rounded and swelling)
forms = {}
for n in FORMS:
    if n in TRACED:                                        # CJ: the traced hatchet and scythe were fine: kept as traced
        o = obj(f"Form_{n}", heightfield(n), M_FLUID)
        finish(o, min(1.0, 3000 / max(sum(len(p.vertices) - 2 for p in o.data.polygons), 1)), 0 if n == "Lance" else 6)
        if n == "Rapier":                                  # its cup guard, round and smooth, flowing into the guard
            cb = bmesh.new(); cup = bmesh.ops.create_uvsphere(cb, u_segments=20, v_segments=10, radius=0.040)
            for v_ in cup["verts"]:
                v_.co.y = max(v_.co.y, 0.0) * 0.5 + 0.004
            tm = bpy.data.meshes.new("cup"); cb.to_mesh(tm); cb.free(); o.data.update()
            bm_ = bmesh.new(); bm_.from_mesh(o.data); bm_.from_mesh(tm); bm_.to_mesh(o.data); bm_.free(); bpy.data.meshes.remove(tm)
            for p_ in o.data.polygons: p_.use_smooth = True
        forms[n] = o; print("PART", n, "traced", sum(len(p.vertices) - 2 for p in o.data.polygons)); continue
    o = obj(f"Form_{n}", build_form(n), M_FLUID)
    for p_ in o.data.polygons: p_.use_smooth = False
    if n == "Spork":                                       # smooth the grid's steps off its outline, then lighten it
        for p_ in o.data.polygons: p_.use_smooth = True
        finish(o, 0.25, 4)
    forms[n] = o
    print("PART", n, "tris", sum(len(p.vertices) - 2 for p in o.data.polygons), "dims", [round(x, 3) for x in o.dimensions])

# ---------------------------------------------------------------- the handle (the device)
def cyl(bm, r, y0, y1, k=20):
    a = [bm.verts.new((r * math.cos(2 * math.pi * i / k), y0, r * math.sin(2 * math.pi * i / k))) for i in range(k)]
    b = [bm.verts.new((r * math.cos(2 * math.pi * i / k), y1, r * math.sin(2 * math.pi * i / k))) for i in range(k)]
    for i in range(k): bm.faces.new((a[i], a[(i + 1) % k], b[(i + 1) % k], b[i]))
    bm.faces.new(list(reversed(a))); bm.faces.new(b)
# The base item as CJ drew it: a plain gold tube, open at the fluid end (hollow, the fluid's container), closed at the
# other, with three cut rings (two near the open end, one near the closed end); no sleeves, no pommel spike.
def tube(bm, ro, ri, y0, y1, k=24):
    oa = [bm.verts.new((ro * math.cos(2 * math.pi * i / k), y0, ro * math.sin(2 * math.pi * i / k))) for i in range(k)]
    ob = [bm.verts.new((ro * math.cos(2 * math.pi * i / k), y1, ro * math.sin(2 * math.pi * i / k))) for i in range(k)]
    ib = [bm.verts.new((ri * math.cos(2 * math.pi * i / k), y1, ri * math.sin(2 * math.pi * i / k))) for i in range(k)]
    ia = [bm.verts.new((ri * math.cos(2 * math.pi * i / k), y1 - 0.05, ri * math.sin(2 * math.pi * i / k))) for i in range(k)]
    for i in range(k):
        j = (i + 1) % k
        bm.faces.new((oa[i], oa[j], ob[j], ob[i])); bm.faces.new((ob[i], ob[j], ib[j], ib[i]))   # outside, lip
        bm.faces.new((ib[i], ib[j], ia[j], ia[i]))                                              # inside wall
    bm.faces.new(list(reversed(oa))); bm.faces.new(ia)                                          # closed end, bottom of the bore
g = bmesh.new(); tube(g, 0.0165, 0.0125, -HANDLE, 0.0)
bmesh.ops.recalc_face_normals(g, faces=g.faces)
handle = obj("Handle_Grip", g, M_GOLD)
w = bmesh.new()
for y0 in (-0.034, -0.048, -HANDLE + 0.030):          # the cut rings: thin dark bands, just proud of the surface
    cyl(w, 0.0168, y0, y0 + 0.0025)
sleeves = obj("Handle_Rings", w, M_RING)
# the fluid inside the bore, its surface just below the lip
fl = bmesh.new(); cyl(fl, 0.0124, -0.05, -0.004)
inner = obj("Fluid_Inside", fl, M_FLUID)
# the chain: an arch over the tube, from an eye near the open end to one near the closed end, on the +z side
ch = bmesh.new(); N = 15
for i in range(N):
    t = (i + 0.5) / N; y = -0.015 - (HANDLE - 0.03) * t; zz = 0.018 + 0.050 * math.sin(math.pi * t)
    tt = (i + 1) / N; y2 = -0.015 - (HANDLE - 0.03) * tt; z2 = 0.018 + 0.050 * math.sin(math.pi * tt)
    fwd = Vector((0, y2 - y, z2 - zz)).normalized(); up = Vector((1, 0, 0)) if i % 2 else Vector((0, 0, 1)).cross(fwd).normalized()
    if i % 2 == 0: up = fwd.cross(Vector((1, 0, 0))).normalized()
    side = up.cross(fwd).normalized()
    m = Matrix.Translation((0, y, zz)) @ Matrix((side, fwd, up)).transposed().to_4x4()
    lk = bmesh.new(); bmesh.ops.create_circle(lk, segments=10, radius=1.0)
    # a link: a torus-ish ring, 13 x 8 mm
    lk.free(); lk = bmesh.new(); K, S = 10, 4
    rings = []
    for j in range(K):
        a_ = 2 * math.pi * j / K; c = Vector((0.0045 * math.cos(a_), 0.0072 * math.sin(a_), 0))
        tg = Vector((-0.0045 * math.sin(a_), 0.0072 * math.cos(a_), 0)).normalized(); sd = tg.cross(Vector((0, 0, 1)))
        rings.append([lk.verts.new(c + 0.0016 * (math.cos(2 * math.pi * s / S) * sd + math.sin(2 * math.pi * s / S) * Vector((0, 0, 1)))) for s in range(S)])
    for j in range(K):
        for s in range(S): lk.faces.new((rings[j][s], rings[(j + 1) % K][s], rings[(j + 1) % K][(s + 1) % S], rings[j][(s + 1) % S]))
    bmesh.ops.transform(lk, matrix=m, verts=lk.verts)
    tm = bpy.data.meshes.new("t"); lk.to_mesh(tm); lk.free(); ch.from_mesh(tm); bpy.data.meshes.remove(tm)
bmesh.ops.recalc_face_normals(ch, faces=ch.faces)
chain = obj("Handle_Chain", ch, M_CHAIN)
# the chain's two eyes on the tube
ey = bmesh.new()
for y in (-0.016, -HANDLE + 0.016):
    bmesh.ops.create_cone(ey, cap_ends=True, segments=10, radius1=0.004, radius2=0.004, depth=0.012,
                          matrix=Matrix.Translation((0, y, 0.019)))
eyes = obj("Handle_Eyes", ey, M_GOLD)

# the fluid spike out of the closed end: only while a form is out (it grows in with the form, back in at rest)
sp = bmesh.new(); pts = []
for i in range(8):
    a_ = math.pi / 4 * i; r = 0.016 if i % 2 == 0 else 0.007
    pts.append(sp.verts.new((r * math.cos(a_), -HANDLE - 0.006, r * math.sin(a_))))
tip = sp.verts.new((0, -HANDLE - 0.070, 0)); base = sp.verts.new((0, -HANDLE + 0.002, 0))
for i in range(8):
    sp.faces.new((pts[i], pts[(i + 1) % 8], tip)); sp.faces.new((pts[(i + 1) % 8], pts[i], base))
bmesh.ops.recalc_face_normals(sp, faces=sp.faces)
spike = obj("Fluid_Spike", sp, M_FLUID)

# ---------------------------------------------------------------- the fluid at the handle's mouth
# The handle is the fluid's container: there's no ball of it outside. Fluid_Bud is the bit of fluid welling out of the
# handle's open end, spiking as ferrofluid does; each form grows out of it, from the handle's end outward.
bl = bmesh.new(); bmesh.ops.create_icosphere(bl, subdivisions=3, radius=0.015)
for vv in bl.verts:
    n_ = vv.co.normalized(); vv.co = Vector((n_.x * 0.015, max(n_.y, -0.2) * 0.022, n_.z * 0.015))
for k in range(14):                                   # ferrofluid spikes, pointing outward from the mouth
    d_ = Vector((random.gauss(0, 1), abs(random.gauss(0, 1)) + 0.6, random.gauss(0, 1))).normalized()
    for vv in bl.verts:
        c_ = vv.co.normalized().dot(d_)
        if c_ > 0.94: vv.co = vv.co + vv.co.normalized() * 0.016 * ((c_ - 0.94) / 0.06) ** 2
bmesh.ops.scale(bl, verts=bl.verts, vec=(0.8, 0.6, 0.8)); bmesh.ops.translate(bl, verts=bl.verts, vec=(0, -0.002, 0))   # welling from the mouth
blob = obj("Fluid_Bud", bl, M_FLUID)

# ---------------------------------------------------------------- the rig (game) and the line-up (viewer)
def link_(o, parent):
    o.parent = parent
    if o.name not in bpy.context.scene.collection.objects: bpy.context.scene.collection.objects.link(o)
    return o
rig = bpy.data.objects.new("Rien_Rig", None); bpy.context.scene.collection.objects.link(rig)
for o in [handle, sleeves, inner, chain, eyes, blob, spike] + list(forms.values()): link_(o, rig)
view = bpy.data.objects.new("Rien", None); bpy.context.scene.collection.objects.link(view)
cols = ["Bud"] + FORMS
for i, n in enumerate(cols):
    e = bpy.data.objects.new(f"Show_{n}", None); bpy.context.scene.collection.objects.link(e); e.parent = view
    e.location = Vector((0.0, (i % 3) * 1.6, -(i // 3) * 0.70))
    for o in [handle, sleeves, inner, chain, eyes] + ([blob] if n == "Bud" else [forms[n], spike]):
        c = bpy.data.objects.new(f"{n}.{o.name}", o.data); bpy.context.scene.collection.objects.link(c); c.parent = e
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(D, "rien.blend"))
print("SAVED")
