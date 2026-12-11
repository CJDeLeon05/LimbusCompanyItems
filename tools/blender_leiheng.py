"""Lei Heng's sword, the Tiantui Star's Blade (Limbus Company), a gunblade, traced from the wiki's sprite
"Lei Heng Tiantui Star's Blade Wield Sprite" (and his standing sprite for the hilt).

    blender -b --factory-startup -P blender_leiheng.py -- [out dir]

What the sprite shows: a broad single-edged dao, widest towards the tip, its edge sweeping up to a point level with a
straight spine. A dark crimson blade with bright red marbled strokes and a gold edge; six gold bullet chambers standing through the spine; at the base
a gold collar, then a revolver's cylinder on a gold frame, a gold trigger guard running back under it to the grip with
the trigger inside; a handle wrapped in crimson cloth, and a gold rectangular loop for a pommel.

Builds "LeiHengSword" (one mesh): the blade along +y (Unity: forward), the spine up (+z), the flat faces towards +-x,
the grip's end at y < 0, metres. Every part gets a procedural painted material (gradients, edge highlights, wear,
tiger stripes, the cloth wrap), then the whole sword is UV-unwrapped and baked into one 2048 px texture (leiheng_tex.png).
Renders previews and saves leiheng.blend. Export with:

    blender -b --factory-startup Z:\\ModelPlayground\\models\\leiheng\\leiheng.blend -P tools/export_mesh.py -- LeiHengSword leiheng <assets dir> keep
    blender -b --factory-startup Z:\\ModelPlayground\\models\\leiheng\\leiheng.blend -P tools/export_glb.py -- LeiHengSword Z:\\ModelPlayground\\models\\leiheng\\leiheng.glb
"""
import bpy, bmesh, math, os, sys
from mathutils import Vector

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
OUT = os.path.abspath(argv[0]) if argv else r"Z:\ModelPlayground\models\leiheng"     # CJ keeps model work in ModelPlayground
TEX = int(argv[1]) if len(argv) > 1 else 2048
os.makedirs(OUT, exist_ok=True)

for o in list(bpy.data.objects): bpy.data.objects.remove(o)
sc = bpy.context.scene

def lin(rgb):
    f = lambda v: (v / 255) / 12.92 if v / 255 <= 0.04045 else ((v / 255 + 0.055) / 1.055) ** 2.4
    return (f(rgb[0]), f(rgb[1]), f(rgb[2]), 1)

# ---------------------------------------------------------------- painted materials (node helpers)
class G:
    """A small node-graph builder for one material."""
    def __init__(self, name):
        self.m = bpy.data.materials.new(name); self.m.use_nodes = True
        self.nt = self.m.node_tree; self.b = self.nt.nodes.get("Principled BSDF")
        self.b.inputs["Roughness"].default_value = 0.5
        tc = self.n("ShaderNodeTexCoord"); self.obj = tc.outputs["Object"]
    def n(self, t, **kw):
        node = self.nt.nodes.new(t)
        for k, v in kw.items(): setattr(node, k, v)
        return node
    def l(self, a, b): self.nt.links.new(a, b)
    def math(self, op, a, b=None, clamp=False):
        m = self.n("ShaderNodeMath", operation=op, use_clamp=clamp)
        for i, v in enumerate((a, b)):
            if v is None: continue
            if isinstance(v, (int, float)): m.inputs[i].default_value = v
            else: self.l(v, m.inputs[i])
        return m.outputs[0]
    def sep(self, vec):
        s = self.n("ShaderNodeSeparateXYZ"); self.l(vec, s.inputs[0]); return s.outputs
    def remap(self, v, a, b, c=0.0, d=1.0):
        r = self.n("ShaderNodeMapRange", clamp=True); self.l(v, r.inputs["Value"])
        r.inputs["From Min"].default_value = a; r.inputs["From Max"].default_value = b
        r.inputs["To Min"].default_value = c; r.inputs["To Max"].default_value = d
        return r.outputs["Result"]
    def ramp(self, fac, stops):
        r = self.n("ShaderNodeValToRGB"); el = r.color_ramp.elements
        while len(el) < len(stops): el.new(0.5)
        for e, (p, c) in zip(el, stops): e.position = p; e.color = lin(c)
        self.l(fac, r.inputs["Fac"]); return r.outputs["Color"]
    def mix(self, fac, a, b, blend="MIX"):
        m = self.n("ShaderNodeMix", data_type="RGBA", blend_type=blend)
        for sock, v in ((m.inputs[0], fac), (m.inputs[6], a), (m.inputs[7], b)):
            if isinstance(v, (int, float)): sock.default_value = v
            elif isinstance(v, tuple): sock.default_value = lin(v)
            else: self.l(v, sock)
        return m.outputs[2]
    def noise(self, scale, detail=4.0, rough=0.55, vec=None):
        t = self.n("ShaderNodeTexNoise"); t.inputs["Scale"].default_value = scale
        t.inputs["Detail"].default_value = detail; t.inputs["Roughness"].default_value = rough
        self.l(vec if vec is not None else self.obj, t.inputs["Vector"]); return t.outputs["Fac"]
    def edge(self, radius, lo=0.0, hi=0.08):
        """1 on convex edges (bevel normal against the true normal): the painted edge highlights."""
        bv = self.n("ShaderNodeBevel"); bv.inputs["Radius"].default_value = radius; bv.samples = 8
        geo = self.n("ShaderNodeNewGeometry")
        d = self.n("ShaderNodeVectorMath", operation="DOT_PRODUCT")
        self.l(bv.outputs["Normal"], d.inputs[0]); self.l(geo.outputs["Normal"], d.inputs[1])
        return self.remap(self.math("SUBTRACT", 1.0, d.outputs["Value"]), lo, hi)
    def ao(self, dist, lo=0.35, hi=1.0):
        a = self.n("ShaderNodeAmbientOcclusion", only_local=True); a.inputs["Distance"].default_value = dist
        return self.remap(a.outputs["AO"], lo, hi)
    def done(self, col, rough=0.5, metal=0.0):
        self.l(col, self.b.inputs["Base Color"])
        self.b.inputs["Roughness"].default_value = rough; self.b.inputs["Metallic"].default_value = metal
        return self.m

