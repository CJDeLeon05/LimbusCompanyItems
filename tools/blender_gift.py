"""Gift-sprite models for REPO valuables, built from Limbus Company's E.G.O gift sprites (see gift_prep.py):
  goldenurn:     the Golden Urn, turned (lathed) from the sprite's outline, open at the mouth; the sprite painted on
                 from the front (and mirrored on the back), so its drawn shading and vine relief wrap the belly
  ancienteffigy: the Ancient Effigy, a headless winged statue: the sprite's outline inflated into round sections
                 (the wings kept as slabs), on a square stepped plinth; the sprite painted on from the front
    blender -b --factory-startup -P blender_gift.py -- <kind> <model folder> <height m>
Writes <kind>.blend with the root named after the kind (Z up, front -Y)."""
import bpy, bmesh, math, os, sys
import numpy as np

argv = sys.argv[sys.argv.index("--") + 1:]
KIND, D, HEIGHT = argv[0], os.path.abspath(argv[1]), float(argv[2])
for o in list(bpy.data.objects): bpy.data.objects.remove(o)
S = np.load(os.path.join(D, "work", "shape.npz"))
H, W = int(S["H"]), int(S["W"])
IMG = bpy.data.images.load(os.path.join(D, "tex", KIND + "_tex.png"))


def mat(name, rgb, metal, rough, image):
    m = bpy.data.materials.new(name); m.use_nodes = True; nt = m.node_tree; p = nt.nodes["Principled BSDF"]
    p.inputs["Base Color"].default_value = (*rgb, 1); p.inputs["Metallic"].default_value = metal
    p.inputs["Roughness"].default_value = rough
    if image:
        t = nt.nodes.new("ShaderNodeTexImage"); t.image = IMG; nt.links.new(t.outputs["Color"], p.inputs["Base Color"])
    return m


root = bpy.data.objects.new({"goldenurn": "GoldenUrn", "ancienteffigy": "AncientEffigy"}[KIND], None)
bpy.context.scene.collection.objects.link(root)


def obj(name, bm, mats, uvfun, smooth=True):
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    for m in mats: me.materials.append(m)
    uv = me.uv_layers.new(name="UV")
    for p in me.polygons:
        p.use_smooth = smooth
        for li in p.loop_indices:
            uv.data[li].uv = uvfun(me.vertices[me.loops[li].vertex_index].co)
    o = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(o); o.parent = root
    return o


def front_uv(s, cx, rbase, zbase):
    """Paint the sprite on from the front: model (x, z) back to the sprite's pixel."""
    def f(co):
        c = cx + co.x / s; r = rbase - (co.z - zbase) / s
        return (min(max(c / W, 0.001), 0.999), min(max(1 - r / H, 0.001), 0.999))
    return f


