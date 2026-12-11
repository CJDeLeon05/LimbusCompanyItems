"""Render a model .glb to a transparent square PNG for the README cards.
    blender -b --factory-startup -P render_card_icon.py -- <in.glb> <out.png> [yaw_deg] [pitch_deg] [keep,names]"""
import bpy, sys, math
from mathutils import Vector
a = sys.argv[sys.argv.index("--") + 1:]
src, out = a[0], a[1]
yaw = math.radians(float(a[2]) if len(a) > 2 else 35); pitch = math.radians(float(a[3]) if len(a) > 3 else 28)
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=src)
sc = bpy.context.scene
keep = a[4].split(",") if len(a) > 4 and a[4] else None
def tagged(o):
    while o:
        if any(k.lower() in o.name.lower() for k in keep): return True
        o = o.parent
    return False
if keep:
    for o in list(sc.objects):
        if o.type == "MESH" and not tagged(o): bpy.data.objects.remove(o)
ms = [o for o in sc.objects if o.type == "MESH"]
pts = [o.matrix_world @ Vector(c) for o in ms for c in o.bound_box]
lo = Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts)))
hi = Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
c = (lo + hi) / 2; r = (hi - lo).length / 2
d = Vector((math.sin(yaw) * math.cos(pitch), -math.cos(yaw) * math.cos(pitch), math.sin(pitch)))
cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam")); sc.collection.objects.link(cam); sc.camera = cam
cam.data.type = "ORTHO"; cam.location = c + d * r * 4
cam.rotation_euler = (-d).to_track_quat("-Z", "Y").to_euler()
# fit: project the bounding box corners onto the camera plane
M = cam.matrix_world.inverted(); bpy.context.view_layer.update(); M = cam.matrix_world.inverted()
q = [M @ p for p in [Vector((x, y, z)) for x in (lo.x, hi.x) for y in (lo.y, hi.y) for z in (lo.z, hi.z)]]
w = max(max(v.x for v in q) - min(v.x for v in q), max(v.y for v in q) - min(v.y for v in q))
mx = (max(v.x for v in q) + min(v.x for v in q)) / 2; my = (max(v.y for v in q) + min(v.y for v in q)) / 2
cam.location = cam.matrix_world @ Vector((mx, my, 0)); cam.data.ortho_scale = w * 1.12
cam.data.clip_end = r * 20
for rot, e in (((math.radians(50), 0, math.radians(30)), 1.6), ((math.radians(60), 0, math.radians(200)), 0.5)):
    l = bpy.data.objects.new("sun", bpy.data.lights.new("sun", "SUN")); l.data.energy = e; l.rotation_euler = rot
    sc.collection.objects.link(l)
sc.world = bpy.data.worlds.new("w"); sc.world.use_nodes = True
sc.world.node_tree.nodes["Background"].inputs[0].default_value = (0.55, 0.52, 0.48, 1); sc.world.node_tree.nodes["Background"].inputs[1].default_value = 0.45
sc.render.engine = "BLENDER_EEVEE"; sc.render.film_transparent = True
sc.render.resolution_x = sc.render.resolution_y = 1024
sc.view_settings.view_transform = "Standard"
sc.render.filepath = out; bpy.ops.render.render(write_still=True); print("ICON", out)
