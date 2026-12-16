"""silver_palace 可拆解展示装配（T18 精修版 · SP，另存 refined 产物，不覆盖原 T11 资产）

基于同目录 silver_palace.blend（原始 15 个网格对象，21,212 三角面）按真实装配关系拆出
可独立控制的部件，建立驱动器（explode_factor / DIST / STAGE / stage_delay / dist_scale），
添加高亮副本（HL_*）、标注（LBL_* / LDR_*）与 450 帧 @30fps 镜头动画，另存为
silver_palace_explode_refined.blend（.blend 被 .gitignore 忽略，仅本地交付），并可渲染验证帧。
T18 精修：四层结构不变，新增 SEQ_DELAY 子阶段错峰（屋面/屋脊/鸱吻/戗脊/风铃、额枋/斗栱、立柱/隔扇门/壶门板分级联动），
展开段线性窗口与停留/复位曲线分离，镜头与标注阈值优化；不删面、不减面、不覆盖原 silver_palace.blend / .glb / T11 产物。

用法（本目录下）：
  blender -b silver_palace.blend --python build_explode.py
  blender -b silver_palace.blend --python build_explode.py -- --render-stills

命名规范见 assets/models/模型提示词/宁波博物馆_可拆解动画提示词.md（SP 前缀）：
  SP_Roof_01 / SP_Ridge_01 / SP_Chiwen_L / SP_Chiwen_R / SP_HipRidge_01..04 / SP_EaveTile_01
  SP_Beam_01..04 / SP_Bracket_01..20 / SP_Column_01..10 / SP_Door_01..04 / SP_Humen_01..06
  SP_Podium_01 / SP_Railing_01 / SP_Plaque_01 / SP_Bell_01..04
控制对象：SP_EXPLODE_CTRL；高亮：HL_BracketContact_01..20、HL_ColumnTop_01..10；
标注：LBL_Roof / LBL_Bracket / LBL_Column / LBL_Podium 与对应 LDR_*。
"""

import bmesh
import bpy
import math
import os
import sys
from mathutils import Matrix, Vector

BASE = os.path.dirname(os.path.abspath(__file__))
OUT_BLEND = os.path.join(BASE, "silver_palace_explode_refined.blend")
SCENE = bpy.context.scene

# 动画参数（帧 @30fps，共 450 帧 = 15 s）
FPS = 30
FRAME_START = 1
FRAME_END = 450
F_EXPLODE_START = 30      # 1.0 s 开始展开
F_EXPLODE_END = 225       # 7.5 s 展开到位（更紧凑，留出充足停留）
F_HOLD_END = 315          # 10.5 s 停留结束（3.0 s 观察窗）
F_RESET_END = 420         # 14.0 s 复位完成（3.5 s 逆序回位）
STAGE_WINDOW = 0.34       # 每级主窗口（更短窗口 + SEQ_DELAY 子阶段错峰，节奏更清晰）
STAGE_SPACING_AT_12 = 0.017   # stage_delay=12 帧时相邻级在 explode_factor 上的起点间距
HIGHLIGHT_RGB = [1.0, 0.702, 0.0]   # #FFB300（sRGB）
HIGHLIGHT_LINEAR = (1.0, 0.46, 0.02, 1.0)
HIGHLIGHT_STRENGTH = 2.0
LABEL_RGB_LINEAR = (1.0, 0.86, 0.60, 1.0)
LABEL_STRENGTH = 2.4
LABEL_SIZE = 0.013
LABEL_SHOW_EF = 0.84
HL_SHOW_EF = 0.88
FONT_CANDIDATES = [r"C:\Windows\Fonts\msyh.ttc", r"C:\Windows\Fonts\simhei.ttf", r"C:\Windows\Fonts\msyhbd.ttc"]


def log(*a):
    print("[SP-EXPLODE]", *a)


# ------------------------------------------------------------------ 基础工具
def ensure_coll(name, parent=None):
    c = bpy.data.collections.get(name)
    if c is None:
        c = bpy.data.collections.new(name)
    target = parent or SCENE.collection
    if c.name not in [x.name for x in target.children]:
        target.children.link(c)
    return c


def comps_of_mesh(me):
    """返回 (comp_items[(root, [vertidx...])], root_of[list[int]])，按边连通分量。"""
    n = len(me.vertices)
    parent = list(range(n))

    def find(a):
        while parent[a] != a:
            parent[a] = parent[parent[a]]
            a = parent[a]
        return a

    for e in me.edges:
        a, b = find(e.vertices[0]), find(e.vertices[1])
        if a != b:
            parent[b] = a
    comps = {}
    root_of = [0] * n
    for i in range(n):
        r = find(i)
        root_of[i] = r
        comps.setdefault(r, []).append(i)
    return list(comps.items()), root_of


def bbox_of(obj):
    co = [v.co for v in obj.data.vertices]
    mn = Vector((min(c.x for c in co), min(c.y for c in co), min(c.z for c in co)))
    mx = Vector((max(c.x for c in co), max(c.y for c in co), max(c.z for c in co)))
    return mn, mx


def comp_bbox(obj, verts):
    co = [obj.data.vertices[i].co for i in verts]
    mn = Vector((min(c.x for c in co), min(c.y for c in co), min(c.z for c in co)))
    mx = Vector((max(c.x for c in co), max(c.y for c in co), max(c.z for c in co)))
    return mn, mx


def interval_gap(a0, a1, b0, b1):
    return max(0.0, a0 - b1, b0 - a1)


