# -*- coding: utf-8 -*-
"""从用户提供的 `assets/十二生肖雕塑.blend` 只读导出 12 件兽首 GLB。

只做读取、刚体变换（居中/缩放/绕 Z 旋转 180° 使正面朝 +Y）与导出；
不修改源 .blend（不保存），不建模、不精修、不减面。
用法：
    blender.exe -b assets/十二生肖雕塑.blend --python export_from_sculpture.py -- --out assets/models/yuanmingyuan_zodiac [--only rat] [--height 0.44]
"""
import bpy
import json
import math
import os
import sys
from mathutils import Matrix

# 由多视角小样识别出的 12 兽首对象映射（源文件无生肖命名）
MAPPING = {
    "rat":    {"object": "3d66-Editable_Poly-31475929-010", "zh": "鼠首", "index": 1},
    "ox":     {"object": "3d66-Editable_Poly-31475929-003", "zh": "牛首", "index": 2},
    "tiger":  {"object": "3d66-Editable_Poly-31475529-009", "zh": "虎首", "index": 3},
    "rabbit": {"object": "3d66-Editable_Poly-31475929-004", "zh": "兔首", "index": 4},
    "dragon": {"object": "3d66-Editable_Poly-31475529-002", "zh": "龙首", "index": 5},
    "snake":  {"object": "3d66-Editable_Poly-31475929-007", "zh": "蛇首", "index": 6},
    "horse":  {"object": "3d66-Editable_Poly-31475529-013", "zh": "马首", "index": 7},
    "goat":   {"object": "3d66-Editable_Poly-31475929-008", "zh": "羊首", "index": 8},
    "monkey": {"object": "3d66-Editable_Poly-31475529-006", "zh": "猴首", "index": 9},
    "rooster": {"object": "3d66-Editable_Poly-31475529-011", "zh": "鸡首", "index": 10},
    "dog":    {"object": "3d66-Editable_Poly-31475529-005", "zh": "狗首", "index": 11},
    "pig":    {"object": "3d66-Editable_Poly-31475929-012", "zh": "猪首", "index": 12},
}


def parse_args():
    argv = sys.argv
    args = argv[argv.index("--") + 1:] if "--" in argv else []
    opts = {"out": os.path.dirname(os.path.abspath(__file__)), "only": None, "height": 0.44}
    i = 0
    while i < len(args):
        if args[i] == "--out" and i + 1 < len(args):
            opts["out"] = args[i + 1]; i += 2
        elif args[i] == "--only" and i + 1 < len(args):
            opts["only"] = args[i + 1]; i += 2
        elif args[i] == "--height" and i + 1 < len(args):
            opts["height"] = float(args[i + 1]); i += 2
        else:
            i += 1
    return opts


def bbox_of_mesh(me):
    xs = [v.co.x for v in me.vertices]
    ys = [v.co.y for v in me.vertices]
    zs = [v.co.z for v in me.vertices]
    return (min(xs), min(ys), min(zs)), (max(xs), max(ys), max(zs))


def main():
    opts = parse_args()
    src_file = bpy.data.filepath
    if "十二生肖雕塑.blend" not in os.path.basename(src_file):
        raise RuntimeError("请以 assets/十二生肖雕塑.blend 作为 Blender 打开文件：当前=%r" % src_file)
    out_dir = os.path.abspath(opts["out"])
    os.makedirs(out_dir, exist_ok=True)
    animals = [opts["only"]] if opts["only"] else list(MAPPING.keys())
    manifest_path = os.path.join(out_dir, "sculpture_export_manifest.json")
    manifest = {}
    if os.path.exists(manifest_path):
        try:
            manifest = json.load(open(manifest_path, encoding="utf-8"))
        except Exception:
            manifest = {}

    scene = bpy.context.scene
    for animal in animals:
        info = MAPPING[animal]
        src = bpy.data.objects.get(info["object"])
        if src is None or src.type != "MESH":
            raise RuntimeError("源对象不存在/非网格：%s" % info["object"])
        src.data.calc_loop_triangles()
        src_tris = len(src.data.loop_triangles)
        me = src.data.copy()
        ob = bpy.data.objects.new("ZS_%s_Sculpt" % animal.capitalize(), me)
        scene.collection.objects.link(ob)
        # 烘焙源世界矩阵（含父级 Empty 变换）
        me.transform(src.matrix_world)
        # 源模型面部朝 -Y；绕 Z 旋转 180° 使正面朝 +Y
        me.transform(Matrix.Rotation(math.pi, 4, "Z"))
        mn, mx = bbox_of_mesh(me)
        raw_dim = [mx[i] - mn[i] for i in range(3)]
        raw_height = raw_dim[2]
        scale = opts["height"] / raw_height
        me.transform(Matrix.Scale(scale, 4))
        mn, mx = bbox_of_mesh(me)
        cx = (mn[0] + mx[0]) * 0.5
        cy = (mn[1] + mx[1]) * 0.5
        me.transform(Matrix.Translation((-cx, -cy, -mn[2])))
        me.update()
        ob.location = (0.0, 0.0, 0.0)
        ob.rotation_euler = (0.0, 0.0, 0.0)
        ob.scale = (1.0, 1.0, 1.0)

        # 只选中当前对象导出
        bpy.ops.object.select_all(action="DESELECT")
        ob.select_set(True)
        bpy.context.view_layer.objects.active = ob
        sub_dir = os.path.join(out_dir, animal)
        os.makedirs(sub_dir, exist_ok=True)
        glb_name = "zodiac_%s.glb" % animal
        glb_path = os.path.join(sub_dir, glb_name)
        bpy.ops.export_scene.gltf(
            filepath=glb_path,
            export_format="GLB",
            use_selection=True,
            export_yup=True,
            export_apply=False,
            export_materials="EXPORT",
            export_cameras=False,
            export_lights=False,
            export_animations=False,
        )
        bpy.data.objects.remove(ob, do_unlink=True)
        bpy.data.meshes.remove(me)

        dims = [round(mx[i] - mn[i], 4) for i in range(3)]
        mats = [ms.material.name if ms.material else None for ms in src.material_slots]
        manifest[animal] = {
            "zh": info["zh"], "index": info["index"], "source_object": info["object"],
            "glb": "%s/%s" % (animal, glb_name), "source_tris": src_tris, "height_m": opts["height"],
            "dimensions_xyz_m": dims, "scale": round(scale, 8),
            "source_raw_dim": [round(v, 2) for v in raw_dim],
            "materials": mats, "glb_bytes": os.path.getsize(glb_path),
        }
        print("EXPORTED", animal, "tris=%d" % src_tris, "dims=%s" % dims,
              "bytes=%d" % os.path.getsize(glb_path), "mats=%s" % mats, flush=True)

    manifest_path = os.path.join(out_dir, "sculpture_export_manifest.json")
    with open(manifest_path, "w", encoding="utf-8") as f:
        json.dump(manifest, f, ensure_ascii=False, indent=2)
    print("MANIFEST", manifest_path, "entries=%d" % len(manifest), flush=True)


if __name__ == "__main__":
    main()