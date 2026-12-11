"""Surgery stall: one walk-in pod after CJ's reference (Limbus assembly-line booths, ref/assembly_line.png).
    blender -b --factory-startup -P blender_surgerystall.py -- <model folder>
Front faces -Y. Writes surgerystall.blend and surgerystall.glb in the folder."""
import bpy, bmesh, math, os, sys
from mathutils import Vector, Matrix

out = sys.argv[sys.argv.index("--") + 1]
bpy.ops.wm.read_factory_settings(use_empty=True)
sc = bpy.context.scene

def mat(name, col, metal=0.0, rough=0.6, emit=0.0):
    m = bpy.data.materials.new(name); m.use_nodes = True
    b = m.node_tree.nodes["Principled BSDF"]
    b.inputs["Base Color"].default_value = (*col, 1); b.inputs["Metallic"].default_value = metal
    b.inputs["Roughness"].default_value = rough
    if emit:
        b.inputs["Emission Color"].default_value = (*col, 1); b.inputs["Emission Strength"].default_value = emit
    m.diffuse_color = (*col, 1)
    return m

CREAM = mat("Frame", (0.80, 0.72, 0.62), 0.1, 0.55)
# CJ (A2): bloody orange, as the reference: #D2562A lit, #A8361A in shade, the gaps darker still
LOUVRE = mat("Louvre", (0.644, 0.093, 0.023), 0.15, 0.55)
LOUVRE2 = mat("Louvre2", (0.392, 0.037, 0.010), 0.15, 0.55)
GAP = mat("LouvreGap", (0.10, 0.012, 0.004), 0.1, 0.7)
INNER = mat("Interior", (0.10, 0.10, 0.10), 0.2, 0.7)
GLOW = mat("Monitor", (0.05, 0.6, 0.15), 0.0, 0.3, 2.0)
TEAL = mat("Door", (0.04, 0.38, 0.38), 0.25, 0.45)
TEALD = mat("DoorDark", (0.02, 0.24, 0.25), 0.25, 0.5)
AMBER = mat("Window", (1.0, 0.62, 0.08), 0.0, 0.3, 0.6)
BLACK = mat("Display", (0.02, 0.02, 0.025), 0.3, 0.3)
RED = mat("Segments", (1.0, 0.05, 0.03), 0.0, 0.3, 6.0)
DARK = mat("Legs", (0.07, 0.07, 0.08), 0.4, 0.6)
STEEL = mat("Screws", (0.55, 0.55, 0.52), 0.8, 0.35)
HAZY = mat("HazardYellow", (0.85, 0.65, 0.05), 0.1, 0.5)
SHELL = mat("Shell", (0.30, 0.26, 0.22), 0.2, 0.7)
SIDE = mat("Side", (0.52, 0.50, 0.47), 0.2, 0.6)
SIDED = mat("SideDark", (0.36, 0.35, 0.33), 0.2, 0.6)

root = bpy.data.objects.new("SurgeryStall", None); sc.collection.objects.link(root)

def obj(name, bm, m, bevel=0.0, seg=2):
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free(); me.materials.append(m)
    o = bpy.data.objects.new(name, me); sc.collection.objects.link(o); o.parent = root
    if bevel:
        md = o.modifiers.new("bevel", "BEVEL"); md.width = bevel; md.segments = seg; md.limit_method = "ANGLE"
        md.harden_normals = False
    for p in me.polygons: p.use_smooth = bevel > 0 and seg > 1
    return o

def box(name, c, s, m, bevel=0.0, seg=2, rot=None):
    bm = bmesh.new()
    M = Matrix.Translation(c) @ (rot or Matrix.Identity(4)) @ Matrix.Diagonal((*s, 1))
    bmesh.ops.create_cube(bm, size=1, matrix=M)
    return obj(name, bm, m, bevel, seg)