def describe_comps(obj, comp_items):
    out = []
    for root, verts in comp_items:
        mn, mx = comp_bbox(obj, verts)
        out.append({"root": root, "verts": verts, "mn": mn, "mx": mx, "size": mx - mn, "c": (mn + mx) * 0.5})
    return out


def cluster_comps(descs, tol=0.0015):
    """按包围盒距离（x/y/z 三轴间距均 ≤ tol）合并连通分量。"""
    n = len(descs)
    parent = list(range(n))

    def find(a):
        while parent[a] != a:
            parent[a] = parent[parent[a]]
            a = parent[a]
        return a

    for i in range(n):
        for j in range(i + 1, n):
            a, b = descs[i], descs[j]
            if (interval_gap(a["mn"].x, a["mx"].x, b["mn"].x, b["mx"].x) <= tol and
                    interval_gap(a["mn"].y, a["mx"].y, b["mn"].y, b["mx"].y) <= tol and
                    interval_gap(a["mn"].z, a["mx"].z, b["mn"].z, b["mx"].z) <= tol):
                ra, rb = find(i), find(j)
                if ra != rb:
                    parent[rb] = ra
    groups = {}
    for i in range(n):
        groups.setdefault(find(i), []).append(i)
    out = []
    for idxs in groups.values():
        mn = Vector((min(descs[k]["mn"].x for k in idxs), min(descs[k]["mn"].y for k in idxs),
                     min(descs[k]["mn"].z for k in idxs)))
        mx = Vector((max(descs[k]["mx"].x for k in idxs), max(descs[k]["mx"].y for k in idxs),
                     max(descs[k]["mx"].z for k in idxs)))
        roots = [descs[k]["root"] for k in idxs]
        out.append({"roots": roots, "mn": mn, "mx": mx, "center": (mn + mx) * 0.5,
                    "ncomp": len(idxs), "nverts": sum(len(descs[k]["verts"]) for k in idxs)})
    return out


def build_drivers(ctrl):
    """部件位置驱动器：
    location[axis] = BASE + DIST_axis * dist_scale * ease_out(stage_progress)
    stage_progress = clamp((explode_factor - (STAGE-1)*stage_delay*0.0225) / 0.46, 0, 1)
    """

    def sub_delay(name):
        """T18 精修：同层内按装配关系再做子阶段错峰（单位：explode_factor）。"""
        if name == "SP_Roof_01": return 0.00
        if name == "SP_EaveTile_01": return 0.02
        if name == "SP_Ridge_01": return 0.05
        if name.startswith("SP_Chiwen"): return 0.09
        if name.startswith("SP_HipRidge"): return 0.03
        if name == "SP_Plaque_01": return 0.02
        if name.startswith("SP_Bell"): return 0.06
        if name.startswith("SP_Beam"): return 0.00
        if name.startswith("SP_Bracket"): return 0.05
        if name.startswith("SP_Column"): return 0.00
        if name.startswith("SP_Door"): return 0.04
        if name.startswith("SP_Humen"): return 0.08
        return 0.0

    def attach(obj, base, dist, stage):
        obj["STAGE"] = int(stage)
        obj["SEQ_DELAY"] = float(sub_delay(obj.name))
        obj["DIST_X"] = float(dist[0])
        obj["DIST_Y"] = float(dist[1])
        obj["DIST_Z"] = float(dist[2])
        if stage >= 4 or (abs(dist[0]) + abs(dist[1]) + abs(dist[2])) == 0.0:
            return
        for axis, key in enumerate(("DIST_X", "DIST_Y", "DIST_Z")):
            expr = (
                "%.5f + (d * ds * (1.0 - (1.0 - min(max((ef - (st - 1.0) * sd * %.4f - dl) / %.3f, 0.0), 1.0)) ** 2.0))"
                % (base[axis], STAGE_SPACING_AT_12, STAGE_WINDOW)
            )
            fc = obj.driver_add("location", axis)
            drv = fc.driver
            drv.type = "SCRIPTED"
            drv.expression = expr
            for name, target_id, path in (
                ("ef", ctrl, '["explode_factor"]'),
                ("ds", ctrl, '["dist_scale"]'),
                ("sd", ctrl, '["stage_delay"]'),
                ("st", obj, '["STAGE"]'),
                ("dl", obj, '["SEQ_DELAY"]'),
                ("d", obj, '["%s"]' % key),
            ):
                var = drv.variables.new()
                var.name = name
                var.type = "SINGLE_PROP"
                var.targets[0].id = target_id
                var.targets[0].data_path = path

    return attach


def reorigin(obj):
    """把世界坐标网格的物体原点移到其包围盒中心（不改世界位置）。"""
    mn, mx = bbox_of(obj)
    center = (mn + mx) * 0.5
    obj.data.transform(Matrix.Translation(-center))
    obj.location = center
    return center, mn, mx


def finalize(obj, name, stage, dist, group, coll, attach):
    obj.name = name
    obj.data.name = name
    for c in list(obj.users_collection):
        c.objects.unlink(obj)
    coll.objects.link(obj)
    center, mn, mx = reorigin(obj)
    obj["GROUP"] = group
    attach(obj, center, dist, stage)
    obj["SRC_BBOX_MIN"] = [round(v, 5) for v in mn]
    obj["SRC_BBOX_MAX"] = [round(v, 5) for v in mx]
    return obj, center, mn, mx


