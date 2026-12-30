"""从 modeling_2026 的爆炸拆解 .blend 导出 Unity 实时拆解资产（读源文件、不改源文件）。

用法：
  blender.exe -b <爆炸拆解.blend> --python export_modeling2026_explode.py -- <id> <out_dir> [suffix]

输出：
  <out_dir>/<id>_explode<suffix>.glb
  <out_dir>/<id>_explode<suffix>_meta.json（--suffix 默认空；Unity 直接读 <id>_explode_meta.json / <id>_explode.glb）

约定与 Unity ExhibitDisassemblyController 一致：
  - 仅导出可拆解部件网格（排除 00_展陈环境 / 光蕊·茶汤·露珠演绎件），全部部件为根级节点；
  - 装配态位置取源 blend 的 wg_base_loc / qg_base_loc 自定义属性，爆炸位移取 wg_explode / qg_explode；
  - 坐标：Blender Z-up → glTF Y-up，to_gltf = (x, z, -y)；Unity 端 GltfToUnity = (-x, y, z)；
  - 每件记录 distance_vector / window_start / window_width / easing，由 explode_factor 统一驱动；
  - 动画时间轴统一为 360 帧 @30fps（12s）：1–30 合体、30–210 展开、210–270 停留、270–330 复位、330–360 收尾。
"""
from __future__ import annotations

import json
import math
import os
import sys

import bpy
from mathutils import Vector

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
if len(argv) < 2:
    raise SystemExit("用法: blender -b <blend> --python export_modeling2026_explode.py -- <id> <out_dir> [suffix]")
EXHIBIT_ID, OUT_DIR = argv[0], argv[1]
SUFFIX = argv[2] if len(argv) > 2 else ""
os.makedirs(OUT_DIR, exist_ok=True)

FPS = 30
FRAME_START = 1
FRAME_360 = 360
DURATION = 12.0

CONFIG = {
    "sedan_chair": {
        "title": "清末民初·万工轿",
        "description": "2026 精修版万工轿爆炸拆解：基座、轿身框架、彩绘玻璃、戏台人物、流苏宫灯、三层屋檐楼阁、五亭主亭、莲座宝顶与轿杆按装配顺序错峰外移。",
        "fact_note": "教学示意性三维模型；拆解展示用于说明结构层次与装配关系，不代表文物真实可拆工艺。",
        "group_delays": {
            "01_基座": 0.00, "02_轿身框架": 0.04, "13_轿杆": 0.08,
            "03_玻璃彩绘": 0.14, "05_流苏宫灯": 0.18, "04_戏台与人物": 0.24,
            "06_一层屋檐": 0.30, "07_二层楼阁": 0.36, "08_二层屋檐": 0.44,
            "09_三层楼阁": 0.50, "10_三层屋檐": 0.58, "11_五亭主亭": 0.66,
            "12_莲座宝顶": 0.80,
        },
        "window_width": 0.47,
        "window_span": 0.30,
        "exclude_groups": set(),
        "labels": ["五亭牌楼与莲座宝顶：逐层升起", "花板、彩绘玻璃与轿杆：分层外移"],
    },
    "qiangong_bed": {
        "title": "清·千工床（甬式朱金木雕拔步床）",
        "description": "2026 精修版千工床爆炸拆解：绢画栏杆、挂饰、床盖、正面挂面、立柱、围屏窗格、内部陈设与底座按装配顺序错峰外移。",
        "fact_note": "教学示意性三维模型；拆解展示用于说明结构层次与装配关系，不代表文物真实可拆工艺。",
        "group_delays": {
            "绢画与栏杆": 0, "挂饰": 2, "床盖": 3, "正面挂面": 5,
            "床身立柱": 7, "围屏窗格": 9, "内部陈设": 11, "底座": 12,
        },
        "window_width": 0.62,
        "window_span": 0.34,
        "exclude_groups": set(),
        "labels": ["床盖与正面挂面：朱金木雕分段拆装", "围屏、立柱与底座：框架围合关系"],
    },
    "celadon_lotus_cup_saucer": {
        "title": "唐·越窑青瓷荷叶形带托茶盏（结构分区示意）",
        "description": "2026 精修版荷叶带托茶盏结构分区：五瓣莲盏先绽、花口沿与压棱外移，盏底盏心升起；荷叶、叶脉、卷边展叶，托心与托底、托圈足向下分离。",
        "fact_note": "教学示意性三维模型；瓷盏与托为一体烧造，本拆解为结构分区示意，不代表文物可真实拆开。",
        "group_delays": {
            "盏瓣·外": 5, "盏瓣·内": 8, "花口沿": 3, "压棱": 10,
            "圈足": 12, "盏底": 13, "盏心": 13, "叶脉": 14, "卷边": 16,
            "荷叶": 17, "托心": 20, "托底": 22, "托圈足": 24,
        },
        "window_width": 0.44,
        "window_span": 0.54,
        "exclude_groups": {"光蕊(演绎)", "茶汤(演绎)", "露珠(演绎)"},
        "labels": ["五瓣莲盏：结构分区外展示意", "荷叶托：叶脉、卷边与托底分层"],
    },
}
if EXHIBIT_ID not in CONFIG:
    raise SystemExit(f"未配置的展品 id: {EXHIBIT_ID}")
