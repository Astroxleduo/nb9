#!/usr/bin/env python
# -*- coding: utf-8 -*-
"""T12 · 将 T11 可拆解装配 blend 导出为 Unity 实时拆解资产：
  <id>_explode.glb  +  <id>_explode_meta.json
用法（Blender 5.3 无头，打开对应 *_explode.blend）：
  blender.exe -b <id>_explode.blend --python export_explode_unity.py -- <id> <PREFIX> <dir>
说明：
  - 不改 blend / 原 glb / 渲染图；只读 blend，写 glb + meta；
  - 遍历所有部件/层级空物体，采样 explode_factor 0→1 拟合窗口与缓动（ease_out/smoothstep/linear/ease_in），
    记录局部 base/delta（glTF Y-up 坐标），供 Unity ExhibitDisassemblyController 实时驱动；
  - HL_* 高亮节点一并导出（glb 中可见），meta 标记 highlight，由 Unity 按 ef>0.90 控制显隐；
  - 标注 LBL_* 文本写入 meta labels（不导出文字网格）。
"""
from __future__ import annotations
import bpy, sys, os, json, math
from mathutils import Vector

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
ID, PREFIX, OUTDIR = argv[0], argv[1], argv[2]
SUFFIX = argv[3] if len(argv) > 3 else ""  # 可选：精修版后缀，如 _refined；默认空保持原行为
os.makedirs(OUTDIR, exist_ok=True)

NOTES = {
    "silver_palace": ("南宋·镂银天封塔地宫（银殿）", "建筑构件按真实装配叠装，展示台基、立柱、斗栱、屋顶、匾额与风铃的层级关系。"),
    "silver_pagoda": ("南宋·「绍兴十四年」铭银塔", "七层六角银塔：塔刹（相轮五重/宝珠/垂链）先升，Tier7→Tier2 逐层错开升起；首层刻文面高亮；层数固定七层、形制固定六角。"),
    "sedan_chair": ("清末民初·万工轿", "四级拆解：五座牌楼与魁星 +Z 升起；16 块轿檐花板沿法线顺时针错峰外移（排穗随移再追加）；四面围板/12 片彩绘玻璃外移与四角龙头斜出；轿杠沿 ±Y 抽出。"),
    "bamboo_deer_cup": ("清·竹圆雕卧鹿衔芝杯", "一器分区：鹿首沿头颈方向前移并抬升、灵芝再上抬、内壁银箔沿杯腔轴 +Z 抽出；杯腔/银箔背面/牧山印高亮。"),
    "celadon_chicken_ewer": ("西晋·越窑提梁人物鸡头壶（结构分区示意，非实际装配）", "一体铸造、盘口无盖（无器盖）；按功能分区展示鸡首流、提梁、双系、壶身连续内腔与约 4 mm 壁厚断面；不表示文物可真实拆开。"),
}
FACT_NOTES = {
    "celadon_chicken_ewer": "一体铸造、盘口无盖（无器盖）；本装配为结构分区示意，非实际装配；不得写「可拆卸」。",
}
# 可由 build 脚本通过控制对象自定义属性覆盖的显隐阈值（旧资产无此属性时保持原默认）
_CTRL_TMP = None
for _o in bpy.data.objects:
    if _o.name.endswith("EXPLODE_CTRL"):
        _CTRL_TMP = _o; break
LABEL_SHOW_EF = float(_CTRL_TMP.get("label_show_ef", 0.86)) if _CTRL_TMP is not None else 0.86
HL_SHOW_EF = float(_CTRL_TMP.get("highlight_show_ef", 0.90)) if _CTRL_TMP is not None else 0.90


def to_gltf(v):
    return [float(v.x), float(v.z), float(-v.y)]


def hex_from_array(val):
    try:
        r, g, b = [float(x) for x in val[:3]]
        if max(r, g, b) <= 1.0 + 1e-4:
            return "#%02X%02X%02X" % (round(r * 255), round(g * 255), round(b * 255))
    except Exception:
        pass
    return "#FFB300"


def serial(v):
    if hasattr(v, "__len__") and not isinstance(v, str):
        try:
            return [float(x) for x in v]
        except Exception:
            return list(v)
    if isinstance(v, (int, float, str, bool)) or v is None:
        return v
    try:
        return float(v)
    except Exception:
        return str(v)


