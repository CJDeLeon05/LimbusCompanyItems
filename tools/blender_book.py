"""Book of Vengeance (a shop item for REPO), modelled from Limbus Company's E.G.O gift art: the 3D render and the 2D
gift sprite (both in the model's ref/ folder; the old "Vengeance Book" status icons there too).
  - a thick hardcover, spine along -x, pages on the other three sides, cover a little wider than deep
  - cover: deep purple with darker flame-like marbling, violet veins and faint light cracks (the atlas's left half)
  - a raised bronze rim round each cover and a bronze cross band (one along x, one along y), mottled light gold with
    dark brown patches (the atlas's right half)
  - dark metal L-shaped caps over the rim at the corners
  - the medallion over the crossing: a thick bronze ring with notches round it like a gear, a black disk, and in it a
    cream rounded-square frame holding four upright bars like a raised fist (short, tall, tall, short)
  - a chain of 5 chunky, flat, squarish bronze links, alternating flat and edge-on, hooked to the medallion's ring,
    running across the cover to the fore-edge (+x) and draping down over it
    blender -b --factory-startup -P blender_book.py [-- <model folder>]
Needs tex/book_atlas.png (tools/book_texture.py). Writes bookofvengeance.blend with the root "BookOfVengeance"
(lying flat, front cover up)."""
import bpy, bmesh, math, os, sys
from mathutils import Matrix, Vector

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
D = os.path.abspath(argv[0]) if argv else r"Z:\ModelPlayground\models\bookofvengeance"
for o in list(bpy.data.objects): bpy.data.objects.remove(o)
ATLAS = bpy.data.images.load(os.path.join(D, "tex", "book_atlas.png"))


def mat(name, rgb, metal=0.0, rough=0.6, image=False):
    m = bpy.data.materials.new(name); m.use_nodes = True; nt = m.node_tree; p = nt.nodes["Principled BSDF"]
    p.inputs["Base Color"].default_value = (*rgb, 1); p.inputs["Metallic"].default_value = metal
    p.inputs["Roughness"].default_value = rough
    if image:
        t = nt.nodes.new("ShaderNodeTexImage"); t.image = ATLAS
        nt.links.new(t.outputs["Color"], p.inputs["Base Color"])
    return m


COVER = mat("Cover", (0.1, 0.02, 0.2), 0.0, 0.45, True)
BRONZE = mat("Bronze", (0.6, 0.45, 0.2), 0.7, 0.4, True)
BLACK = mat("Black", (0.012, 0.010, 0.012), 0.2, 0.5)
CREAM = mat("Cream", (0.80, 0.70, 0.48), 0.1, 0.5)
IRON = mat("Iron", (0.035, 0.032, 0.036), 0.8, 0.45)
PAGES = mat("Pages", (0.86, 0.78, 0.62), 0.0, 0.9)
LINES = mat("PageLines", (0.45, 0.38, 0.28), 0.0, 0.9)
REGION = {"Cover": 0.0, "Bronze": 0.5}            # each textured material's half of the atlas
root = bpy.data.objects.new("BookOfVengeance", None); bpy.context.scene.collection.objects.link(root)


def project_uvs(me, m, scale):
    """Box-project the part's faces into its material's half of the atlas."""
    if m.name not in REGION: return
    u0 = REGION[m.name]
    uv = me.uv_layers.new(name="UV")
    for p in me.polygons:
        n = p.normal; ax = max(range(3), key=lambda i: abs(n[i]))
        a, b = [(1, 2), (0, 2), (0, 1)][ax]
        for li in p.loop_indices:
            co = me.vertices[me.loops[li].vertex_index].co
            u = (co[a] * scale + 0.5) % 1.0; v = (co[b] * scale + 0.5) % 1.0
            uv.data[li].uv = (u0 + 0.005 + u * 0.49, 0.01 + v * 0.98)


def part(name, bm, m, bevel=0.0, smooth=False, scale=4.0):
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free(); me.materials.append(m)
    o = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(o); o.parent = root
    if bevel:
        bv = o.modifiers.new("b", "BEVEL"); bv.width = bevel; bv.segments = 2; bv.limit_method = "ANGLE"
        bpy.context.view_layer.objects.active = o; bpy.ops.object.modifier_apply(modifier="b")
    for p in o.data.polygons: p.use_smooth = smooth
    project_uvs(o.data, m, scale)
    return o


def box(c, s, m, name, bevel=0.0, scale=4.0):
    bm = bmesh.new(); bmesh.ops.create_cube(bm, size=1, matrix=Matrix.Translation(c) @ Matrix.Diagonal((*s, 1)))
    return part(name, bm, m, bevel, scale=scale)


def cyl(r, z0, h, m, name, segs=48, c=(0, 0)):
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, segments=segs, radius1=r, radius2=r, depth=h,
                          matrix=Matrix.Translation((c[0], c[1], z0 + h / 2)))
    o = part(name, bm, m, scale=8.0)
    for p in o.data.polygons: p.use_smooth = abs(p.normal.z) < 0.5
    return o