CFG = CONFIG[EXHIBIT_ID]


def to_gltf(v: Vector) -> list[float]:
    # Blender Z-up → glTF Y-up（export_yup=True 对应）：(x, y, z) -> (x, z, -y)
    return [round(float(v.x), 6), round(float(v.z), 6), round(float(-v.y), 6)]


def vec3_prop(obj, key):
    val = obj.get(key)
    if val is None:
        return None
    try:
        return Vector((float(val[0]), float(val[1]), float(val[2])))
    except Exception:
        return None


def part_flag(obj) -> bool:
    return obj.type == "MESH" and bool(obj.get("wg_is_part") or obj.get("qg_is_part"))


def group_of(obj) -> str:
    return str(obj.get("wg_group") or obj.get("qg_group") or "")


def base_of(obj) -> Vector:
    return vec3_prop(obj, "wg_base_loc") or vec3_prop(obj, "qg_base_loc") or obj.location.copy()


def explode_of(obj, group: str) -> Vector:
    ex = vec3_prop(obj, "wg_explode") or vec3_prop(obj, "qg_explode") or Vector((0.0, 0.0, 0.0))
    if EXHIBIT_ID == "celadon_lotus_cup_saucer":
        base = base_of(obj)
        bl = math.hypot(base.x, base.y)
        rad = Vector((base.x / bl, base.y / bl, 0.0)) if bl > 1e-6 else Vector((1.0, 0.0, 0.0))
        if group == "压棱":
            return rad * 0.36 + Vector((0.0, 0.0, 0.16))
        if group == "叶脉":
            return rad * 0.375 + Vector((0.0, 0.0, -0.075))
        if group == "卷边":
            return rad * 0.385 + Vector((0.0, 0.0, -0.068))
    return ex


def window_for(group: str):
    delays = CFG["group_delays"]
    span = float(CFG["window_span"])
    width = float(CFG["window_width"])
    if EXHIBIT_ID == "qiangong_bed":
        d = float(delays.get(group, 6))
        start = (d / 12.0) * span
    elif EXHIBIT_ID == "celadon_lotus_cup_saucer":
        d = float(delays.get(group, 12))
        start = (d / 24.0) * span
    else:
        d = float(delays.get(group, 0.2))
        start = min(0.92, d) * span
    start = max(0.0, min(0.90, start))
    width = max(0.08, min(width, 1.0 - start))
    return round(start, 4), round(width, 4)


def clear_animation(obj):
    if obj.animation_data:
        obj.animation_data_clear()
    if obj.data and getattr(obj.data, "animation_data", None):
        obj.data.animation_data_clear()


