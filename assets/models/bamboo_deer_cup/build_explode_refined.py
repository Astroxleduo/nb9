"""bamboo_deer_cup 竹圆雕卧鹿衔芝杯 可拆解展示装配（T11 · BD）

基于同目录 bamboo_deer_cup.blend（原有 9 个展品网格，合计 22,160 个多边形 / 27,416 三角面；
不删面、不减面、不覆盖原文件）重建可拆解动画。

- 控制对象 BD_EXPLODE_CTRL（SP 参数组，speed 默认 0.08 m/s）。
- 两级部件（BD_* 命名）：
  ① 鹿首组：BD_Deer_Head（Deer 网格按顶点组 Head+Antler 拆出）+ BD_Antler（原 Deer_Antler）+
     BD_Eye_L / BD_Eye_R（原 Deer_Eye_L/R）+ BD_Lingzhi（原 Lingzhi_Stem+Cap 合并）。
     鹿首连同鹿角、双眼、灵芝沿实际头颈朝向 +X 前移 0.04 m 并 +Z 抬 0.015 m（1–3 s，ef 0–2/7）；
     灵芝随鹿首同移后，再沿 +Z 抬 0.02 m（3–5 s，ef 2/7–4/7）。
  ② 鹿身组：BD_Deer_Body（Deer 其余 Body 面）、BD_Leg_LF/RF/LH/RH（Deer Legs 面按象限）、BD_Tail（Tail 面）、
     BD_Cavity（原 Cup_Cavity，固定）、BD_SilverFoil（原 Silver_Foil，沿杯腔轴 +Z 抽出 0.035 m，5–8 s，
     ef 4/7–1）、BD_Seal（原 Seal，只高亮不位移）。
- 360 帧 @30 fps（12 s）：0–1 s 合体环视；1–3 s 鹿首前移抬头；3–5 s 灵芝上抬；5–8 s 银箔沿轴抽出、
  镜头推近切剖面视角；8–10 s 停留（HL_Cavity / HL_SilverFoil / HL_Seal 高亮 #FFB300 强度 2.0，
  LBL_Cavity「杯腔：竹节中空」/ LBL_Silver「银箔：内壁包银，防渗」）；10–11.5 s 逆序复位；11.5–12 s 收尾。
- 另存 bamboo_deer_cup_explode.blend；--render-stills 渲染 4 张验证帧。

用法（本目录下）：
  blender -b bamboo_deer_cup.blend --python build_explode.py
  blender -b bamboo_deer_cup.blend --python build_explode.py -- --render-stills
"""

import bpy
import bmesh
import math
import os
import sys
from collections import Counter
from mathutils import Matrix, Vector

BASE = os.path.dirname(os.path.abspath(__file__))
OUT_BLEND = os.path.join(BASE, "bamboo_deer_cup_explode_refined.blend")
SCENE = bpy.context.scene

FPS = 30
FRAME_START = 1
FRAME_END = 360
F_EXP_START = 36      # 1.2 s
F_EXP_END = 246       # 8.2 s（展开 7 s）
F_HOLD_END = 306      # 10.2 s（停留 2 s）
F_RESET_END = 345     # 11.5 s（复位 1.3 s）
EXPAND_FRAMES = 210.0
EF_HEAD = 2.0 / 7.0      # 1.2–3.2 s
EF_LINGZHI = 2.0 / 7.0   # 3.2–5.2 s
EF_FOIL = 3.0 / 7.0      # 5.2–8.2 s

D_HEAD_X = 0.04
D_HEAD_Z = 0.015
D_LINGZHI_Z = 0.02
D_FOIL_Z = 0.035

HIGHLIGHT_RGB = [1.0, 0.702, 0.0]  # #FFB300 sRGB
HIGHLIGHT_LINEAR = (0.36, 0.1624, 0.0086, 1.0)  # #FFB300 线性 × 0.36（AgX 下饱和不泛白）
HIGHLIGHT_STRENGTH = 2.0
LABEL_RGB_LINEAR = (1.0, 0.78, 0.42, 1.0)
LABEL_STRENGTH = 1.8
BG_RGB_LINEAR = (0.012, 0.016, 0.028, 1.0)
LEADER_RGB_LINEAR = (1.0, 0.45, 0.04, 1.0)
LEADER_STRENGTH = 1.8
LABEL_SIZE = 0.0045
LABEL_SHOW_EF = 0.84
HL_SHOW_EF = 0.88
FONT_CANDIDATES = [r"C:\Windows\Fonts\msyh.ttc", r"C:\Windows\Fonts\simhei.ttf", r"C:\Windows\Fonts\msyhbd.ttc"]
BG_CAM_LINEAR = (0.46, 0.47, 0.50, 1.0)

HL_OBJS = []
LABEL_OBJS = []


def log(*a):
    print("[BD-EXPLODE]", *a)


def ensure_coll(name, parent=None):
    c = bpy.data.collections.get(name)
    if c is None:
        c = bpy.data.collections.new(name)
    target = parent or SCENE.collection
    if c.name not in [x.name for x in target.children]:
        target.children.link(c)
    return c


def move_to_coll(obj, coll):
    for c in list(obj.users_collection):
        c.objects.unlink(obj)
    coll.objects.link(obj)