def split_groups(src, groups, coll, attach):
    """按连通分量根集合把 src 拆成多个对象（不删面：每个面只随其所属分量走）。"""
    comp_items, root_of = comps_of_mesh(src.data)
    results = {}
    for g in groups:
        name = g["name"]
        roots = set(g["roots"])
        dup = src.copy()
        dup.data = src.data.copy()
        dup.name = name
        coll.objects.link(dup)
        bm = bmesh.new()
        bm.from_mesh(dup.data)
        bm.verts.ensure_lookup_table()
        bm.faces.ensure_lookup_table()
        del_faces = [f for f in bm.faces if root_of[f.verts[0].index] not in roots]
        if del_faces:
            bmesh.ops.delete(bm, geom=del_faces, context="FACES")
        loose = [v for v in bm.verts if not v.link_faces]
        if loose:
            bmesh.ops.delete(bm, geom=loose, context="VERTS")
        bm.to_mesh(dup.data)
        bm.free()
        dup.data.update()
        obj, center, mn, mx = finalize(dup, name, g["stage"], g["dist"], g["group"], coll, attach)
        results[name] = {"obj": obj, "center": center, "mn": mn, "mx": mx}
    bpy.data.objects.remove(src, do_unlink=True)
    return results


def add_visibility_driver(obj, ctrl, expression, extra_vars=()):
    """给 hide_render / hide_viewport 加驱动器，返回显隐由表达式决定（1 隐藏 / 0 显示）。"""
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


