"""The Prescript beeper (Limbus Company's "Someone's Device" E.G.O gift, the Index's pager), shaped like the gift sprite:
a long flat bar lying screen-up (about 3:1, a third as thick as wide), dark sides, a white top with a long navy LCD of
seven cyan asterisks in a black bezel and raised white lip, and a grey clip rail along the back edge that steps up
into a Z-shaped hook at the right end.
    blender -b --factory-startup -P blender_beeper.py -- <model folder>
Writes prescriptbeeper.blend with two roots at the same origin (bottom at z = 0, screen facing up):
"PrescriptBeeper" (the body, matte) and "PrescriptScreen" (the LCD and asterisks, made to glow in game)."""
import bpy, bmesh, math, os, sys
from mathutils import Matrix

D = os.path.abspath(sys.argv[sys.argv.index("--") + 1])
for o in list(bpy.data.objects): bpy.data.objects.remove(o)


def mat(name, rgb, metal=0.0, rough=0.5, emit=0.0):
    m = bpy.data.materials.new(name); m.use_nodes = True; p = m.node_tree.nodes["Principled BSDF"]
    p.inputs["Base Color"].default_value = (*rgb, 1); p.inputs["Metallic"].default_value = metal
    p.inputs["Roughness"].default_value = rough
    if emit:
        p.inputs["Emission Color"].default_value = (*rgb, 1); p.inputs["Emission Strength"].default_value = emit
    return m


WHITE = mat("Shell", (0.95, 0.95, 0.94), 0.0, 0.45)
SHADE = mat("ShellShade", (0.70, 0.70, 0.69), 0.0, 0.5)
DARK = mat("Bevel", (0.03, 0.03, 0.035), 0.0, 0.5)
FRAME = mat("ScreenFrame", (0.03, 0.03, 0.035), 0.0, 0.4)
DECK = mat("Deck", (0.80, 0.77, 0.66), 0.85, 0.30)    # CJ: the olive bits are a metallic sheen: a metal plate
CLIPSH = mat("ClipShade", (0.26, 0.24, 0.15), 0.0, 0.6)
SEAM = mat("Seam", (0.25, 0.25, 0.24), 0.0, 0.6)
SCREEN = mat("Screen", (0.0, 0.0, 0.0), 0.0, 0.2)
STAR = mat("Asterisk", (0.10, 0.80, 1.00), 0.0, 0.3, 3.0)

roots = {}
for rn in ("PrescriptBeeper", "PrescriptScreen", "PrescriptClip"):
    r = bpy.data.objects.new(rn, None); bpy.context.scene.collection.objects.link(r); roots[rn] = r


def part(name, bm, m, root="PrescriptBeeper", M=None):
    if M is not None: bm.transform(M)
    # smooth shading, split only at real corners (so fillets read round, flat faces stay flat)
    for f in bm.faces: f.smooth = False      # flat shading: every face and chamfer reads crisp
    for e in bm.edges:
        if len(e.link_faces) == 2 and e.calc_face_angle(0) > math.radians(40): e.smooth = False
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free(); me.materials.append(m)
    o = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(o); o.parent = roots[root]
    return o


def cube(c, s, bevel=0.0, seg=2):
    bm = bmesh.new(); bmesh.ops.create_cube(bm, size=1, matrix=Matrix.Translation(c) @ Matrix.Diagonal((*s, 1)))
    if bevel: bmesh.ops.bevel(bm, geom=list(bm.edges), offset=bevel, segments=seg, affect="EDGES")
    return bm


def slab(c, s, rc, re, seg=8, axis=2):
    """A rounded box: its edges along `axis` rounded by rc (the plan corners), then every other edge by re."""
    bm = bmesh.new(); bmesh.ops.create_cube(bm, size=1, matrix=Matrix.Translation(c) @ Matrix.Diagonal((*s, 1)))
    ax = [e for e in bm.edges if all(abs(e.verts[0].co[k] - e.verts[1].co[k]) < 1e-9 for k in range(3) if k != axis)]
    rc, re = rc * 0.5, re * 0.6            # CJ: the sprite isn't rounded: crisp 45-degree chamfers, flat faces
    if rc: bmesh.ops.bevel(bm, geom=ax, offset=rc, segments=1, affect="EDGES", profile=0.5, clamp_overlap=True)
    if re:
        rest = [e for e in bm.edges if len(e.link_faces) == 2 and e.calc_face_angle(0) > math.radians(60)]
        bmesh.ops.bevel(bm, geom=rest, offset=re, segments=1, affect="EDGES", profile=0.5, clamp_overlap=True)
    return bm


# Built from the Real-ESRGAN enhanced gift sprite (ref/sprite_enhanced.png) and CJ's circled/red-line notes.
# The pager is a long box lying screen-up (+z), about half as thick as it is wide:
# - top face: a white frame round a black bezel and black screen with seven cyan asterisks; a light-grey block at
#   the right end of the screen; along the far third of the face, a beige plate layered on top (dark olive patches),
#   whose right end widens into a hook: corner cut at 45 degrees, it reaches across toward the grey block and drops
#   down over the right end face, ending in a notch.
# - near long side: white with a light-grey band, black bottom edge. Left end: black.
L, W, T = 0.075, 0.026, 0.013
cb = 0.0080                          # the beige plate's band width along the far edge