def reorigin(obj):
    me = obj.data
    if not me.vertices:
        return Vector((0, 0, 0))
    xs = [v.co.x for v in me.vertices]
    ys = [v.co.y for v in me.vertices]
    zs = [v.co.z for v in me.vertices]
    center = Vector(((min(xs) + max(xs)) * 0.5, (min(ys) + max(ys)) * 0.5, (min(zs) + max(zs)) * 0.5))
    me.transform(Matrix.Translation(-center))
    me.update()
    obj.location = center
    return center


def add_visibility_driver(obj, ctrl, expression, extra_vars=()):
    for channel in ("hide_render", "hide_viewport"):
        fc = obj.driver_add(channel)
        drv = fc.driver
        drv.type = "SCRIPTED"
        drv.expression = expression
        var = drv.variables.new()
        var.name = "ef"
        var.type = "SINGLE_PROP"
        var.targets[0].id = ctrl
        var.targets[0].data_path = '["explode_factor"]'
        for vname, path in extra_vars:
            v2 = drv.variables.new()
            v2.name = vname
            v2.type = "SINGLE_PROP"
            v2.targets[0].id = ctrl
            v2.targets[0].data_path = path


def make_emission_mat(name, color_linear, strength):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    for n in list(nt.nodes):
        nt.nodes.remove(n)
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    em = nt.nodes.new("ShaderNodeEmission")
    em.inputs["Color"].default_value = color_linear
    em.inputs["Strength"].default_value = strength
    nt.links.new(em.outputs["Emission"], out.inputs["Surface"])
    return m, em


def add_loc_driver(obj, axis, expr, variables):
    fc = obj.driver_add("location", axis)
    drv = fc.driver
    drv.type = "SCRIPTED"
    drv.expression = expr
    for name, tid, path in variables:
        var = drv.variables.new()
        var.name = name
        var.type = "SINGLE_PROP"
        var.targets[0].id = tid
        var.targets[0].data_path = path
    return drv


def eout(expr_inner):
    return "(1.0 - (1.0 - %s) ** 2.0)" % expr_inner


def clamp01(inner):
    return "min(max(%s, 0.0), 1.0)" % inner


def drive_part(obj, ctrl, time_expr, axis_keys=(("x", 0, "DIST_X"), ("y", 1, "DIST_Y"), ("z", 2, "DIST_Z"))):
    for ax, idx, key in axis_keys:
        d = obj[key]
        if abs(d) < 1e-9:
            continue
        expr = "%.6f + (d * ds * %s)" % (obj.location[idx], eout(clamp01(time_expr)))
        vars_ = [("ef", ctrl, '["explode_factor"]'), ("ds", ctrl, '["dist_scale"]'), ("d", obj, '["%s"]' % key)]
        if "BD_DELAY" in obj.keys():
            vars_.append(("dl", obj, '["BD_DELAY"]'))
        add_loc_driver(obj, idx, expr, vars_)


def set_props(obj, stage, group, dist=(0.0, 0.0, 0.0), idx=None):
    obj["STAGE"] = stage
    obj["GROUP"] = group
    obj["DIST_X"] = float(dist[0])
    obj["DIST_Y"] = float(dist[1])
    obj["DIST_Z"] = float(dist[2])
    if idx is not None:
        obj["IDX"] = int(idx)


def make_part(src, keep_faces, new_name, coll):
    dup = src.copy()
    dup.data = src.data.copy()
    dup.name = new_name
    dup.data.name = new_name + "_mesh"
    coll.objects.link(dup)
    for c in list(dup.users_collection):
        if c is not coll:
            c.objects.unlink(dup)
    keep = set(keep_faces)
    bm = bmesh.new()
    bm.from_mesh(dup.data)
    bm.faces.ensure_lookup_table()
    dead = [f for f in bm.faces if f.index not in keep]
    bmesh.ops.delete(bm, geom=dead, context="FACES")
    loose = [v for v in bm.verts if not v.link_faces]
    if loose:
        bmesh.ops.delete(bm, geom=loose, context="VERTS")
    bm.to_mesh(dup.data)
    bm.free()
    dup.data.update()
    reorigin(dup)
    return dup


def parent_keep_local(child, parent):
    """父子挂接：双方均已 reorigin（loc=包围盒中心，rot=0，scale=1），保留静止世界位姿。"""
    c_local = child.location - parent.location
    child.parent = parent
    child.matrix_parent_inverse = Matrix.Identity(4)
    child.location = c_local


def dominant_group_by_face(obj):
    gname = {g.index: g.name for g in obj.vertex_groups}
    out = []
    for p in obj.data.polygons:
        c = Counter()
        for vi in p.vertices:
            v = obj.data.vertices[vi]
            if v.groups:
                g = max(v.groups, key=lambda g: g.weight)
                c[gname[g.group]] += 1
        out.append(c.most_common(1)[0][0] if c else "<none>")
    return out


