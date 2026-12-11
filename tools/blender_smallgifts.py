"""Two small Limbus Company gift models for REPO, from their E.G.O gift sprites (each model's ref/ folder):
  vestige: a small clear glass jar (round body, rounded shoulders, a short neck and a lip rim) full of jagged crystal
           shards. Two roots: "VestigeJar" (the glass) and "VestigeShards" (the shards, in five materials S0..S4 so
           the mod can colour each tier's shards with its own five colours).
  chance:  Chance & Choice: a thick round dial with a brown rim, its face (tex/chance_face.png, chance_texture.py)
           split blue "150%" / yellow "-50%", and a dark bronze needle on a hub at the centre that spins.
           Two roots: "ChanceDial" and "ChanceNeedle" (pivot at the origin, pointing along +x).
    blender -b --factory-startup -P blender_smallgifts.py -- <vestige|chance> <model folder>
Both are exported with "keep" (the roots' origins line up)."""
import bpy, bmesh, math, os, sys, random
from mathutils import Vector, Matrix

argv = sys.argv[sys.argv.index("--") + 1:]
KIND, D = argv[0], os.path.abspath(argv[1])
for o in list(bpy.data.objects): bpy.data.objects.remove(o)


def mat(name, rgb, metal=0.0, rough=0.5, image=None):
    m = bpy.data.materials.new(name); m.use_nodes = True; nt = m.node_tree; p = nt.nodes["Principled BSDF"]
    p.inputs["Base Color"].default_value = (*rgb, 1); p.inputs["Metallic"].default_value = metal
    p.inputs["Roughness"].default_value = rough
    if image:
        t = nt.nodes.new("ShaderNodeTexImage"); t.image = bpy.data.images.load(image)
        nt.links.new(t.outputs["Color"], p.inputs["Base Color"])
    return m


def new_root(name):
    r = bpy.data.objects.new(name, None); bpy.context.scene.collection.objects.link(r); return r


def part(root, name, bm, mats, smooth=False, uvfun=None):
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    for m in mats: me.materials.append(m)
    if uvfun:
        uv = me.uv_layers.new(name="UV")
        for p in me.polygons:
            for li in p.loop_indices: uv.data[li].uv = uvfun(me.vertices[me.loops[li].vertex_index].co, p)
    for p in me.polygons: p.use_smooth = smooth
    o = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(o); o.parent = root
    return o


def lathe(bm, prof, K=32, cap_bottom=True):
    rings = [[bm.verts.new((r * math.cos(2 * math.pi * k / K), r * math.sin(2 * math.pi * k / K), z)) for k in range(K)] for r, z in prof]
    for A, B in zip(rings, rings[1:]):
        for k in range(K): bm.faces.new((A[k], A[(k + 1) % K], B[(k + 1) % K], B[k]))
    if cap_bottom: bm.faces.new(list(reversed(rings[0])))
    return rings


