#!/usr/bin/env python
# -*- coding: utf-8 -*-
"""NB9 · T18-2 精修版 · celadon_chicken_ewer 越窑提梁人物鸡头壶 结构分区/拆解展示装配（另存 *_refined*）

运行（打开原始 blend，另存 *_explode.blend，不覆盖原 glb/三张原图）：
  blender.exe -b celadon_chicken_ewer.blend --python build_explode.py
  blender.exe -b celadon_chicken_ewer.blend --python build_explode.py -- --render

说明：
  - 一体铸造、盘口无盖：禁止虚构器盖；本装配为「结构分区示意，非实际装配」，不得写「可拆卸」。
  - 原单网格 CW_Chicken_Ewer（27,880 三角面）按连通分量 + 功能分区拆为 CE_* 部件，不删面、不减面。
  - 位移全驱动器，唯一手 K 是 CE_EXPLODE_CTRL.explode_factor；360 帧 @ 30 fps（12 s）。
  - T18-2 精修：三阶段窗口收紧 + 同层 SEQ_DELAY 错峰（鸡首组颈/头/喙/眼、双系内外），展开段 LINEAR、停留 2.2 s、复位 BEZIER；
    另存 *_explode_refined.blend（本地忽略）与 4 张 celadon_chicken_ewer_refined_*.png，不覆盖 T11 原产物。
"""
from __future__ import annotations
import bpy, bmesh, math, os, sys, json, argparse
from mathutils import Vector, Matrix, Euler

HERE = os.path.dirname(os.path.abspath(__file__))
MSYH = r"C:\Windows\Fonts\msyh.ttc"
CTRL_NAME = "CE_EXPLODE_CTRL"


def srgb(hexstr: str):
    h = hexstr.lstrip("#")
    c = [int(h[i:i + 2], 16) / 255.0 for i in (0, 2, 4)]
    return tuple((x / 12.92) if x <= 0.04045 else ((x + 0.055) / 1.055) ** 2.4 for x in c) + (1.0,)


# ------------------------------------------------------------------ geometry helpers
def new_mesh_obj(name, verts, faces, mat, collection, smooth=True):
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata(verts, [], faces)
    mesh.update()
    obj = bpy.data.objects.new(name, mesh)
    collection.objects.link(obj)
    if mat is not None:
        mesh.materials.append(mat)
    if smooth:
        for p in mesh.polygons:
            p.use_smooth = True
    return obj


def make_annulus(name, center, normal, r_out, r_in, mat, collection, seg=14, offset=0.0):
    """Flat low-poly annulus (for 4 mm wall section patch / cavity rim highlight)."""
    c = Vector(center); n = Vector(normal).normalized()
    hint = Vector((0, 0, 1)) if abs(n.z) < 0.9 else Vector((1, 0, 0))
    u = n.cross(hint).normalized(); v = n.cross(u).normalized()
    c = c + n * offset
    verts = []; faces = []
    for j in range(seg):
        a = 2 * math.pi * j / seg
        d = u * math.cos(a) + v * math.sin(a)
        verts.append(c + d * r_out)
        verts.append(c + d * r_in)
    for j in range(seg):
        j2 = (j + 1) % seg
        faces.append((2 * j, 2 * j2, 2 * j2 + 1, 2 * j + 1))
    return new_mesh_obj(name, verts, faces, mat, collection, smooth=False)


def merge_mesh_parts(name, parts, mat, collection):
    """parts = list of (verts, faces) with local lists; merged into a single object."""
    all_v = []; all_f = []
    for v, f in parts:
        base = len(all_v)
        all_v.extend([tuple(x) for x in v])
        all_f.extend([tuple(i + base for i in face) for face in f])
    return new_mesh_obj(name, all_v, all_f, mat, collection, smooth=False)


def make_tube(name, p0, p1, r, mat, collection, seg=6):
    p0 = Vector(p0); p1 = Vector(p1); d = (p1 - p0)
    if d.length < 1e-7:
        return None
    n = d.normalized(); hint = Vector((0, 0, 1)) if abs(n.z) < 0.9 else Vector((1, 0, 0))
    u = n.cross(hint).normalized(); v = n.cross(u).normalized()
    verts = []; faces = []
    for p in (p0, p1):
        for j in range(seg):
            a = 2 * math.pi * j / seg
            verts.append(p + (u * math.cos(a) + v * math.sin(a)) * r)
    for j in range(seg):
        j2 = (j + 1) % seg
        faces.append((j, j2, seg + j2, seg + j))
    return new_mesh_obj(name, verts, faces, mat, collection, smooth=False)


# ------------------------------------------------------------------ material helpers
def make_biscuit_section_material():
    mat = bpy.data.materials.new("M_Celadon_Section_Biscuit")
    mat.use_nodes = True
    b = mat.node_tree.nodes.get("Principled BSDF")
    b.inputs["Base Color"].default_value = srgb("#C8B79A")
    b.inputs["Metallic"].default_value = 0.0
    b.inputs["Roughness"].default_value = 0.78
    return mat