def main():
    log("Blender", bpy.app.version_string, "file", bpy.data.filepath, "out", OUT_BLEND)
    SCENE.render.fps = FPS
    SCENE.frame_start = FRAME_START
    SCENE.frame_end = FRAME_END
    if SCENE.camera:
        SCENE.camera = None
    for o in bpy.data.objects:
        if o.animation_data:
            o.animation_data_clear()
    for act in list(bpy.data.actions):
        try:
            bpy.data.actions.remove(act)
        except Exception:  # noqa: BLE001
            pass

    top = ensure_coll("BD_Explode")
    coll_s1 = ensure_coll("BD_Stage1_Head", top)
    coll_s2 = ensure_coll("BD_Stage2_Body", top)
    coll_ctrl = ensure_coll("BD_Control", top)
    coll_hl = ensure_coll("BD_Highlight", top)
    coll_lbl = ensure_coll("BD_Label", top)
    coll_cam = ensure_coll("BD_Camera", top)

    # ---------------------------------------------------------------- 1) 控制对象
    ctrl = bpy.data.objects.new("BD_EXPLODE_CTRL", None)
    ctrl.empty_display_type = "PLAIN_AXES"
    ctrl.empty_display_size = 0.01
    coll_ctrl.objects.link(ctrl)
    defaults = {
        "explode_factor": (0.0, 0.0, 1.0, "总拆解进度：0 合体，1 完全展开"),
        "stage_count": (2, 2, 2, "拆解层级数（①鹿首与灵芝 / ②鹿身、杯腔与银箔）"),
        "stage_delay": (12.0, 4.0, 36.0, "相邻层级错峰（帧等效，默认 12；当前节奏已烘焙进各层窗口）"),
        "speed": (0.08, 0.01, 0.5, "构件沿拆解轴移动速度（米/秒，默认 0.08；当前节奏已烘焙进 explode_factor 曲线）"),
        "dist_scale": (1.0, 0.2, 2.0, "所有拆解距离的总倍率；只调某一级时改对应对象的 DIST_X/Y/Z"),
        "hold_time": (2.0, 0.0, 6.0, "完全展开后停留时间（秒，对应 246–306 帧）"),
        "reset_time": (1.3, 0.5, 6.0, "复位时长（秒，对应 306–345 帧）"),
        "reset_ease": ("ease_in_out", None, None, "复位曲线：ease_in_out / linear / ease_out"),
        "highlight_strength": (HIGHLIGHT_STRENGTH, 0.0, 10.0, "关键部件高亮自发光强度"),
        "label_visible": (1, 0, 1, "是否显示标注（1 显示，0 隐藏）"),
        "label_offset": (0.03, 0.0, 0.2, "标注文字与部件的间距（米，SP 统一默认）"),
    }
    for k, (val, lo, hi, desc) in defaults.items():
        ctrl[k] = val
        try:
            if lo is not None:
                ctrl.id_properties_ui(k).update(min=lo, max=hi, description=desc)
            else:
                ctrl.id_properties_ui(k).update(description=desc)
        except Exception as exc:  # noqa: BLE001
            log("ui prop skip", k, exc)
    ctrl["highlight_rgb"] = list(HIGHLIGHT_RGB)
    ctrl["label_show_ef"] = 0.84
    ctrl["highlight_show_ef"] = 0.88
    ctrl["refinement_note"] = "T18-5 精修：1.2–8.2 s 展开（鹿首 1.2–3.2 / 灵芝 3.2–5.2 / 银箔 5.2–8.2），停留 2.0 s（f246–306），复位 1.3 s（f306–345）；BD_DELAY 同层错峰属性接入驱动器"
    try:
        ctrl.id_properties_ui("highlight_rgb").update(subtype="COLOR", min=0.0, max=1.0,
                                                     description="关键部件高亮色 #FFB300")
    except Exception as exc:  # noqa: BLE001
        log("ui prop skip highlight_rgb", exc)

    # ---------------------------------------------------------------- 2) 拆分 / 重命名原对象
    # 2.1 Deer 单体融合网格按顶点组主权重拆面：Head+Antler → BD_Deer_Head；Tail → BD_Tail；
    #     Legs → BD_Leg_LF/RF/LH/RH（按 x/y 象限）；其余 Body → BD_Deer_Body
    src_deer = bpy.data.objects["Deer"]
    dom = dominant_group_by_face(src_deer)
    me_d = src_deer.data
    f_head, f_tail, f_body = [], [], []
    f_legs = {"LF": [], "RF": [], "LH": [], "RH": []}
    for p in me_d.polygons:
        g = dom[p.index]
        if g in ("Head", "Antler"):
            f_head.append(p.index)
        elif g == "Tail":
            f_tail.append(p.index)
        elif g == "Legs":
            c = p.center
            if c.x > 0:
                f_legs["LF" if c.y > 0 else "RF"].append(p.index)
            else:
                f_legs["LH" if c.y > 0 else "RH"].append(p.index)
        else:
            f_body.append(p.index)
    # 杯口内的鹿身残余凸点（原 mesh 布尔切割后留在杯腔内的 10 条平脊小岛，z≈0.0407–0.0412）：
    # 单独拆为 BD_Body_InnerBumps（不删面），银箔抽出后由驱动器隐藏，避免杯腔露出鹿身内部杂面
    f_bumps, f_body2 = [], []
    for idx in f_body:
        c = me_d.polygons[idx].center
        r = math.sqrt(((c.x - 0.006) / 0.0463) ** 2 + ((c.y - 0.0) / 0.0162) ** 2)
        if r < 0.90 and 0.0395 < c.z < 0.0413:
            f_bumps.append(idx)
        else:
            f_body2.append(idx)
    log("Deer faces: head", len(f_head), "body", len(f_body2), "bumps", len(f_bumps), "tail", len(f_tail),
        "legs", {k: len(v) for k, v in f_legs.items()},
        "sum", len(f_head) + len(f_body2) + len(f_bumps) + len(f_tail) + sum(len(v) for v in f_legs.values()))
    assert len(f_head) + len(f_body2) + len(f_bumps) + len(f_tail) + sum(len(v) for v in f_legs.values()) == len(me_d.polygons)

    head = make_part(src_deer, f_head, "BD_Deer_Head", coll_s1)
    body = make_part(src_deer, f_body2, "BD_Deer_Body", coll_s2)
    bumps = make_part(src_deer, f_bumps, "BD_Body_InnerBumps", coll_s2)
    tail = make_part(src_deer, f_tail, "BD_Tail", coll_s2)
    legs = {}
    for k in ("LF", "RF", "LH", "RH"):
        legs[k] = make_part(src_deer, f_legs[k], "BD_Leg_" + k, coll_s2)
    bpy.data.objects.remove(src_deer, do_unlink=True)

    for o in (head, body, bumps, tail, *legs.values()):
        log("deer part", o.name, "faces", len(o.data.polygons), "center", tuple(round(v, 4) for v in o.location))
    # 杯口内残余凸点：固定，ef>0.40（银箔开始抽出前）隐藏、复位后再出现（不删面）
    set_props(bumps, 2, "Body")
    bumps["FIXED"] = 1
    add_visibility_driver(bumps, ctrl, "1.0 if ef > 0.40 else 0.0")  # hide_render=True 表示隐藏

    # 2.2 其他独立对象重命名 / 合并
    rename_map = {
        "Deer_Antler": ("BD_Antler", coll_s1, 1, "Head"),
        "Deer_Eye_L": ("BD_Eye_L", coll_s1, 1, "Head"),
        "Deer_Eye_R": ("BD_Eye_R", coll_s1, 1, "Head"),
        "Cup_Cavity": ("BD_Cavity", coll_s2, 2, "Cavity"),
        "Silver_Foil": ("BD_SilverFoil", coll_s2, 2, "SilverFoil"),
        "Seal": ("BD_Seal", coll_s2, 2, "Seal"),
    }
    for old, (new, coll, stage, grp) in rename_map.items():
        o = bpy.data.objects[old]
        o.name = new
        o.data.name = new + "_mesh"
        move_to_coll(o, coll)
        reorigin(o)
        set_props(o, stage, grp)
        log("renamed", new, "faces", len(o.data.polygons), "center", tuple(round(v, 4) for v in o.location))

    # 灵芝：Lingzhi_Stem + Lingzhi_Cap 合并为 BD_Lingzhi（同一材质 M_Lingzhi）
    stem = bpy.data.objects["Lingzhi_Stem"]
    cap = bpy.data.objects["Lingzhi_Cap"]
    ling_mat = bpy.data.materials.get("M_Lingzhi")
    bm = bmesh.new()
    bm.from_mesh(stem.data)
    bm.from_mesh(cap.data)
    ling_mesh = bpy.data.meshes.new("BD_Lingzhi_mesh")
    bm.to_mesh(ling_mesh)
    bm.free()
    ling_mesh.materials.append(ling_mat)
    lingzhi = bpy.data.objects.new("BD_Lingzhi", ling_mesh)
    coll_s1.objects.link(lingzhi)
    reorigin(lingzhi)
    set_props(lingzhi, 1, "Lingzhi", (0.0, 0.0, D_LINGZHI_Z))
    log("BD_Lingzhi merged faces", len(lingzhi.data.polygons), "(stem", len(stem.data.polygons), "+ cap", len(cap.data.polygons), ") center", tuple(round(v, 4) for v in lingzhi.location))
    bpy.data.objects.remove(stem, do_unlink=True)
    bpy.data.objects.remove(cap, do_unlink=True)

    # ---------------------------------------------------------------- 3) 部件属性与父子关系
    set_props(head, 1, "Head", (D_HEAD_X, 0.0, D_HEAD_Z))
    for n in ("BD_Antler", "BD_Eye_L", "BD_Eye_R"):
        o = bpy.data.objects[n]
        parent_keep_local(o, head)
        log("parented", n, "local", tuple(round(v, 4) for v in o.location))
    parent_keep_local(lingzhi, head)
    log("parented BD_Lingzhi local", tuple(round(v, 4) for v in lingzhi.location))

    set_props(bpy.data.objects["BD_SilverFoil"], 2, "SilverFoil", (0.0, 0.0, D_FOIL_Z))
    for n in ("BD_Deer_Body", "BD_Leg_LF", "BD_Leg_RF", "BD_Leg_LH", "BD_Leg_RH", "BD_Tail", "BD_Cavity", "BD_Seal"):
        set_props(bpy.data.objects[n], 2, "Body", (0.0, 0.0, 0.0))
        bpy.data.objects[n]["FIXED"] = 1

    # ---------------------------------------------------------------- 4) 驱动器（BD_DELAY 同层错峰属性，默认 0）
    for n in ("BD_Deer_Head", "BD_Antler", "BD_Eye_L", "BD_Eye_R", "BD_Lingzhi"):
        bpy.data.objects[n]["BD_DELAY"] = 0.0
    lingzhi["BD_DELAY"] = 0.0
    drive_part(head, ctrl, "(ef - dl) / %.6f" % EF_HEAD)
    log("head driver: +X %.3f, +Z %.3f, ef 0~%.3f, delay" % (D_HEAD_X, D_HEAD_Z, EF_HEAD), head["BD_DELAY"])
    drive_part(lingzhi, ctrl, "(ef - %.6f - dl) / %.6f" % (EF_HEAD, EF_LINGZHI), axis_keys=(("z", 2, "DIST_Z"),))
    log("lingzhi driver: extra +Z %.3f, ef %.3f~%.3f, delay" % (D_LINGZHI_Z, EF_HEAD, EF_HEAD + EF_LINGZHI), lingzhi["BD_DELAY"])
    foil = bpy.data.objects["BD_SilverFoil"]
    foil["BD_DELAY"] = 0.0
    drive_part(foil, ctrl, "(ef - %.6f - dl) / %.6f" % (EF_HEAD + EF_LINGZHI, EF_FOIL), axis_keys=(("z", 2, "DIST_Z"),))
    log("foil driver: +Z %.3f, ef %.3f~1, delay" % (D_FOIL_Z, EF_HEAD + EF_LINGZHI), foil["BD_DELAY"])

    # ---------------------------------------------------------------- 5) 高亮副本
    hl_mat, _ = make_emission_mat("M_Highlight_BD", HIGHLIGHT_LINEAR, HIGHLIGHT_STRENGTH)
    try:
        fc = hl_mat.node_tree.driver_add('nodes["Emission"].inputs[1].default_value')
        drv = fc.driver
        drv.type = "SCRIPTED"
        drv.expression = "hs"
        var = drv.variables.new()
        var.name = "hs"
        var.type = "SINGLE_PROP"
        var.targets[0].id = ctrl
        var.targets[0].data_path = '["highlight_strength"]'
    except Exception as exc:  # noqa: BLE001
        log("highlight strength driver skip:", exc)

    def make_hl_copy(src, hl_name, scale=1.0, offset=(0.0, 0.0, 0.0), parent_to_src=False, keep_faces=None):
        hl = src.copy()
        hl.data = src.data.copy()
        hl.animation_data_clear()
        hl.name = hl_name
        hl.data.name = hl_name + "_mesh"
        coll_hl.objects.link(hl)
        for c in list(hl.users_collection):
            if c is not coll_hl:
                c.objects.unlink(hl)
        if keep_faces is not None:
            keep = set(keep_faces)
            bm = bmesh.new()
            bm.from_mesh(hl.data)
            bm.faces.ensure_lookup_table()
            dead = [f for f in bm.faces if f.index not in keep]
            bmesh.ops.delete(bm, geom=dead, context="FACES")
            loose = [v for v in bm.verts if not v.link_faces]
            if loose:
                bmesh.ops.delete(bm, geom=loose, context="VERTS")
            bm.to_mesh(hl.data)
            bm.free()
            hl.data.update()
        hl.data.materials.clear()
        hl.data.materials.append(hl_mat)
        for p in hl.data.polygons:
            p.material_index = 0
        if parent_to_src:
            hl.parent = src
            hl.matrix_parent_inverse = Matrix.Identity(4)
            hl.location = offset
            hl.rotation_euler = (0.0, 0.0, 0.0)
            hl.scale = (scale, scale, scale)
        else:
            hl.parent = None
            hl.location = Vector(src.location) + Vector(offset)
            hl.rotation_euler = (0.0, 0.0, 0.0)
            hl.scale = (scale, scale, scale)
        hl["HL_FOR"] = src.name
        add_visibility_driver(hl, ctrl, "0.0 if ef > %.2f else 1.0" % HL_SHOW_EF)
        HL_OBJS.append(hl)
        return hl

    cav = bpy.data.objects["BD_Cavity"]
    seal = bpy.data.objects["BD_Seal"]
    # 杯腔内壁：整体高亮副本略缩进（scale 0.992）避免与真实腔壁 z-fighting，从口部看是整圈内壁发光
    make_hl_copy(cav, "HL_Cavity", scale=0.985, offset=(0.0, 0.0, 0.0008))
    # 银箔：大面积单层曲面若整体自发光会盖住银质反光，故取口沿 2 圈面片做琥珀色高亮轮廓（随银箔父级运动）
    bm_f = bmesh.new()
    bm_f.from_mesh(foil.data)
    bm_f.faces.ensure_lookup_table()
    rim = set()
    for f in bm_f.faces:
        if any(e.is_boundary for e in f.edges):
            rim.add(f.index)
    ring1 = set(rim)
    ring2 = set(rim)
    for f in bm_f.faces:
        if f.index in ring1:
            continue
        if any(e for e in f.edges if any(g.index in ring1 for g in e.link_faces if g is not f)):
            ring2.add(f.index)
    bm_f.free()
    make_hl_copy(foil, "HL_SilverFoil", scale=1.012, parent_to_src=True, keep_faces=ring2)
    log("HL_SilverFoil rim faces:", len(ring2), "of", len(foil.data.polygons))
    make_hl_copy(seal, "HL_Seal", scale=1.06, parent_to_src=True)
    log("highlight objects:", len(HL_OBJS), [o.name for o in HL_OBJS])

    # ---------------------------------------------------------------- 6) 相机 BD_CAM 100 mm 微距
    cam_data = bpy.data.cameras.new("BD_CAM")
    cam_data.lens = 100.0
    cam_data.sensor_width = 36.0
    cam_data.clip_start = 0.01
    cam_data.clip_end = 10.0
    cam_data.dof.use_dof = True
    cam_data.dof.aperture_fstop = 90.0
    cam = bpy.data.objects.new("BD_CAM", cam_data)
    coll_cam.objects.link(cam)
    SCENE.camera = cam

    cam_state = {"prev": None, "focus": None}

    def set_cam(frame, az_deg, el_deg, dist, tx, ty, tz):
        """az=0 相机在 -Y 侧（正面，可见「牧山」印）；az 正向偏向 +X（鹿首侧）。"""
        az = math.radians(az_deg)
        el = math.radians(el_deg)
        target = Vector((tx, ty, tz))
        pos = target + Vector((math.sin(az) * math.cos(el), -math.cos(az) * math.cos(el), math.sin(el))) * dist
        cam.location = pos
        quat = (target - pos).to_track_quat("-Z", "Y")
        eul = quat.to_euler("XYZ", cam_state["prev"]) if cam_state["prev"] is not None else quat.to_euler("XYZ")
        cam_state["prev"] = eul.copy()
        cam.rotation_euler = eul
        cam_data.dof.focus_distance = dist
        cam.keyframe_insert("location", frame=frame)
        cam.keyframe_insert("rotation_euler", frame=frame)
        cam_data.keyframe_insert("dof.focus_distance", frame=frame)

    shot = [
        (1, -24.0, 14.0, 0.450, 0.004, 0.0, 0.032),    # 0 s 合体 正面偏 -24°
        (36, 8.0, 16.0, 0.440, 0.006, 0.0, 0.034),     # 1.2 s 合体环视结束
        (96, 15.0, 18.0, 0.470, 0.018, 0.0, 0.044),    # 3.2 s 鹿首前移抬头
        (156, 16.0, 20.0, 0.490, 0.014, 0.0, 0.048),   # 5.2 s 灵芝上抬
        (196, 13.0, 21.0, 0.492, 0.013, 0.0, 0.050),   # 6.5 s 银箔抽出中段、镜头下降
        (246, 11.0, 21.0, 0.490, 0.012, 0.0, 0.050),   # 8.2 s 银箔抽出到位、剖面视角
        (276, 11.5, 21.2, 0.489, 0.012, 0.0, 0.050),   # 9.2 s 停留极慢漂移
        (306, 12.0, 21.4, 0.488, 0.012, 0.0, 0.050),   # 10.2 s 停留结束
        (330, 9.0, 18.5, 0.462, 0.010, 0.0, 0.041),    # 11.0 s 复位中段
        (345, 8.0, 17.0, 0.455, 0.010, 0.0, 0.040),    # 11.5 s 复位到位
        (360, 3.0, 15.0, 0.445, 0.006, 0.0, 0.034),    # 12 s 收尾
    ]
    for f, az, el, dist, tx, ty, tz in shot:
        set_cam(f, az, el, dist, tx, ty, tz)

    # 停留视角基向量（11°, 21°, 0.49 m @ (0.012, 0, 0.050)）：取相机矩阵的右/上方向
    SCENE.frame_set(276)
    bpy.context.view_layer.update()
    cam_mat = cam.matrix_world.copy()
    right_v = cam_mat.to_3x3() @ Vector((1.0, 0.0, 0.0))
    up_v = cam_mat.to_3x3() @ Vector((0.0, 1.0, 0.0))
    right_v.z = 0.0
    right_v.normalize()
    up_v = (up_v - right_v * up_v.dot(right_v)).normalized()
    log("hold basis right", tuple(round(v, 3) for v in right_v), "up", tuple(round(v, 3) for v in up_v))

    # ---------------------------------------------------------------- 7) 标注
    label_mat, _ = make_emission_mat("M_Label_BD", LABEL_RGB_LINEAR, LABEL_STRENGTH)
    bg_mat, _ = make_emission_mat("M_LabelBG_BD", BG_RGB_LINEAR, 1.0)
    leader_mat, _ = make_emission_mat("M_Leader_BD", LEADER_RGB_LINEAR, LEADER_STRENGTH)

    font = None
    for fp in FONT_CANDIDATES:
        if os.path.exists(fp):
            try:
                font = bpy.data.fonts.load(fp)
                log("label font:", fp)
                break
            except Exception as exc:  # noqa: BLE001
                log("font load fail", fp, exc)
    assert font is not None, "找不到中文字体"

    # 停留视角（第 270 帧）下：
    #  杯腔（BD_Cavity 固定）口沿约 z=0.0397、x∈[-0.040,0.052]、y±0.016；
    #  银箔抽出 +0.035 后 z∈[0.048,0.0765]。锚点取杯腔前侧内壁与抽出银箔的前沿。
    anchor_cav = Vector((-0.004, -0.012, 0.030))
    pos_cav = anchor_cav - right_v * 0.038 + up_v * 0.024
    anchor_foil = Vector((0.040, -0.010, 0.070))
    pos_foil = anchor_foil + right_v * 0.020 + up_v * 0.028
    lead_cav = [tuple(pos_cav + right_v * 0.026),
                tuple(anchor_cav - right_v * 0.012 + up_v * 0.008),
                tuple(anchor_cav)]
    lead_foil = [tuple(pos_foil - right_v * 0.020 + up_v * (-0.001)),
                 tuple(anchor_foil + right_v * 0.010 + up_v * 0.010),
                 tuple(anchor_foil)]
    labels = [
        ("LBL_Cavity", "杯腔：竹节中空", tuple(pos_cav), "CENTER", LABEL_SIZE, lead_cav),
        ("LBL_Silver", "银箔：内壁包银，防渗", tuple(pos_foil), "CENTER", LABEL_SIZE, lead_foil),
    ]
    for name, text, pos, align, size, lead in labels:
        cu = bpy.data.curves.new(name, "FONT")
        cu.body = text
        cu.font = font
        cu.size = size
        cu.align_x = align
        cu.align_y = "CENTER"
        cu.extrude = 0.00001
        cu.materials.append(label_mat)
        tobj = bpy.data.objects.new(name, cu)
        coll_lbl.objects.link(tobj)
        tobj.location = pos
        con = tobj.constraints.new("COPY_ROTATION")
        con.target = cam
        con.name = "FaceCamera"
        add_visibility_driver(tobj, ctrl, "0.0 if (ef > %.2f and lv > 0.5) else 1.0" % LABEL_SHOW_EF,
                              extra_vars=[("lv", '["label_visible"]')])
        LABEL_OBJS.append(tobj)

        lname = name.replace("LBL_", "LDR_")
        lc = bpy.data.curves.new(lname, "CURVE")
        lc.dimensions = "3D"
        lc.bevel_depth = 0.00022
        lc.bevel_resolution = 2
        lc.use_fill_caps = True
        lc.materials.append(leader_mat)
        sp = lc.splines.new("POLY")
        sp.points.add(len(lead) - 1)
        for i, p in enumerate(lead):
            sp.points[i].co = (p[0], p[1], p[2], 1.0)
        lobj = bpy.data.objects.new(lname, lc)
        coll_lbl.objects.link(lobj)
        lobj.location = (0.0, 0.0, 0.0)
        add_visibility_driver(lobj, ctrl, "0.0 if (ef > %.2f and lv > 0.5) else 1.0" % LABEL_SHOW_EF,
                              extra_vars=[("lv", '["label_visible"]')])

    bpy.context.view_layer.update()
    for tobj in LABEL_OBJS:
        xs = [c[0] for c in tobj.bound_box]
        ys = [c[1] for c in tobj.bound_box]
        pad_x, pad_y = 0.0022, 0.0013
        x0, x1 = min(xs) - pad_x, max(xs) + pad_x
        y0, y1 = min(ys) - pad_y, max(ys) + pad_y
        me2 = bpy.data.meshes.new(tobj.name + "_BG")
        bm2 = bmesh.new()
        vs = [bm2.verts.new((x0, y0, -0.0003)), bm2.verts.new((x1, y0, -0.0003)),
              bm2.verts.new((x1, y1, -0.0003)), bm2.verts.new((x0, y1, -0.0003))]
        bm2.faces.new(vs)
        bm2.to_mesh(me2)
        bm2.free()
        me2.materials.append(bg_mat)
        bg = bpy.data.objects.new(tobj.name + "_BG", me2)
        coll_lbl.objects.link(bg)
        bg.parent = tobj
        bg.location = (0.0, 0.0, 0.0)
        add_visibility_driver(bg, ctrl, "0.0 if (ef > %.2f and lv > 0.5) else 1.0" % LABEL_SHOW_EF,
                              extra_vars=[("lv", '["label_visible"]')])
    log("labels:", [(o.name, round(max(c[0] for c in o.bound_box) - min(c[0] for c in o.bound_box), 4),
                     round(max(c[1] for c in o.bound_box) - min(c[1] for c in o.bound_box), 4)) for o in LABEL_OBJS])

    # ---------------------------------------------------------------- 8) 背景：地面材质调为浅灰展台（加少量自发光），世界相机射线浅灰
    gm = bpy.data.materials.get("M_Studio_Ground")
    if gm and gm.use_nodes:
        for n in gm.node_tree.nodes:
            if n.type == "BSDF_PRINCIPLED":
                n.inputs["Base Color"].default_value = (0.55, 0.56, 0.58, 1.0)
                n.inputs["Roughness"].default_value = 0.60
                try:
                    n.inputs["Emission Color"].default_value = (0.33, 0.34, 0.36, 1.0)
                    n.inputs["Emission Strength"].default_value = 0.85
                except Exception as exc:  # noqa: BLE001
                    log("ground emission skip", exc)
                log("ground: light gray backdrop with emission")
                break
    # 世界背景：相机射线浅灰、照明保持原世界
    w = SCENE.world
    if w and w.use_nodes:
        nt = w.node_tree
        out_node = next((n for n in nt.nodes if n.type == "OUTPUT_WORLD"), None)
        bg_orig = next((n for n in nt.nodes if n.type == "BACKGROUND"), None)
        if out_node is not None and bg_orig is not None:
            lp = nt.nodes.new("ShaderNodeLightPath")
            bg_cam = nt.nodes.new("ShaderNodeBackground")
            bg_cam.inputs[0].default_value = BG_CAM_LINEAR
            bg_cam.inputs[1].default_value = 1.0
            mix = nt.nodes.new("ShaderNodeMixShader")
            nt.links.new(lp.outputs["Is Camera Ray"], mix.inputs[0])
            nt.links.new(bg_orig.outputs[0], mix.inputs[1])
            nt.links.new(bg_cam.outputs[0], mix.inputs[2])
            nt.links.new(mix.outputs[0], out_node.inputs["Surface"])
            log("world: camera rays -> light gray, lighting rays -> original background")

    # ---------------------------------------------------------------- 9) explode_factor 关键帧
    keys = [(1, 0.0, "LINEAR"), (F_EXP_START, 0.0, "LINEAR"), (F_EXP_END, 1.0, "LINEAR"),
            (F_HOLD_END, 1.0, "BEZIER"), (F_RESET_END, 0.0, "LINEAR"), (FRAME_END, 0.0, "LINEAR")]
    for f, v, _ in keys:
        ctrl["explode_factor"] = v
        ctrl.keyframe_insert(data_path='["explode_factor"]', frame=f)
    act = ctrl.animation_data.action
    fcurves = []
    try:
        fcurves = list(act.fcurves)
    except Exception:  # noqa: BLE001
        pass
    if not fcurves:
        try:
            for layer in act.layers:
                for strip in layer.strips:
                    for cb in strip.channelbags:
                        fcurves.extend(cb.fcurves)
        except Exception as exc:  # noqa: BLE001
            log("fcurve enumerate skip:", exc)
    for fc in fcurves:
        for kp, (_, _, interp) in zip(fc.keyframe_points, keys):
            kp.interpolation = interp
            kp.handle_left_type = "AUTO_CLAMPED"
            kp.handle_right_type = "AUTO_CLAMPED"
        fc.update()
    log("explode_factor fcurves:", len(fcurves))

    # ---------------------------------------------------------------- 10) 渲染设置
    SCENE.render.engine = "CYCLES"
    SCENE.cycles.device = "CPU"
    SCENE.cycles.samples = 96
    SCENE.cycles.use_denoising = True
    SCENE.render.resolution_x = 1600
    SCENE.render.resolution_y = 1200
    SCENE.render.resolution_percentage = 100
    SCENE.render.image_settings.media_type = "IMAGE"
    SCENE.render.image_settings.file_format = "PNG"
    SCENE.render.image_settings.color_mode = "RGB"

    # ---------------------------------------------------------------- 11) 驱动器验证
    watch = ["BD_Deer_Head", "BD_Antler", "BD_Eye_L", "BD_Lingzhi", "BD_SilverFoil", "BD_Cavity", "BD_Seal",
             "BD_Deer_Body", "BD_Leg_LF", "BD_Tail"]
    SCENE.frame_set(1)
    bpy.context.view_layer.update()
    dg = bpy.context.evaluated_depsgraph_get()
    base_pos = {n: bpy.data.objects[n].evaluated_get(dg).matrix_world.translation.copy() for n in watch}
    for f in (1, 18, 36, 60, 96, 120, 156, 196, 226, 246, 276, 306, 325, 345, 360):
        SCENE.frame_set(f)
        bpy.context.view_layer.update()
        dg = bpy.context.evaluated_depsgraph_get()
        row = {"f": f, "ef": round(ctrl["explode_factor"], 3)}
        for n in watch:
            p = bpy.data.objects[n].evaluated_get(dg).matrix_world.translation
            d = p - base_pos[n]
            row[n] = [round(d.x, 4), round(d.y, 4), round(d.z, 4)]
        row["hl_hidden"] = bool(HL_OBJS[0].evaluated_get(dg).hide_render)
        row["lbl_hidden"] = bool(LABEL_OBJS[0].evaluated_get(dg).hide_render)
        log("check", row)

    part_names = [o.name for o in bpy.data.objects if o.type == "MESH" and o.name.startswith("BD_") and not o.name.startswith("BD_Explode")]
    total_faces = sum(len(bpy.data.objects[n].data.polygons) for n in part_names)
    log("parts:", len(part_names), "total polys (BD parts):", total_faces,
        "tris:", sum(len(p.vertices) - 2 for n in part_names for p in bpy.data.objects[n].data.polygons))

    SCENE.frame_set(1)
    bpy.ops.wm.save_as_mainfile(filepath=OUT_BLEND)
    log("saved", OUT_BLEND)

    if "--render-stills" in sys.argv:
        stills = [
            (18, "bamboo_deer_cup_refined_01_assemble.png"),
            (105, "bamboo_deer_cup_refined_02_head_lift.png"),
            (276, "bamboo_deer_cup_refined_03_full_highlight.png"),
            (325, "bamboo_deer_cup_refined_04_reset.png"),
        ]
        for f, fname in stills:
            SCENE.frame_set(f)
            SCENE.render.filepath = os.path.join(BASE, fname)
            log("render", fname, "frame", f)
            bpy.ops.render.render(write_still=True)
        SCENE.frame_set(1)
        log("stills done")


if __name__ == "__main__":
    main()