# ------------------------------------------------------------------ 主流程
def main():
    log("Blender", bpy.app.version_string, "file", bpy.data.filepath)
    SCENE.render.fps = FPS
    SCENE.frame_start = FRAME_START
    SCENE.frame_end = FRAME_END

    top = ensure_coll("SP_EXPLODE")
    coll_s1 = ensure_coll("SP_Stage1_Roof", top)
    coll_s2 = ensure_coll("SP_Stage2_Bracket", top)
    coll_s3 = ensure_coll("SP_Stage3_ColumnDoor", top)
    coll_s4 = ensure_coll("SP_Stage4_Podium", top)
    coll_ctrl = ensure_coll("SP_Control", top)
    coll_hl = ensure_coll("SP_Highlight", top)
    coll_lbl = ensure_coll("SP_Label", top)
    coll_cam = ensure_coll("SP_Camera", top)

    # 0) 源对象网格统一到世界坐标（全部归零）
    src_names = ["Roof", "Roof_Ridge", "Roof_Chiwen", "Roof_HipRidge", "Roof_EaveTile",
                 "Brackets", "Columns", "Doors", "Plaque", "Podium_Base", "Podium_Railing",
                 "Bell_1", "Bell_2", "Bell_3", "Bell_4"]
    src = {}
    for n in src_names:
        o = bpy.data.objects.get(n)
        assert o is not None, "缺少源对象 " + n
        mw = o.matrix_world.copy()
        o.data.transform(mw)
        o.matrix_world = Matrix.Identity(4)
        o.animation_data_clear()
        src[n] = o

    # 1) 控制对象
    ctrl = bpy.data.objects.new("SP_EXPLODE_CTRL", None)
    ctrl.empty_display_type = "PLAIN_AXES"
    ctrl.empty_display_size = 0.06
    coll_ctrl.objects.link(ctrl)
    defaults = {
        "explode_factor": (0.0, 0.0, 1.0, "总拆解进度：0 合体，1 完全展开"),
        "stage_count": (4, 2, 4, "分几个层级展开（4 级：屋顶 / 斗栱额枋 / 柱与门窗 / 台基栏杆）"),
        "stage_delay": (12.0, 4.0, 24.0, "相邻层级错峰（帧等效，默认 12；T18 精修再叠加同层 SEQ_DELAY 子阶段）"),
        "speed": (0.35, 0.05, 1.0, "构件沿拆解轴移动速度（米/秒；当前节奏已烘焙进 explode_factor 曲线）"),
        "dist_scale": (1.0, 0.2, 2.0, "所有拆解距离的总倍率；只调某一级时改该部件的 DIST_X/Y/Z"),
        "hold_time": (3.0, 0.0, 6.0, "完全展开后停留时间（秒；精修 3.0 s，帧 225–315）"),
        "reset_time": (3.5, 0.5, 6.0, "复位时长（秒；精修 3.5 s，帧 315–420）"),
        "reset_ease": ("ease_in_out", None, None, "复位曲线：ease_in_out / linear / ease_out"),
        "highlight_strength": (HIGHLIGHT_STRENGTH, 0.0, 10.0, "关键部件高亮自发光强度"),
        "label_visible": (1, 0, 1, "是否显示标注（1 显示，0 隐藏）"),
        "label_offset": (0.03, 0.0, 0.2, "标注文字与部件的间距（米）"),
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
    ctrl["label_show_ef"] = LABEL_SHOW_EF
    ctrl["highlight_show_ef"] = HL_SHOW_EF
    try:
        ctrl.id_properties_ui("highlight_rgb").update(subtype="COLOR", min=0.0, max=1.0,
                                                     description="关键部件高亮色 #FFB300")
    except Exception as exc:  # noqa: BLE001
        log("ui prop skip highlight_rgb", exc)

    attach = build_drivers(ctrl)
    parts = {}

    # ---------------------------------------------------------------- 一级：屋顶 + 匾额 + 风铃
    DIST_ROOF = (0.0, 0.0, 0.25)
    for n, new_name, grp in (("Roof", "SP_Roof_01", "Roof"), ("Roof_Ridge", "SP_Ridge_01", "Ridge"),
                             ("Roof_EaveTile", "SP_EaveTile_01", "EaveTile")):
        obj, c, mn, mx = finalize(src.pop(n), new_name, 1, DIST_ROOF, grp, coll_s1, attach)
        parts[new_name] = {"obj": obj, "center": c, "mn": mn, "mx": mx}

    o = src.pop("Roof_Chiwen")
    comp_items, _ = comps_of_mesh(o.data)
    descs = describe_comps(o, comp_items)
    left = [d["root"] for d in descs if d["c"].x < 0]
    right = [d["root"] for d in descs if d["c"].x >= 0]
    res = split_groups(o, [
        {"name": "SP_Chiwen_L", "roots": left, "stage": 1, "dist": DIST_ROOF, "group": "Chiwen"},
        {"name": "SP_Chiwen_R", "roots": right, "stage": 1, "dist": DIST_ROOF, "group": "Chiwen"},
    ], coll_s1, attach)
    parts.update(res)

    o = src.pop("Roof_HipRidge")
    comp_items, _ = comps_of_mesh(o.data)
    descs = describe_comps(o, comp_items)
    quad = {}
    for d in descs:
        key = (1 if d["c"].x > 0 else -1, 1 if d["c"].y > 0 else -1)
        quad.setdefault(key, []).append(d["root"])
    order = [(-1, -1), (1, -1), (-1, 1), (1, 1)]
    res = split_groups(o, [
        {"name": "SP_HipRidge_%02d" % (i + 1), "roots": quad.get(key, []), "stage": 1,
         "dist": DIST_ROOF, "group": "HipRidge"}
        for i, key in enumerate(order)
    ], coll_s1, attach)
    parts.update(res)
    log("HipRidge quadrants comps:", {str(k): len(v) for k, v in quad.items()})

    # 匾额：模型正面朝 -Y（匾额在 y≈-0.095），前移取 -Y 0.08 m
    obj, c, mn, mx = finalize(src.pop("Plaque"), "SP_Plaque_01", 1, (0.0, -0.08, 0.0), "Plaque", coll_s1, attach)
    parts["SP_Plaque_01"] = {"obj": obj, "center": c, "mn": mn, "mx": mx}
    log("Plaque center", tuple(round(v, 4) for v in c), "-> -Y 0.08 (front is -Y)")

    bells = []
    for n in ("Bell_1", "Bell_2", "Bell_3", "Bell_4"):
        o = src.pop(n)
        mn, mx = bbox_of(o)
        cc = (mn + mx) * 0.5
        bells.append((cc.y, cc.x, o))
    bells.sort(key=lambda t: (round(t[0], 3), round(t[1], 3)))
    for i, (_, _, o) in enumerate(bells):
        obj, c, mn, mx = finalize(o, "SP_Bell_%02d" % (i + 1), 1, (0.0, 0.0, -0.04), "Bell", coll_s1, attach)
        parts[obj.name] = {"obj": obj, "center": c, "mn": mn, "mx": mx}

    # ---------------------------------------------------------------- 二级：斗栱与额枋（+Z 0.15）
    DIST_BRACKET = (0.0, 0.0, 0.15)
    o = src.pop("Brackets")
    comp_items, _ = comps_of_mesh(o.data)
    descs = describe_comps(o, comp_items)
    beams = [d for d in descs if max(d["size"].x, d["size"].y) > 0.08]
    pods = [d for d in descs if d not in beams and 0.010 <= d["size"].x <= 0.015 and 0.010 <= d["size"].y <= 0.015
            and 0.123 <= d["c"].z <= 0.129]
    rest = [d for d in descs if d not in beams and d not in pods]
    log("Brackets comps:", len(descs), "beams", len(beams), "podou anchors", len(pods), "rest", len(rest))
    assert len(pods) == 20, "栌斗锚点应为 20，实际 %d" % len(pods)
    assert len(beams) == 8, "额枋/普拍枋应为 8 段，实际 %d" % len(beams)
    clusters = {i: [pods[i]["root"]] for i in range(len(pods))}
    for d in rest:
        best = min(range(len(pods)), key=lambda i: (d["c"].x - pods[i]["c"].x) ** 2 + (d["c"].y - pods[i]["c"].y) ** 2)
        clusters[best].append(d["root"])
    bracket_clusters = []
    for i, d in enumerate(pods):
        mn = Vector((min(descs[j]["mn"].x for j in range(len(descs)) if descs[j]["root"] in clusters[i]),
                     min(descs[j]["mn"].y for j in range(len(descs)) if descs[j]["root"] in clusters[i]),
                     min(descs[j]["mn"].z for j in range(len(descs)) if descs[j]["root"] in clusters[i])))
        mx = Vector((max(descs[j]["mx"].x for j in range(len(descs)) if descs[j]["root"] in clusters[i]),
                     max(descs[j]["mx"].y for j in range(len(descs)) if descs[j]["root"] in clusters[i]),
                     max(descs[j]["mx"].z for j in range(len(descs)) if descs[j]["root"] in clusters[i])))
        bracket_clusters.append({"roots": clusters[i], "anchor_xy": (d["c"].x, d["c"].y), "mn": mn, "mx": mx,
                                 "center": d["c"], "podu": d["verts"]})
    bracket_clusters.sort(key=lambda g: (round(g["center"].y, 3), g["center"].x))

    def beam_key(d):
        if d["size"].x > d["size"].y:
            return ("X", 1 if d["c"].y > 0 else -1)
        return ("Y", 1 if d["c"].x > 0 else -1)

    bmap = {}
    for d in beams:
        bmap.setdefault(beam_key(d), []).append(d["root"])
    order_keys = [("X", -1), ("X", 1), ("Y", -1), ("Y", 1)]
    assert all(k in bmap for k in order_keys), ("beam keys", list(bmap.keys()))

    groups = [{"name": "SP_Beam_%02d" % (i + 1), "roots": bmap[k], "stage": 2, "dist": DIST_BRACKET, "group": "Beam"}
              for i, k in enumerate(order_keys)]
    groups += [{"name": "SP_Bracket_%02d" % (i + 1), "roots": g["roots"], "stage": 2,
                "dist": DIST_BRACKET, "group": "Bracket"} for i, g in enumerate(bracket_clusters)]
    # 高亮副本 HL_BracketContact_XX：复制每朵斗栱的栌斗几何（先做，此时源对象 o 还在）
    hl_mat = bpy.data.materials.new("M_Highlight_SP")
    hl_mat.use_nodes = True
    hnt = hl_mat.node_tree
    for n in list(hnt.nodes):
        hnt.nodes.remove(n)
    hout = hnt.nodes.new("ShaderNodeOutputMaterial")
    hem = hnt.nodes.new("ShaderNodeEmission")
    hem.inputs["Color"].default_value = HIGHLIGHT_LINEAR
    hem.inputs["Strength"].default_value = HIGHLIGHT_STRENGTH
    hnt.links.new(hem.outputs["Emission"], hout.inputs["Surface"])
    try:
        hfc = hnt.driver_add('nodes["Emission"].inputs[1].default_value')
        hdrv = hfc.driver
        hdrv.type = "SCRIPTED"
        hdrv.expression = "hs"
        hvar = hdrv.variables.new()
        hvar.name = "hs"
        hvar.type = "SINGLE_PROP"
        hvar.targets[0].id = ctrl
        hvar.targets[0].data_path = '["highlight_strength"]'
    except Exception as exc:  # noqa: BLE001
        log("highlight strength driver skip:", exc)

    hl_podu = []
    for i, g in enumerate(bracket_clusters):
        keep = set(g["podu"])
        dup = o.copy()
        dup.data = o.data.copy()
        dup.name = "HL_BracketContact_%02d" % (i + 1)
        coll_hl.objects.link(dup)
        bm = bmesh.new()
        bm.from_mesh(dup.data)
        bm.verts.ensure_lookup_table()
        bm.faces.ensure_lookup_table()
        del_faces = [f for f in bm.faces if f.verts[0].index not in keep]
        if del_faces:
            bmesh.ops.delete(bm, geom=del_faces, context="FACES")
        loose = [v for v in bm.verts if not v.link_faces]
        if loose:
            bmesh.ops.delete(bm, geom=loose, context="VERTS")
        bm.to_mesh(dup.data)
        bm.free()
        dup.data.update()
        dup.data.materials.clear()
        dup.data.materials.append(hl_mat)
        for p in dup.data.polygons:
            p.material_index = 0
        hl_c, _, _ = reorigin(dup)
        hl_podu.append({"obj": dup, "center": hl_c})

    res = split_groups(o, groups, coll_s2, attach)
    parts.update(res)
    log("Bracket names:", ["SP_Bracket_%02d" % (i + 1) for i in range(len(bracket_clusters))])

    # ---------------------------------------------------------------- 三级：柱 + 隔扇门 + 壶门板（径向 0.06）
    DIST_RADIAL = 0.06
    o = src.pop("Columns")
    comp_items, _ = comps_of_mesh(o.data)
    descs = describe_comps(o, comp_items)
    shafts = [d for d in descs if d["size"].z > 0.06]
    assert len(shafts) == 10, "柱身锚点应为 10，实际 %d" % len(shafts)
    col_clusters = {i: [shafts[i]["root"]] for i in range(len(shafts))}
    for d in descs:
        if d in shafts:
            continue
        best = min(range(len(shafts)), key=lambda i: (d["c"].x - shafts[i]["c"].x) ** 2 + (d["c"].y - shafts[i]["c"].y) ** 2)
        col_clusters[best].append(d["root"])
    col_infos = []
    for i, a in enumerate(shafts):
        mn = Vector((min(d["mn"].x for d in descs if d["root"] in col_clusters[i]),
                     min(d["mn"].y for d in descs if d["root"] in col_clusters[i]),
                     min(d["mn"].z for d in descs if d["root"] in col_clusters[i])))
        mx = Vector((max(d["mx"].x for d in descs if d["root"] in col_clusters[i]),
                     max(d["mx"].y for d in descs if d["root"] in col_clusters[i]),
                     max(d["mx"].z for d in descs if d["root"] in col_clusters[i])))
        col_infos.append({"roots": col_clusters[i], "center": a["c"], "top_xy": (a["c"].x, a["c"].y),
                          "top_z": mx.z, "mn": mn, "mx": mx})
    col_infos.sort(key=lambda g: (round(g["center"].y, 3), g["center"].x))
    col_groups = []
    for i, g in enumerate(col_infos):
        cx, cy = g["center"].x, g["center"].y
        norm = max((cx * cx + cy * cy) ** 0.5, 1e-6)
        dist = (cx / norm * DIST_RADIAL, cy / norm * DIST_RADIAL, 0.0)
        g["dist"] = dist
        col_groups.append({"name": "SP_Column_%02d" % (i + 1), "roots": g["roots"], "stage": 3,
                           "dist": dist, "group": "Column"})
    res = split_groups(o, col_groups, coll_s3, attach)
    parts.update(res)
    log("Columns:", [(i + 1, tuple(round(v, 3) for v in g["center"]), tuple(round(v, 4) for v in g["dist"]))
                     for i, g in enumerate(col_infos)])

    o = src.pop("Doors")
    comp_items, _ = comps_of_mesh(o.data)
    descs = describe_comps(o, comp_items)
    dclusters = cluster_comps(descs, tol=0.0015)
    log("Doors clusters:", [(tuple(round(v, 3) for v in c["center"]), tuple(round(v, 3) for v in c["mx"] - c["mn"]))
                            for c in dclusters])
    assert len(dclusters) == 8, "门/壶门板应聚成 8 组，实际 %d" % len(dclusters)
    front_groups = []
    other_groups = []
    for cl in dclusters:
        if cl["center"].y < -0.04:
            # 前檐左右两次间各一樘双扇隔扇门 → 按中缝拆成 4 扇
            mid_x = cl["center"].x
            left_roots, right_roots = [], []
            for d in descs:
                if d["root"] in cl["roots"]:
                    (left_roots if d["c"].x < mid_x else right_roots).append(d["root"])
            assert left_roots and right_roots, "隔扇门中缝拆分失败"
            for roots, cx in ((left_roots, mid_x - 0.016), (right_roots, mid_x + 0.016)):
                front_groups.append({"roots": roots, "center": Vector((cx, cl["center"].y, cl["center"].z))})
        else:
            other_groups.append(cl)
    front_groups.sort(key=lambda g: g["center"].x)
    assert len(front_groups) == 4, "隔扇门应为 4 扇，实际 %d" % len(front_groups)
    # 壶门板：背面 2、左侧 2、右侧 2
    back = sorted([c for c in other_groups if c["center"].y > 0.04], key=lambda c: c["center"].x)
    lefts = sorted([c for c in other_groups if c["center"].x < -0.09], key=lambda c: c["center"].y)
    rights = sorted([c for c in other_groups if c["center"].x > 0.09], key=lambda c: c["center"].y)
    humens = back + lefts + rights
    assert len(humens) == 6, "壶门板应为 6，实际 %d" % len(humens)

    def radial_dist(cx, cy):
        norm = max((cx * cx + cy * cy) ** 0.5, 1e-6)
        return (cx / norm * DIST_RADIAL, cy / norm * DIST_RADIAL, 0.0)

    door_groups = []
    for i, g in enumerate(front_groups):
        door_groups.append({"name": "SP_Door_%02d" % (i + 1), "roots": g["roots"], "stage": 3,
                            "dist": radial_dist(g["center"].x, g["center"].y), "group": "Door"})
    for i, g in enumerate(humens):
        door_groups.append({"name": "SP_Humen_%02d" % (i + 1), "roots": g["roots"], "stage": 3,
                            "dist": radial_dist(g["center"].x, g["center"].y), "group": "Humen"})
    res = split_groups(o, door_groups, coll_s3, attach)
    parts.update(res)

    # ---------------------------------------------------------------- 四级：须弥座台基与栏杆（固定对照）
    obj, c, mn, mx = finalize(src.pop("Podium_Base"), "SP_Podium_01", 4, (0.0, 0.0, 0.0), "Podium", coll_s4, attach)
    parts["SP_Podium_01"] = {"obj": obj, "center": c, "mn": mn, "mx": mx}
    obj, c, mn, mx = finalize(src.pop("Podium_Railing"), "SP_Railing_01", 4, (0.0, 0.0, 0.0), "Railing", coll_s4, attach)
    parts["SP_Railing_01"] = {"obj": obj, "center": c, "mn": mn, "mx": mx}

    log("Total SP parts:", len(parts), "objects left in src:", list(src.keys()))

    # ---------------------------------------------------------------- 高亮副本（接触面）
    # hl_mat 已在斗栱段创建（M_Highlight_SP，Emission #FFB300，强度由 highlight_strength 驱动）
    def make_box_mesh(name, sx, sy, sz):
        me = bpy.data.meshes.new(name)
        bm = bmesh.new()
        bmesh.ops.create_cube(bm, size=1.0)
        bmesh.ops.scale(bm, vec=Vector((sx, sy, sz)), verts=bm.verts)
        bm.to_mesh(me)
        bm.free()
        me.materials.append(hl_mat)
        return me

    pad_column_me = make_box_mesh("HL_ColumnTop_pad", 0.015, 0.015, 0.0012)

    hl_objects = []
    for i, hl_info in enumerate(hl_podu):
        br_name = "SP_Bracket_%02d" % (i + 1)
        br_obj = parts[br_name]["obj"]
        hl = hl_info["obj"]
        hl.parent = br_obj
        hl.location = hl_info["center"] - br_obj.location
        hl.scale = (1.08, 1.08, 1.08)
        add_visibility_driver(hl, ctrl, "0.0 if ef > %.2f else 1.0" % HL_SHOW_EF)
        hl["HL_FOR"] = br_name
        hl_objects.append(hl)
    for i, g in enumerate(col_infos):
        col_name = "SP_Column_%02d" % (i + 1)
        col_obj = parts[col_name]["obj"]
        hl = bpy.data.objects.new("HL_ColumnTop_%02d" % (i + 1), pad_column_me)
        coll_hl.objects.link(hl)
        hl.parent = col_obj
        world = Vector((g["top_xy"][0], g["top_xy"][1], g["top_z"] + 0.0006))
        hl.location = world - col_obj.location
        add_visibility_driver(hl, ctrl, "0.0 if ef > %.2f else 1.0" % HL_SHOW_EF)
        hl["HL_FOR"] = col_name
        hl_objects.append(hl)
    log("Highlight objects:", len(hl_objects))

    # ---------------------------------------------------------------- 相机（先建，供标注朝向约束）
    cam_data = bpy.data.cameras.new("SP_CAM")
    cam_data.lens = 85.0
    cam_data.sensor_width = 36.0
    cam_data.clip_start = 0.01
    cam_data.clip_end = 50.0
    cam = bpy.data.objects.new("SP_CAM", cam_data)
    coll_cam.objects.link(cam)
    SCENE.camera = cam

    def set_cam(frame, az_deg, el_deg, dist, tz, tx=0.0, ty=0.0):
        az = math.radians(az_deg)
        el = math.radians(el_deg)
        target = Vector((tx, ty, tz))
        pos = target + Vector((math.sin(az) * math.cos(el), -math.cos(az) * math.cos(el), math.sin(el))) * dist
        cam.location = pos
        cam.rotation_euler = (target - pos).to_track_quat("-Z", "Y").to_euler()
        cam.keyframe_insert("location", frame=frame)
        cam.keyframe_insert("rotation_euler", frame=frame)

    shot = [
        (1, -22.0, 8.0, 1.38, 0.15),
        (30, 12.0, 8.0, 1.38, 0.15),
        (90, 17.0, 15.0, 1.72, 0.225),
        (150, 20.0, 21.0, 1.92, 0.265),
        (225, 24.0, 28.0, 2.00, 0.285),
        (315, 27.0, 29.0, 2.00, 0.285),
        (360, 24.0, 28.0, 1.94, 0.275),
        (420, 19.0, 19.0, 1.68, 0.22),
        (450, 15.0, 14.0, 1.40, 0.155),
    ]
    for f, az, el, dist, tz in shot:
        set_cam(f, az, el, dist, tz)

    # ---------------------------------------------------------------- 标注文字与引线
    label_mat = bpy.data.materials.new("M_Label_SP")
    label_mat.use_nodes = True
    lnt = label_mat.node_tree
    for n in list(lnt.nodes):
        lnt.nodes.remove(n)
    lout = lnt.nodes.new("ShaderNodeOutputMaterial")
    lem = lnt.nodes.new("ShaderNodeEmission")
    lem.inputs["Color"].default_value = LABEL_RGB_LINEAR
    lem.inputs["Strength"].default_value = LABEL_STRENGTH
    lnt.links.new(lem.outputs["Emission"], lout.inputs["Surface"])

    # 标签底板材质（深蓝黑自发光，不受灯光影响，任何背景下都清晰）
    bg_mat = bpy.data.materials.new("M_LabelBG_SP")
    bg_mat.use_nodes = True
    bnt = bg_mat.node_tree
    for n in list(bnt.nodes):
        bnt.nodes.remove(n)
    bout = bnt.nodes.new("ShaderNodeOutputMaterial")
    bem = bnt.nodes.new("ShaderNodeEmission")
    bem.inputs["Color"].default_value = (0.012, 0.016, 0.028, 1.0)
    bem.inputs["Strength"].default_value = 1.0
    bnt.links.new(bem.outputs["Emission"], bout.inputs["Surface"])

    # 引线材质（琥珀色）
    leader_mat = bpy.data.materials.new("M_Leader_SP")
    leader_mat.use_nodes = True
    rnt = leader_mat.node_tree
    for n in list(rnt.nodes):
        rnt.nodes.remove(n)
    rout = rnt.nodes.new("ShaderNodeOutputMaterial")
    rem = rnt.nodes.new("ShaderNodeEmission")
    rem.inputs["Color"].default_value = (1.0, 0.42, 0.02, 1.0)
    rem.inputs["Strength"].default_value = 1.6
    rnt.links.new(rem.outputs["Emission"], rout.inputs["Surface"])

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

    labels = [
        ("LBL_Roof", "屋顶：单檐歇山，瓦垄瓦当", (-0.36, -0.10, 0.50), "LEFT",
         [(-0.232, -0.10, 0.50), (-0.185, -0.055, 0.475), (-0.115, -0.015, 0.44)]),
        ("LBL_Bracket", "斗栱：承托出檐，分散屋面荷载", (0.37, -0.09, 0.335), "RIGHT",
         [(0.222, -0.09, 0.335), (0.165, -0.06, 0.32), (0.11, -0.03, 0.30)]),
        ("LBL_Column", "立柱：十柱承托额枋与斗栱", (-0.36, -0.17, 0.175), "LEFT",
         [(-0.228, -0.17, 0.175), (-0.198, -0.135, 0.158), (-0.17, -0.095, 0.128)]),
        ("LBL_Podium", "须弥座：束腰叠涩，承托殿身", (-0.36, -0.17, 0.045), "LEFT",
         [(-0.218, -0.17, 0.045), (-0.175, -0.145, 0.038), (-0.14, -0.118, 0.03)]),
    ]
    label_objects = []
    for name, text, pos, align, lead in labels:
        cu = bpy.data.curves.new(name, "FONT")
        cu.body = text
        cu.font = font
        cu.size = LABEL_SIZE
        cu.align_x = align
        cu.align_y = "CENTER"
        cu.extrude = 0.0001
        cu.materials.append(label_mat)
        tobj = bpy.data.objects.new(name, cu)
        coll_lbl.objects.link(tobj)
        tobj.location = pos
        con = tobj.constraints.new("COPY_ROTATION")
        con.target = cam
        con.name = "FaceCamera"
        add_visibility_driver(tobj, ctrl, "0.0 if (ef > %.2f and lv > 0.5) else 1.0" % LABEL_SHOW_EF,
                              extra_vars=[("lv", '["label_visible"]')])
        label_objects.append(tobj)

        lname = name.replace("LBL_", "LDR_")
        lc = bpy.data.curves.new(lname, "CURVE")
        lc.dimensions = "3D"
        lc.bevel_depth = 0.0008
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

    # 给每个标注文字加一块深色底板（子对象，随文字一起朝向相机、一起显隐）
    bpy.context.view_layer.update()
    for tobj in label_objects:
        xs = [c[0] for c in tobj.bound_box]
        ys = [c[1] for c in tobj.bound_box]
        x0, x1 = min(xs) - 0.007, max(xs) + 0.007
        y0, y1 = min(ys) - 0.005, max(ys) + 0.005
        me = bpy.data.meshes.new(tobj.name + "_BG")
        bm = bmesh.new()
        vs = [bm.verts.new((x0, y0, -0.0015)), bm.verts.new((x1, y0, -0.0015)),
              bm.verts.new((x1, y1, -0.0015)), bm.verts.new((x0, y1, -0.0015))]
        bm.faces.new(vs)
        bm.to_mesh(me)
        bm.free()
        me.materials.append(bg_mat)
        bg = bpy.data.objects.new(tobj.name + "_BG", me)
        coll_lbl.objects.link(bg)
        bg.parent = tobj
        bg.location = (0.0, 0.0, 0.0)
        add_visibility_driver(bg, ctrl, "0.0 if (ef > %.2f and lv > 0.5) else 1.0" % LABEL_SHOW_EF,
                              extra_vars=[("lv", '["label_visible"]')])
    log("labels:", [o.name for o in label_objects], "bbox widths:",
        [(o.name, round(max(c[0] for c in o.bound_box) - min(c[0] for c in o.bound_box), 4)) for o in label_objects])

    # ---------------------------------------------------------------- explode_factor 关键帧（唯一手 K 的曲线）
    keys = [
        (1, 0.0, "CONSTANT"), (F_EXPLODE_START, 0.0, "LINEAR"),
        (F_EXPLODE_END, 1.0, "LINEAR"), (F_HOLD_END, 1.0, "BEZIER"),
        (F_RESET_END, 0.0, "LINEAR"), (450, 0.0, "CONSTANT"),
    ]
    for f, v, _interp in keys:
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
    interp_by_frame = {f: it for f, _v, it in keys}
    for fc in fcurves:
        for kp in fc.keyframe_points:
            f = round(kp.co.x)
            kp.interpolation = interp_by_frame.get(f, "BEZIER")
            kp.handle_left_type = "AUTO_CLAMPED"
            kp.handle_right_type = "AUTO_CLAMPED"
        fc.update()
    log("explode_factor fcurves:", len(fcurves))

    # ---------------------------------------------------------------- 渲染设置
    SCENE.render.engine = "CYCLES"
    SCENE.cycles.device = "CPU"
    SCENE.cycles.samples = 96
    SCENE.cycles.use_denoising = True
    SCENE.render.resolution_x = 1600
    SCENE.render.resolution_y = 1200
    SCENE.render.resolution_percentage = 100
    SCENE.render.image_settings.file_format = "PNG"
    SCENE.render.image_settings.color_mode = "RGB"
    SCENE.view_settings.view_transform = "AgX"
    SCENE.view_settings.look = "AgX - Medium High Contrast"
    SCENE.view_settings.exposure = -0.15

    # ---------------------------------------------------------------- 验证驱动器
    def check_at(frame):
        SCENE.frame_set(frame)
        bpy.context.view_layer.update()
        dg = bpy.context.evaluated_depsgraph_get()
        res = {"frame": frame, "ef": round(ctrl["explode_factor"], 4)}
        for n in ("SP_Roof_01", "SP_Bracket_01", "SP_Column_01", "SP_Podium_01", "SP_Bell_01", "SP_Plaque_01"):
            o = parts[n]["obj"]
            oe = o.evaluated_get(dg)
            d = oe.matrix_world.translation - o.matrix_world.translation * 0
            base = parts[n]["center"]
            res[n] = [round((oe.matrix_world.translation - base)[i], 5) for i in range(3)]
        hl = hl_objects[0]
        lb = label_objects[0]
        res["hl_hidden"] = bool(hl.evaluated_get(dg).hide_render)
        res["label_hidden"] = bool(lb.evaluated_get(dg).hide_render)
        return res

    for f in (1, 15, 60, 110, 150, 225, 270, 315, 360, 400, 450):
        log("check", check_at(f))

    SCENE.frame_set(1)
    bpy.ops.wm.save_as_mainfile(filepath=OUT_BLEND)
    log("saved", OUT_BLEND)

    # ---------------------------------------------------------------- 验证帧渲染
    if "--render-stills" in sys.argv:
        stills = [
            (15, "silver_palace_refined_01_assemble.png"),
            (140, "silver_palace_refined_02_roof_bracket.png"),
            (270, "silver_palace_refined_03_full_highlight.png"),
            (360, "silver_palace_refined_04_reset.png"),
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