def ring(r_out, r_in, z0, h, m, name, segs=48):
    bm = bmesh.new()
    lo_o = [bm.verts.new((r_out * math.cos(2 * math.pi * i / segs), r_out * math.sin(2 * math.pi * i / segs), z0)) for i in range(segs)]
    lo_i = [bm.verts.new((r_in * math.cos(2 * math.pi * i / segs), r_in * math.sin(2 * math.pi * i / segs), z0)) for i in range(segs)]
    hi_o = [bm.verts.new((v.co.x, v.co.y, z0 + h)) for v in lo_o]; hi_i = [bm.verts.new((v.co.x, v.co.y, z0 + h)) for v in lo_i]
    for i in range(segs):
        j = (i + 1) % segs
        bm.faces.new((hi_o[i], hi_o[j], hi_i[j], hi_i[i])); bm.faces.new((lo_o[j], lo_o[i], lo_i[i], lo_i[j]))
        bm.faces.new((lo_o[i], lo_o[j], hi_o[j], hi_o[i])); bm.faces.new((lo_i[j], lo_i[i], hi_i[i], hi_i[j]))
    o = part(name, bm, m, scale=8.0)
    for p in o.data.polygons: p.use_smooth = abs(p.normal.z) < 0.5
    return o


def rect_ring(hl, hw, t, d, m, name, mx):
    """A flat squarish chain link: a rectangle hl x hw (half sizes) with a bar t wide, d thick, placed by matrix mx."""
    bm = bmesh.new()
    def loop(a, b, z): return [bm.verts.new(mx @ Vector(p)) for p in ((-a, -b, z), (a, -b, z), (a, b, z), (-a, b, z))]
    oL, iL, oH, iH = loop(hl, hw, -d / 2), loop(hl - t, hw - t, -d / 2), loop(hl, hw, d / 2), loop(hl - t, hw - t, d / 2)
    for i in range(4):
        j = (i + 1) % 4
        bm.faces.new((oH[i], oH[j], iH[j], iH[i])); bm.faces.new((oL[j], oL[i], iL[i], iL[j]))
        bm.faces.new((oL[i], oL[j], oH[j], oH[i])); bm.faces.new((iL[j], iL[i], iH[i], iH[j]))
    return part(name, bm, m, 0.0018, scale=10.0)


# ------------------------------------------------------------------ the book
X, Y, T, B = 0.22, 0.20, 0.07, 0.0075        # spine-to-fore-edge (x), head-to-tail (y), thickness, board thickness
for z, n in ((B / 2, "BackBoard"), (T - B / 2, "FrontBoard")):
    box((0.002, 0, z), (X - 0.004, Y, B), COVER, n, 0.0015)
box((0.004, 0, T / 2), (X - 0.016, Y - 0.010, T - 2 * B), PAGES, "Pages")
for i in range(1, 10):
    z = B + (T - 2 * B) * i / 10
    box((X / 2 - 0.004, 0, z), (0.0008, Y - 0.012, 0.0006), LINES, "PageLine")
    for y in (Y / 2 - 0.005, -Y / 2 + 0.005):
        box((0.004, y, z), (X - 0.018, 0.0008, 0.0006), LINES, "PageLine")
# the spine: a thick rounded purple back along -x
K = 14
bm = bmesh.new()
pts = [(-X / 2 - 0.010 * math.sin(math.pi * k / K), T / 2 - T / 2 * math.cos(math.pi * k / K)) for k in range(K + 1)]
a = [bm.verts.new((x, -Y / 2, z)) for x, z in pts]; b = [bm.verts.new((x, Y / 2, z)) for x, z in pts]
for k in range(K): bm.faces.new((a[k + 1], b[k + 1], b[k], a[k]))
bmesh.ops.solidify(bm, geom=list(bm.faces), thickness=0.003)
part("Spine", bm, COVER, smooth=True)

# ------------------------------------------------------------------ bronze rims, cross band, corner caps
RW, RH = 0.011, 0.0035                       # rim width and height
BW, BH = 0.017, 0.0026                       # band width and height
for zf, up in ((T, 1), (0.0, -1)):
    zc = zf + up * RH / 2
    box((0.002, Y / 2 - RW / 2, zc), (X - 0.004, RW, RH), BRONZE, "Rim", 0.0012)
    box((0.002, -Y / 2 + RW / 2, zc), (X - 0.004, RW, RH), BRONZE, "Rim", 0.0012)
    box((X / 2 - RW / 2, 0, zc), (RW, Y - 2 * RW, RH), BRONZE, "Rim", 0.0012)
    box((-X / 2 + 0.002 + RW / 2, 0, zc), (RW, Y - 2 * RW, RH), BRONZE, "Rim", 0.0012)
    # dark L caps over the rim at each corner
    for sx in (-1, 1):
        for sy in (-1, 1):
            cx, cy = (X / 2 if sx > 0 else -X / 2 + 0.002), sy * Y / 2
            zc2 = zf + up * (RH + 0.0015)
            box((cx - sx * 0.018, cy - sy * 0.0055, zc2), (0.036, 0.011, 0.003), IRON, "CornerCap", 0.0008)
            box((cx - sx * 0.0055, cy - sy * 0.018, zc2), (0.011, 0.036, 0.003), IRON, "CornerCap", 0.0008)
            if sx > 0:          # wrapped over the board's edge on the open side
                box((cx + 0.0015, cy - sy * 0.012, zf - up * B / 2 + up * 0.0012), (0.003, 0.024, B + 0.006), IRON, "CornerCap", 0.0008)
            box((cx - sx * 0.012, cy + sy * 0.0015, zf - up * B / 2 + up * 0.0012), (0.024, 0.003, B + 0.006), IRON, "CornerCap", 0.0008)