def painted_metal(name, dark, mid, light, hi, shadow, wear, edge_r=0.0025, noise_s=45.0, clean=False, dashes=False):
    g = G(name)
    if clean:
        # clean polished gold/brass (CJ: "why is your brass metal so dirty?"): a soft gradient, crisp edge highlights
        col = g.ramp(g.noise(4.0, 1.0, 0.3), [(0.35, mid), (0.65, light)])
        col = g.mix(g.math("MULTIPLY", g.edge(edge_r, 0.0, 0.06), 0.95), col, hi)
        if dashes:
            # the few darker brown dash marks along the edge band, as drawn: on its middle, along the straight part
            x, y, z = g.sep(g.obj)
            d = g.remap(g.noise(1.0, 0.0, 0.5, vec=g.math("MULTIPLY", y, 9.0)), 0.56, 0.60)
            along = g.remap(y, 0.62, 0.58)
            mask = g.math("MULTIPLY", d, along)
            col = g.mix(g.math("MULTIPLY", mask, 0.85), col, (120, 78, 36))
        col = g.mix(g.ao(0.012, 0.55), shadow, col)
        return g.done(col, 0.3, 0.0)
    col = g.ramp(g.noise(noise_s, 5), [(0.3, dark), (0.5, mid), (0.72, light)])
    col = g.mix(g.math("MULTIPLY", g.edge(edge_r), 0.9), col, hi)                     # edge highlights
    w = g.remap(g.noise(160, 6, 0.7), 0.60, 0.70)                                     # small worn spots
    col = g.mix(g.math("MULTIPLY", w, 0.55), col, wear)
    col = g.mix(g.ao(0.02), shadow, col)                                              # dark in the creases
    return g.done(col, 0.35, 0.0)

def blade_mat():
    """CJ: "carve out the print of each section, clean it up, and use it instead". The print is cut from the sprite
    (leiheng_ref.png), straightened panel by panel, the chambers' gaps filled, upscaled and reduced to its three
    colours with clean edges (tools: print_extract.py -> print_panels/blade_print.png), and mapped along the blade's
    flat (UV map "print": along the blade, back to gold band), the far side mirrored."""
    g = G("blade")
    uv = g.n("ShaderNodeAttribute", attribute_name="printuv")
    t = g.n("ShaderNodeTexImage")
    t.image = bpy.data.images.load(PRINT_IMG); t.extension = "EXTEND"; t.interpolation = "Linear"
    g.l(uv.outputs["Vector"], t.inputs["Vector"])
    return g.done(t.outputs["Color"], 0.9)

def cord_mat():
    """The handle's crimson cloth wrap (CJ: "the handle is wrapped in some kind of crimson cloth"): one strip wound round
    in overlapping turns (same function as the handle's relief), each turn's edge lying over the next, with a weave
    and soft folds."""
    g = G("cloth")
    x, y, z = g.sep(g.obj)
    ang = g.math("DIVIDE", g.math("ARCTAN2", g.math("SUBTRACT", z, CZ), x), 2 * math.pi)
    v = g.math("FRACT", g.math("ADD", ang, g.math("DIVIDE", y, PITCH)))
    col = g.ramp(v, [(0.0, (46, 4, 12)), (0.10, (128, 12, 30)), (0.55, (172, 22, 40)), (0.92, (150, 16, 34)), (1.0, (96, 8, 22))])
    folds = g.n("ShaderNodeTexWave", wave_type="RINGS", wave_profile="SIN")
    folds.inputs["Scale"].default_value = 9; folds.inputs["Distortion"].default_value = 6; folds.inputs["Detail"].default_value = 2
    g.l(g.obj, folds.inputs["Vector"])
    col = g.mix(g.math("MULTIPLY", g.remap(folds.outputs["Fac"], 0.5, 1.0), 0.28), col, (70, 6, 18))        # soft folds
    col = g.mix(g.math("MULTIPLY", g.remap(g.noise(420, 2, 0.4), 0.45, 0.65), 0.22), col, (200, 50, 64))     # the weave
    col = g.mix(g.ao(0.008, 0.3), (30, 2, 8), col)
    return g.done(col, 0.85)

PRINT_IMG = r"Z:/ModelPlayground/models/leiheng/print_panels/blade_print.png"
W_BLADE, EDGE = 0.100, 0.030    # the blade: spine to edge, and the gold edge band (also used by the materials)
M = {
    "blade": None, "cord": None,
    "gold": painted_metal("gold", None, (222, 180, 104), (246, 220, 150), (255, 248, 214), (120, 80, 34), None, clean=True),
    "goldedge": painted_metal("goldedge", None, (222, 180, 104), (246, 220, 150), (255, 248, 214), (120, 80, 34), None, 0.002, clean=True, dashes=True),
    "brass": painted_metal("brass", None, (206, 160, 80), (238, 204, 128), (255, 244, 200), (96, 60, 20), None, 0.0012, clean=True),
    "copper": painted_metal("copper", None, (184, 100, 60), (220, 140, 96), (252, 210, 172), (80, 34, 16), None, 0.0012, clean=True),
    "cylinder": painted_metal("cylinder", (54, 16, 24), (80, 26, 34), (104, 38, 46), (178, 92, 100), (14, 4, 6), (60, 22, 26), 0.003, 30),
    "neck": painted_metal("neck", (34, 10, 16), (50, 16, 22), (66, 24, 30), (128, 70, 74), (10, 3, 5), (44, 14, 18), 0.002, 40),
    "bore": painted_metal("bore", (10, 3, 4), (16, 5, 7), (24, 8, 10), (70, 36, 38), (4, 1, 2), (16, 5, 7), 0.001, 60),
}

# ---------------------------------------------------------------- geometry helpers
def obj(name, bm, mats):
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-6)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    o = bpy.data.objects.new(name, me); sc.collection.objects.link(o)
    for m in mats: o.data.materials.append(M[m])
    return o

def apply(o, mod):
    bpy.context.view_layer.objects.active = o
    bpy.ops.object.modifier_apply(modifier=mod.name)

def bevel(o, width, segs=2, angle=40):
    b = o.modifiers.new("bevel", "BEVEL"); b.width = width; b.segments = segs
    b.limit_method = "ANGLE"; b.angle_limit = math.radians(angle); b.harden_normals = False
    apply(o, b); return o

def smooth(e0, e1, x):
    x = min(max((x - e0) / (e1 - e0), 0.0), 1.0)
    return x * x * (3 - 2 * x)

# ---------------------------------------------------------------- the blade
BL = 0.80                 # blade length
CZ = -0.022               # the hilt's axis (z): raised to the sprite (proportion check)
WRAPS, PITCH = 1.0, 0.024 # the cloth strip: metres per turn

