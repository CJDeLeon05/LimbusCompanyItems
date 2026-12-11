"""Laevateinn (Limbus Company): Matthias's sealed sword, built as ONE model whose four forms are states of it.
Traced off CJ's side-view sheet of the four forms (ref/laevateinn_ref_sheet.png) by tools/laevateinn_trace.py, which
writes the parts' outlines (tex/laevateinn_parts.json) and the textures (tex/laevateinn_*.png). Run that first.

    blender -b --factory-startup -P blender_laevateinn.py -- [model dir]

The parts (one mesh each, named so the game can switch them):
    Hilt                     always
    Blade                    the bare red-hot blade, inside everything until form 4
    Chains                   form 1 only (gold links); come off at 1 -> 2
    Case_TopBlock, Case_TopPlate     the top half: dark in form 1, glowing in form 2; fly off at 2 -> 3
    Case_Collar, Case_EndCap, Case_Lower_1..4   the rest of the outer case; break off at 2 -> 3
    Core_FrontPlate, Core_GlowTop, Core_Lower, Core_EndCap   the trimmed casing and the glowing core of form 3,
                             inside the outer case until then; fly off at 3 -> 4
Every part is a loft of the sheet's outline, column by column, with a chamfered section (real thickness, bevelled
edges, raised and inset parts at different depths) and the sheet's own paint projected on its sides.

Writes laevateinn.blend. Export: "Laevateinn" -> laevateinn.glb (the viewer's: the sword assembled, and exploded below
it), "Laevateinn_Rig" -> laevateinn_rig.glb (the game's: the one model, every part), "Laevateinn_States" ->
laevateinn_states.glb (the four forms as states of the same parts).
Axes: the blade along +y, its top up (+z), its flat faces towards +-x, the grip's end at y < 0, metres.
"""
import bpy, bmesh, json, math, os, random, sys
from mathutils import Vector, Matrix

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
D = os.path.abspath(argv[0]) if argv else r"Z:\ModelPlayground\models\laevateinn"
TEX = os.path.join(D, "tex")
data = json.load(open(os.path.join(TEX, "laevateinn_parts.json")))
W, H, PARTS = data["W"], data["H"], data["parts"]
SW = {"A": [4, 4, 44, 44], "B": [52, 4, 92, 44]}      # plain patches in the textures (see laevateinn_trace.py)
def swatch_uv(key):
    u0, v0, u1, v1 = SW[key]; return ((u0 + u1) / 2 / W, 1 - (v0 + v1) / 2 / H)
random.seed(7)

for o in list(bpy.data.objects): bpy.data.objects.remove(o)
for m in list(bpy.data.meshes): bpy.data.meshes.remove(m)

S = 0.0015                 # metres per sheet pixel: the case is ~1.1 m long, the whole sword ~1.5 m
U0 = 300                   # the sheet column where the hilt meets the case: y = 0
def Y(u): return (u - U0) * S

# ---------------------------------------------------------------- materials
def img(name):
    return bpy.data.images.load(os.path.join(TEX, name), check_existing=True)
def painted(name, tex, metal, rough, emit=None, strength=0.0):
    m = bpy.data.materials.new(name); m.use_nodes = True; nt = m.node_tree
    b = nt.nodes["Principled BSDF"]
    t = nt.nodes.new("ShaderNodeTexImage"); t.image = img(tex); t.interpolation = "Linear"
    nt.links.new(t.outputs["Color"], b.inputs["Base Color"])
    b.inputs["Metallic"].default_value = metal; b.inputs["Roughness"].default_value = rough
    if emit:
        e = nt.nodes.new("ShaderNodeTexImage"); e.image = img(emit)
        nt.links.new(e.outputs["Color"], b.inputs["Emission Color"]); b.inputs["Emission Strength"].default_value = strength
    return m
def plain(name, rgb, metal, rough):
    m = bpy.data.materials.new(name); m.use_nodes = True
    b = m.node_tree.nodes["Principled BSDF"]
    b.inputs["Base Color"].default_value = (*rgb, 1); b.inputs["Metallic"].default_value = metal; b.inputs["Roughness"].default_value = rough
    return m
M_DARK = painted("Laevateinn Sealed", "laevateinn_dark.png", 0.55, 0.42)           # form 1: the orange cooled to metal
M_SHEET = painted("Laevateinn Metal", "laevateinn_sheet.png", 0.55, 0.42)          # the dark metal as drawn
M_HOT = painted("Laevateinn Hot", "laevateinn_sheet.png", 0.0, 0.45, "laevateinn_emit.png", 1.0)   # glowing
M_GOLD = plain("Chain Gold", (0.80, 0.58, 0.24), 1.0, 0.3)