def prism(name, outline, y0, y1, m, bevel=0.0, seg=2):
    """A flat piece from an (x, z) outline, from y0 to y1."""
    bm = bmesh.new()
    a = [bm.verts.new((x, y0, z)) for x, z in outline]; b = [bm.verts.new((x, y1, z)) for x, z in outline]
    n = len(outline)
    for k in range(n): bm.faces.new((a[k], a[(k + 1) % n], b[(k + 1) % n], b[k]))
    bm.faces.new(a); bm.faces.new(b[::-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return obj(name, bm, m, bevel, seg)

W, D, H, LEG = 1.20, 1.20, 2.30, 0.14
x1, z0, zs, zt, xt = W / 2, LEG, 1.78, H, 0.40          # outline: walls up to zs, then the chamfer in to xt at the top
outline = [(-x1, z0), (x1, z0), (x1, zs), (xt, zt), (-xt, zt), (-x1, zs)]
yF, yB = -D / 2, D / 2

# the shell between the two frames, and its inside (faces turned in, so it can be seen from within)
prism("Shell", [(x * 0.97, z0 + 0.03 + (z - z0) * 0.97) for x, z in outline], yF + 0.06, yB - 0.06, SHELL)
inner = prism("Interior", [(x * 0.95, z0 + 0.05 + (z - z0) * 0.95) for x, z in outline], yF + 0.07, yB - 0.07, INNER)
inner.data.flip_normals()
inset = [(x - math.copysign(0.05, x), z + (0.05 if z < 1 else -0.05)) for x, z in outline]
# CJ (A1, A3): no grey on the door side: a teal backing fills the frame behind the door, window and louvres
prism("FrontBacking", inset, yF + 0.055, yF + 0.065, TEALD)
# CJ (A5): the back is blue too
prism("Back", inset, yB - 0.065, yB - 0.035, TEAL, 0.01, 2)

# the chunky cream frame: a thick bevelled ring round the front and the back, and rails along the edges
def ring(name, y, t=0.13, d=0.16):
    n = len(outline)
    for k in range(n):
        p, q = Vector(outline[k]), Vector(outline[(k + 1) % n])
        mid = (p + q) / 2; L = (q - p).length + t; ang = math.atan2(q.y - p.y, q.x - p.x)
        box(f"{name}{k}", (mid.x, y, mid.y), (L, d, t), CREAM, 0.022, 2, Matrix.Rotation(-ang, 4, "Y"))
ring("FrameFront", yF + 0.05)
ring("FrameBack", yB - 0.05)
for k, (x, z) in enumerate(outline):
    box(f"Rail{k}", (x, 0, z), (0.12, D - 0.10, 0.12), CREAM, 0.022, 2)

# the sloped louvred top of the front: slats between the chamfer and the display
lz0, lz1 = 1.62, 2.24
nsl = 8
for i in range(nsl):
    z = lz0 + (lz1 - lz0) * (i + 0.5) / nsl
    half = x1 - 0.06 if z < zs else x1 - 0.09 - (z - zs) * (x1 - xt) / (zt - zs)
    box(f"Louvre{i}", (0, yF + 0.02 + (z - lz0) * 0.10, z), (2 * half - 0.06, 0.05, 0.075), LOUVRE if i % 2 == 0 else LOUVRE2, 0.006, 1,
        Matrix.Rotation(math.radians(-35), 4, "X"))
box("LouvreBack", (0, yF + 0.09, (lz0 + lz1) / 2), (2 * x1 - 0.10, 0.02, lz1 - lz0 + 0.06), GAP)
# CJ (A4): louvres on the two sloping sides of the roof as well
for sg, nm in ((-1, "L"), (1, "R")):
    p0, p1 = Vector((sg * x1, zs)), Vector((sg * xt, zt))
    along = (p1 - p0); Ls = along.length; along.normalize()
    out_ = Vector((sg * along.y, -sg * along.x)) if sg > 0 else Vector((-along.y, along.x))
    ang = math.atan2(along.y, along.x)
    prism(f"SlopeGap{nm}", [tuple(p0 + out_ * 0.01), tuple(p1 + out_ * 0.01), tuple(p1 + out_ * 0.03), tuple(p0 + out_ * 0.03)],
          yF + 0.10, yB - 0.10, GAP)
    k = 5
    for i in range(k):
        c = p0 + along * (0.06 + (Ls - 0.12) * (i + 0.5) / k) + out_ * 0.035
        box(f"SlopeLouvre{nm}{i}", (c.x, 0, c.y), ((Ls - 0.12) / k * 0.95, D - 0.24, 0.03), LOUVRE if i % 2 == 0 else LOUVRE2, 0.004, 1,
            Matrix.Rotation(-ang + sg * math.radians(18), 4, "Y"))

disp = bpy.data.objects.new("SurgeryStallDisplay", None); sc.collection.objects.link(disp)   # its own mesh: it blinks in game
# display strip above the door, two red segments
box("Display", (0, yF + 0.025, 1.53), (2 * x1 - 0.12, 0.05, 0.13), BLACK, 0.015, 2)
for i, x in enumerate((0.12, 0.19)):
    box(f"Segment{i}", (x, yF, 1.53), (0.035, 0.012, 0.075), RED).parent = disp

# CJ: one wide teal door, pillar to pillar (no amber window), its full height built here rather than stretched
LIFT = 0.977
dx0, dx1, dz0, dz1 = -x1 + 0.06, x1 - 0.06, z0 + 0.06, 1.455 + LIFT
box("Door", ((dx0 + dx1) / 2, yF + 0.04, (dz0 + dz1) / 2), (dx1 - dx0, 0.05, dz1 - dz0), TEAL, 0.012, 2)
splits = [dz0 + 0.06, dz0 + 0.06 + (dz1 - dz0 - 0.12) * 0.40, dz1 - 0.06]
for i in range(2):
    a_, b_ = splits[i] + (0.03 if i else 0), splits[i + 1] - (0 if i else 0.03)
    box(f"DoorPanel{i}", ((dx0 + dx1) / 2, yF + 0.012, (a_ + b_) / 2), (dx1 - dx0 - 0.12, 0.012, b_ - a_), TEALD, 0.01, 2)
zm = splits[1]
for i, (x, z) in enumerate(((dx0 + 0.04, dz1 - 0.04), (dx1 - 0.04, dz1 - 0.04), (dx0 + 0.04, dz0 + 0.04), (dx1 - 0.04, dz0 + 0.04),
                            (dx0 + 0.04, zm), (dx1 - 0.04, zm))):
    bm = bmesh.new(); bmesh.ops.create_cone(bm, cap_ends=True, segments=6, radius1=0.016, radius2=0.016, depth=0.012,
                                            matrix=Matrix.Translation((x, yF + 0.01, z)) @ Matrix.Rotation(math.radians(90), 4, "X"))
    obj(f"Screw{i}", bm, STEEL)
# hazard plate on the lower panel: black plate, yellow diagonal stripes
hx, hz, hw, hh = (dx0 + dx1) / 2, dz0 + 0.30, 0.40, 0.12
box("HazardPlate", (hx, yF + 0.006, hz), (hw, 0.01, hh), BLACK)
for i in range(7):
    x = hx - hw / 2 + 0.03 + i * 0.057
    box(f"HazardStripe{i}", (x, yF + 0.0, hz), (0.022, 0.006, hh - 0.02), HAZY, 0, 1, Matrix.Rotation(math.radians(35), 4, "Y"))
# the long handle bar on the left frame
box("Handle", (dx1 - 0.10, yF - 0.05, (dz0 + dz1) / 2), (0.025, 0.025, 0.80), CREAM, 0.01, 2)
for z in ((dz0 + dz1) / 2 - 0.34, (dz0 + dz1) / 2 + 0.34):
    box(f"HandleMount{int(z*100)}", (dx1 - 0.10, yF - 0.02, z), (0.025, 0.05, 0.025), CREAM)
# CJ: the door opens and closes in game, so it's its own mesh (hinged on its left edge, the handle on the right)
door = bpy.data.objects.new("SurgeryStallDoor", None); sc.collection.objects.link(door)
for o in list(sc.objects):
    if o.type == "MESH" and o.name.startswith(("Door", "Screw", "Hazard", "Handle")): o.parent = door
print("HINGE", dx0, yF)

# the sides: teal panels, one with an X brace
for s, name in ((-1, "L"), (1, "R")):
    x = s * (x1 + 0.005)
    box(f"Side{name}", (x, 0, (z0 + zs) / 2 + 0.03), (0.03, D - 0.30, zs - z0 - 0.20), SIDE, 0.01, 2)   # CJ: the sides are the grey
    if s > 0:
        L = math.hypot(D - 0.40, zs - z0 - 0.30); a = math.atan2(zs - z0 - 0.30, D - 0.40)
        for k, sg in enumerate((1, -1)):
            box(f"Brace{k}", (x + s * 0.02, 0, (z0 + zs) / 2 + 0.03), (0.02, L, 0.05), SIDED, 0, 1, Matrix.Rotation(sg * a, 4, "X"))

MZ = 1.70   # about 1.48 m up once scaled: a semibot's eye height
# CJ: a little monitor inside, on the back wall, facing whoever's in there; its screen is its own mesh (it glows in game)
box("MonitorCase", (0, yB - 0.11, MZ), (0.40, 0.06, 0.30), BLACK, 0.01, 2)
box("MonitorArm", (0, yB - 0.08, MZ), (0.06, 0.06, 0.06), BLACK)
mon = bpy.data.objects.new("SurgeryStallMonitor", None); sc.collection.objects.link(mon)
box("MonitorScreen", (0, yB - 0.142, MZ), (0.34, 0.004, 0.24), GLOW).parent = mon

# short dark legs
for i, (x, y) in enumerate(((-0.42, -0.42), (0.42, -0.42), (-0.42, 0.42), (0.42, 0.42))):
    box(f"Leg{i}", (x, y, LEG / 2), (0.14, 0.14, LEG), DARK, 0.01, 2)
box("Skid", (0, 0, LEG - 0.02), (W - 0.10, D - 0.10, 0.04), DARK)

# CJ: REPO's tall loot size. Everything was built at full size; scaled down so it stands about 2 m tall.
SCALE = 0.87
# CJ: a door a semibot can stand in. Everything above the middle of the stall goes up by LIFT (the door, the walls
# and the frame stretch; the display, louvres and roof just move up), so the door opening is ~1.95 m once scaled.
for o in sc.objects:
    if o.type != "MESH" or o.name.startswith(("Monitor", "Door", "Screw", "Hazard", "Handle")): continue
    mw = o.matrix_world; inv = mw.inverted()
    for v in o.data.vertices:
        w = mw @ v.co
        if w.z > 1.0: v.co = inv @ (w + Vector((0, 0, LIFT)))
for o in sc.objects:
    if o.type == "MESH":
        o.data.transform(Matrix.Scale(SCALE, 4))
        for md in o.modifiers:
            if md.type == "BEVEL": md.width *= SCALE

os.makedirs(out, exist_ok=True)
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(out, "surgerystall.blend"))
bpy.ops.export_scene.gltf(filepath=os.path.join(out, "surgerystall.glb"), export_apply=True)
print("SAVED")
