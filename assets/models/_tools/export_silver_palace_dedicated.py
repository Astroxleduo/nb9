"""从 annex 的 2026 银殿专属动画源文件只读导出 Unity 资产。

用法：
  blender.exe -b "银殿_爆炸拆解.blend" --python export_silver_palace_dedicated.py -- <out_dir>

输出（不覆盖旧版 silver_palace_explode.glb / silver_palace_explode_meta.json）：
  <out_dir>/silver_palace_explode_2026.glb
  <out_dir>/silver_palace_explode_2026_meta.json

新动画对应源文件 360 帧 / 30fps 专属动画（12.0s）：
  1–24 合体 → 22–132 分组延迟爆炸 → 132–246 全景停留
  → 242–292 上层屋盖体系二次外掀（clearance_vector）
  → 258–306 殿内银塔升起/逐层展开 + 258–360 银塔缓转约 115°
Unity 端 ExhibitDisassemblyController 新增对 clearance_vector / spin_y_deg 的支持；
时间轴以归一化 ef=(frame-1)/359 驱动（keyframes 1→0，360→1）。
"""
from __future__ import annotations

import json
import math
import os
import re
import sys

import bpy
from mathutils import Vector

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
if len(argv) < 1:
    raise SystemExit("用法: blender -b <blend> --python export_silver_palace_dedicated.py -- <out_dir>")
OUT_DIR = argv[0]
os.makedirs(OUT_DIR, exist_ok=True)

EXHIBIT_ID = "silver_palace"
SUFFIX = "_2026"
FPS = 30
FRAME_START = 1
FRAME_END = 360
TOTAL_FRAMES = 359.0  # (frame-1)/359 映射到 ef 0..1
DURATION = TOTAL_FRAMES / FPS  # 11.9667 s（360 帧 @30fps）
LIFT = 0.92
FAN = 0.054
ROT_TOTAL = math.radians(115.0)

GROUP_DELAY = {
    "屋脊与饰件": 0, "筒瓦垄": 4, "屋面": 9, "匾额": 11, "墙体与门窗": 12,
    "斗拱": 14, "立柱": 16, "额枋": 16, "幔幕": 18, "勾栏": 20, "须弥座台基": 24,
}
F_CLEAR0, F_CLEAR1 = 242, 292
CLEAR_GROUPS = ("屋面", "筒瓦垄", "屋脊与饰件", "额枋", "斗拱", "匾额", "墙体与门窗", "幔幕")
F_RISE0, F_RISE1 = 258, 306
F_ROT0, F_ROT1 = 258, 360


def nf(frame: float) -> float:
    return max(0.0, min(1.0, (float(frame) - FRAME_START) / TOTAL_FRAMES))


def to_gltf(v: Vector) -> list[float]:
    # Blender Z-up -> glTF Y-up: (x, y, z) -> (x, z, -y)
    return [round(float(v.x), 6), round(float(v.z), 6), round(float(-v.y), 6)]


def v3(val, default=(0.0, 0.0, 0.0)) -> Vector:
    if val is None:
        return Vector(default)
    try:
        return Vector((float(val[0]), float(val[1]), float(val[2])))
    except Exception:
        return Vector(default)


def clearance_extra(grp: str, base: Vector, ex: Vector) -> Vector:
    """与源动画 yd_animate.py 一致的阶段二屋盖外掀向量（Blender 世界坐标）。"""
    if grp not in CLEAR_GROUPS:
        return Vector((0, 0, 0))
    dirh = Vector((ex.x, ex.y, 0))
    if grp == "幔幕":
        if abs(base.x) < 0.25:
            return Vector((0.95, -0.75, -0.58))
        sgn = 1.0 if base.x > 0.25 else -1.0
        return Vector((sgn * 0.95, -0.72, -0.52))
    if grp == "匾额":
        return Vector((0.0, -0.55, -0.58))
    if grp == "墙体与门窗":
        if base.y < -0.35:
            return Vector((0.0, -1.12, -0.34))
        return Vector((0, 0, 0))
    if grp == "额枋":
        if abs(base.y) >= abs(base.x):
            sy = 1.0 if base.y >= 0 else -1.0
            return Vector((0.0, sy * 0.95, -0.58))
        sx = 1.0 if base.x >= 0 else -1.0
        return Vector((sx * 1.15, 0.0, -0.58))
    if dirh.length < 0.12:
        dirh = Vector((0.0, 1.0 if base.y >= 0.05 else -1.0, 0.0)) if abs(base.y) > 0.05 else Vector((0.0, 1.0, 0.0))
    dirh = dirh.normalized()
    if grp == "屋面":
        return dirh * 1.55 + Vector((0, 0, 0.58))
    if grp == "屋脊与饰件":
        return dirh * 1.35 + Vector((0, 0, 0.52))
    if grp == "筒瓦垄":
        return dirh * 1.05 + Vector((0, 0, 0.42))
    if grp == "斗拱":
        return dirh * 1.25 + Vector((0, 0, 0.30))
    return Vector((0, 0, 0))


