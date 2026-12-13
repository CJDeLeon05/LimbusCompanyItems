"""Export a model from a .blend (made by one of the blender_*.py scripts) into the mod's mesh format, with a flat-colour palette.

    blender -b --factory-startup <file.blend> -P export_mesh.py -- <root object> <name> <out dir> [keep]

Exports the root object (if it is a mesh) and everything under it.
Writes <out>/<name>.mesh and <out>/<name>_albedo.png:
  .mesh: int vertexCount, int indexCount, float3 positions, float3 normals, float2 uvs, int indices
         (metres, Unity axes: y up, front +z; Blender (x, y, z) -> (x, z, y) with the winding reversed)
  palette: one 4 px cell per material colour, UV at the cell's centre.
  A material whose Base Color comes from an Image Texture keeps its own UVs instead: its image goes into the albedo
  above the palette strip (at most one such image per model).
The model's lowest point sits at y = 0, centred in x and z; with "keep", the root's origin stays the origin.
"""
import os, struct, sys
import bpy

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
ROOT, NAME = argv[0], argv[1]
OUT = os.path.abspath(argv[2]) if len(argv) > 2 else os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "assets"))
KEEP = len(argv) > 3 and argv[3] == "keep"
os.makedirs(OUT, exist_ok=True)

root = bpy.data.objects[ROOT]
dg = bpy.context.evaluated_depsgraph_get()
inv = root.matrix_world.inverted()

def image_of(m):
    """The image a material's Base Color is wired to, if any."""
    if m is None or not m.use_nodes: return None
    b = m.node_tree.nodes.get("Principled BSDF")
    if not b or not b.inputs["Base Color"].is_linked: return None
    n = b.inputs["Base Color"].links[0].from_node
    return n.image if n.type == "TEX_IMAGE" else None

def colour(m):
    if m is None: return (255, 255, 255)
    b = m.node_tree.nodes.get("Principled BSDF") if m.use_nodes else None
    c = b.inputs["Base Color"].default_value if b else m.diffuse_color
    f = lambda v: v * 12.92 if v <= 0.0031308 else 1.055 * v ** (1 / 2.4) - 0.055   # linear -> sRGB
    return tuple(int(round(max(0, min(1, f(c[i]))) * 255)) for i in range(3))

palette = []          # colours in cell order
def cell(rgb):
    if rgb not in palette: palette.append(rgb)
    return palette.index(rgb)

tris = []             # (pos[3], nrm[3], cell, uvs or None)
IMAGE = None
for o in [root] + list(root.children_recursive):
    if o.type != "MESH": continue
    ev = o.evaluated_get(dg)
    me = ev.to_mesh()
    me.calc_loop_triangles()
    mw = inv @ o.matrix_world
    nw = mw.to_3x3().inverted().transposed()
    mats = [colour(s.material) for s in ev.material_slots] or [(255, 255, 255)]
    imgs = [image_of(s.material) for s in ev.material_slots] or [None]
    uvl = me.uv_layers.active
    try: corner = me.corner_normals            # Blender 4.1+
    except AttributeError: me.calc_normals_split(); corner = None
    for t in me.loop_triangles:
        mi = min(t.material_index, len(mats) - 1)
        rgb = mats[mi]
        im = imgs[mi]
        if im is not None:
            if IMAGE is not None and IMAGE != im: raise SystemExit("EXPORT only one image per model")
            IMAGE = im
        uvs = [tuple(uvl.data[li].uv) for li in t.loops] if (im is not None and uvl) else None
        ps, ns = [], []
        for li, vi in zip(t.loops, t.vertices):
            ps.append(mw @ me.vertices[vi].co)
            n = corner[li].vector if corner is not None else me.loops[li].normal
            if not t.use_smooth: n = t.normal
            ns.append((nw @ n).normalized())
        tris.append((ps, ns, -1 if uvs else cell(rgb), uvs))
    ev.to_mesh_clear()

xs = [p.x for t in tris for p in t[0]]; ys = [p.y for t in tris for p in t[0]]; zs = [p.z for t in tris for p in t[0]]
cx, cy, z0 = (min(xs) + max(xs)) / 2, (min(ys) + max(ys)) / 2, min(zs)
if KEEP: cx = cy = z0 = 0.0          # keep the root's own origin (parts that must line up, or turn about it)

n = len(palette)
# Albedo size: just the palette strip, or the image with the strip under it.
IW, IH = (IMAGE.size[0], IMAGE.size[1]) if IMAGE else (0, 0)
W, H = max(4 * n, IW), 4 + IH if IMAGE else 4
verts, index, seen = [], [], {}
for ps, ns, k, uvs in tris:
    ids = []
    for i, (p, nr) in enumerate(zip(ps, ns)):
        if uvs: uv = (uvs[i][0] * IW / W, (4 + uvs[i][1] * IH) / H)
        else: uv = ((4 * k + 2) / W, 2 / H) if IMAGE else ((k + 0.5) / n, 0.5)
        key = (round(p.x - cx, 5), round(p.z - z0, 5), round(p.y - cy, 5), round(nr.x, 3), round(nr.z, 3), round(nr.y, 3), k,
               (round(uv[0], 5), round(uv[1], 5)) if uvs else None)
        if key not in seen:
            seen[key] = len(verts)
            verts.append(((p.x - cx, p.z - z0, p.y - cy), (nr.x, nr.z, nr.y), uv))
        ids.append(seen[key])
    index += [ids[0], ids[2], ids[1]]          # y/z swap mirrors: reverse the winding

import gzip   # stored gzipped (lossless; Assets.LoadMesh unzips it)
with gzip.open(os.path.join(OUT, NAME + ".mesh.gz"), "wb", 9) as f:
    f.write(struct.pack("<ii", len(verts), len(index)))
    for v in verts: f.write(struct.pack("<3f", *v[0]))
    for v in verts: f.write(struct.pack("<3f", *v[1]))
    for v in verts: f.write(struct.pack("<2f", *v[2]))
    f.write(struct.pack("<%di" % len(index), *index))

img = bpy.data.images.new(NAME + "_albedo", W, H, alpha=True)
img.colorspace_settings.name = "sRGB"
px = []
src = list(IMAGE.pixels) if IMAGE else None
for y in range(H):
    for x in range(W):
        if y < 4:
            r, g, b = palette[min(x // 4, n - 1)] if n else (255, 255, 255)
            px += [r / 255, g / 255, b / 255, 1.0]
        elif x < IW:
            i = ((y - 4) * IW + x) * 4
            px += [src[i], src[i + 1], src[i + 2], 1.0]
        else:
            px += [0.0, 0.0, 0.0, 1.0]
img.pixels = px
img.filepath_raw = os.path.join(OUT, NAME + "_albedo.png"); img.file_format = "PNG"; img.save()

size = (max(xs) - min(xs), max(zs) - min(zs), max(ys) - min(ys))
print("EXPORT image", (IMAGE.name, IW, IH) if IMAGE else None, "albedo", (W, H))
print("EXPORT verts=%d tris=%d colours=%d size(w,h,d)=%.3f,%.3f,%.3f" % (len(verts), len(index) // 3, n, *size))
print("EXPORT palette", palette)
