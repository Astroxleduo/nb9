import bpy
import math
import os
import shutil
from mathutils import Vector

scene = bpy.context.scene
cam = bpy.data.objects["Camera"]
pivot = bpy.data.objects["ST_Turntable"]

TOP = 0.2874
center = Vector((0, 0, TOP * 0.5))
fov_v = 2 * math.atan(18.0 / 85.0)
dist = (TOP * 1.30 / 2) / math.tan(fov_v / 2)
full_loc = center + Vector((dist * 0.40, -dist * 0.90, TOP * 0.06))
full_rot = (center - full_loc).to_track_quat('-Z', 'Y').to_euler()

# 拆解阶段取景：七层上移后总高约 0.47
EX_TOP = TOP + 0.18
exp_center = Vector((0, 0, EX_TOP * 0.52))
exp_dist = (EX_TOP * 1.20 / 2) / math.tan(fov_v / 2)
exp_loc = exp_center + Vector((exp_dist * 0.30, -exp_dist * 0.92, EX_TOP * 0.05))
exp_rot = (exp_center - exp_loc).to_track_quat('-Z', 'Y').to_euler()

panel_target = Vector((0.030, 0.0, 0.038))
panel_loc = panel_target + Vector((0.155, -0.055, 0.020))
panel_rot = (panel_target - panel_loc).to_track_quat('-Z', 'Y').to_euler()

# 覆盖相机关键帧：1/150 全身，270 拆解，360 推近面板
cam.location = full_loc
cam.rotation_euler = full_rot
cam.keyframe_insert("location", frame=1)
cam.keyframe_insert("rotation_euler", frame=1)
cam.keyframe_insert("location", frame=150)
cam.keyframe_insert("rotation_euler", frame=150)

cam.location = exp_loc
cam.rotation_euler = exp_rot
cam.keyframe_insert("location", frame=270)
cam.keyframe_insert("rotation_euler", frame=270)

cam.location = panel_loc
cam.rotation_euler = panel_rot
cam.keyframe_insert("location", frame=360)
cam.keyframe_insert("rotation_euler", frame=360)

# ---------- 保存 + 导出 ----------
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

# ---------- 三张预览 ----------
out = r"E:\GitRepositories\MetaCourseDesign\_tools\render"
scene.render.resolution_x = 900
scene.render.resolution_y = 1200
for f, name in ((150, "st_13_full.png"), (270, "st_13_explode.png"), (360, "st_13_panel.png")):
    scene.frame_set(f)
    scene.render.filepath = os.path.join(out, name)
    bpy.ops.render.render(write_still=True)

for src, dst in (("st_13_full.png", "silver_pagoda_full.png"),
                 ("st_13_explode.png", "silver_pagoda_explode.png"),
                 ("st_13_panel.png", "silver_pagoda_panel.png")):
    shutil.copyfile(os.path.join(out, src), os.path.join(root, dst))

meshes = [o for o in bpy.data.objects if o.type == 'MESH' and o.name.startswith("ST_")]
print("MESHES", len(meshes), "TRIS", sum(len(o.data.polygons) for o in meshes))
print("GLB", os.path.getsize(glb_path), "BLEND", os.path.getsize(blend_path))