# ---- locate control
ctrl = None
for o in bpy.data.objects:
    if o.name.endswith("EXPLODE_CTRL") and o.name.startswith(PREFIX):
        ctrl = o; break
if ctrl is None:
    for o in bpy.data.objects:
        if "EXPLODE_CTRL" in o.name:
            ctrl = o; break
if ctrl is None:
    raise RuntimeError("EXPLODE_CTRL not found")

# ---- keyframes / timeline (before muting action)
def all_fcurves(act):
    try:
        return list(act.fcurves)
    except Exception:
        out = []
        for layer in act.layers:
            for strip in layer.strips:
                for bag in strip.channelbags:
                    out.extend(list(bag.fcurves))
        return out

keyframes = []
if ctrl.animation_data and ctrl.animation_data.action:
    for fc in all_fcurves(ctrl.animation_data.action):
        if "explode_factor" in fc.data_path:
            keyframes = [{"frame": round(float(k.co.x), 3), "value": round(float(k.co.y), 5), "interpolation": k.interpolation} for k in fc.keyframe_points]
            break
scene = bpy.context.scene
fps = int(scene.render.fps or 30)
frame_start = int(scene.frame_start); frame_end = int(scene.frame_end)

# mute action to control custom property manually (drivers still evaluate)
old_action = None
if ctrl.animation_data:
    old_action = ctrl.animation_data.action
    ctrl.animation_data.action = None

# ---- collect model objects (mesh + needed parent empties)
EXCLUDE_PREFIX = ("LBL", "LDR")
def is_model_mesh(o):
    if o.type != 'MESH':
        return False
    if any(o.name.startswith(p) for p in EXCLUDE_PREFIX):
        return False
    if o.name.endswith("_BG") or o.name == "Studio_Ground":
        return False
    return o.name.startswith(PREFIX) or o.name.startswith("HL_")

meshes = [o for o in bpy.data.objects if is_model_mesh(o)]
if not meshes:
    raise RuntimeError("no model meshes found")
parents = set()
for o in meshes:
    p = o.parent
    while p is not None:
        if p.type == 'EMPTY' and p is not ctrl:
            parents.add(p)
        p = p.parent
# also include relevant moving empties (e.g. ST Tier_N even if empty parent of meshes already captured)
for o in bpy.data.objects:
    if o.type == 'EMPTY' and o is not ctrl and o.parent is not None and o.parent.type == 'EMPTY':
        pass
export_objs = list(meshes) + list(parents)
print(f"[export] {ID}: meshes={len(meshes)} parents={len(parents)}", flush=True)

# identify location-driven objects
def has_location_driver(o):
    if not o.animation_data:
        return False
    for fc in o.animation_data.drivers:
        dp = fc.data_path
        if dp == "location" or dp.startswith("location["):
            return True
    return False

moving = []
for o in export_objs:
    if has_location_driver(o):
        # ensure at least one driver actually changes value; we'll sample
        moving.append(o)
print(f"[export] {ID}: moving_nodes={len(moving)}", flush=True)

# ---- sample local locations at ef=0..1 (21 steps)
STEPS = 20
samples = {o.name: [] for o in moving}
for i in range(STEPS + 1):
    ctrl["explode_factor"] = i / STEPS
    ctrl.update_tag()
    for o in moving:
        o.update_tag()
    dg = bpy.context.evaluated_depsgraph_get(); dg.update()
    for o in moving:
        samples[o.name].append(o.evaluated_get(dg).location.copy())

# base location for all export objs at ef=0 (evaluated local location)
ctrl["explode_factor"] = 0.0
ctrl.update_tag()
for o in export_objs:
    o.update_tag()
dg = bpy.context.evaluated_depsgraph_get(); dg.update()
base_loc = {o.name: o.evaluated_get(dg).location.copy() for o in export_objs}

# ---- easing fit
EASINGS = {
    "linear": lambda t: t,
    "ease_out": lambda t: 1.0 - (1.0 - t) ** 2.0,
    "ease_in": lambda t: t * t,
    "smoothstep": lambda t: t * t * (3.0 - 2.0 * t),
}
ef_grid = [i / STEPS for i in range(STEPS + 1)]