def plan(outline, z0, z1, ch=0.0003):
    """A flat piece from a plan outline (x, y), z0 to z1, its edges lightly chamfered."""
    bm = bmesh.new()
    lo = [bm.verts.new((x, y, z0)) for x, y in outline]; hi = [bm.verts.new((x, y, z1)) for x, y in outline]
    n = len(outline)
    for k in range(n): bm.faces.new((lo[k], lo[(k + 1) % n], hi[(k + 1) % n], hi[k]))
    bm.faces.new(lo[::-1]); bm.faces.new(hi)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    if ch: bmesh.ops.bevel(bm, geom=list(bm.edges), offset=ch, segments=1, affect="EDGES", clamp_overlap=True)
    return bm


bw = W - cb                          # the body is the near two-thirds; the far third is all plate (CJ B4, B7, C1)
yf = W / 2; hy = yf - 0.0150
part("Body", plan([(-L / 2, -W / 2), (L / 2, -W / 2), (L / 2, hy), (L / 2 - 0.0070, hy), (L / 2 - 0.0070, yf - cb - 0.0030),
                   (L / 2 - 0.0120, yf - cb), (-L / 2, yf - cb)], 0.0, T), WHITE)   # D4: notched round the hook
part("EndL", slab((-L / 2 - 0.0002, -cb / 2, T / 2), (0.0010, bw + 0.0002, T + 0.0002), 0, 0), DARK)   # B9: body only
part("SideBand", slab((0, -W / 2 - 0.0002, T * 0.55), (L - 0.006, 0.0004, T * 0.35), 0, 0), SHADE)
part("BottomEdge", slab((0, -W / 2 - 0.0002, 0.0010), (L, 0.0006, 0.0020), 0, 0), DARK)

# the beige plate on the top face, and its hook
yf = W / 2
hy = yf - 0.0150                     # how far across the face the hook reaches
pz1 = T + 0.0030
# the far band: one solid piece from the bottom to above the face (no seam, no gap: CJ B8), its right corner cut along
# CJ's plane (B7): past that cut there is only plate
# D2, D3: band, hook and the drop over the right end are one merged piece, one height, no steps or seams
xe = L / 2 + 0.0015
whole = [(-L / 2 - 0.0015, yf - cb), (-L / 2 - 0.0015, yf), (L / 2 - 0.0060, yf), (xe, yf - 0.0075), (xe, hy),
         (L / 2 - 0.0070, hy), (L / 2 - 0.0070, yf - cb - 0.0030), (L / 2 - 0.0120, yf - cb)]
part("Plate", plan(whole, 0.0, pz1), DECK, "PrescriptClip")
# C3 extension: the band runs 1.5 mm past the left end and covers that end full height.
# C9: nothing of the plate reaches past y = yf - cb toward the front there (the old wrap overhang is gone)
# the screen in its white frame below the plate, and the grey block at the right end under the hook
fy0, fy1 = -W / 2 + 0.0010, yf - cb - 0.0006
SX = 0.046; SY = (fy1 - fy0) - 0.0055
CX, CY = -L / 2 + 0.0030 + (SX + 0.0060) / 2, (fy0 + fy1) / 2
# CJ D5, "screens don't pop out": the screen sits sunk into the face, stepping inward:
# white frame lip 0.4 mm down, black bezel 0.7 mm down, the screen 1.0 mm down
def carve(o, c, sz):
    cut = bpy.data.objects.new("cut", bpy.data.meshes.new("cut")); bpy.context.scene.collection.objects.link(cut)
    bm = bmesh.new(); bmesh.ops.create_cube(bm, size=1, matrix=Matrix.Translation(c) @ Matrix.Diagonal((*sz, 1))); bm.to_mesh(cut.data)
    md = o.modifiers.new("b", "BOOLEAN"); md.operation = "DIFFERENCE"; md.object = cut; md.solver = "EXACT"
    dg = bpy.context.evaluated_depsgraph_get(); me = bpy.data.meshes.new_from_object(o.evaluated_get(dg))
    o.modifiers.clear(); o.data = me; bpy.data.objects.remove(cut)
    for f in me.polygons: f.use_smooth = False
body = bpy.data.objects["Body"]
carve(body, (CX, CY, T), (SX + 0.0060, SY + 0.0045, 0.0008))                 # frame lip, floor at T - 0.0004
carve(body, (CX, CY, T - 0.0004), (SX + 0.0030, SY + 0.0026, 0.0016))        # bezel well, floor at T - 0.0012
bez = part("Bezel", slab((CX, CY, T - 0.00095), (SX + 0.0030, SY + 0.0026, 0.0005), 0, 0), FRAME)
carve(bez, (CX, CY, T), (SX, SY, 0.0020))
part("Screen", slab((CX, CY, T - 0.0011), (SX, SY, 0.0002), 0, 0), SCREEN, "PrescriptScreen")
for i in range(7):
    cx = CX - SX / 2 + SX * (i + 0.5) / 7
    bm = bmesh.new()
    for k in range(3):
        a_ = math.pi / 3 * k + math.pi / 2
        bmesh.ops.create_cube(bm, size=1, matrix=Matrix.Translation((cx, CY, T - 0.0009)) @ Matrix.Rotation(a_, 4, "Z")
                              @ Matrix.Diagonal((0.0058, 0.0013, 0.0002, 1)))
    part(f"Asterisk{i}", bm, STAR, "PrescriptScreen")
bx0, bx1 = CX + (SX + 0.0060) / 2 + 0.0010, L / 2 - 0.0080
part("EndShade", slab(((bx0 + bx1) / 2, (-W / 2 + 0.0015 + hy - 0.0008) / 2, T + 0.0001),
                      (bx1 - bx0, hy - 0.0008 + W / 2 - 0.0015, 0.0002), 0, 0), SHADE)     # flush: CJ ping A8

bpy.ops.wm.save_as_mainfile(filepath=os.path.join(D, "prescriptbeeper.blend")); print("SAVED")