# ---------------------------------------------------------------- one part: a loft of chamfered sections
def section(kind, th, t, b):
    """A ring of (x, v) points (v in sheet pixels) for a column whose ink runs from v=t (top) to v=b (bottom)."""
    h = (b - t) * S
    if kind == "blade":                                 # a diamond: sharp top and bottom edges
        mid = t + 0.5 * (b - t)
        return [(0.0, t), (th, mid), (0.0, b), (-th, mid)]
    c = min(0.006, 0.3 * th, 0.25 * h) if kind == "box" else 0.42 * th
    cv = c / S
    return [(-th + c, t), (th - c, t), (th, t + cv), (th, b - cv), (th - c, b), (-th + c, b), (-th, b - cv), (-th, t + cv)]

def build(name, spec):
    cols, vc, half = spec["cols"], spec["vc"], spec["half"]
    bm = bmesh.new(); uvl = bm.loops.layers.uv.new("UVMap")
    rings, ruv = [], []
    for u, t, b in cols:
        h = (b - t) * S
        if half == "hilt": kind, th = "hilt", max(0.008, 0.30 * h)
        elif half == "blade": kind, th = "blade", max(0.0025, min(0.010, 0.22 * h))
        else: kind, th = "box", half
        pts = section(kind, th, t, b)
        rings.append([bm.verts.new((x, Y(u), (vc - v) * S)) for x, v in pts])
        # the outline's very edge is anti-aliased paper: the top and bottom faces sample a few pixels inside it
        ins = 3 if kind == "hilt" else 6
        ruv.append([(u / W, 1 - (min(v + ins, (t + b) / 2) if v <= t + 0.01 else max(v - ins, (t + b) / 2) if v >= b - 0.01 else v) / H)
                    for x, v in pts])
    n = len(rings[0])
    def face(vs, uvs):
        f = bm.faces.new(vs)
        for l, uv in zip(f.loops, uvs): l[uvl].uv = uv
        return f
    # the top and bottom faces (and the ends) aren't in the side view: a plain patch, so the paint doesn't smear on them
    plainuv = swatch_uv("B" if spec["glow"] and half != "blade" else "A")
    flat = {0, 4} if n == 8 else set()
    for i in range(len(rings) - 1):
        a, b, ua, ub = rings[i], rings[i + 1], ruv[i], ruv[i + 1]
        for k in range(n):
            j = (k + 1) % n
            uvs = [plainuv] * 4 if k in flat else (ua[k], ub[k], ub[j], ua[j])
            face((a[k], b[k], b[j], a[j]), uvs)
    face(list(reversed(rings[0])), [plainuv] * n)
    face(rings[-1], [plainuv] * n)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    for p in me.polygons: p.use_smooth = True
    me.set_sharp_from_angle(angle=math.radians(35))
    return bpy.data.objects.new(name, me)

meshes = {name: build(name, spec) for name, spec in PARTS.items()}

# ---------------------------------------------------------------- the chains (form 1), link by link as drawn
# laevateinn_chains.py finds every link drawn on form 1 of the sheet (its centre, direction, length, width). Each is
# placed exactly there on the case's drawn side, laid flat on it (wide in the drawing) or standing on edge (thin).
# Where a link is drawn above the case's top edge or below its bottom, it is bent over that edge, onto the top or
# under the bottom, so the chain wraps round the case. The back isn't drawn: it is the front mirrored.
CH = json.load(open(os.path.join(D, "tex", "laevateinn_chain_links.json")))
VC1 = 195.5                                   # form 1's hilt line on the sheet (form 2's is 500)
def case_span(u):                            # the outer case's top and bottom at u, as heights (m)
    t, b = 1e9, -1e9
    for n in ["Case_TopBlock", "Case_TopPlate", "Case_Collar", "Case_EndCap"] + [f"Case_Lower_{i}" for i in range(1, 5)]:
        cols = PARTS[n]["cols"]
        if cols[0][0] <= u <= cols[-1][0]:
            c = min(cols, key=lambda c: abs(c[0] - u)); vc = PARTS[n]["vc"]
            t, b = min(t, c[1] - vc), max(b, c[2] - vc)
    return (None, None) if t > 1e8 else (-t * S, -b * S)
