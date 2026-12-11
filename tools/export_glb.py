"""Export a model (a root object and its children) from a .blend to .glb for Ping Viewer.

    blender -b --factory-startup <file.blend> -P export_glb.py -- <root object> <out.glb>
"""
import bpy, sys
argv = sys.argv[sys.argv.index("--") + 1:]
root, out = argv[0], argv[1]
r = bpy.data.objects[root]
for o in bpy.data.objects: o.select_set(False)
r.hide_set(False); r.hide_render = False
for o in [r] + list(r.children_recursive): o.hide_set(False); o.select_set(True)
bpy.ops.export_scene.gltf(filepath=out, use_selection=True, export_format="GLB", export_yup=True)
print("GLB", out)