def main():
    sc = bpy.context.scene
    sc.frame_set(1)
    bpy.context.view_layer.update()

    parts = []
    for o in bpy.data.objects:
        if not part_flag(o):
            continue
        grp = group_of(o)
        if grp in CFG["exclude_groups"]:
            continue
        parts.append(o)
    parts.sort(key=lambda o: o.name)
    if not parts:
        raise RuntimeError("没有找到可导出部件")

    # 只保留部件，排除环境/灯光/相机/文字；根级导出，装配态位置 = base_loc
    for o in list(bpy.data.objects):
        if o not in parts:
            o.hide_set(True)
            continue
        clear_animation(o)
        o.hide_viewport = False
        o.hide_render = False
        o.hide_set(False)
        o.location = base_of(o).copy()

    bpy.context.view_layer.update()

    # 统计装配态与全爆炸包络（Blender 世界坐标，用于标注锚点）
    mn = Vector((1e9, 1e9, 1e9))
    mx = Vector((-1e9, -1e9, -1e9))
    for o in parts:
        base = o.location.copy()
        ex = explode_of(o, group_of(o))
        for corner in o.bound_box:
            w = o.matrix_world @ Vector(corner)
            p1 = w
            p2 = w + ex
            for p in (p1, p2):
                mn.x = min(mn.x, p.x); mn.y = min(mn.y, p.y); mn.z = min(mn.z, p.z)
                mx.x = max(mx.x, p.x); mx.y = max(mx.y, p.y); mx.z = max(mx.z, p.z)
    size = mx - mn
    center = (mn + mx) * 0.5

    # 部件元数据
    parts_meta = []
    moving_count = 0
    stage_id = 0
    group_stage = {}
    for o in parts:
        grp = group_of(o)
        base = o.location.copy()
        ex = explode_of(o, grp)
        entry = {
            "name": o.name,
            "type": "mesh",
            "parent": None,
            "base_location": to_gltf(base),
            "tris": sum(len(p.vertices) - 2 for p in o.data.polygons),
        }
        if ex.length > 1e-6:
            ws, ww = window_for(grp)
            if grp not in group_stage:
                group_stage[grp] = stage_id
                stage_id += 1
            entry.update({
                "distance_vector": to_gltf(ex),
                "distance_m": round(float(ex.length), 6),
                "window_start": ws,
                "window_width": ww,
                "easing": "smoothstep",
                "fit_rmse": 0.0,
                "stage": group_stage[grp],
            })
            moving_count += 1
        else:
            entry["stage"] = None
        parts_meta.append(entry)

    # 标注锚点（glTF 本地坐标；落在爆炸包络的上部/两侧）
    label_anchors = [
        to_gltf(Vector((center.x - size.x * 0.32, center.y - size.y * 0.30, mx.z - size.z * 0.10))),
        to_gltf(Vector((center.x + size.x * 0.32, center.y + size.y * 0.30, center.z + size.z * 0.16))),
    ]
    labels_meta = [
        {"name": f"LBL_{i + 1}", "text": txt, "anchor": label_anchors[i],
         "visible_when": "ef > 0.84 && label_visible"}
        for i, txt in enumerate(CFG["labels"])
    ]

    meta = {
        "exhibit": EXHIBIT_ID,
        "title": CFG["title"],
        "description": CFG["description"],
        "fact_note": CFG["fact_note"],
        "coordinate_system": {
            "units": "m", "up": "+Y(glTF)",
            "source_blender": "Z-up, exported export_yup=True",
        },
        "source_blend": os.path.basename(bpy.data.filepath),
        "control_object": None,
        "animation": {
            "fps": FPS,
            "frame_start": FRAME_START,
            "frame_end": FRAME_360,
            "duration_sec": DURATION,
            "keyframes": [
                {"frame": 1, "value": 0.0, "interpolation": "LINEAR"},
                {"frame": 30, "value": 0.0, "interpolation": "LINEAR"},
                {"frame": 210, "value": 1.0, "interpolation": "LINEAR"},
                {"frame": 270, "value": 1.0, "interpolation": "BEZIER"},
                {"frame": 330, "value": 0.0, "interpolation": "LINEAR"},
                {"frame": 360, "value": 0.0, "interpolation": "LINEAR"},
            ],
        },
        "default_params": {
            "explode_factor": 0.0,
            "dist_scale": 1.0,
            "highlight_strength": 2.0,
            "label_visible": 1,
            "label_show_ef": 0.84,
            "highlight_show_ef": 0.88,
        },
        "parts": parts_meta,
        "highlights": [],
        "labels": labels_meta,
        "notes": "由 modeling_2026 爆炸拆解 .blend 导出的 T12 通用格式：parts[*].base_location/distance_vector 为 glTF 本地坐标（Y-up，米）；window_start/window_width 为 explode_factor 归一化窗口；easing ∈ {ease_out, smoothstep, linear, ease_in}。",
    }
    meta_path = os.path.join(OUT_DIR, f"{EXHIBIT_ID}_explode{SUFFIX}_meta.json")
    with open(meta_path, "w", encoding="utf-8") as f:
        json.dump(meta, f, ensure_ascii=False, indent=2)

    # 导出 glb：只选部件、根级节点、不烘焙动画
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
    print(f"[EXPLODE] {EXHIBIT_ID}: parts={len(parts)} moving={moving_count} stages={stage_id} "
          f"glb={glb_path} ({os.path.getsize(glb_path)} bytes) meta={meta_path}", flush=True)


if __name__ == "__main__":
    main()