# The blade's outline, measured off CJ's reference (leiheng_ref.png, rotated so the chambers' tops run level; ping
# A7: "check the sprite again"). s runs 0 (hilt) .. 1 (point); z in metres, 0 = the back at the hilt, edge below.
# The back runs straight, rises a little past the chambers, then sweeps down in a guan dao curve to the point; the
# sharp edge runs straight but slowly drops away from the back (the blade widens towards the tip), bellies out, and
# curves up to meet it.
# Re-measured column by column off the sprite (pings B2, B5): the back dips a little, then rises to a sharp corner
# above the last chamber (s 0.85) and runs nearly straight down to the point; the gold edge band runs full width
# right out to the point.
CORNER = 0.85
BACK_K = [(0.0, 0.0), (0.2, -0.006), (0.32, -0.010), (0.47, -0.009), (0.59, -0.003), (0.70, 0.0076), (0.76, 0.017),
          (CORNER, 0.038)]
TIP_K = [(CORNER, 0.038), (0.90, -0.004), (0.948, -0.0335), (1.0, -0.064)]       # straight-ish, no rounding at the corner
EDGE_K = [(0.0, -0.096), (0.2, -0.110), (0.32, -0.120), (0.47, -0.133), (0.59, -0.143), (0.70, -0.1486), (0.76, -0.1463),
          (0.81, -0.1418), (0.85, -0.1319), (0.90, -0.1175), (0.95, -0.0985), (0.99, -0.0743), (1.0, -0.064)]

def interp(K, s):
    """Catmull-Rom through the knots (s, z)."""
    s = min(max(s, K[0][0]), K[-1][0])
    for i in range(len(K) - 1):
        if K[i][0] <= s <= K[i + 1][0]: break
    p0 = K[max(i - 1, 0)][1]; p1 = K[i][1]; p2 = K[i + 1][1]; p3 = K[min(i + 2, len(K) - 1)][1]
    t = (s - K[i][0]) / (K[i + 1][0] - K[i][0])
    return 0.5 * (2 * p1 + (-p0 + p2) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t * t + (-p0 + 3 * p1 - 3 * p2 + p3) * t ** 3)

def lerp(K, s):
    for i in range(len(K) - 1):
        if K[i][0] <= s <= K[i + 1][0]:
            t = (s - K[i][0]) / (K[i + 1][0] - K[i][0]); return K[i][1] + (K[i + 1][1] - K[i][1]) * t
    return K[-1][1]

def back(s): return interp(BACK_K, s) if s <= CORNER else lerp(TIP_K, min(s, 1.0))
def edge(s): return interp(EDGE_K, s)
def back_slope(s, h=0.004): return (back(min(s + h, 1)) - back(max(s - h, 0))) / ((min(s + h, 1) - max(s - h, 0)) * BL)

def thick(s):
    """Spine thickness: thick enough to hold the chambers (the reference's top view), narrowing to the point."""
    return 0.024 * (1 - 0.85 * smooth(0.80, 1.0, s))

RAIL = 0.0028             # the two gold rails along the spine's top edges

def blade():
    bm = bmesh.new()
    N, R = 96, 5
    rows, tops, gold_row = [], [], []
    puv = {}
    SS = sorted(set([i / N for i in range(N + 1)] + [CORNER]))      # a row exactly on the corner
    for s in SS:
        y = s * BL
        zb, z_edge = back(s), edge(s)
        w = max(zb - z_edge, 0.0008)
        t = thick(s)
        band = min(EDGE, w - 0.0006)                           # full width out to the point
        z_band = z_edge + band
        gold_row.append(w < EDGE + 0.003)                     # at the point the band is the whole blade (ping B9)
        pts = []
        for r in range(R + 1):
            z = zb + (z_band - zb) * r / R
            pts.append((z, t / 2))                            # flat, parallel sides down to the gold band (pings B7)
        pts.append((z_edge + band * 0.55, t / 2 * 0.62))      # the gold band's ridge line
        pts.append((z_edge + band * 0.45, t / 2 * 0.50))      # its groove
        pts.append((z_edge, 0.0003))                          # the edge
        rows.append([(bm.verts.new((h, y, z)), bm.verts.new((-h, y, z))) for z, h in pts])
        for r, pair in enumerate(rows[-1]):
            for v_ in pair: puv[v_] = (s, 1.0 - min(r, R) / R)
        r_ = min(RAIL, t / 2 * 0.4)
        tops.append((bm.verts.new((t / 2 - r_, y, zb)), bm.verts.new((-t / 2 + r_, y, zb))))
        for v_ in tops[-1]: puv[v_] = (s, 1.0)
    K = len(rows[0])
    for i in range(len(SS) - 1):
        for k in range(K - 1):
            for side in (0, 1):
                a, b = rows[i][k][side], rows[i][k + 1][side]
                c, d = rows[i + 1][k + 1][side], rows[i + 1][k][side]
                f = bm.faces.new((a, b, c, d) if side == 0 else (d, c, b, a))
                f.material_index = (0 if not (gold_row[i] and gold_row[i + 1]) else 1) if k < R else 2      # plain gold band, no dark dashes (ping C8)
        # the spine's top: gold rail, red between, gold rail
        A0, A1, B0, B1 = rows[i][0][0], rows[i][0][1], rows[i + 1][0][0], rows[i + 1][0][1]
        a0, a1, b0, b1 = tops[i][0], tops[i][1], tops[i + 1][0], tops[i + 1][1]
        bm.faces.new((a0, A0, B0, b0)).material_index = 2
        bm.faces.new((a1, a0, b0, b1)).material_index = 2 if (gold_row[i] and gold_row[i + 1]) else 0
        bm.faces.new((A1, a1, b1, B1)).material_index = 2
    cap = [rows[0][k][0] for k in range(K)] + [rows[0][k][1] for k in reversed(range(K))]
    bm.faces.new(cap).material_index = 0
    keyed = {tuple(round(c, 6) for c in v.co): uv for v, uv in puv.items()}
    o = obj("blade", bm, ["blade", "goldedge", "gold"])
    # CJ's sprite print, mapped along the blade: a corner attribute, not a UV map, so the bake unwrap ignores it
    me = o.data; at = me.attributes.new("printuv", "FLOAT_VECTOR", "CORNER")   # 3D, so Blender does not take it for a UV map
    for lp in me.loops:
        u_ = keyed.get(tuple(round(c, 6) for c in me.vertices[lp.vertex_index].co), (0.0, 0.0)); at.data[lp.index].vector = (u_[0], u_[1], 0.0)
    return o

M["blade"] = blade_mat(); M["cord"] = cord_mat()
parts = [blade()]

