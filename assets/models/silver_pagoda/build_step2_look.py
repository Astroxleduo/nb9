import bpy
import math
import os
from mathutils import Vector

scene = bpy.context.scene
mat = bpy.data.materials["Silver_Pagoda"]
b = mat.node_tree.nodes["Principled BSDF"]
b.inputs["Base Color"].default_value = (0.52, 0.53, 0.55, 1)
b.inputs["Metallic"].default_value = 0.62
b.inputs["Roughness"].default_value = 0.40

soft = bpy.data.materials.get("SoftboxEmit")
if soft:
    for n in soft.node_tree.nodes:
        if n.type == 'EMISSION':
            n.inputs["Strength"].default_value = 0.55

for nm, e in (("Key", 10), ("Fill", 3), ("Rim", 6)):
    o = bpy.data.objects.get(nm)
    if o:
        o.data.energy = e

scene.view_settings.exposure = -0.35
scene.view_settings.view_transform = 'Standard'
scene.world.node_tree.nodes["Background"].inputs[0].default_value = (0.20, 0.21, 0.23, 1)
scene.world.node_tree.nodes["Background"].inputs[1].default_value = 0.22

cam = bpy.data.objects["Camera"]
cam.data.lens = 85
TOP = 0.2874
center = Vector((0, 0, TOP * 0.5))
fov_v = 2 * math.atan(18.0 / 85.0)
dist = (TOP * 1.30 / 2) / math.tan(fov_v / 2)
out = r"E:\GitRepositories\MetaCourseDesign\_tools\render"

cam.location = center + Vector((dist * 0.40, -dist * 0.90, TOP * 0.06))
cam.rotation_euler = (center - cam.location).to_track_quat('-Z', 'Y').to_euler()
scene.render.filepath = os.path.join(out, "st_07_full.png")
bpy.ops.render.render(write_still=True)

target = Vector((0, 0, TOP * 0.88))
cam.location = target + Vector((0.075, -0.155, 0.030))
cam.rotation_euler = (target - cam.location).to_track_quat('-Z', 'Y').to_euler()
scene.render.filepath = os.path.join(out, "st_07_top.png")
bpy.ops.render.render(write_still=True)
print("OK")