def make_highlight_material(ctrl):
    mat = bpy.data.materials.new("M_Highlight_CE")
    mat.use_nodes = True
    nt = mat.node_tree; b = nt.nodes.get("Principled BSDF")
    b.inputs["Base Color"].default_value = srgb("#1E1509")
    b.inputs["Metallic"].default_value = 0.0
    b.inputs["Roughness"].default_value = 0.4
    emis_col = b.inputs.get("Emission Color") or b.inputs.get("Emission")
    emis_str = b.inputs.get("Emission Strength")
    base = srgb("#FFB300")
    if emis_col is not None:
        emis_col.default_value = (base[0] * 0.36, base[1] * 0.36, base[2] * 0.36, 1.0)
    if emis_str is not None:
        emis_str.default_value = 2.0
        drv = emis_str.driver_add("default_value")
        drv.driver.type = 'SCRIPTED'
        drv.driver.expression = "hs * (1.0 if ef > 0.88 else 0.0)"
        v = drv.driver.variables.new(); v.name = "hs"; v.type = 'SINGLE_PROP'
        v.targets[0].id = ctrl; v.targets[0].data_path = '["highlight_strength"]'
        v = drv.driver.variables.new(); v.name = "ef"; v.type = 'SINGLE_PROP'
        v.targets[0].id = ctrl; v.targets[0].data_path = '["explode_factor"]'
    return mat


def make_label_dark_material():
    mat = bpy.data.materials.new("M_Label_Dark_CE")
    mat.use_nodes = True
    b = mat.node_tree.nodes.get("Principled BSDF")
    b.inputs["Base Color"].default_value = srgb("#10161C")
    b.inputs["Metallic"].default_value = 0.0
    b.inputs["Roughness"].default_value = 0.9
    return mat


def make_text_material():
    mat = bpy.data.materials.new("M_Label_Text_CE")
    mat.use_nodes = True
    b = mat.node_tree.nodes.get("Principled BSDF")
    b.inputs["Base Color"].default_value = srgb("#F4EBDA")
    b.inputs["Metallic"].default_value = 0.0
    b.inputs["Roughness"].default_value = 0.5
    emis_col = b.inputs.get("Emission Color") or b.inputs.get("Emission")
    emis_str = b.inputs.get("Emission Strength")
    if emis_col is not None:
        emis_col.default_value = srgb("#F4EBDA")
    if emis_str is not None:
        emis_str.default_value = 0.6
    return mat


def make_leader_material():
    mat = bpy.data.materials.new("M_Leader_Amber_CE")
    mat.use_nodes = True
    b = mat.node_tree.nodes.get("Principled BSDF")
    b.inputs["Base Color"].default_value = srgb("#FFB300")
    b.inputs["Metallic"].default_value = 0.0
    b.inputs["Roughness"].default_value = 0.4
    emis_col = b.inputs.get("Emission Color") or b.inputs.get("Emission")
    emis_str = b.inputs.get("Emission Strength")
    if emis_col is not None:
        emis_col.default_value = srgb("#FFB300")
    if emis_str is not None:
        emis_str.default_value = 1.2
    return mat


# ------------------------------------------------------------------ original mesh splitting
def components_of(mesh):
    n = len(mesh.vertices)
    adj = [[] for _ in range(n)]
    for e in mesh.edges:
        a, b = e.vertices
        adj[a].append(b); adj[b].append(a)
    seen = [False] * n; comps = []
    for i in range(n):
        if seen[i]:
            continue
        stack = [i]; seen[i] = True; comp = []
        while stack:
            x = stack.pop(); comp.append(x)
            for y in adj[x]:
                if not seen[y]:
                    seen[y] = True; stack.append(y)
        comps.append(comp)
    return comps


def extract_faces(src_mesh, name, face_indices, collection):
    """Copy src mesh, keep only face_indices via bmesh (preserves UVs, materials, smooth flags)."""
    new_me = src_mesh.copy()
    new_me.name = name
    bm = bmesh.new(); bm.from_mesh(new_me)
    bm.faces.ensure_lookup_table()
    keep = set(face_indices)
    kill = [f for f in bm.faces if f.index not in keep]
    if kill:
        bmesh.ops.delete(bm, geom=kill, context='FACES')
    bm.to_mesh(new_me); bm.free()
    new_me.update()
    ob = bpy.data.objects.new(name, new_me)
    collection.objects.link(ob)
    return ob


# ------------------------------------------------------------------ drivers
def add_var(driver, name, id_obj, path):
    v = driver.variables.new(); v.name = name; v.type = 'SINGLE_PROP'
    v.targets[0].id = id_obj; v.targets[0].data_path = path