def box(name, centre, size, m, bev=0.0018):
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    for v in bm.verts: v.co = Vector((v.co.x * size[0], v.co.y * size[1], v.co.z * size[2])) + Vector(centre)
    o = obj(name, bm, [m])
    return bevel(o, bev, 2) if bev else o

def lathe(name, y0, y1, radius, zc, m, sides=32, x0=0.0):
    bm = bmesh.new()
    a = [bm.verts.new((x0 + radius * math.cos(2 * math.pi * k / sides), y0, zc + radius * math.sin(2 * math.pi * k / sides))) for k in range(sides)]
    b = [bm.verts.new((v.co.x, y1, v.co.z)) for v in a]
    for k in range(sides): bm.faces.new((a[k], a[(k + 1) % sides], b[(k + 1) % sides], b[k]))
    bm.faces.new(list(reversed(a))); bm.faces.new(b)
    return obj(name, bm, [m])

def tube(name, pts, rad, m, S=10, flat=1.0):
    """A tube along the points; flat < 1 squashes it across x (a flat bar)."""
    bm = bmesh.new(); rings = []
    for i, p in enumerate(pts):
        p = Vector(p)
        d = (Vector(pts[min(i + 1, len(pts) - 1)]) - Vector(pts[max(i - 1, 0)])).normalized()
        u = Vector((1, 0, 0)); v = d.cross(u).normalized()
        rings.append([bm.verts.new(p + u * math.cos(2 * math.pi * k / S) * rad * flat + v * math.sin(2 * math.pi * k / S) * rad) for k in range(S)])
    for a, b in zip(rings, rings[1:]):
        for k in range(S): bm.faces.new((a[k], a[(k + 1) % S], b[(k + 1) % S], b[k]))
    bm.faces.new(list(reversed(rings[0]))); bm.faces.new(rings[-1])
    return obj(name, bm, [m])

def curve(pts, n=6):
    """Catmull-Rom through the points, n steps per span: smooth bends for the guard and trigger."""
    P = [Vector(p) for p in pts]; P = [P[0]] + P + [P[-1]]; out = []
    for i in range(1, len(P) - 2):
        p0, p1, p2, p3 = P[i - 1], P[i], P[i + 1], P[i + 2]
        for k in range(n):
            t = k / n
            out.append(tuple(0.5 * ((2 * p1) + (-p0 + p2) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t * t + (-p0 + 3 * p1 - 3 * p2 + p3) * t ** 3)))
    out.append(tuple(P[-2])); return out

def zlathe(name, z0, z1, radius, xc, yc, m, sides=32):
    """A cylinder standing along z (across the blade, spine to edge)."""
    bm = bmesh.new()
    a = [bm.verts.new((xc + radius * math.cos(2 * math.pi * k / sides), yc + radius * math.sin(2 * math.pi * k / sides), z0)) for k in range(sides)]
    b = [bm.verts.new((v.co.x, v.co.y, z1)) for v in a]
    for k in range(sides): bm.faces.new((a[k], a[(k + 1) % sides], b[(k + 1) % sides], b[k]))
    bm.faces.new(list(reversed(a))); bm.faces.new(b)
    return obj(name, bm, [m])

def revolve(name, prof, m_out, m_in, r_in, sides=32):
    """A solid of revolution about z from a (r, z) profile; faces inside the bore (r <= r_in) get m_in."""
    bm = bmesh.new(); rings = []
    for r, z in prof:
        if r == 0: rings.append([bm.verts.new((0, 0, z))] * sides)
        else: rings.append([bm.verts.new((r * math.cos(2 * math.pi * k / sides), r * math.sin(2 * math.pi * k / sides), z)) for k in range(sides)])
    for a, b in zip(rings, rings[1:]):
        for k in range(sides):
            q = [a[k], a[(k + 1) % sides], b[(k + 1) % sides], b[k]]
            u = []
            for v in q:
                if v not in u: u.append(v)
            if len(u) >= 3: bm.faces.new(u)
    o = obj(name, bm, [m_out, m_in])
    for p in o.data.polygons:
        if all(math.hypot(o.data.vertices[i].co.x, o.data.vertices[i].co.y) <= r_in + 1e-5 for i in p.vertices) and p.center.z < prof[-2][1] - 1e-4:
            p.material_index = 1
    return o

# Six bullet chambers (CJ: the spine pieces are bullet chambers; "the chambers go down the flat and end where the edge
# is"): round gold tubes standing upright through the spine, leaning a little towards the tip, from just above the
# spine (an open round bore on top, a ring seen from above) all the way down the flat to the gold edge band.
R_CH, R_BORE = 0.0169, 0.0106      # round, 1.25x the original both ways, wider than the blade (ping D1)
LEAN = 0.0
CH_Y = 1.0                                   # round (CJ: "oval chambers?")
chamber_holes = []
def prism_x(name, yz, x0, x1, m="bore"):
    """A cutter: a polygon in (y, z), pushed out along x from x0 to x1."""
    bm = bmesh.new()
    a = [bm.verts.new((x0, y_, z_)) for y_, z_ in yz]; b = [bm.verts.new((x1, y_, z_)) for y_, z_ in yz]
    bm.faces.new(a); bm.faces.new(list(reversed(b)))
    n = len(yz)
    for i in range(n): bm.faces.new((a[i], a[(i + 1) % n], b[(i + 1) % n], b[i]))
    return obj(name, bm, [m])
def chamber_cuts(y, zb, z_top, z_bot):
    """The cut-outs low on each chamber, both sides (CJ's crop): an uneven window in the lower middle, a groove right
    round the tube below it, and a pair of short slits side by side at the very bottom. All show the dark bore."""
    H = z_top - z_bot; Z = lambda u: zb + z_top - u * H           # u: 0 at the top, 1 at the bottom
    r = R_CH; cuts = []
    # the window: a "B", two rounded lobes stacked, a straight back on one side (leiheng_ref_chamberbottom.png)
    win = [(-0.45, 0.70), (-0.45, 0.42)]
    for c0, h in ((0.49, 0.07), (0.63, 0.07)):                     # each lobe: a half-round bulging out
        win += [(-0.45 + 0.35 + 0.45 * math.sin(t), c0 + h * -math.cos(t)) for t in [i * math.pi / 8 for i in range(9)]][:: 1]
    win = [win[0], win[1]] + win[2:]
    win = [(x, u) for x, u in win]
    for sx in (1, -1):
        x0, x1 = sx * (R_BORE - 0.001), sx * (r + 0.01)
        cuts.append(prism_x("cut_win", [(y + a * r, Z(u)) for a, u in win], x0, x1))
        for dy in (-0.33, 0.33):
            cuts.append(prism_x("cut_slit", [(y + (dy - 0.11) * r, Z(0.82)), (y + (dy + 0.11) * r, Z(0.82)),
                                             (y + (dy + 0.11) * r, Z(0.97)), (y + (dy - 0.11) * r, Z(0.97))], x0, x1))
    g = zlathe("cut_groove", Z(0.775), Z(0.755), r + 0.01, 0, y, "bore", 32)          # the groove: a ring cut into the wall
    inner = zlathe("cut_groove_in", Z(0.79), Z(0.74), r - 0.0013, 0, y, "bore", 32)
    m_ = g.modifiers.new("in", "BOOLEAN"); m_.operation = "DIFFERENCE"; m_.object = inner; m_.solver = "EXACT"; apply(g, m_)
    bpy.data.objects.remove(inner)
    cuts.append(g)
    return cuts