if KIND == "vestige":
    GLASS = mat("Glass", (0.85, 0.9, 0.95), 0.0, 0.05)
    jar = new_root("VestigeJar")
    # the jar's outline: a round bottom, straight body, rounded shoulders, a short neck, a lip
    prof = [(0.0, 0.0)]
    for i in range(1, 6):
        a = math.pi / 2 * i / 5; prof.append((0.006 + 0.024 * math.sin(a), 0.006 * (1 - math.cos(a))))
    prof += [(0.030, 0.012), (0.030, 0.060)]
    for i in range(1, 7):
        a = math.pi / 2 * i / 6; prof.append((0.019 + 0.011 * math.cos(a), 0.060 + 0.014 * math.sin(a)))
    prof += [(0.019, 0.082), (0.0225, 0.083), (0.0235, 0.087), (0.0225, 0.091), (0.0175, 0.091), (0.0175, 0.086)]
    bm = bmesh.new(); lathe(bm, prof[1:], cap_bottom=True)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    part(jar, "Jar", bm, [GLASS], smooth=True)
    # the fill: the jar packed to the brim, one solid just inside the glass up into the neck, painted with a mosaic of
    # big angular shards (tex/vestige_cells.png, vestige_cells.py: an index map the mod colours per tier)
    sh = new_root("VestigeShards")
    FILL = mat("Fill", (1, 1, 1), 0.0, 0.35, os.path.join(D, "tex", "vestige_cells.png"))
    fp = [(0.0055, 0.0018)]
    for i in range(1, 6):
        a = math.pi / 2 * i / 5; fp.append((0.0055 + 0.0225 * math.sin(a), 0.0018 + 0.0052 * (1 - math.cos(a))))
    fp += [(0.028, 0.012), (0.028, 0.060)]
    for i in range(1, 7):
        a = math.pi / 2 * i / 6; fp.append((0.0175 + 0.0105 * math.cos(a), 0.060 + 0.0135 * math.sin(a)))
    fp += [(0.0165, 0.086)]
    K = 48
    bm = bmesh.new()
    rings = [[bm.verts.new((r * math.cos(2 * math.pi * k / K), r * math.sin(2 * math.pi * k / K), z)) for k in range(K + 1)] for r, z in fp]
    for A, B in zip(rings, rings[1:]):
        for k in range(K): bm.faces.new((A[k], A[k + 1], B[k + 1], B[k]))
    bot = bm.verts.new((0, 0, 0.0018)); top = bm.verts.new((0, 0, 0.086))
    for k in range(K): bm.faces.new((rings[0][k + 1], rings[0][k], bot)); bm.faces.new((rings[-1][k], rings[-1][k + 1], top))
    bmesh.ops.remove_doubles(bm, verts=[v for r in (rings[0], rings[-1]) for v in r], dist=0.0)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    def fuv(co, p):
        c = p.center
        if abs(p.normal.z) > 0.7:                       # the top and bottom: a patch of the mosaic
            return (0.5 + co.x * 8, 0.5 + co.y * 8)
        u = (math.atan2(c.y, c.x) / (2 * math.pi)) % 1.0
        a_ = math.atan2(co.y, co.x) / (2 * math.pi) % 1.0
        if a_ - u > 0.5: a_ -= 1.0
        if u - a_ > 0.5: a_ += 1.0
        return (a_, co.z / 0.086)
    part(sh, "Fill", bm, [FILL], smooth=True, uvfun=fuv)
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(D, "vestige.blend"))
else:
    FACE = mat("Face", (1, 1, 1), 0.0, 0.4, os.path.join(D, "tex", "chance_face.png"))
    RIM = mat("Rim", (0.23, 0.12, 0.05), 0.1, 0.55)
    RIMDARK = mat("RimDark", (0.08, 0.045, 0.02), 0.1, 0.6)
    BRONZE = mat("Needle", (0.16, 0.09, 0.04), 0.6, 0.4)
    R, T = 0.065, 0.018
    dial = new_root("ChanceDial")
    bm = bmesh.new(); K = 64
    face = [bm.verts.new((R * 0.93 * math.cos(2 * math.pi * k / K), R * 0.93 * math.sin(2 * math.pi * k / K), T)) for k in range(K)]
    f = bm.faces.new(face)
    part(dial, "Face", bm, [FACE], uvfun=lambda co, p: (0.5 + co.x / (2 * R * 0.93) * 0.985, 0.5 + co.y / (2 * R * 0.93) * 0.985))
    # the rim: a raised brown ring round the face, the body below it, the dark underside
    bm = bmesh.new()
    prof = [(R * 0.80, 0.0), (R * 0.97, 0.002), (R, 0.006), (R, T - 0.002), (R * 0.985, T + 0.003), (R * 0.95, T + 0.003), (R * 0.93, T)]
    lathe(bm, prof, K=K, cap_bottom=True)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    part(dial, "Rim", bm, [RIM], smooth=True)
    # the needle: a diamond arrowhead at +x, a shaft, a wavy curling tail at -x, a round hub
    nd = new_root("ChanceNeedle")
    half = []
    for i in range(21):              # the tail: a wave narrowing to a curl, one side
        t = i / 20; x = -0.050 * t; y = 0.006 * math.sin(t * 2.8 * math.pi) + 0.004 * t * t
        half.append((x, y))
    pts = [(0.052, 0.0), (0.040, 0.008), (0.032, 0.0025), (0.006, 0.0025)]
    pts += [(x, y + 0.0028 * (1 - 0.6 * i / 20)) for i, (x, y) in enumerate(half)]
    pts += [(x, y - 0.0028 * (1 - 0.6 * i / 20)) for i, (x, y) in reversed(list(enumerate(half)))]
    pts += [(0.006, -0.0025), (0.032, -0.0025), (0.040, -0.008)]
    bm = bmesh.new(); h = 0.003
    lo = [bm.verts.new((x, y, 0)) for x, y in pts]; hi = [bm.verts.new((x, y, h)) for x, y in pts]
    bm.faces.new(lo[::-1]); bm.faces.new(hi)
    for k in range(len(pts)): bm.faces.new((lo[k], lo[(k + 1) % len(pts)], hi[(k + 1) % len(pts)], hi[k]))
    bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 4])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    o = part(nd, "Needle", bm, [BRONZE]); o.location.z = T + 0.003
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, segments=24, radius1=0.0085, radius2=0.006, depth=0.007, matrix=Matrix.Translation((0, 0, T + 0.0045)))
    part(nd, "Hub", bm, [BRONZE], smooth=True)
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(D, "chancechoice.blend"))
print("SAVED", KIND)