def fit_part(name):
    pts = samples[name]
    base = pts[0]; end = pts[-1]
    delta = end - base
    d2 = delta.length_squared
    if d2 < 1e-12:
        return None
    prog = []
    for p in pts:
        val = (p - base).dot(delta) / d2
        prog.append(max(0.0, min(1.0, val)))
    if max(prog) < 0.01:
        return None
    best = (1e9, "linear", 0.0, 1.0)
    for ename, fn in EASINGS.items():
        for s in [x * 0.05 for x in range(0, 20)]:
            for w in [x * 0.05 for x in range(2, 21)]:
                err = 0.0
                for ef, pv in zip(ef_grid, prog):
                    t = max(0.0, min(1.0, (ef - s) / w))
                    err += (fn(t) - pv) ** 2
                if err < best[0]:
                    best = (err, ename, s, w)
    err, ename, s, w = best
    return {"distance_vector": to_gltf(delta), "distance_m": float(delta.length), "window_start": round(s, 3),
            "window_width": round(w, 3), "easing": ename, "fit_rmse": round(math.sqrt(err / (STEPS + 1)), 4)}

# ---- meta parts
parts_meta = []
hl_meta = []
for o in export_objs:
    if o.type == 'MESH':
        entry = {"name": o.name, "type": "mesh", "parent": o.parent.name if o.parent else None,
                 "base_location": to_gltf(base_loc[o.name]),
                 "tris": sum(len(p.vertices) - 2 for p in o.data.polygons)}
        fit = fit_part(o.name) if o.name in samples else None
        if fit:
            entry.update(fit)
        if "STAGE" in o.keys():
            entry["stage"] = int(o["STAGE"])
        elif "CE_STAGE" in o.keys() and int(o["CE_STAGE"]) >= 0:
            entry["stage"] = int(o["CE_STAGE"])
        elif "SC_STAGE" in o.keys() and int(o["SC_STAGE"]) >= 0:
            entry["stage"] = int(o["SC_STAGE"])
        else:
            entry["stage"] = None
        if "ST_DELAY" in o.keys():
            entry["seq_delay"] = float(o["ST_DELAY"])
        elif "CE_DELAY" in o.keys():
            entry["seq_delay"] = float(o["CE_DELAY"])
        elif "SC_DELAY" in o.keys():
            entry["seq_delay"] = float(o["SC_DELAY"])
        elif "BD_DELAY" in o.keys():
            entry["seq_delay"] = float(o["BD_DELAY"])
        if "CE_AXIS" in o.keys():
            ax = str(o["CE_AXIS"])
            dval = float(o.get("CE_DIST", 0.0))
            entry["axis"] = ("+" if dval >= 0 else "-") + ax if abs(dval) > 1e-9 else None
        elif "DIST_Z" in o.keys() and abs(float(o["DIST_Z"])) > 1e-9:
            entry["axis"] = "+Z" if float(o["DIST_Z"]) >= 0 else "-Z"
        parts_meta.append(entry)
        if o.name.startswith("HL_"):
            hl_meta.append({"name": o.name, "visible_when": f"ef > {HL_SHOW_EF:.2f}", "material": (o.data.materials[0].name if o.data.materials else None)})
    else:
        entry = {"name": o.name, "type": "empty", "parent": o.parent.name if o.parent else None,
                 "base_location": to_gltf(base_loc[o.name])}
        fit = fit_part(o.name) if o.name in samples else None
        if fit:
            entry.update(fit)
        if "STAGE" in o.keys():
            entry["stage"] = int(o["STAGE"])
        elif "CE_STAGE" in o.keys() and int(o["CE_STAGE"]) >= 0:
            entry["stage"] = int(o["CE_STAGE"])
        elif "SC_STAGE" in o.keys() and int(o["SC_STAGE"]) >= 0:
            entry["stage"] = int(o["SC_STAGE"])
        else:
            entry["stage"] = None
        if "ST_DELAY" in o.keys():
            entry["seq_delay"] = float(o["ST_DELAY"])
        elif "CE_DELAY" in o.keys():
            entry["seq_delay"] = float(o["CE_DELAY"])
        elif "SC_DELAY" in o.keys():
            entry["seq_delay"] = float(o["SC_DELAY"])
        elif "BD_DELAY" in o.keys():
            entry["seq_delay"] = float(o["BD_DELAY"])
        if "CE_AXIS" in o.keys():
            ax = str(o["CE_AXIS"])
            dval = float(o.get("CE_DIST", 0.0))
            entry["axis"] = ("+" if dval >= 0 else "-") + ax if abs(dval) > 1e-9 else None
        elif "DIST_Z" in o.keys() and abs(float(o["DIST_Z"])) > 1e-9:
            entry["axis"] = "+Z" if float(o["DIST_Z"]) >= 0 else "-Z"
        parts_meta.append(entry)

