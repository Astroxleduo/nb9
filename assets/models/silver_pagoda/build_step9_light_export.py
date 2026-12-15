import bpy
import math
import os
import shutil
from mathutils import Vector

scene = bpy.context.scene
out = r"E:\GitRepositories\MetaCourseDesign\_tools\render"
root = r"E:\GitRepositories\MetaCourseDesign\nb9\assets\models\silver_pagoda"

# ---------- 最终调光 ----------
world = scene.world
nt = world.node_tree
ramp = [n for n in nt.nodes if n.type == 'VALTORGB'][0]
ramp.color_ramp.elements[0].position = 0.0
ramp.color_ramp.elements[0].color = (0.26, 0.265, 0.275, 1)
ramp.color_ramp.elements[1].position = 1.0
ramp.color_ramp.elements[1].color = (0.86, 0.87, 0.88, 1)
nt.nodes["Background"].inputs["Strength"].default_value = 1.15

mat = bpy.data.materials["Silver_Pagoda"]
b = [n for n in mat.node_tree.nodes if n.type == 'BSDF_PRINCIPLED'][0]
b.inputs["Metallic"].default_value = 0.88
b.inputs["Roughness"].default_value = 0.28
b.inputs["Base Color"].default_value = (0.76, 0.775, 0.795, 1)

for nm, e in (("Key", 12.0), ("Fill", 4.0), ("Rim", 7.0)):
    o = bpy.data.objects.get(nm)
    if o:
        o.data.energy = e

scene.view_settings.exposure = -0.35
scene.render.resolution_x = 1200
scene.render.resolution_y = 1600
scene.cycles.samples = 160

rc = bpy.data.objects["RenderCam"]
cd = rc.data
cd.type = 'PERSP'
cd.lens = 85
cd.dof.use_dof = True
cd.dof.aperture_fstop = 8
scene.camera = rc

TOP = 0.2874
fov_v = 2 * math.atan(18.0 / 85.0)
dist = (TOP * 1.45 / 2) / math.tan(fov_v / 2)
center = Vector((0, 0, TOP * 0.50))

# 1. 全身
loc = center + Vector((dist * 0.24, -dist * 0.97, -TOP * 0.02))
rc.location = loc
rc.rotation_euler = (center - loc).to_track_quat('-Z', 'Y').to_euler()
cd.dof.focus_distance = dist
scene.render.filepath = os.path.join(out, "st_70_full.png")
bpy.ops.render.render(write_still=True)

# 2. 首层刻文面
target = Vector((0.030, 0.0, 0.038))
loc = target + Vector((0.105, -0.040, 0.010))
rc.location = loc
rc.rotation_euler = (target - loc).to_track_quat('-Z', 'Y').to_euler()
cd.dof.focus_distance = (target - loc).length
scene.render.filepath = os.path.join(out, "st_70_panel.png")
bpy.ops.render.render(write_still=True)

# 3. 拆解（临时错层，不动动画）
for i in range(1, 8):
    bpy.data.objects["Tier_%d" % i].location.z = (i - 1) * 0.030
bpy.context.view_layer.update()
EX_TOP = TOP + 0.18
exp_center = Vector((0, 0, EX_TOP * 0.52))
exp_dist = (EX_TOP * 1.10 / 2) / math.tan(fov_v / 2)
loc = exp_center + Vector((exp_dist * 0.22, -exp_dist * 0.96, EX_TOP * 0.02))
rc.location = loc
rc.rotation_euler = (exp_center - loc).to_track_quat('-Z', 'Y').to_euler()
cd.dof.focus_distance = exp_dist
scene.render.filepath = os.path.join(out, "st_70_explode.png")
bpy.ops.render.render(write_still=True)
for i in range(1, 8):
    bpy.data.objects["Tier_%d" % i].location.z = 0.0

# ---------- 恢复动画 ----------
for i in range(1, 8):
    e = bpy.data.objects["Tier_%d" % i]
    act = bpy.data.actions.get("Tier_%dAction" % i)
    if act:
        if e.animation_data is None:
            e.animation_data_create()
        e.animation_data.action = act
pivot = bpy.data.objects.get("ST_Turntable")
if pivot:
    act = bpy.data.actions.get("ST_TurntableAction")
    if act:
        if pivot.animation_data is None:
            pivot.animation_data_create()
        pivot.animation_data.action = act
scene.frame_set(1)

# ---------- 保存与导出 ----------
blend_path = os.path.join(root, "silver_pagoda.blend")
glb_path = os.path.join(root, "silver_pagoda.glb")
bpy.ops.wm.save_as_mainfile(filepath=blend_path)

bpy.ops.object.select_all(action='DESELECT')
for o in bpy.data.objects:
    if o.type == 'MESH' and o.name.startswith("ST_"):
        o.select_set(True)
bpy.ops.export_scene.gltf(filepath=glb_path, export_format='GLB', use_selection=True,
                          export_apply=True, export_yup=True)

for src, dst in (("st_70_full.png", "silver_pagoda_full.png"),
                 ("st_70_explode.png", "silver_pagoda_explode.png"),
                 ("st_70_panel.png", "silver_pagoda_panel.png")):
    shutil.copyfile(os.path.join(out, src), os.path.join(root, dst))

meshes = [o for o in bpy.data.objects if o.type == 'MESH' and o.name.startswith("ST_")]
print("MESHES", len(meshes), "TRIS", sum(len(o.data.polygons) for o in meshes))
print("GLB", os.path.getsize(glb_path), "BLEND", os.path.getsize(blend_path))