import bpy
import math
import os
import shutil
from mathutils import Vector

scene = bpy.context.scene
scene.render.fps = 30
scene.frame_start = 1
scene.frame_end = 360

# ---------------- 面板材质（干净银面，无氧化噪点） ----------------
panel_mat = bpy.data.materials.get("Silver_Panel")
if panel_mat:
    bpy.data.materials.remove(panel_mat)
panel_mat = bpy.data.materials.new("Silver_Panel")
panel_mat.use_nodes = True
pb = panel_mat.node_tree.nodes["Principled BSDF"]
pb.inputs["Base Color"].default_value = (0.72, 0.735, 0.755, 1)
pb.inputs["Metallic"].default_value = 1.0
pb.inputs["Roughness"].default_value = 0.30

for o in bpy.data.objects:
    if o.type == 'MESH' and "_InsPanel" in o.name and "_Groove" not in o.name:
        o.data.materials.clear()
        o.data.materials.append(panel_mat)

# ---------------- 分组集合 ----------------
def ensure_coll(name):
    c = bpy.data.collections.get(name)
    if c is None:
        c = bpy.data.collections.new(name)
        scene.collection.children.link(c)
    return c


coll_base = ensure_coll("Base")
coll_finial = ensure_coll("Finial")
coll_chain = ensure_coll("Chains")
tier_colls = {i: ensure_coll("Tier_%d" % i) for i in range(1, 8)}

# 清空旧 ST_SilverPagoda 集合（只移出，不删对象）
old_coll = bpy.data.collections.get("ST_SilverPagoda")

def classify(name):
    if name.startswith("ST_Base"):
        return coll_base
    if name.startswith("ST_Finial"):
        return coll_finial
    if name.startswith("ST_Chain"):
        return coll_chain
    for i in range(1, 8):
        if name.startswith("ST_Tier%d_" % i):
            return tier_colls[i]
    return None


for o in list(bpy.data.objects):
    if o.type != 'MESH':
        continue
    if not o.name.startswith("ST_"):
        continue
    c = classify(o.name)
    if c is None:
        continue
    if old_coll and o.name in old_coll.objects:
        old_coll.objects.unlink(o)
    if o.name not in c.objects:
        c.objects.link(o)

# ---------------- 层级空物体（供拆件动画） ----------------
def make_empty(name, coll):
    e = bpy.data.objects.new(name, None)
    e.empty_display_type = 'PLAIN_AXES'
    e.empty_display_size = 0.03
    coll.objects.link(e)
    return e


tier_empties = {}
for i in range(1, 8):
    e = make_empty("Tier_%d" % i, tier_colls[i])
    tier_empties[i] = e

base_empty = make_empty("Base", coll_base)
finial_empty = make_empty("Finial", coll_finial)
chain_empty = make_empty("Chains", coll_chain)


def reparent(obj, parent):
    obj.parent = parent
    obj.matrix_parent_inverse = parent.matrix_world.inverted()


for o in list(scene.objects):
    if o.type != 'MESH' or not o.name.startswith("ST_"):
        continue
    if o.name.startswith("ST_Base"):
        reparent(o, base_empty)
    elif o.name.startswith("ST_Finial"):
        reparent(o, finial_empty)
    elif o.name.startswith("ST_Chain"):
        reparent(o, chain_empty)
    else:
        for i in range(1, 8):
            if o.name.startswith("ST_Tier%d_" % i):
                reparent(o, tier_empties[i])
                break

# 塔刹与垂链挂到第七层空物体上，随顶层一起拆出
reparent(finial_empty, tier_empties[7])
reparent(chain_empty, tier_empties[7])

# ---------------- 动画：转台 → 分层 → 复位推近 ----------------
# 1–150 帧（0–5s）转台；150–270（5–9s）逐层上移；270–360（9–12s）复位并推近
pivot = bpy.data.objects.get("ST_Turntable")
if pivot is None:
    pivot = make_empty("ST_Turntable", scene.collection)

cam = bpy.data.objects["Camera"]
cam.parent = pivot
cam.matrix_parent_inverse = pivot.matrix_world.inverted()

TOP = 0.2874
center = Vector((0, 0, TOP * 0.5))
fov_v = 2 * math.atan(18.0 / 85.0)
dist = (TOP * 1.30 / 2) / math.tan(fov_v / 2)
full_loc = center + Vector((dist * 0.40, -dist * 0.90, TOP * 0.06))
full_rot = (center - full_loc).to_track_quat('-Z', 'Y').to_euler()

panel_target = Vector((0.030, 0.0, 0.038))
panel_loc = panel_target + Vector((0.155, -0.055, 0.020))
panel_rot = (panel_target - panel_loc).to_track_quat('-Z', 'Y').to_euler()

# 转台关键帧
pivot.rotation_euler = (0, 0, 0)
pivot.keyframe_insert("rotation_euler", frame=1)
pivot.rotation_euler = (0, 0, math.radians(360))
pivot.keyframe_insert("rotation_euler", frame=150)
pivot.rotation_euler = (0, 0, math.radians(360))
pivot.keyframe_insert("rotation_euler", frame=360)

# 各层 Z 错开 0.03m
for i, e in tier_empties.items():
    off = (i - 1) * 0.030
    e.location = (0, 0, 0)
    e.keyframe_insert("location", frame=1)
    e.keyframe_insert("location", frame=150)
    e.location = (0, 0, off)
    e.keyframe_insert("location", frame=270)
    e.location = (0, 0, 0)
    e.keyframe_insert("location", frame=360)

# 相机关键帧
cam.location = full_loc
cam.rotation_euler = full_rot
cam.keyframe_insert("location", frame=1)
cam.keyframe_insert("rotation_euler", frame=1)
cam.keyframe_insert("location", frame=270)
cam.keyframe_insert("rotation_euler", frame=270)
cam.location = panel_loc
cam.rotation_euler = panel_rot
cam.keyframe_insert("location", frame=360)
cam.keyframe_insert("rotation_euler", frame=360)

scene.frame_set(1)

# ---------------- 保存与导出 ----------------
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

# 出两张预览：第 1 帧全身、第 360 帧推近
scene.render.resolution_x = 900
scene.render.resolution_y = 1200
out = r"E:\GitRepositories\MetaCourseDesign\_tools\render"
scene.frame_set(1)
scene.render.filepath = os.path.join(out, "st_11_full.png")
bpy.ops.render.render(write_still=True)
scene.frame_set(360)
scene.render.filepath = os.path.join(out, "st_11_panel.png")
bpy.ops.render.render(write_still=True)
scene.frame_set(1)

meshes = [o for o in bpy.data.objects if o.type == 'MESH' and o.name.startswith("ST_")]
print("MESHES", len(meshes), "TRIS", sum(len(o.data.polygons) for o in meshes))
print("GLB", os.path.getsize(glb_path), "BLEND", os.path.getsize(blend_path))