chamber_cut_list = []
for k, sv in enumerate((0.100, 0.235, 0.372, 0.507, 0.655, 0.803)):      # where the reference has them
    y = sv * BL
    Z_TOP = 0.015                                                       # above the back (sprite)
    Z_BOT = edge(sv) - back(sv) + EDGE + 0.002                          # down to the gold band
    # a plain straight tube (ping A9): the same round section all the way down as the ring seen at the top,
    # its bore going down inside it
    prof = [(0, Z_BOT), (R_CH - 0.0008, Z_BOT), (R_CH, Z_BOT + 0.0008), (R_CH, Z_TOP - 0.0008), (R_CH - 0.0008, Z_TOP),
            (R_BORE + 0.0006, Z_TOP), (R_BORE, Z_TOP - 0.0006), (R_BORE, Z_BOT + 0.003), (0, Z_BOT + 0.003)]   # hollow (ping C4)
    c = revolve("chamber%d" % k, prof, "gold", "bore", R_BORE)
    c.rotation_euler = (0, 0, 0)                                        # straight up, square to the blade (ping B7)
    c.location = (0, y, back(sv)); c.scale = (1, CH_Y, 1)
    bpy.context.view_layer.objects.active = c
    for o in bpy.data.objects: o.select_set(False)
    c.select_set(True); bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    print("CHAMBER %d mesh(unity) %.4f %.4f %.4f" % (k, 0.0, back(sv) + Z_TOP, y))      # where its open top is, for the mod
    cuts = chamber_cuts(y, back(sv), Z_TOP, Z_BOT)
    for ct in cuts:
        m_ = c.modifiers.new("cut", "BOOLEAN"); m_.operation = "DIFFERENCE"; m_.object = ct; m_.solver = "EXACT"; apply(c, m_)
    chamber_cut_list += [ct for ct in cuts if ct.name.startswith("cut_win") or ct.name.startswith("cut_slit")]
    for ct in cuts:
        if not (ct.name.startswith("cut_win") or ct.name.startswith("cut_slit")): bpy.data.objects.remove(ct)
    parts.append(c)
    zb = back(sv)
    fl = zlathe("chbase%d" % k, zb + Z_BOT + 0.003, zb + Z_BOT + 0.0052, R_BORE - 0.0001, 0, y, "brass", 24)
    ho = zlathe("hole", zb + Z_BOT + 0.0025, zb + Z_TOP + 0.01, R_BORE + 0.0002, 0, y, "bore", 24)
    for o_ in (fl, ho):
        for v in o_.data.vertices: v.co.y = y + (v.co.y - y) * CH_Y
    parts.append(bevel(fl, 0.0006, 2))                                   # brass floor
    chamber_holes.append(ho)
# cut the blade away inside the hollow chambers
_bl = parts[0]
for h in chamber_holes:
    m_ = _bl.modifiers.new("hole", "BOOLEAN"); m_.operation = "DIFFERENCE"; m_.object = h; m_.solver = "EXACT"
    apply(_bl, m_); bpy.data.objects.remove(h)
for h in chamber_cut_list:                       # the windows and slits go through into the bore, past the blade too
    m_ = _bl.modifiers.new("cut", "BOOLEAN"); m_.operation = "DIFFERENCE"; m_.object = h; m_.solver = "EXACT"
    apply(_bl, m_); bpy.data.objects.remove(h)

# the hilt top at the blade's base: a round gold plate
parts.append(bevel(lathe("collar", -0.016, 0.0, 0.082, CZ - 0.020, "gold", sides=64), 0.0025, 2))   # one round plate over cylinder and frame (C1)      # round (ping A4)

# ---------------------------------------------------------------- the revolver cylinder
CY0, CY1, CR = -0.146, -0.0158, 0.060      # its rear and front faces, radius (widened to the round plate: ping A4)
CH_R, CH_AT = 0.0115, 0.036               # chamber bore radius, distance from the axis
def cylinder():
    body = lathe("cylinder", CY0, CY1, CR, CZ, "cylinder", sides=64)
    bevel(body, 0.004, 3)
    cutters = bpy.data.collections.new("cutters"); sc.collection.children.link(cutters)
    def cutter(o):
        sc.collection.objects.unlink(o); cutters.objects.link(o)
    for k in range(6):
        a = 2 * math.pi * k / 6 + math.pi / 2
        cx, cz = CH_AT * math.cos(a), CZ + CH_AT * math.sin(a)
        for y0, y1 in ((CY0 - 0.01, CY0 + 0.030), (CY1 - 0.022, CY1 + 0.01)):          # bored from both faces
            cutter(lathe("bore", y0, y1, CH_R, cz, "bore", sides=24, x0=cx))
        # a flute between two chambers: a rounded groove along the outside
        fa = a + math.pi / 6
        fx, fz = (CR + 0.0062) * math.cos(fa), CZ + (CR + 0.0062) * math.sin(fa)
        bm = bmesh.new()
        bmesh.ops.create_uvsphere(bm, u_segments=20, v_segments=12, radius=1.0)
        for v in bm.verts: v.co = Vector((fx + v.co.x * 0.0105, -0.084 + v.co.y * 0.050, fz + v.co.z * 0.0105))
        fl = obj("flute", bm, ["cylinder"]); cutter(fl)
    b = body.modifiers.new("cut", "BOOLEAN"); b.operation = "DIFFERENCE"; b.operand_type = "COLLECTION"
    b.collection = cutters; b.solver = "EXACT"
    apply(body, b)
    body.data.materials.append(M["bore"])
    # faces inside the bores: dark
    vs = body.data.vertices
    for p in body.data.polygons:
        for k in range(6):
            a = 2 * math.pi * k / 6 + math.pi / 2
            ax, az = CH_AT * math.cos(a), CZ + CH_AT * math.sin(a)
            if all(math.hypot(vs[i].co.x - ax, vs[i].co.z - az) < CH_R + 0.0004 for i in p.vertices) and abs(p.normal.y) < 0.9:
                p.material_index = 1
    for o in list(cutters.objects): bpy.data.objects.remove(o)
    bpy.data.collections.remove(cutters)
    out = [body]
    # what shows in the chambers: cartridge bases (brass, a primer in the middle) at the back, bullet tips at the front
    for k in range(6):
        a = 2 * math.pi * k / 6 + math.pi / 2
        cx, cz = CH_AT * math.cos(a), CZ + CH_AT * math.sin(a)
        out.append(bevel(lathe("case%d" % k, CY0 + 0.004, CY0 + 0.028, CH_R - 0.0006, cz, "brass", sides=24, x0=cx), 0.0008, 2))
        out.append(lathe("primer%d" % k, CY0 + 0.0032, CY0 + 0.005, 0.0032, cz, "copper", sides=16, x0=cx))
        bm = bmesh.new()
        bmesh.ops.create_uvsphere(bm, u_segments=16, v_segments=10, radius=1.0)
        for v in bm.verts:
            yy = max(v.co.y, -0.2)
            v.co = Vector((cx + v.co.x * (CH_R - 0.001), CY1 - 0.016 + yy * 0.009, cz + v.co.z * (CH_R - 0.001)))
        out.append(obj("bullet%d" % k, bm, ["copper"]))
    # the axle pin through the middle
    out.append(bevel(lathe("axle", CY0 - 0.004, CY1 + 0.003, 0.0075, CZ, "gold", sides=24), 0.0012, 2))
    return out