def add_move_driver(obj, axis_idx, dist, stage, ctrl, delay=0.0, window=0.28):
    """T18 精修：location_axis = dist * dist_scale * ease_out(clamp((ef - (stage*stage_delay*0.025 + delay)) / window, 0, 1))"""
    expr = (f"{dist:.6f} * ds * (1.0 - (1.0 - min(max((ef - (st * sd * 0.025 + dl)) / ww, 0.0), 1.0)) ** 2.0)")
    fc = obj.driver_add("location", axis_idx)
    drv = fc.driver; drv.type = 'SCRIPTED'; drv.expression = expr
    add_var(drv, "ef", ctrl, '["explode_factor"]')
    add_var(drv, "ds", ctrl, '["dist_scale"]')
    add_var(drv, "sd", ctrl, '["stage_delay"]')
    add_var(drv, "st", obj, '["CE_STAGE"]')
    add_var(drv, "dl", obj, '["CE_DELAY"]')
    add_var(drv, "ww", obj, '["CE_WINDOW"]')


def add_visibility_driver(obj, prop, ctrl, expr, extra_vars=()):
    fc = obj.driver_add(prop)
    drv = fc.driver; drv.type = 'SCRIPTED'; drv.expression = expr
    add_var(drv, "ef", ctrl, '["explode_factor"]')
    for nm, pth in extra_vars:
        add_var(drv, nm, ctrl, pth)


def add_highlight_visibility(obj, ctrl):
    for prop in ("hide_render", "hide_viewport"):
        add_visibility_driver(obj, prop, ctrl, "0.0 if ef > 0.88 else 1.0")


def add_label_visibility(obj, ctrl):
    for prop in ("hide_render", "hide_viewport"):
        add_visibility_driver(obj, prop, ctrl, "0.0 if (ef > 0.84 and vis > 0.5) else 1.0",
                              [("vis", '["label_visible"]')])