ZT = T + BH
box((0.002, 0, T + BH / 2), (X - 2 * RW, BW, BH), BRONZE, "BandX", 0.0008)
box((0.002, 0, T + BH / 2 + 0.0002), (BW, Y - 2 * RW, BH), BRONZE, "BandY", 0.0008)

# ------------------------------------------------------------------ the medallion
MX = 0.002
Z0 = T
R1, R2, R3 = 0.054, 0.040, 0.036             # bronze ring outside / inside, black disk
o = ring(R1, R2 - 0.002, Z0, 0.010, BRONZE, "MedallionRing"); o.location.x = MX
for i in range(16):                          # the notches round its rim, like a gear
    a = 2 * math.pi * (i + 0.5) / 16
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1, matrix=Matrix.Translation((MX + (R1 + 0.0025) * math.cos(a), (R1 + 0.0025) * math.sin(a), Z0 + 0.004))
                          @ Matrix.Rotation(a, 4, "Z") @ Matrix.Diagonal((0.007, 0.008, 0.008, 1)))
    part("MedallionNotch", bm, BRONZE, 0.0008, scale=10.0)
cyl(R2, Z0, 0.0075, BLACK, "MedallionDisk", c=(MX, 0))
# the cream rounded-square frame and its four upright bars (short, tall, tall, short), the black disk showing round
# them as their outline
S, FT, ZP = 0.023, 0.0035, Z0 + 0.0075
for (cx, cy, sx, sy) in ((0, S - FT / 2, 2 * S, FT), (0, -S + FT / 2, 2 * S, FT), (S - FT / 2, 0, FT, 2 * S), (-S + FT / 2, 0, FT, 2 * S)):
    box((MX + cx, cy, ZP + 0.0015), (sx, sy, 0.003), CREAM, "FistFrame", 0.0012)
for bx, h in ((-0.0123, 0.020), (-0.0041, 0.030), (0.0041, 0.030), (0.0123, 0.020)):
    y0 = -S + FT + 0.004
    box((MX + bx, y0 + h / 2, ZP + 0.002), (0.0062, h, 0.004), CREAM, "FistBar", 0.0014)

# ------------------------------------------------------------------ the chain
# hooked to an eye on the ring's fore-edge side, across the cover to the fore-edge and down over it
EYE = Vector((MX + R1 + 0.004, 0, Z0 + 0.006))
rect_ring(0.007, 0.005, 0.0028, 0.004, BRONZE, "ChainEye", Matrix.Translation(EYE) @ Matrix.Rotation(math.pi / 2, 4, "X"))
path = [EYE + Vector((0.006, 0, 0)), Vector((X / 2 - 0.004, 0, T + RH + 0.004)), Vector((X / 2 + 0.010, 0, T - 0.010)),
        Vector((X / 2 + 0.012, 0, 0.012))]
seg = [(path[i], path[i + 1]) for i in range(len(path) - 1)]
total = sum((b - a).length for a, b in seg)
HL, HW, TT, DD = 0.0175, 0.0125, 0.0055, 0.0055          # link half length / half width / bar / thickness
NL = 5
step = (total - 2 * (HL - TT)) / (NL - 1)
for k in range(NL):
    s = (HL - TT) + k * step
    for a, b in seg:
        L = (b - a).length
        if s <= L or (a, b) == seg[-1]: break
        s -= L
    t = (b - a).normalized(); p = a + t * min(s, (b - a).length)
    side = Vector((0, 1, 0))
    up = t.cross(side).normalized()
    if up.z < 0 and abs(t.z) < 0.9: up = -up
    if t.z < -0.9: up = Vector((1, 0, 0))
    flat = k % 2 == 0
    ny = side if flat else up                # the link's own y axis: across the chain (flat) or standing up
    nz = t.cross(ny).normalized()
    mx = Matrix((t, ny, nz)).transposed().to_4x4(); mx.translation = p + (up * (DD / 2) if flat else up * (HW - TT / 2))
    rect_ring(HL, HW, TT, DD, BRONZE, f"ChainLink{k}", mx)

bpy.ops.wm.save_as_mainfile(filepath=os.path.join(D, "bookofvengeance.blend")); print("SAVED")