# ---- labels from FONT objects
labels_meta = []
for o in bpy.data.objects:
    if o.type == 'FONT' and o.name.startswith("LBL_"):
        try:
            txt = o.data.body
        except Exception:
            txt = o.name
        labels_meta.append({"name": o.name, "text": txt, "anchor": to_gltf(o.matrix_world.translation),
                            "visible_when": f"ef > {LABEL_SHOW_EF:.2f} && label_visible"})

# ---- highlights hidden at rest, temporarily unhide for glTF export
for o in export_objs:
    if o.animation_data:
        for fc in list(o.animation_data.drivers):
            if 'hide' in fc.data_path:
                try:
                    fc.mute = True
                except Exception:
                    pass
    o.hide_render = False
    o.hide_viewport = False
    o.hide_set(False)

# restore ef=0 & update; keep location drivers active so base pose is exported
ctrl["explode_factor"] = 0.0
ctrl.update_tag()
for o in export_objs:
    o.update_tag()
bpy.context.evaluated_depsgraph_get().update()

# ---- deliverables meta
cn, desc = NOTES.get(ID, (ID, ""))
defaults = {}
for k in ctrl.keys():
    if k == "_RNA_UI":
        continue
    v = ctrl[k]
    if k == "highlight_rgb":
        defaults[k] = hex_from_array(v) if hasattr(v, "__len__") and not isinstance(v, str) else serial(v)
    else:
        defaults[k] = serial(v)

meta = {
    "exhibit": ID,
    "title": cn,
    "description": desc,
    "fact_note": FACT_NOTES.get(ID, "教学示意性三维模型；拆解展示用于说明结构层次与装配关系，不代表文物真实可拆工艺。"),
    "coordinate_system": {"units": "m", "up": "+Y(glTF)", "source_blender": "Z-up, exported export_yup=True"},
    "source_blend": os.path.basename(bpy.data.filepath),
    "control_object": ctrl.name,
    "animation": {"fps": fps, "frame_start": frame_start, "frame_end": frame_end,
                  "duration_sec": round((frame_end - frame_start) / float(fps), 3),
                  "keyframes": keyframes},
    "default_params": defaults,
    "parts": parts_meta,
    "highlights": hl_meta,
    "labels": labels_meta,
    "notes": "parts[*].distance_vector/base_location 为 glTF 本地坐标（Y-up，米）；window_start/window_width 为 explode_factor 归一化窗口；easing ∈ {ease_out, smoothstep, linear, ease_in}。",
}
if "missing_features" in ctrl.keys():
    meta["missing_features"] = str(ctrl["missing_features"])
meta_path = os.path.join(OUTDIR, f"{ID}_explode{SUFFIX}_meta.json")
with open(meta_path, "w", encoding="utf-8") as f:
    json.dump(meta, f, ensure_ascii=False, indent=2)
print("META", meta_path, flush=True)

# ---- export glb (model nodes only, no camera/lights/labels, no baked animation)
bpy.ops.object.select_all(action='DESELECT')
for o in export_objs:
    try:
        o.hide_viewport = False
        o.hide_set(False)
        o.select_set(True)
    except Exception as ex:
        print("WARN select", o.name, ex, flush=True)
bpy.context.view_layer.objects.active = export_objs[0]
glb_path = os.path.join(OUTDIR, f"{ID}_explode{SUFFIX}.glb")
bpy.ops.export_scene.gltf(filepath=glb_path, export_format='GLB', use_selection=True,
                          export_apply=True, export_materials='EXPORT', export_yup=True,
                          export_animations=False, export_cameras=False, export_lights=False)
print("EXPORTED", glb_path, len(export_objs), "objects", flush=True)