# ------------------------------------------------------------------ main build
def build():
    scene = bpy.context.scene
    src_obj = bpy.data.objects.get("CW_Chicken_Ewer")
    if src_obj is None or src_obj.type != 'MESH':
        raise RuntimeError("CW_Chicken_Ewer mesh not found in opened blend")
    me = src_obj.data
    original_faces = len(me.polygons)
    original_tris = sum(len(p.vertices) - 2 for p in me.polygons)
    print(f"[orig] faces={original_faces} tris={original_tris} verts={len(me.vertices)}", flush=True)

    # collections
    col_parts = bpy.data.collections.new("CE_Parts")
    col_section = bpy.data.collections.new("CE_Section")
    col_hl = bpy.data.collections.new("CE_Highlight")
    col_labels = bpy.data.collections.new("CE_Label")
    col_cam = bpy.data.collections.new("CE_Camera")
    for c in (col_parts, col_section, col_hl, col_labels, col_cam):
        scene.collection.children.link(c)

    # control empty
    ctrl = bpy.data.objects.new(CTRL_NAME, None)
    ctrl.empty_display_size = 0.03
    col_parts.objects.link(ctrl)
    ctrl["explode_factor"] = 0.0
    ctrl["stage_count"] = 3
    ctrl["stage_delay"] = 12.0
    ctrl["speed"] = 0.35
    ctrl["dist_scale"] = 1.0
    ctrl["hold_time"] = 2.2
    ctrl["reset_time"] = 2.2
    ctrl["reset_ease"] = "ease_in_out"
    ctrl["highlight_rgb"] = "#FFB300"
    ctrl["highlight_strength"] = 2.0
    ctrl["label_visible"] = 1
    ctrl["label_offset"] = 0.0
    ctrl["label_show_ef"] = 0.84
    ctrl["highlight_show_ef"] = 0.88
    ctrl["fact_note"] = "一体铸造、盘口无盖（无器盖）；本装配为结构分区示意，非实际装配；不得写「可拆卸」。"
    ctrl["missing_features"] = "器盖：无（盘口、一体铸造；禁止虚构器盖）；提梁人物贴塑：本轮未补（无粗糙几何充数，保留原曲柄）；颈部羽毛/肉垂：本轮未补"
    ctrl["note"] = "结构分区示意，非实际装配；盘口无盖；不得写可拆卸（T18-2 精修版）"

    # connected components of original mesh
    comps = components_of(me)
    comps.sort(key=lambda c: -len(c))
    vert_comp = [-1] * len(me.vertices)
    for ci, c in enumerate(comps):
        for vi in c:
            vert_comp[vi] = ci
    comp_meta = []
    for ci, c in enumerate(comps):
        pts = [me.vertices[i].co for i in c]
        ctr = sum(pts, Vector()) / len(pts)
        mn = Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts)))
        mx = Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
        comp_meta.append((ci, c, ctr, mn, mx, len(c)))

    # classify each component
    comp_part = {}
    for ci, c, ctr, mn, mx, nv in comp_meta:
        if ci == 0:
            part = "CE_Body"
        elif abs(ctr.x) < 0.02 and abs(ctr.y) < 0.02 and mx.z < 0.03:
            part = "CE_Body"  # 平底圈足 merge into body (fixed)
        elif abs(ctr.y) > 0.06:
            part = "CE_Lug_01" if ctr.y > 0 else "CE_Lug_02"
        elif ctr.z > 0.192 and abs(ctr.x) < 0.02:
            part = "CE_Mouth_Rim"
        elif ctr.x < -0.01:
            part = "CE_Handle"
        elif ctr.x > 0.045:
            if ctr.x > 0.085:
                part = "CE_Beak"
            elif ctr.z > 0.170:
                part = "CE_Comb"
            elif abs(ctr.y) > 0.005 and nv > 100:
                part = "CE_Eye_L" if ctr.y > 0 else "CE_Eye_R"
            elif ctr.z >= 0.146:
                part = "CE_Spout_Head"
            else:
                part = "CE_Spout_Neck"
        else:
            part = "CE_Body"
        comp_part[ci] = part

    # assign original faces to parts
    face_part = {}
    for p in me.polygons:
        ci = vert_comp[p.vertices[0]]
        face_part[p.index] = comp_part[ci]

    # split body comp faces into outer body + inner continuous cavity
    cavity_faces = []
    body_outer_faces = []
    for fi, part in face_part.items():
        if part != "CE_Body":
            continue
        p = me.polygons[fi]; c = p.center
        r = math.hypot(c.x, c.y)
        radial = Vector((c.x, c.y, 0.0))
        radial = radial.normalized() if radial.length > 1e-6 else Vector((0, 0, 1))
        dot = p.normal.dot(radial)
        if c.z > 0.012 and r > 0.008 and r < 0.074 and dot < -0.25:
            cavity_faces.append(fi)
        else:
            body_outer_faces.append(fi)
    print(f"[split] cavity_faces={len(cavity_faces)} body_outer={len(body_outer_faces)} total_body={len(cavity_faces)+len(body_outer_faces)}", flush=True)
    if not cavity_faces:
        raise RuntimeError("CE_Cavity inner faces not detected")

    part_faces = {k: [] for k in ("CE_Body", "CE_Cavity", "CE_Mouth_Rim", "CE_Spout_Neck", "CE_Spout_Head",
                                  "CE_Comb", "CE_Beak", "CE_Eye_L", "CE_Eye_R", "CE_Handle", "CE_Lug_01", "CE_Lug_02")}
    for fi, part in face_part.items():
        if part == "CE_Body":
            continue
        part_faces[part].append(fi)
    part_faces["CE_Body"] = body_outer_faces
    part_faces["CE_Cavity"] = cavity_faces

    # create part objects (preserve UV/material via mesh copy)
    parts = {}
    for pname, flist in part_faces.items():
        if not flist:
            raise RuntimeError(f"empty part {pname}")
        ob = extract_faces(me, pname, flist, col_parts)
        parts[pname] = ob
    # remove source object (mesh copies already hold all faces; original data block left unused)
    bpy.data.objects.remove(src_obj, do_unlink=True)

    # stage / displacement definition
    # stage 0 = spout +X 0.04; stage 1 = handle +Z 0.06; stage 2 = lugs ±Y 0.025
    # (stage, axis_idx, distance, seq_delay)
    stage_map = {
        "CE_Spout_Neck": (0, 0, 0.04, 0.000), "CE_Spout_Head": (0, 0, 0.04, 0.015),
        "CE_Comb": (0, 0, 0.04, 0.035), "CE_Beak": (0, 0, 0.04, 0.025),
        "CE_Eye_L": (0, 0, 0.04, 0.030), "CE_Eye_R": (0, 0, 0.04, 0.030),
        "CE_Handle": (1, 2, 0.06, 0.000),
        "CE_Lug_01": (2, 1, 0.025, 0.000), "CE_Lug_02": (2, 1, -0.025, 0.020),
    }
    for pname, ob in parts.items():
        ob.location = (0.0, 0.0, 0.0)
        if pname in stage_map:
            stage, axis, dist, delay = stage_map[pname]
            ob["CE_STAGE"] = stage
            ob["CE_DELAY"] = delay
            ob["CE_WINDOW"] = 0.28
            ob["CE_AXIS"] = "XYZ"[axis]
            ob["CE_DIST"] = dist
            ob["CE_ROLE"] = "moving"
            add_move_driver(ob, axis, dist, stage, ctrl, delay=delay, window=0.28)
        else:
            ob["CE_STAGE"] = -1
            ob["CE_DIST"] = 0.0
            ob["CE_ROLE"] = "fixed"

    # keyframe explode_factor (unique hand-K channel) — T18-2 refined timing
    # 1-30 0；30-204 LINEAR 0→1；204-270=1(2.2s 停留)；270-336 BEZIER 1→0(2.2s 复位)；336-360=0
    for fr, val in ((1, 0.0), (30, 0.0), (204, 1.0), (270, 1.0), (336, 0.0), (360, 0.0)):
        ctrl["explode_factor"] = val
        ctrl.keyframe_insert(data_path='["explode_factor"]', frame=fr)
    act = ctrl.animation_data.action
    fcs = []
    try:
        fcs = list(act.fcurves)
    except Exception:
        # Blender 5.x layered action fallback
        for layer in act.layers:
            for strip in layer.strips:
                for bag in strip.channelbags:
                    fcs.extend(list(bag.fcurves))
    for fc in fcs:
        if 'explode_factor' in fc.data_path:
            for kp in fc.keyframe_points:
                fr = round(kp.co.x)
                if fr in (1, 30, 204, 336):
                    kp.interpolation = 'LINEAR'
                elif fr == 270:
                    kp.interpolation = 'BEZIER'
                    kp.handle_left_type = 'AUTO_CLAMPED'; kp.handle_right_type = 'AUTO_CLAMPED'
                elif fr == 360:
                    kp.interpolation = 'CONSTANT'

    # materials for section / highlight / labels
    mat_biscuit = make_biscuit_section_material()
    mat_hl = make_highlight_material(ctrl)
    mat_label_bg = make_label_dark_material()
    mat_text = make_text_material()
    mat_leader = make_leader_material()

    # section patches (浅色胎质 4mm 壁厚断面) fixed on body side at seams; shown only after split side moves
    section_specs = [
        ("Spout", (0.0660, 0.0, 0.1320), (0.98, 0.0, 0.20), 0.0110, 0.0066, 0.12),
        ("Handle_Bottom", (-0.0665, 0.0, 0.1240), (-0.99, 0.0, 0.14), 0.0078, 0.0036, 0.36),
        ("Handle_Top", (-0.0288, 0.0, 0.1800), (-0.99, 0.0, 0.16), 0.0075, 0.0033, 0.36),
        ("Lug_01", (0.0, 0.0605, 0.1535), (0.0, 1.0, 0.0), 0.0092, 0.0050, 0.70),
        ("Lug_02", (0.0, -0.0605, 0.1535), (0.0, -1.0, 0.0), 0.0092, 0.0050, 0.70),
    ]
    sec_objs = []; hl_sec_objs = []
    for tag, ctr, nrm, ro, ri, thresh in section_specs:
        so = make_annulus("CE_Section_" + tag, ctr, nrm, ro, ri, mat_biscuit, col_section, seg=14)
        add_visibility_driver(so, "hide_render", ctrl, f"0.0 if ef > {thresh:.3f} else 1.0")
        add_visibility_driver(so, "hide_viewport", ctrl, f"0.0 if ef > {thresh:.3f} else 1.0")
        sec_objs.append(so)
        ho = make_annulus("HL_Section_" + tag, ctr, nrm, ro * 1.06, ri * 0.94, mat_hl, col_hl, seg=14, offset=0.0008)
        add_highlight_visibility(ho, ctrl)
        hl_sec_objs.append(ho)

    # cavity rim highlight ring (low poly) + label
    hl_rim = make_annulus("HL_Cavity_Rim", (0.0, 0.0, 0.2138), (0.0, 0.0, 1.0), 0.0502, 0.0458, mat_hl, col_hl, seg=28, offset=0.0006)
    add_highlight_visibility(hl_rim, ctrl)

    # ---------------- camera ----------------
    cam_data = bpy.data.cameras.new("CE_CAM")
    cam_data.lens = 85.0; cam_data.sensor_width = 36.0
    ce_cam = bpy.data.objects.new("CE_CAM", cam_data)
    col_cam.objects.link(ce_cam)
    scene.camera = ce_cam

    cam_keys = [
        (1,   (0.300, -0.820, 0.380), (0.020, 0.000, 0.118)),
        (30,  (0.460, -0.720, 0.400), (0.020, 0.000, 0.118)),
        (90,  (0.470, -0.900, 0.445), (0.040, 0.000, 0.132)),
        (150, (0.390, -1.060, 0.505), (0.015, 0.000, 0.145)),
        (204, (0.330, -1.180, 0.550), (0.015, 0.000, 0.150)),
        (234, (0.455, -1.030, 0.305), (0.022, 0.000, 0.160)),
        (270, (0.425, -0.995, 0.292), (0.022, 0.000, 0.160)),
        (300, (0.385, -0.925, 0.385), (0.020, 0.000, 0.140)),
        (336, (0.305, -0.800, 0.386), (0.018, 0.000, 0.120)),
        (360, (0.300, -0.820, 0.380), (0.020, 0.000, 0.118)),
    ]
    prev_e = None
    for fr, loc, tgt in cam_keys:
        ce_cam.location = Vector(loc)
        quat = (Vector(tgt) - Vector(loc)).to_track_quat('-Z', 'Y')
        eul = quat.to_euler('XYZ', prev_e) if prev_e is not None else quat.to_euler('XYZ')
        ce_cam.rotation_euler = eul; prev_e = eul.copy()
        ce_cam.keyframe_insert("location", frame=fr)
        ce_cam.keyframe_insert("rotation_euler", frame=fr)
    for fc in (ce_cam.animation_data.action.fcurves if hasattr(ce_cam.animation_data.action, 'fcurves') and ce_cam.animation_data.action.fcurves else []):
        for kp in fc.keyframe_points:
            kp.interpolation = 'BEZIER'; kp.handle_left_type = 'AUTO_CLAMPED'; kp.handle_right_type = 'AUTO_CLAMPED'

    # ---------------- labels ----------------
    font = bpy.data.fonts.load(MSYH) if os.path.exists(MSYH) else None

    def add_label(name, text, loc, target=None, size=0.017):
        cu = bpy.data.curves.new(name, 'FONT')
        cu.body = text
        if font:
            cu.font = font
        cu.align_x = 'CENTER'; cu.align_y = 'CENTER'; cu.size = size
        cu.materials.append(mat_text)
        ob = bpy.data.objects.new(name, cu)
        col_labels.objects.link(ob)
        ob.location = Vector(loc)
        bpy.context.view_layer.update()
        w = max(0.02, ob.dimensions.x + 0.008)
        h = max(0.012, ob.dimensions.y + 0.006)
        # background plane parented to text (local XY, behind along local -Z)
        bv = [(-w / 2, -h / 2, -0.0010), (w / 2, -h / 2, -0.0010), (w / 2, h / 2, -0.0010), (-w / 2, h / 2, -0.0010)]
        bg = new_mesh_obj(name + "_BG", bv, [(0, 1, 2, 3)], mat_label_bg, col_labels, smooth=False)
        bg.parent = ob; bg.matrix_parent_inverse = Matrix.Identity(4); bg.location = (0, 0, 0)
        # face camera
        con = ob.constraints.new('COPY_ROTATION'); con.target = ce_cam
        # visibility + label_offset driver on text z
        add_label_visibility(ob, ctrl); add_label_visibility(bg, ctrl)
        if "label_offset" in ctrl:
            fc = ob.driver_add("location", 2)
            drv = fc.driver; drv.type = 'SCRIPTED'
            drv.expression = f"{loc[2]:.6f} + lo"
            add_var(drv, "lo", ctrl, '["label_offset"]')
        if target is not None:
            tgt = Vector(target); p1 = Vector(loc)
            # shorten leader so it starts at panel edge-ish
            d = p1 - tgt
            if d.length > 1e-5:
                p1 = tgt + d.normalized() * min(d.length * 0.72, d.length - 0.015)
            ldr = make_tube("LDR_" + name.replace("LBL_", ""), tgt, p1, 0.00045, mat_leader, col_labels, seg=6)
            if ldr is not None:
                add_label_visibility(ldr, ctrl)
        return ob

    lbl_wall = add_label("LBL_Wall", "壁厚约 4 毫米", (0.118, -0.090, 0.262), (0.066, -0.004, 0.133), size=0.017)
    lbl_cav = add_label("LBL_Cavity", "空腔：可盛酒水", (-0.030, -0.100, 0.306), (0.018, -0.020, 0.214), size=0.017)
    lbl_note = add_label("LBL_Note", "结构分区示意，非实际装配", (0.015, -0.145, 0.042), (-0.025, 0.0, 0.075), size=0.015)

    # ---------------- studio tweaks ----------------
    # 顶部柔光 + 右前主光；保留青釉高光不过曝
    for name, loc, energy, size in (("Key", (0.26, -0.26, 0.36), 7.0, 0.22),
                                    ("Top", (0.00, 0.00, 0.46), 3.0, 0.40),
                                    ("Fill", (-0.24, -0.18, 0.13), 1.2, 0.30),
                                    ("Rim", (0.16, 0.26, 0.28), 2.8, 0.22)):
        lo = bpy.data.objects.get(name)
        if lo is not None and lo.type == 'LIGHT':
            lo.location = Vector(loc)
            lo.data.energy = energy
            try:
                lo.data.size = size
            except Exception:
                pass
    grd = bpy.data.objects.get("Studio_Ground")
    if grd is not None:
        grd.scale = (3.5, 3.5, 1.0)
    # world: keep existing; if missing create dark neutral
    if scene.world is None:
        w = bpy.data.worlds.new("CE_World"); scene.world = w

    # scene render settings
    scene.frame_start = 1; scene.frame_end = 360; scene.render.fps = 30
    scene.render.engine = 'CYCLES'
    scene.cycles.samples = 96
    scene.render.resolution_x = 1600; scene.render.resolution_y = 1200
    try:
        scene.cycles.use_denoising = True
    except Exception:
        pass

    # ---------------- validation prints ----------------
    for fr in (1, 15, 30, 60, 90, 120, 150, 180, 204, 234, 270, 300, 336, 360):
        scene.frame_set(fr)
        bpy.context.view_layer.update()
        dg = bpy.context.evaluated_depsgraph_get()
        vals = {}
        for nm in ("CE_Spout_Head", "CE_Beak", "CE_Handle", "CE_Lug_01", "CE_Lug_02"):
            ob = bpy.data.objects[nm]
            loc = ob.evaluated_get(dg).matrix_world.translation
            vals[nm] = (round(loc.x, 4), round(loc.y, 4), round(loc.z, 4))
        print(f"[frame {fr:3d}] ef={ctrl['explode_factor']:.3f} {vals}", flush=True)
    scene.frame_set(1)

    # counts
    def mesh_tris(ob):
        return sum(len(p.vertices) - 2 for p in ob.data.polygons) if ob.type == 'MESH' else 0
    part_tris = sum(mesh_tris(o) for o in parts.values())
    section_tris = sum(mesh_tris(o) for o in sec_objs)
    hl_tris = sum(mesh_tris(o) for o in hl_sec_objs) + mesh_tris(hl_rim)
    delivered_tris = part_tris + section_tris + hl_tris
    print(f"[stats] parts_tris={part_tris} section={section_tris} hl={hl_tris} delivered_tris={delivered_tris} original_tris={original_tris}", flush=True)
    if delivered_tris > 30000:
        raise RuntimeError(f"delivered triangles {delivered_tris} > 30000")
    if part_tris != original_tris:
        raise RuntimeError(f"face preservation mismatch parts={part_tris} orig={original_tris}")

    # ---------------- meta json ----------------
    def base_loc(ob):
        return [0.0, 0.0, 0.0]

    meta = {
        "exhibit": "celadon_chicken_ewer",
        "title": "西晋越窑提梁人物鸡头壶 · 结构分区示意，非实际装配",
        "fact_note": "一体铸造、盘口无盖（无器盖）；本装配为结构分区示意，非实际装配；不得写「可拆卸」。",
        "coordinate_system": {"units": "m", "up": "+Z", "spout": "+X", "origin": "圈足底面中心", "front": "+Y(参考)"},
        "source_object": "CW_Chicken_Ewer",
        "original_stats": {"verts": len(me.vertices) if hasattr(me, 'vertices') else 0, "tris": original_tris, "faces": original_faces},
        "delivered_tris": {"original_parts": part_tris, "section_cuts": section_tris, "highlight": hl_tris, "total": delivered_tris, "limit": 30000, "note": "标注文字/LDR 引线为本地渲染辅助对象，不计入 glb 模型三角面"},
        "animation": {"fps": 30, "frame_start": 1, "frame_end": 360, "duration_sec": 12,
                      "timeline": [
                          {"t": [0, 1], "frames": [1, 30], "event": "合体环视", "ef": [0, 0]},
                          {"t": [1, 2.8], "frames": [30, 84], "event": "鸡首流整组沿 +X 外移 0.04 m（颈/头/喙/冠/眼轻微错峰）", "stage": 0},
                          {"t": [2.8, 4.8], "frames": [84, 144], "event": "提梁沿 +Z 上抬 0.06 m", "stage": 1},
                          {"t": [4.8, 6.8], "frames": [144, 204], "event": "双系沿各自法线（±Y）外移 0.025 m", "stage": 2},
                          {"t": [6.8, 9.0], "frames": [204, 270], "event": "停留 2.2 s：高亮断面与内腔口沿 + 显示标注", "ef": 1},
                          {"t": [9.0, 11.2], "frames": [270, 336], "event": "逆序复位（双系→提梁→鸡首流）", "ef": [1, 0]},
                          {"t": [11.2, 12.0], "frames": [336, 360], "event": "收尾", "ef": 0}
                      ]},
        "default_params": {k: ctrl[k] for k in ("explode_factor", "stage_count", "stage_delay", "speed", "dist_scale",
                                                "hold_time", "reset_time", "reset_ease", "highlight_rgb",
                                                "highlight_strength", "label_visible", "label_offset",
                                                "label_show_ef", "highlight_show_ef")},
        "stages": [
            {"id": 0, "name": "鸡首流", "parts": ["CE_Spout_Neck", "CE_Spout_Head", "CE_Comb", "CE_Beak", "CE_Eye_L", "CE_Eye_R"],
             "axis": "+X", "distance_m": 0.04, "ef_window": [0.0, 0.28], "ease": "ease_out", "seq_delay_max": 0.05},
            {"id": 1, "name": "提梁", "parts": ["CE_Handle"], "axis": "+Z", "distance_m": 0.06,
             "ef_window": [0.30, 0.58], "ease": "ease_out", "note": "现有首轮模型为曲柄，未含两端攀附人物贴塑"},
            {"id": 2, "name": "双系", "parts": ["CE_Lug_01", "CE_Lug_02"], "axis": "±Y", "distance_m": 0.025,
             "ef_window": [0.60, 0.88], "ease": "ease_out", "seq_delay_max": 0.02}
        ],
        "parts": [],
        "highlights": [
            {"name": "HL_Section_Spout", "material": "M_Highlight_CE", "emission_hex": "#FFB300", "strength_driver": "highlight_strength", "visible_when": "ef > 0.88"},
            {"name": "HL_Section_Handle_Bottom", "material": "M_Highlight_CE", "emission_hex": "#FFB300", "strength_driver": "highlight_strength", "visible_when": "ef > 0.88"},
            {"name": "HL_Section_Handle_Top", "material": "M_Highlight_CE", "emission_hex": "#FFB300", "strength_driver": "highlight_strength", "visible_when": "ef > 0.88"},
            {"name": "HL_Section_Lug_01", "material": "M_Highlight_CE", "emission_hex": "#FFB300", "strength_driver": "highlight_strength", "visible_when": "ef > 0.88"},
            {"name": "HL_Section_Lug_02", "material": "M_Highlight_CE", "emission_hex": "#FFB300", "strength_driver": "highlight_strength", "visible_when": "ef > 0.88"},
            {"name": "HL_Cavity_Rim", "material": "M_Highlight_CE", "emission_hex": "#FFB300", "strength_driver": "highlight_strength", "visible_when": "ef > 0.88"}
        ],
        "labels": [
            {"name": "LBL_Wall", "text": "壁厚约 4 毫米", "target": [0.066, -0.004, 0.133], "visible_when": "ef > 0.84 && label_visible"},
            {"name": "LBL_Cavity", "text": "空腔：可盛酒水", "target": [0.018, -0.020, 0.214], "visible_when": "ef > 0.84 && label_visible"},
            {"name": "LBL_Note", "text": "结构分区示意，非实际装配", "target": [-0.030, 0.0, 0.075], "visible_when": "ef > 0.84 && label_visible"}
        ],
        "missing_features": ["器盖：无（盘口、一体铸造；禁止虚构器盖）", "提梁人物贴塑：现有首轮模型未含（曲柄仅主体、无两端攀附人物）", "颈部羽毛/肉垂：现有首轮模型未单独建模"],
        "notes": "原 CW_Chicken_Ewer 27,880 三角面全部分配至 CE_* 部件（CE_Body/CE_Cavity 由原壶身内外壁按法线拆分），不删面不减面。断面为 4 mm 示意外观小件，非文物实测切割。"
    }
    for pname, ob in parts.items():
        if pname in stage_map:
            stage, axis, dist, delay = stage_map[pname]
            meta["parts"].append({"name": pname, "stage": stage, "axis": "XYZ"[axis], "distance_m": dist, "seq_delay": delay, "base_location": [0.0, 0.0, 0.0], "driver": "location", "tris": mesh_tris(ob)})
        else:
            meta["parts"].append({"name": pname, "stage": None, "axis": None, "distance_m": 0.0, "base_location": [0.0, 0.0, 0.0], "driver": None, "tris": mesh_tris(ob)})
    meta_path = os.path.join(HERE, "celadon_chicken_ewer_explode_refined_meta.json")
    with open(meta_path, "w", encoding="utf-8") as f:
        json.dump(meta, f, ensure_ascii=False, indent=2)
    print("META", meta_path, flush=True)

    # ---------------- save blend + export glb ----------------
    blend_path = os.path.join(HERE, "celadon_chicken_ewer_explode_refined.blend")
    bpy.ops.wm.save_as_mainfile(filepath=blend_path)
    scene.frame_set(1)
    bpy.ops.object.select_all(action='DESELECT')
    exp_objs = [o for o in bpy.data.objects if o.type == 'MESH' and (o.name.startswith("CE_") or o.name.startswith("HL_"))]
    # 临时静音 hide 驱动器并解除隐藏，确保断面/高亮几何一并导出（blend 已在上面保存，原驱动状态不受影响）
    for o in exp_objs:
        if o.animation_data:
            for fc in list(o.animation_data.drivers):
                if 'hide' in fc.data_path:
                    fc.mute = True
        o.hide_render = False
        o.hide_viewport = False
        try:
            o.hide_set(False)
        except Exception:
            pass
        o.select_set(True)
    # 防止导出时 location 驱动器把部件带到展开位：导出前临时静音所有移动/显示驱动
    for o in exp_objs:
        if o.animation_data:
            for fc in list(o.animation_data.drivers):
                fc.mute = True
        o.location = (0.0, 0.0, 0.0)
    if exp_objs:
        bpy.context.view_layer.objects.active = exp_objs[0]
    glb_path = os.path.join(HERE, "celadon_chicken_ewer_explode_refined.glb")
    bpy.ops.export_scene.gltf(filepath=glb_path, export_format='GLB', use_selection=True,
                              export_apply=True, export_materials='EXPORT', export_yup=True)
    print("EXPORTED", glb_path, len(exp_objs), "objects", flush=True)

    # ---------------- optional final renders ----------------
    if RENDER:
        scene.render.resolution_x = 1600; scene.render.resolution_y = 1200
        scene.render.image_settings.file_format = 'PNG'
        scene.cycles.samples = 96
        frames = [(24, "celadon_chicken_ewer_refined_01_assemble.png"),
                  (90, "celadon_chicken_ewer_refined_02_spout_out.png"),
                  (240, "celadon_chicken_ewer_refined_03_full_highlight.png"),
                  (300, "celadon_chicken_ewer_refined_04_reset.png")]
        for fr, fn in frames:
            scene.frame_set(fr)
            scene.render.filepath = os.path.join(HERE, fn)
            bpy.ops.render.render(write_still=True)
            print("RENDERED", scene.render.filepath, flush=True)
    print("DONE", flush=True)


if __name__ == "__main__":
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    ap = argparse.ArgumentParser()
    ap.add_argument("--render", action="store_true")
    args = ap.parse_args(argv)
    RENDER = args.render
    build()