parts += cylinder()

def mini_cylinder(y0=-0.214, y1=-0.156,      # right against the main cylinder: no gap (ping A1)
                   r=0.030, ch_at=0.0195, ch_r=0.0045):
    """CJ: "The sprite has a mini-revolver chamber where it meets the handle": a second, smaller cylinder on the
    handle's axis, the same dark maroon metal, fluted along its length, with six small chambers bored into both faces."""
    body = lathe("minicyl", y0, y1, r, CZ, "cylinder", sides=48)
    bevel(body, 0.0025, 3)
    cutters = bpy.data.collections.new("minicutters"); sc.collection.children.link(cutters)
    def cutter(o):
        sc.collection.objects.unlink(o); cutters.objects.link(o)
    for k in range(6):
        a = 2 * math.pi * k / 6 + math.pi / 2
        cx, cz = ch_at * math.cos(a), CZ + ch_at * math.sin(a)
        for a0, a1 in ((y0 - 0.01, y0 + 0.010), (y1 - 0.010, y1 + 0.01)):
            cutter(lathe("bore", a0, a1, ch_r, cz, "bore", sides=16, x0=cx))
        fa = a + math.pi / 6
        fx, fz = (r + 0.0038) * math.cos(fa), CZ + (r + 0.0038) * math.sin(fa)
        bm = bmesh.new()
        bmesh.ops.create_uvsphere(bm, u_segments=16, v_segments=10, radius=1.0)
        for v in bm.verts: v.co = Vector((fx + v.co.x * 0.0065, (y0 + y1) / 2 + v.co.y * (y1 - y0) * 0.40, fz + v.co.z * 0.0065))
        cutter(obj("flute", bm, ["cylinder"]))
    b = body.modifiers.new("cut", "BOOLEAN"); b.operation = "DIFFERENCE"; b.operand_type = "COLLECTION"
    b.collection = cutters; b.solver = "EXACT"
    apply(body, b)
    body.data.materials.append(M["bore"])
    vs = body.data.vertices
    for p in body.data.polygons:
        for k in range(6):
            a = 2 * math.pi * k / 6 + math.pi / 2
            ax, az = ch_at * math.cos(a), CZ + ch_at * math.sin(a)
            if all(math.hypot(vs[i].co.x - ax, vs[i].co.z - az) < ch_r + 0.0003 for i in p.vertices) and abs(p.normal.y) < 0.9:
                p.material_index = 1
    for o in list(cutters.objects): bpy.data.objects.remove(o)
    bpy.data.collections.remove(cutters)
    return [body]

parts += mini_cylinder()

# the frame under the cylinder, the trigger guard (the gold loop that runs back to the grip) and the trigger
FB = CZ - CR - 0.005                       # the frame's middle (z)
# (no gold frame plate under the cylinder: ping A3)
# (no gold block behind the cylinder: ping A6)
# The revolver frame (CJ's crop, leiheng_ref_frame.png): dark metal enclosing the main cylinder, like a real revolver's:
# a top strap over it, a recoil shield behind it, the round gold plate in front, and a deeper lower frame under it,
# so the cylinder shows through the side windows. The lower frame's side has three ridges at the back, the trigger
# (CJ: "the latch there is the trigger": a gold key shape, round head and a short stem) and a gold screw in front.
# The gold trigger guard strip runs from under the handle into the lower frame's back corner, held by a round pin.
CB = CZ - CR                               # the main cylinder's underside
FBOT = CB - 0.042                          # the lower frame's bottom
FW = 0.056                                 # the frame's width (x)
FY0, FY1 = CY0 - 0.002, -0.016              # (no gap behind: ping C3)                  # the lower frame: back to the round plate
FSLANT = 0.030                             # ping C9: the lower frame's back slants forward going down, as in the sprite
def frame_low():
    bm = bmesh.new()
    yz = [(FY0, CB + 0.006), (FY0 + FSLANT, FBOT), (FY1, FBOT), (FY1, CB + 0.006)]
    a = [bm.verts.new((FW / 2, y_, z_)) for y_, z_ in yz]; b = [bm.verts.new((-FW / 2, y_, z_)) for y_, z_ in yz]
    bm.faces.new(a); bm.faces.new(list(reversed(b)))
    for i in range(4): bm.faces.new((a[i], b[i], b[(i + 1) % 4], a[(i + 1) % 4]))
    return bevel(obj("frame_low", bm, ["cylinder"]), 0.003, 2)