def tier_index(name: str):
    if "一层" in name:
        return 1
    m = re.search(r"银塔_(\d)层", name)
    if m:
        return int(m.group(1))
    return None


def pagoda_rise(name: str) -> Vector:
    """与 yd_animate.py 一致的银塔升起向量；底座不动。"""
    if "底座" in name:
        return Vector((0, 0, 0))
    n = tier_index(name)
    if n is not None:
        extra = FAN * (n - 1)
    elif "塔刹" in name:
        extra = FAN * 6.6
    else:
        extra = 0.0
    return Vector((0.0, 0.0, LIFT + extra))


def clear_animation(obj):
    if obj.animation_data:
        obj.animation_data_clear()
    if obj.data and getattr(obj.data, "animation_data", None):
        obj.data.animation_data_clear()


def main():
    sc = bpy.context.scene
    sc.frame_set(1)
    bpy.context.view_layer.update()

    parts = [o for o in bpy.data.objects if o.type == "MESH" and o.get("qg_is_part")]
    parts.sort(key=lambda o: o.name)
    if not parts:
        raise RuntimeError("未找到 qg_is_part 部件")

    # 清除动画并回到装配态 base_loc；不保存源 blend
    for o in bpy.data.objects:
        if o not in parts:
            o.hide_set(True)
            continue
        clear_animation(o)
        o.hide_viewport = False
        o.hide_render = False
        o.hide_set(False)
        o.location = v3(o.get("qg_base_loc"), tuple(o.location)).copy()
    bpy.context.view_layer.update()

    group_stage = {}
    stage_id = 0
    parts_meta = []
    moving_count = 0
    clearance_count = 0
    spin_count = 0
    pagoda_count = 0
    pagoda_top = -1e9
    pagoda_base_xy = Vector((0, 0, 0))
    pagoda_names = []

    # 全包络（含爆炸、二次外掀与银塔升起后的近似范围）用于标注锚点
    mn = Vector((1e9, 1e9, 1e9))
    mx = Vector((-1e9, -1e9, -1e9))

    for o in parts:
        name = o.name
        grp = str(o.get("qg_group") or "")
        base = o.location.copy()
        ex = v3(o.get("qg_explode"), (0, 0, 0))
        tris = sum(len(p.vertices) - 2 for p in o.data.polygons)

        entry = {
            "name": name,
            "type": "mesh",
            "parent": None,
            "base_location": to_gltf(base),
            "tris": tris,
            "stage": group_stage.get(grp, None),
        }

        main_vec = Vector((0, 0, 0))
        extra_vec = Vector((0, 0, 0))
        spin_y = 0.0

        if grp == "殿内银塔":
            pagoda_count += 1
            pagoda_names.append(name)
            lift = pagoda_rise(name)
            extra_vec = lift
            if lift.length > 1e-6:
                entry.update({
                    "clearance_vector": to_gltf(lift),
                    "clearance_start": round(nf(F_RISE0), 6),
                    "clearance_width": round((F_RISE1 - F_RISE0) / TOTAL_FRAMES, 6),
                    "clearance_easing": "smoothstep",
                    # Blender 绕 +Z 正转 115° -> Unity 左手系绕 +Y 负转 115°
                    "spin_y_deg": round(-math.degrees(ROT_TOTAL), 4),
                    "spin_start": round(nf(F_ROT0), 6),
                    "spin_width": round((F_ROT1 - F_ROT0) / TOTAL_FRAMES, 6),
                    "spin_easing": "linear",
                })
                clearance_count += 1
                spin_count += 1
                # 最终位置用于包络
                final_pos = base + lift
                pagoda_top = max(pagoda_top, final_pos.z + 0.08)
                pagoda_base_xy = Vector((base.x, base.y, 0))
        else:
            if ex.length > 1e-6:
                if grp not in group_stage:
                    group_stage[grp] = stage_id
                    stage_id += 1
                delay = GROUP_DELAY.get(grp, 10)
                t0 = 22 + delay
                t1 = t0 + 80
                main_vec = ex
                entry.update({
                    "distance_vector": to_gltf(ex),
                    "distance_m": round(float(ex.length), 6),
                    "window_start": round(nf(t0), 6),
                    "window_width": round((t1 - t0) / TOTAL_FRAMES, 6),
                    "easing": "smoothstep",
                    "fit_rmse": 0.0,
                    "stage": group_stage[grp],
                })
                moving_count += 1
                extra = clearance_extra(grp, base, ex)
                if extra.length > 1e-4:
                    extra_vec = extra
                    entry.update({
                        "clearance_vector": to_gltf(extra),
                        "clearance_start": round(nf(F_CLEAR0), 6),
                        "clearance_width": round((F_CLEAR1 - F_CLEAR0) / TOTAL_FRAMES, 6),
                        "clearance_easing": "smoothstep",
                    })
                    clearance_count += 1

        # 更新所有部件的最终位置包络（含主爆炸与二次外掀/银塔升起）
        final = base + main_vec + extra_vec
        for corner in o.bound_box:
            w = Vector((o.matrix_world @ Vector(corner)))
            # matrix_world 可能含原点偏移；直接使用 base + 局部角点近似
            local = Vector(corner)
            p = final + local
            mn.x = min(mn.x, p.x); mn.y = min(mn.y, p.y); mn.z = min(mn.z, p.z)
            mx.x = max(mx.x, p.x); mx.y = max(mx.y, p.y); mx.z = max(mx.z, p.z)

        parts_meta.append(entry)

    center = (mn + mx) * 0.5
    size = mx - mn
    if pagoda_top < 0:
        pagoda_top = mx.z - 0.2

    # 标注锚点（glTF 本地坐标；Unity GltfToUnity 后落在专属动画高潮位置）
    anchors = [
        to_gltf(Vector((pagoda_base_xy.x, pagoda_base_xy.y, pagoda_top + 0.06))),
        to_gltf(Vector((mx.x * 0.58, center.y - size.y * 0.12, mx.z - size.z * 0.22))),
    ]
    labels_meta = [
        {"name": "LBL_1", "text": "上层屋盖二次外掀，为殿心让出视野",
         "anchor": anchors[0], "visible_when": "ef > 0.86 && label_visible"},
        {"name": "LBL_2", "text": "殿内银塔升起、逐层展开、缓转约 115°",
         "anchor": anchors[1], "visible_when": "ef > 0.86 && label_visible"},
    ]

    meta = {
        "exhibit": EXHIBIT_ID,
        "variant": "dedicated_2026",
        "variant_label": "2026 专属动画 · 银殿拆解 + 银塔升起旋转",
        "title": "南宋“天封塔地宫殿”铭银殿 · 2026 专属动画",
        "description": "2026 精修 461 件银殿专属动画：屋盖/斗栱/墙窗/立柱/勾栏/台基等按装配顺序错峰外移，上层屋盖二次外掀为殿心让出视野，随后殿内银塔升起、逐层展开并缓转约 115°。",
        "fact_note": "教学示意复刻；殿内银塔为独立馆藏文物的简化示意，非银殿本体构件；动画用于说明结构层次与展示关系，非文物实测。",
        "coordinate_system": {
            "units": "m", "up": "+Y(glTF)",
            "source_blender": "Z-up, exported export_yup=True",
        },
        "source_blend": "银殿_爆炸拆解.blend",
        "control_object": None,
        "animation": {
            "fps": FPS,
            "frame_start": FRAME_START,
            "frame_end": FRAME_END,
            "duration_sec": round(DURATION, 4),
            "keyframes": [
                {"frame": 1, "value": 0.0, "interpolation": "LINEAR"},
                {"frame": 360, "value": 1.0, "interpolation": "LINEAR"},
            ],
            "note": "专属动画以归一化时间 ef=(frame-1)/359 驱动：主爆炸 22–132 帧；屋盖二次外掀 242–292 帧；银塔升起 258–306 帧；银塔旋转 258–360 帧。",
        },
        "default_params": {
            "explode_factor": 0.0,
            "dist_scale": 1.0,
            "highlight_strength": 2.0,
            "label_visible": 1,
            "label_show_ef": 0.86,
            "highlight_show_ef": 0.90,
        },
        "parts": parts_meta,
        "highlights": [],
        "labels": labels_meta,
        "notes": "2026 银殿专属动画 T12 通用扩展格式：parts[*].base_location / distance_vector / clearance_vector 为 glTF 本地坐标（Y-up，米）；window_start/window_width 为主爆炸窗口，clearance_start/clearance_width 为二次位移窗口；spin_y_deg 为 Unity +Y 轴旋转总角度（线性 spin_start/spin_width）；ef 为归一化时间轴 0..1。",
    }

    meta_path = os.path.join(OUT_DIR, f"{EXHIBIT_ID}_explode{SUFFIX}_meta.json")
    with open(meta_path, "w", encoding="utf-8") as f:
        json.dump(meta, f, ensure_ascii=False, indent=2)

    # 导出 glb：只选 461 个部件，根级节点，不烘焙动画（动画由 Unity 实时驱动）
    bpy.ops.object.select_all(action="DESELECT")
    for o in parts:
        o.hide_viewport = False
        o.hide_set(False)
        o.select_set(True)
    bpy.context.view_layer.objects.active = parts[0]
    glb_path = os.path.join(OUT_DIR, f"{EXHIBIT_ID}_explode{SUFFIX}.glb")
    bpy.ops.export_scene.gltf(
        filepath=glb_path,
        export_format="GLB",
        use_selection=True,
        export_apply=True,
        export_materials="EXPORT",
        export_yup=True,
        export_animations=False,
        export_cameras=False,
        export_lights=False,
    )
    print(f"[SILVER_DEDICATED] parts={len(parts)} moving={moving_count} clearance={clearance_count} "
          f"spin={spin_count} pagoda={pagoda_count} stages={stage_id} "
          f"glb={glb_path} ({os.path.getsize(glb_path)} bytes) meta={meta_path}", flush=True)


if __name__ == "__main__":
    main()
