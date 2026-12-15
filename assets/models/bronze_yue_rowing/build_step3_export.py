import bpy
import math
import os

root = r"E:\GitRepositories\MetaCourseDesign\nb9\assets\models\bronze_yue_rowing"

# ---------- 1. 数据块改名，与物体同名 ----------
for o in bpy.data.objects:
    if o.type == 'MESH':
        o.data.name = o.name + "_mesh"

# ---------- 2. 转台：相机挂到空物体上绕 Z 转一圈（15 秒 / 30fps / 450 帧） ----------
scene = bpy.context.scene
scene.render.fps = 30
scene.frame_start = 1
scene.frame_end = 450

pivot = bpy.data.objects.get("Turntable")
if pivot is None:
    pivot = bpy.data.objects.new("Turntable", None)
    pivot.empty_display_type = 'PLAIN_AXES'
    pivot.empty_display_size = 0.05
    bpy.context.scene.collection.objects.link(pivot)

cam = bpy.data.objects["Camera"]
cam.data.type = 'PERSP'
cam.data.lens = 85
cam.parent = pivot
cam.matrix_parent_inverse = pivot.matrix_world.inverted()
cam.location = (0.0, -0.34, 0.085)
cam.rotation_euler = (math.radians(84), 0, 0)
cam.keyframe_insert("rotation_euler", frame=1)

pivot.rotation_euler = (0, 0, 0)
pivot.keyframe_insert("rotation_euler", frame=1)
pivot.rotation_euler = (0, 0, math.radians(360))
pivot.keyframe_insert("rotation_euler", frame=451)

# Blender 5 的分层 Action 不再暴露 action.fcurves，保持默认插值

scene.frame_set(1)

# ---------- 3. 保存并重新导出 ----------
blend_path = os.path.join(root, "bronze_yue_rowing.blend")
glb_path = os.path.join(root, "bronze_yue_rowing.glb")
bpy.ops.wm.save_as_mainfile(filepath=blend_path)

bpy.ops.object.select_all(action='DESELECT')
for o in bpy.data.objects:
    if o.type == 'MESH':
        o.select_set(True)
bpy.ops.export_scene.gltf(filepath=glb_path, export_format='GLB', use_selection=True,
                          export_apply=True, export_yup=True)

names = sorted(o.name for o in bpy.data.objects if o.type == 'MESH')
print("MESH_NAMES:", names)
print("SIZE_GLB:", os.path.getsize(glb_path))