parts.append(frame_low())
parts.append(box("frame_top", (0, (CY0 - 0.010 + FY1) / 2, CZ + CR + 0.004), (0.030, FY1 - CY0 + 0.010, 0.010), "cylinder", 0.0025))
parts.append(box("frame_shield", (0, CY0 - 0.0055, (CB + CZ + CR + 0.009) / 2), (FW, 0.009, CZ + CR + 0.009 - CB), "cylinder", 0.0025))
def xdisc(name, y, z, r, x0, x1, m, sides=24):
    """A short cylinder standing out of the frame's side (along x)."""
    o = zlathe(name, x0, x1, r, 0, 0, m, sides=sides)
    for v in o.data.vertices: v.co = Vector((v.co.z, v.co.y + y, v.co.x + z))
    o.data.update()
    bm_ = bmesh.new(); bm_.from_mesh(o.data); bmesh.ops.recalc_face_normals(bm_, faces=bm_.faces); bm_.to_mesh(o.data); bm_.free()
    return o
for sx in (1, -1):
    xs = sx * FW / 2
    for k, z in enumerate((CB - 0.010, CB - 0.020, CB - 0.030)):            # the ridged panel at the back
        parts.append(box("ridge%d" % k, (xs + sx * 0.0012, -0.103, z), (0.003, 0.040, 0.0045), "cylinder", 0.001))
    parts.append(bevel(xdisc("trighead", -0.064, CB - 0.019, 0.0058, min(xs, xs + sx * 0.003), max(xs, xs + sx * 0.003), "gold"), 0.0008, 2))
    parts.append(box("trigstem", (xs + sx * 0.0012, -0.064, CB - 0.030), (0.0026, 0.0045, 0.016), "gold", 0.0007))
    parts.append(bevel(xdisc("screw", -0.042, CB - 0.033, 0.0036, min(xs, xs + sx * 0.0022), max(xs, xs + sx * 0.0022), "gold", 16), 0.0006, 2))
for sx in (1, -1):                         # ping B8: the L on each side of the frame, as in the sprite
    L = curve([(0, CY0 - 0.004, CZ + CR + 0.002), (0, CY0 - 0.004, CB + 0.018), (0, CY0 + 0.010, CB + 0.002),
               (0, CY0 + 0.040, CB - 0.002), (0, FY1 - 0.004, CB - 0.002)], 6)
    L = [(sx * (FW / 2 + 0.0006), y, z) for _, y, z in L]
    parts.append(tube("frameL", L, 0.0062, "cylinder", S=12, flat=0.32))
def strip(name, pts):
    parts.append(tube(name, pts, 0.0032, "gold", S=8, flat=1.9))
G_START = (0, -0.226, CZ - 0.019)          # under the handle
G_CORNER = (0, -0.200, FBOT + 0.004)
G_PIN = (0, FY0 + FSLANT, FBOT)                 # the lower frame's back corner
strip("guard_diag", [G_START, G_CORNER])
strip("guard_low", [G_CORNER, G_PIN])
parts.append(bevel(xdisc("guardpin", G_PIN[1], G_PIN[2], 0.0046, -0.0072, 0.0072, "gold", 20), 0.0008, 2))
# the trigger (ping C6): a small curved gold blade hanging from the back of the frame inside the guard, tip curling back
trig = curve([(0, -0.158, CZ - 0.026), (0, -0.162, CZ - 0.042), (0, -0.170, CZ - 0.055), (0, -0.182, CZ - 0.062)], 5)
parts.append(tube("trigger", trig, 0.0036, "gold", S=10, flat=0.7))

# ---------------------------------------------------------------- the cloth-wrapped handle, the pommel loop

def cord_h(ang, y):
    """Where on the cloth strip a point is (0 at the edge of the turn lying over it .. 1 at its own edge): matches cord_mat."""
    v = ang / (2 * math.pi) + y / PITCH
    return v - math.floor(v)

def grip(y0, y1, rad, zc):
    bm = bmesh.new()
    S, N = 32, 110
    rings = []
    for i in range(N + 1):
        y = y0 + (y1 - y0) * i / N
        ring = []
        for k in range(S):
            th = 2 * math.pi * k / S - math.pi
            r = rad * (1 + 0.09 * cord_h(th, y) ** 0.6)
            ring.append(bm.verts.new((r * math.cos(th), y, zc + r * math.sin(th))))
        rings.append(ring)
    for i in range(N):
        for k in range(S):
            bm.faces.new((rings[i][k], rings[i][(k + 1) % S], rings[i + 1][(k + 1) % S], rings[i + 1][k]))
    bm.faces.new(list(reversed(rings[0]))); bm.faces.new(rings[-1])
    return obj("grip", bm, ["cord"])

parts.append(grip(-0.516, -0.212, 0.026, CZ))      # sprite: handle 0.30 m long, 5 cm thick (proportion check)
parts.append(bevel(lathe("gripring", -0.523, -0.511, 0.031, CZ, "gold", sides=32), 0.0015, 2))

def loop(yc, zc, ly, lz, bar, depth):
    """The pommel: a gold rectangular loop, its opening across the flat of the blade (one bevelled frame)."""
    bm = bmesh.new()
    def q(y, z, h): return bm.verts.new((h, y, z))
    o = [(yc - ly / 2, zc - lz / 2), (yc + ly / 2, zc - lz / 2), (yc + ly / 2, zc + lz / 2), (yc - ly / 2, zc + lz / 2)]
    i = [(yc - ly / 2 + bar, zc - lz / 2 + bar), (yc + ly / 2 - bar, zc - lz / 2 + bar), (yc + ly / 2 - bar, zc + lz / 2 - bar), (yc - ly / 2 + bar, zc + lz / 2 - bar)]
    of = [q(y, z, depth / 2) for y, z in o]; ob = [q(y, z, -depth / 2) for y, z in o]
    inf = [q(y, z, depth / 2) for y, z in i]; inb = [q(y, z, -depth / 2) for y, z in i]
    for k in range(4):
        n = (k + 1) % 4
        bm.faces.new((of[k], of[n], inf[n], inf[k])); bm.faces.new((ob[n], ob[k], inb[k], inb[n]))
        bm.faces.new((ob[k], ob[n], of[n], of[k])); bm.faces.new((inf[k], inf[n], inb[n], inb[k]))
    lo = obj("pommel", bm, ["gold"])
    return bevel(lo, 0.0022, 2)
parts.append(loop(-0.562, CZ, 0.084, 0.076, 0.012, 0.016))

# ---------------------------------------------------------------- one mesh, smooth shading, UVs, bake
for o in bpy.data.objects: o.select_set(False)
for o in parts: o.select_set(True)
root = parts[0]
bpy.context.view_layer.objects.active = root
bpy.ops.object.join()
root.name = "LeiHengSword"; root.data.name = "LeiHengSword"
bpy.ops.object.shade_smooth_by_angle(angle=math.radians(34))
tris = sum(len(p.vertices) - 2 for p in root.data.polygons)
print("SWORD triangles %d, length %.2f m" % (tris, BL + 0.605))

