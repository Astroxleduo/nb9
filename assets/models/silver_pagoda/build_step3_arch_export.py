import bpy
import math
import os
import shutil
from mathutils import Vector

scene = bpy.context.scene
coll = bpy.data.collections["ST_SilverPagoda"]
body1 = bpy.data.objects["ST_Tier1_Body"]

# ---------- 第一层正面与背面各开一个壶门 ----------
# 塔身底面半径与层高（与建模参数保持一致）
RB, H, Z0 = 0.0345, 0.050, 0.013
r_face = RB * math.cos(math.radians(30))

for idx, ang_deg in enumerate((30, 210), start=1):
    ang = math.radians(ang_deg)
    cx, cy = math.cos(ang) * r_face, math.sin(ang) * r_face
    bpy.ops.mesh.primitive_cube_add(size=1, location=(cx, cy, Z0 + 0.019))
    cutter = bpy.context.active_object
    cutter.name = "cut_arch_%d" % idx
    cutter.scale = (0.0065, 0.010, 0.0115)
    cutter.rotation_euler = (0, 0, ang)
    bpy.context.view_layer.objects.active = body1
    mod = body1.modifiers.new("Arch_%d" % idx, 'BOOLEAN')
    mod.operation = 'DIFFERENCE'
    mod.object = cutter
    mod.solver = 'EXACT'
    bpy.ops.object.modifier_apply(modifier=mod.name)
    bpy.data.objects.remove(cutter, do_unlink=True)

# ---------- 转台动画（15 秒 / 30fps） ----------
scene.render.fps = 30
scene.frame_start = 1
scene.frame_end = 450

pivot = bpy.data.objects.get("ST_Turntable")
if pivot is None:
    pivot = bpy.data.objects.new("ST_Turntable", None)
    pivot.empty_display_size = 0.06
    scene.collection.objects.link(pivot)

cam = bpy.data.objects["Camera"]
TOP = 0.2874
center = Vector((0, 0, TOP * 0.5))
fov_v = 2 * math.atan(18.0 / 85.0)
dist = (TOP * 1.30 / 2) / math.tan(fov_v / 2)
cam.parent = pivot
cam.location = center + Vector((dist * 0.40, -dist * 0.90, TOP * 0.06))
cam.rotation_euler = (center - cam.location).to_track_quat('-Z', 'Y').to_euler()

pivot.rotation_euler = (0, 0, 0)
pivot.keyframe_insert("rotation_euler", frame=1)
pivot.rotation_euler = (0, 0, math.radians(360))
pivot.keyframe_insert("rotation_euler", frame=451)
pivot.rotation_euler = (0, 0, 0)
scene.frame_set(1)

# ---------- 保存与导出 ----------
root = r"E:\GitRepositories\MetaCourseDesign\nb9\assets\models\silver_pagoda"
os.makedirs(root, exist_ok=True)
blend_path = os.path.join(root, "silver_pagoda.blend")
glb_path = os.path.join(root, "silver_pagoda.glb")
bpy.ops.wm.save_as_mainfile(filepath=blend_path)

bpy.ops.object.select_all(action='DESELECT')
for o in bpy.data.objects:
    if o.type == 'MESH' and o.name.startswith("ST_"):
        o.select_set(True)
bpy.ops.export_scene.gltf(filepath=glb_path, export_format='GLB', use_selection=True,
                          export_apply=True, export_yup=True)

out = r"E:\GitRepositories\MetaCourseDesign\_tools\render"
scene.render.filepath = os.path.join(out, "st_09_full.png")
bpy.ops.render.render(write_still=True)

target = Vector((0, 0, 0.045))
cam2_loc = target + Vector((0.075, -0.115, 0.020))
bpy.data.objects["Camera"].parent = None
bpy.data.objects["Camera"].location = cam2_loc
bpy.data.objects["Camera"].rotation_euler = (target - cam2_loc).to_track_quat('-Z', 'Y').to_euler()
scene.render.filepath = os.path.join(out, "st_09_base.png")
bpy.ops.render.render(write_still=True)

for src, dst in (("st_09_full.png", "silver_pagoda_full.png"),
                 ("st_09_base.png", "silver_pagoda_base.png")):
    s = os.path.join(out, src)
    if os.path.exists(s):
        shutil.copyfile(s, os.path.join(root, dst))

print("BODY1_TRIS", len(body1.data.polygons))
print("GLB", os.path.getsize(glb_path))