X_FACE = 0.056 + 0.010                        # just off the case's side
def rect_link(hl, hw, r, seg=8, rs=4):        # a long rounded-rectangle link: length 2*hl, width 2*hw, wire radius r
    bm = bmesh.new(); rings = []; cr = hw * 0.55
    st = [(hw - cr, hl - cr, 0), (-(hw - cr), hl - cr, 1), (-(hw - cr), -(hl - cr), 2), (hw - cr, -(hl - cr), 3)]
    pts = []
    for cx, cy, q in st:
        for j in range(seg // 4):
            t = (q + j / (seg // 4 - 1 if seg > 4 else 1)) * math.pi / 2 if seg > 4 else q * math.pi / 2
            pts.append((Vector((cx + cr * math.cos(t), cy + cr * math.sin(t), 0)), Vector((-math.sin(t), math.cos(t), 0))))
    for c, tg in pts:
        side = tg.cross(Vector((0, 0, 1))).normalized()
        rings.append([bm.verts.new(c + r * (math.cos(2 * math.pi * k / rs + math.pi / 4) * side + math.sin(2 * math.pi * k / rs + math.pi / 4) * Vector((0, 0, 1)))) for k in range(rs)])
    for i in range(len(rings)):
        A_, B_ = rings[i], rings[(i + 1) % len(rings)]
        for k in range(rs): bm.faces.new((A_[k], B_[k], B_[(k + 1) % rs], A_[(k + 1) % rs]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return bm
chain = bmesh.new()
for idx, l in enumerate(CH):
    y, z = Y(l["u"]), (VC1 - l["v"]) * S
    top, bot = case_span(l["u"])
    t = math.radians(l["ang"]); fwd = Vector((0, math.cos(t), -math.sin(t)))
    flat = l["wid"] >= 5.5                    # (the gold only shows between the ink lines: drawn links are ~12 px wide)
    x = X_FACE + 0.006 * (idx % 3)            # crossing links stack a little
    normal = Vector((1, 0, 0))
    if top is not None and z > top - 0.004:   # over the top edge: lean it over onto the top
        e = min(1.0, (z - top + 0.004) / 0.03); x *= 1 - 0.85 * e; z = min(z, top + 0.012); normal = Vector((1 - e, 0, e)).normalized()
    elif bot is not None and z < bot + 0.004: # under the bottom edge
        e = min(1.0, (bot + 0.004 - z) / 0.03); x *= 1 - 0.85 * e; z = max(z, bot - 0.012); normal = Vector((1 - e, 0, -e)).normalized()
    fwd = (fwd - normal * fwd.dot(normal)).normalized()
    tilt = math.radians(25 if idx % 2 else -25)                 # alternate links lean a little each way, as links do
    edge = fwd.cross(normal).normalized()
    up = (normal * math.cos(tilt) + edge * math.sin(tilt)) if flat else edge
    side = up.cross(fwd).normalized(); up = fwd.cross(side).normalized()
    hl = 0.030 if l["len"] >= 13 else 0.024; hw = 0.0125        # outer size as drawn, ~35 x 13 px (~3:1, wire included)
    for sgn in (1, -1):                       # the drawn side, and the back (mirrored)
        m = Matrix.Translation(Vector((sgn * x, y, z))) @ Matrix(((sgn * side.x, sgn * fwd.x, sgn * up.x), (side.y, fwd.y, up.y), (side.z, fwd.z, up.z))).to_4x4()
        bm = rect_link(hl - 0.0055, hw - 0.0055, 0.0055); bmesh.ops.transform(bm, matrix=m, verts=bm.verts)
        if sgn < 0: bmesh.ops.reverse_faces(bm, faces=bm.faces)
        tm = bpy.data.meshes.new("t"); bm.to_mesh(tm); bm.free(); chain.from_mesh(tm); bpy.data.meshes.remove(tm)
# where a strand is drawn reaching over the top (or under the bottom), it carries on across the top (bottom) to the
# back: a short run of links across, one crossing per place
for edge, picks in (("top", 1), ("bot", -1)):
    done = []
    for l in CH:
        y, z = Y(l["u"]), (VC1 - l["v"]) * S; top, bot = case_span(l["u"])
        if top is None: continue
        h = top if edge == "top" else bot
        # (a strand drawn reaching to within ~2 cm of the edge goes over it: the sheet draws the link on the edge as a
        #  black blot, e.g. the near-hilt strand over the top block)
        if (z - h) * picks < -0.02 or any(abs(y - d) < 0.05 for d in done): continue
        done.append(y)
        for j, x in enumerate((0.040, 0.0, -0.040)):
            fwd = Vector((1, 0, 0)); up = Vector((0, 0, picks)) if j % 2 == 0 else Vector((0, 1, 0))
            side = up.cross(fwd).normalized()
            m = Matrix.Translation(Vector((x, y + 0.006 * (j - 1), h + picks * 0.010))) @ Matrix((side, fwd, up)).transposed().to_4x4()
            bm = rect_link(0.030 - 0.0055, 0.0125 - 0.0055, 0.0055); bmesh.ops.transform(bm, matrix=m, verts=bm.verts)
            tm = bpy.data.meshes.new("t"); bm.to_mesh(tm); bm.free(); chain.from_mesh(tm); bpy.data.meshes.remove(tm)
    print("CROSS", edge, len(done))
me = bpy.data.meshes.new("Chains"); chain.to_mesh(me); chain.free()
for p in me.polygons: p.use_smooth = True
meshes["Chains"] = bpy.data.objects.new("Chains", me)

# ---------------------------------------------------------------- materials per state, the rig, the four states
STATE_MATS = {   # part -> material in states 1..4 (None: not shown in that state)
    "Hilt": [M_DARK] * 4,
    "Chains": [M_GOLD, None, None, None],
    "Case_TopBlock": [M_DARK, M_HOT, None, None], "Case_TopPlate": [M_DARK, M_HOT, None, None],
    "Case_Collar": [M_DARK, M_SHEET, None, None], "Case_EndCap": [M_DARK, M_SHEET, None, None],
    **{f"Case_Lower_{i}": [M_DARK, M_SHEET, None, None] for i in range(1, 5)},
    "Core_FrontPlate": [None, None, M_SHEET, None], "Core_GlowTop": [None, None, M_HOT, None],
    "Core_Lower": [None, None, M_SHEET, None], "Core_EndCap": [None, None, M_SHEET, None],
    "Blade": [None, None, None, M_HOT],
}
RIG_MAT = {"Core_FrontPlate": M_SHEET, "Core_GlowTop": M_HOT, "Core_Lower": M_SHEET, "Core_EndCap": M_SHEET, "Blade": M_HOT}

def link(o, parent=None):
    bpy.context.scene.collection.objects.link(o)
    if parent: o.parent = parent
    return o

# The one sword (the rig, for the game): every part in place, nested; outer parts as in form 1.
rig = link(bpy.data.objects.new("Laevateinn_Rig", None))
for name, o in meshes.items():
    o.data.materials.append(RIG_MAT.get(name, STATE_MATS[name][0])); link(o, rig)

def copy_into(parent, name, mat, prefix):
    c = bpy.data.objects.new(f"{prefix}.{name}", meshes[name].data.copy()); c.data.materials.clear(); c.data.materials.append(mat)
    return link(c, parent)

# The viewer's file: that same sword assembled, and below it the same parts pulled apart, layer by layer, along the
# same axis (each keeps its place along the blade): chains / top half / the rest of the outer case / the core
# casing / the blade on the hilt.
view = link(bpy.data.objects.new("Laevateinn", None))
asm = link(bpy.data.objects.new("Assembled", None), view)
for name in meshes: copy_into(asm, name, RIG_MAT.get(name, STATE_MATS[name][0]), "Assembled")
LAYERS = [["Chains"], ["Case_TopBlock", "Case_TopPlate"],
          ["Case_Collar", "Case_EndCap"] + [f"Case_Lower_{i}" for i in range(1, 5)],
          ["Core_FrontPlate", "Core_GlowTop", "Core_Lower", "Core_EndCap"], ["Blade", "Hilt"]]
exp = link(bpy.data.objects.new("Exploded", None), view); exp.location = (0, 0, -0.6)
for k, names in enumerate(LAYERS):
    e = link(bpy.data.objects.new(f"Layer{k + 1}", None), exp); e.location = (0, 0, -0.33 * k - (0.12 if k else 0.0))
    for name in names: copy_into(e, name, RIG_MAT.get(name, STATE_MATS[name][0]), f"Layer{k + 1}")

# The four forms, as states of the same parts (its own file)
states = link(bpy.data.objects.new("Laevateinn_States", None))
NAMES = ["Form1_Sealed", "Form2_FirstSeal", "Form3_SecondSeal", "Form4_Unboxed"]
for k, sname in enumerate(NAMES):
    e = link(bpy.data.objects.new(sname, None), states); e.location = (0, 0, -0.40 * k)
    for name in meshes:
        m = STATE_MATS[name][k]
        if m is not None: copy_into(e, name, m, sname)

bpy.ops.wm.save_as_mainfile(filepath=os.path.join(D, "laevateinn.blend"))
for name, o in meshes.items(): print("PART", name, "tris", sum(len(p.vertices) - 2 for p in o.data.polygons))
bb = [o.matrix_world @ Vector(c) for o in meshes.values() for c in o.bound_box]
print("SIZE", [round(max(p[i] for p in bb) - min(p[i] for p in bb), 3) for i in range(3)])