# the print coordinates get in the way of the unwrap: set them aside and put them back afterwards
_pv = [tuple(d.vector) for d in root.data.attributes["printuv"].data]
root.data.attributes.remove(root.data.attributes["printuv"])
bpy.ops.object.mode_set(mode="EDIT"); bpy.ops.mesh.select_all(action="SELECT")
bpy.ops.uv.smart_project(angle_limit=math.radians(60), island_margin=0.003, scale_to_bounds=False, correct_aspect=False)   # the wide print image would squash it
bpy.ops.object.mode_set(mode="OBJECT")
_at = root.data.attributes.new("printuv", "FLOAT_VECTOR", "CORNER")
for d, v in zip(_at.data, _pv): d.vector = v

img = bpy.data.images.new("leiheng_tex", TEX, TEX, alpha=False)
for slot in root.material_slots:
    nt = slot.material.node_tree
    t = nt.nodes.new("ShaderNodeTexImage"); t.image = img; nt.nodes.active = t
sc.render.engine = "CYCLES"; sc.cycles.samples = 16; sc.cycles.device = "CPU"
sc.render.bake.margin = 12; sc.render.bake.use_pass_direct = False; sc.render.bake.use_pass_indirect = False
bpy.ops.object.bake(type="DIFFUSE", pass_filter={"COLOR"}, margin=12, use_clear=True)
img.filepath_raw = os.path.join(OUT, "leiheng_tex.png"); img.file_format = "PNG"; img.save()
img.pack()

# a second bake for the final material: green = roughness, blue = metallic (glTF's metallic-roughness layout).
# Gold, brass and copper are polished metal; the blade and the cloth are matte.
mask = bpy.data.images.new("leiheng_mr", TEX // 2, TEX // 2, alpha=False)
mask.colorspace_settings.name = "Non-Color"
MR = {"gold": (0.25, 1.0), "goldedge": (0.25, 1.0), "brass": (0.22, 1.0), "copper": (0.25, 1.0),  # polished metal (CJ: "a more metallic sheen")
      "blade": (0.9, 0.0), "cloth": (0.95, 0.0), "cylinder": (0.55, 0.2), "bore": (0.9, 0.0)}
for slot in root.material_slots:
    m = slot.material; nt = m.node_tree; b_ = nt.nodes.get("Principled BSDF")
    for l in list(b_.inputs["Base Color"].links): nt.links.remove(l)
    r, mt_ = MR.get(m.name.split(".")[0], (0.6, 0.0))
    b_.inputs["Base Color"].default_value = (0.0, r, mt_, 1)
    for n in nt.nodes:
        if n.type == "TEX_IMAGE": n.image = mask; nt.nodes.active = n
sc.cycles.samples = 1
bpy.ops.object.bake(type="DIFFUSE", pass_filter={"COLOR"}, margin=12, use_clear=True)
mask.filepath_raw = os.path.join(OUT, "leiheng_mr.png"); mask.file_format = "PNG"; mask.save()
mask.pack()

root.data.attributes.remove(root.data.attributes["printuv"])     # baked in
# the baked texture replaces the procedural materials
final = bpy.data.materials.new("leiheng"); final.use_nodes = True
b = final.node_tree.nodes.get("Principled BSDF")
t = final.node_tree.nodes.new("ShaderNodeTexImage"); t.image = img
final.node_tree.links.new(t.outputs["Color"], b.inputs["Base Color"])
mt = final.node_tree.nodes.new("ShaderNodeTexImage"); mt.image = mask
sp = final.node_tree.nodes.new("ShaderNodeSeparateColor")
final.node_tree.links.new(mt.outputs["Color"], sp.inputs["Color"])
final.node_tree.links.new(sp.outputs["Green"], b.inputs["Roughness"])
final.node_tree.links.new(sp.outputs["Blue"], b.inputs["Metallic"])
root.data.materials.clear(); root.data.materials.append(final)
for p in root.data.polygons: p.material_index = 0

# ---------------------------------------------------------------- previews
sc.render.engine = "BLENDER_EEVEE" if "BLENDER_EEVEE" in [e.identifier for e in bpy.types.RenderSettings.bl_rna.properties["engine"].enum_items] else "BLENDER_EEVEE_NEXT"
sc.render.resolution_x, sc.render.resolution_y = 1200, 800
sc.view_settings.view_transform = "Standard"
w = bpy.data.worlds.new("w"); sc.world = w; w.use_nodes = True
w.node_tree.nodes["Background"].inputs[0].default_value = (0.22, 0.22, 0.24, 1)
w.node_tree.nodes["Background"].inputs[1].default_value = 1.0

def light(loc, energy, size=2.0, at=(0, 0.15, -0.03)):
    l = bpy.data.objects.new("l", bpy.data.lights.new("l", "AREA")); sc.collection.objects.link(l)
    l.data.energy = energy; l.data.size = size; l.location = loc
    l.rotation_euler = (Vector(at) - Vector(loc)).to_track_quat("-Z", "Y").to_euler()
light((1.5, 0.2, 1.0), 60); light((-1.5, 0.4, 0.6), 30); light((0.2, -1.2, 1.2), 25)

cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam")); sc.collection.objects.link(cam); sc.camera = cam
def shot(name, loc, target, lens=50, ortho=None):
    cam.location = loc
    if ortho: cam.data.type = "ORTHO"; cam.data.ortho_scale = ortho
    else: cam.data.type = "PERSP"; cam.data.lens = lens
    cam.rotation_euler = (Vector(target) - Vector(loc)).to_track_quat("-Z", "Y").to_euler()
    sc.render.filepath = os.path.join(OUT, name); bpy.ops.render.render(write_still=True)

mid = (0, 0.15, -0.03)
shot("leiheng_front.png", (2.0, 0.15, -0.03), mid, ortho=1.6)
shot("leiheng_side.png", (0.0, 0.15, 2.0), mid, ortho=1.6)
shot("leiheng_iso.png", (1.3, -0.55, 0.75), mid, lens=38)
shot("leiheng_hilt.png", (0.42, -0.30, 0.10), (0, -0.16, -0.06), lens=50)
shot("leiheng_chambers.png", (0.16, -0.42, 0.02), (0, -0.146, CZ), lens=55)
for o in [o for o in bpy.data.objects if o.type in ("CAMERA", "LIGHT")]: bpy.data.objects.remove(o)
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, "leiheng.blend"))
print("done")