if KIND == "goldenurn":
    # turned from the sprite's outline (smoothed), wrapped with tex/goldenurn_wrap.png (urn_texture.py): u once round,
    # v down the outline by distance travelled, so nothing stretches; the motif's relief (goldenurn_height.png) is
    # raised out of the surface for real
    prof = S["profile"]
    r0, r1 = prof[0, 0], prof[-1, 0]
    s = HEIGHT / (r1 - r0 + 1)
    rad = np.convolve(np.pad(prof[:, 1], 6, mode="edge"), np.ones(13) / 13, mode="valid") * s
    zz = (r1 - prof[:, 0]) * s
    seg = np.hypot(np.diff(rad), np.diff(zz)); arc = np.concatenate([[0], np.cumsum(seg)]); arc /= arc[-1]
    ROWS, K = 128, 128
    ts = np.linspace(0, 1, ROWS)
    R_ = np.interp(ts, arc, rad); Z_ = np.interp(ts, arc, zz)
    # the outline's outward normal in (r, z), for the relief
    dR, dZ = np.gradient(R_), np.gradient(Z_); ln = np.hypot(dR, dZ) + 1e-9
    nR, nZ = -dZ / ln, dR / ln
    if np.mean(nR) < 0: nR, nZ = -nR, -nZ
    wrap = bpy.data.images.load(os.path.join(D, "tex", "goldenurn_wrap.png"))
    himg = bpy.data.images.load(os.path.join(D, "tex", "goldenurn_height.png"))
    hw, hh_ = himg.size
    hp = np.array(himg.pixels[:], dtype=np.float32).reshape(hh_, hw, 4)[::-1, :, 0]     # rows top-down
    RELIEF = 0.004
    GOLD = mat("Gold", (0.8, 0.5, 0.1), 0.85, 0.3, False)
    nt = GOLD.node_tree; t = nt.nodes.new("ShaderNodeTexImage"); t.image = wrap
    nt.links.new(t.outputs["Color"], nt.nodes["Principled BSDF"].inputs["Base Color"])
    INSIDE = mat("Inside", (0.09, 0.055, 0.02), 0.6, 0.55, False)
    bm = bmesh.new(); grid = []; uvs = {}
    for i in range(ROWS):
        row = []
        for k in range(K + 1):
            u = k / K; th = 2 * math.pi * u
            hv = hp[min(int(ts[i] * (hh_ - 1)), hh_ - 1), min(int(u * hw), hw - 1)]
            d = RELIEF * hv
            r = R_[i] + nR[i] * d; z = Z_[i] + nZ[i] * d
            v = bm.verts.new((r * math.cos(th), r * math.sin(th), z)); uvs[v] = (u, 1 - ts[i]); row.append(v)
        grid.append(row)
    for i in range(ROWS - 1):
        for k in range(K): bm.faces.new((grid[i][k], grid[i][k + 1], grid[i + 1][k + 1], grid[i + 1][k]))
    foot = bm.verts.new((0, 0, Z_[-1])); uvs[foot] = (0.5, 0.0)
    for k in range(K): bm.faces.new((grid[-1][k + 1], grid[-1][k], foot))
    # hollow: the lip rolls over from the outer wall to an inner wall 6 mm in, which follows the outer shape down to
    # a flat inner floor above the foot; the inside is dark bronze
    T = 0.006
    def rz(v): return math.hypot(v.co.x, v.co.y), v.co.z
    R0, Z0 = rz(grid[0][0])
    Ri0, Zi0 = R0 - nR[0] * T, Z0 - nZ[0] * T
    cr, cz = (R0 + Ri0) / 2, (Z0 + Zi0) / 2
    dr, dz = (Ri0 - R0) / T, (Zi0 - Z0) / T          # outer -> inner, unit
    pr, pz = (-dz, dr) if dr < 0 else (dz, -dr)        # perpendicular, pointing up
    if pz < 0: pr, pz = -pr, -pz
    prev = grid[0]
    for j in range(1, 7):
        a_ = math.pi * j / 6
        r_ = cr - (T / 2) * math.cos(a_) * dr + (T / 2) * math.sin(a_) * pr
        z_ = cz - (T / 2) * math.cos(a_) * dz + (T / 2) * math.sin(a_) * pz
        ring = []
        for k in range(K + 1):
            th = 2 * math.pi * k / K
            v = bm.verts.new((r_ * math.cos(th), r_ * math.sin(th), z_)); uvs[v] = (k / K, 0.999); ring.append(v)
        for k in range(K): bm.faces.new((prev[k + 1], prev[k], ring[k], ring[k + 1]))
        prev = ring
    lip_in = [v.co.copy() for v in prev]
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.verts.index_update()
    byidx = [None] * len(bm.verts)
    for v, uv in uvs.items(): byidx[v.index] = uv
    o = obj("Urn", bm, [GOLD], lambda co: (0.5, 0.5))
    uvl = o.data.uv_layers["UV"]
    for li, lp in enumerate(o.data.loops): uvl.data[li].uv = byidx[lp.vertex_index] or (0.5, 0.5)
    # the inside, from the lip's inner edge down
    bm = bmesh.new()
    rows_in = [[bm.verts.new(c) for c in lip_in]]
    last = 0
    for i in range(1, ROWS):
        ri, zi = R_[i] - nR[i] * T, Z_[i] - nZ[i] * T
        if ts[i] > 0.93 or ri < 0.02: break
        last = i
        rows_in.append([bm.verts.new((ri * math.cos(2 * math.pi * k / K), ri * math.sin(2 * math.pi * k / K), zi)) for k in range(K + 1)])
    for A, B_ in zip(rows_in, rows_in[1:]):
        for k in range(K): bm.faces.new((A[k], A[k + 1], B_[k + 1], B_[k]))
    floor = bm.verts.new((0, 0, rows_in[-1][0].co.z))
    for k in range(K): bm.faces.new((rows_in[-1][k], rows_in[-1][k + 1], floor))
    bmesh.remove_doubles(bm, verts=bm.verts, dist=1e-6) if hasattr(bmesh, "remove_doubles") else bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-6)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    for f in bm.faces: f.normal_flip()          # facing into the hollow
    fz = floor.co.z
    obj("Inside", bm, [INSIDE], lambda co: (0.5, 0.5))
    print("HOLLOW inner rows", len(rows_in), "floor z", round(fz, 3), "top z", round(Z0, 3))
else:
    fig, h, cx = S["fig"], S["h"], float(S["cx"])
    tp = int(S["top_of_plinth"]); pl = S["plinth"]
    rows = np.nonzero(fig.any(1))[0]
    s = HEIGHT / (pl[-1, 0] - rows[0] + 1)
    STONE = mat("Stone", (0.5, 0.5, 0.5), 0.0, 0.85, True)
    PLINTH = mat("PlinthStone", (0.26, 0.27, 0.28), 0.0, 0.9, False)   # the sprite's plinth grey, plain
    PZ = (pl[-1, 0] - tp + 1) * s                    # the plinth's height
    ST = 2                                           # grid step, px
    sub = fig[::ST, ::ST]; hh = h[::ST, ::ST]
    R_, C_ = sub.shape
    bm = bmesh.new(); F, B = {}, {}
    def v(r, c, side):
        d = F if side > 0 else B
        if (r, c) not in d:
            d[(r, c)] = bm.verts.new(((c * ST - cx) * s, -side * float(hh[r, c]) * s, PZ + (tp - r * ST) * s))
        return d[(r, c)]
    edges = {}
    for r in range(R_ - 1):
        for c in range(C_ - 1):
            if sub[r, c] and sub[r + 1, c] and sub[r, c + 1] and sub[r + 1, c + 1]:
                q = [(r, c), (r, c + 1), (r + 1, c + 1), (r + 1, c)]
                bm.faces.new([v(*p, 1) for p in q]); bm.faces.new([v(*p, -1) for p in reversed(q)])
                for i in range(4):
                    e = (q[i], q[(i + 1) % 4]); k = frozenset(e)
                    edges[k] = None if k in edges else e
    for k, e in edges.items():
        if e is None: continue
        p, q = e; bm.faces.new((v(*q, 1), v(*p, 1), v(*p, -1), v(*q, -1)))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    o = obj("Figure", bm, [STONE], front_uv(s, cx, tp, PZ))
    bpy.context.view_layer.objects.active = o
    sm = o.modifiers.new("smooth", "SMOOTH"); sm.factor = 0.5; sm.iterations = 4
    dc = o.modifiers.new("dec", "DECIMATE"); dc.ratio = 0.15
    for md in list(o.modifiers): bpy.ops.object.modifier_apply(modifier=md.name)
    # the plinth: two square steps, as wide as drawn
    wide = (pl[:, 2] - pl[:, 1]).max() * s
    ph = PZ
    for (w, z0, z1) in ((wide * 0.92, 0.0, ph * 0.55), (wide * 0.74, ph * 0.55, ph)):
        bm = bmesh.new()
        bmesh.ops.create_cube(bm, size=1)
        for vv in bm.verts: vv.co = (vv.co.x * w, vv.co.y * w, z0 + (vv.co.z + 0.5) * (z1 - z0))
        bv = bmesh.ops.bevel(bm, geom=list(bm.edges), offset=0.004, segments=1, affect="EDGES")
        obj("Plinth", bm, [PLINTH], lambda co: (0.5, 0.5), smooth=False)
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(D, KIND + ".blend")); print("SAVED", KIND)
