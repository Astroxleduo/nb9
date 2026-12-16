"""sedan_chair 万工轿 可拆解展示装配（T11 · SC）

基于同目录 sedan_chair.blend（原有 17 个展品网格，合计 10,154 面；不删面、不减面、不覆盖原文件）
重建可拆解动画：按 SC 规范拆分为约 60 个可独立控制的部件，新增小榫头几何与高亮/标注/相机。

- 控制对象 SC_EXPLODE_CTRL（SP 参数组 + board_stagger）。
- 四级部件：
  ① 轿顶五座牌楼 SC_Pavilion_C / L1 / L2 / R1 / R2 与正中魁星 SC_KuiXing：+Z 0.60 m（中央与魁星 0.68 m）
  ② 16 块轿檐花板 SC_Eave_01..16：沿各自外法线 0.30 m，按顺时针依次错峰 board_stagger 帧；
     排穗 SC_Tassel_01..16：随对应花板同移并追加 0.05 m（共 0.35 m）
  ③ 四面围板 SC_Panel_F/B/L/R 与彩绘玻璃 SC_Glass_01..12：沿各面外法线 0.35 m；
     四角龙头花板 SC_DragonHead_01..04 与角饰 SC_Ornament_01..04：沿 45° 斜向外出 0.25 m；
     花板上下榫头 SC_Tenon_01..16（随花板）
  ④ 轿底板 SC_BaseBoard 固定；两根轿杠 SC_Pole_L / SC_Pole_R 沿 ∓Y / ±Y 各外抽 0.40 m
- 540 帧 @30 fps（18 s）：0–2 s 合体环视 60°；2–5 s 牌楼升起；5–9 s 花板顺时针外移；
  9–12 s 围板/玻璃外移、龙头花板斜出；12–14 s 轿杠抽出；14–16 s 停留（高亮 #FFB300 强度 2.0 +
  标注「榫卯：全轿不用一枚钉子」「花板：数百片可拆卸，装箱运输」）；16–17.5 s 逆序复位；17.5–18 s 收尾。
- 另存 sedan_chair_explode.blend（.blend 被 .gitignore 忽略，仅本地交付）；--render-stills 渲染 4 张验证帧。

用法（本目录下）：
  blender -b sedan_chair.blend --python build_explode.py
  blender -b sedan_chair.blend --python build_explode.py -- --render-stills
"""

import bpy
import bmesh
import math
import os
import sys
from mathutils import Matrix, Vector

BASE = os.path.dirname(os.path.abspath(__file__))
OUT_BLEND = os.path.join(BASE, "sedan_chair_explode_refined.blend")
SCENE = bpy.context.scene

FPS = 30
FRAME_START = 1
FRAME_END = 540
F_EXPAND_START = 60      # 2.0 s
F_EXPAND_END = 420       # 14.0 s
F_HOLD_END = 480         # 16.0 s
F_RESET_END = 525        # 17.5 s
EXPAND_FRAMES = 360.0    # 60 -> 420
EF_PER_FRAME = 1.0 / EXPAND_FRAMES

# 各阶段在 explode_factor 上的窗口（ef = (frame-60)/360，展开段近似线性）
W_PAV = (0.0, 0.25)              # 2–5 s
W_EAVE = (0.25, 0.20)            # 5–9 s，16 块依次错峰 board_stagger 帧
W_BODY = (0.583333, 0.25)        # 9–12 s 围板/玻璃
W_DRAGON = (0.62, 0.213333)      # 9.7–12 s 龙头花板/角饰
W_POLE = (0.833333, 0.166667)    # 12–14 s 轿杠
BOARD_STAGGER_DEFAULT = 3.0

# 尺寸与位移（米）
D_PAV_C = 0.68        # 中央牌楼 0.60 + 0.08
D_PAV_SIDE = 0.60
D_EAVE = 0.30
D_TASSEL = 0.35       # 随花板 0.30 + 末端 0.05
D_PANEL = 0.35
D_GLASS = 0.35
D_DRAGON = 0.25
D_ORNAMENT = 0.25
D_POLE = 0.40

HIGHLIGHT_RGB = [1.0, 0.702, 0.0]   # #FFB300（sRGB）
HIGHLIGHT_LINEAR = (0.36, 0.1624, 0.0086, 1.0)  # #FFB300 线性值 × 0.36：AgX 视图 + strength 2.0 下仍呈琥珀色不泛白
HIGHLIGHT_STRENGTH = 2.0
LABEL_RGB_LINEAR = (1.0, 0.70, 0.32, 1.0)
LABEL_STRENGTH = 1.6
BG_RGB_LINEAR = (0.012, 0.016, 0.028, 1.0)
LEADER_RGB_LINEAR = (1.0, 0.42, 0.02, 1.0)
LEADER_STRENGTH = 1.6
LABEL_SIZE = 0.092
LABEL_SHOW_EF = 0.84
HL_SHOW_EF = 0.88
FONT_CANDIDATES = [r"C:\Windows\Fonts\msyh.ttc", r"C:\Windows\Fonts\simhei.ttf", r"C:\Windows\Fonts\msyhbd.ttc"]

HL_OBJS = []
LABEL_OBJS = []


def log(*a):
    print("[SC-EXPLODE]", *a)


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


def bbox_world(obj):
    co = [obj.matrix_world @ Vector(c) for c in obj.bound_box]
    mn = Vector((min(c.x for c in co), min(c.y for c in co), min(c.z for c in co)))
    mx = Vector((max(c.x for c in co), max(c.y for c in co), max(c.z for c in co)))
    return mn, mx


def reorigin(obj):
    """把对象原点移到几何包围盒中心（所有原对象均 loc0/rot0/scale1）。"""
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


def std_vars(ctrl):
    return [("ef", ctrl, '["explode_factor"]'), ("ds", ctrl, '["dist_scale"]')]


def drive_part(obj, ctrl, time_expr, variables, axes=("x", "y", "z")):
    """沿 DIST_X/Y/Z 驱动位移：base + DIST_axis × dist_scale × ease_out(time_expr)。"""
    for axis, key, ax in ((0, "DIST_X", "x"), (1, "DIST_Y", "y"), (2, "DIST_Z", "z")):
        d = obj[key]
        if abs(d) < 1e-9:
            continue
        expr = "%.6f + (d * ds * %s)" % (obj.location[axis], eout(clamp01(time_expr)))
        vars_ = std_vars(ctrl) + [("d", obj, '["%s"]' % key)]
        for extra in variables:
            if all(v[0] != extra[0] for v in vars_):
                vars_.append(extra)
        add_loc_driver(obj, axis, expr, vars_)


def components_of(obj):
    """连通分量（按网格边 union-find），返回每个分量的根、顶点、包围盒、面数、所属面列表。"""
    me = obj.data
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
    for i in range(n):
        comps.setdefault(find(i), {"verts": [], "faces": []})["verts"].append(i)
    for p in me.polygons:
        r = find(p.vertices[0])
        comps[r]["faces"].append(p.index)
    out = []
    for r, d in comps.items():
        co = [me.vertices[i].co for i in d["verts"]]
        mn = Vector((min(c.x for c in co), min(c.y for c in co), min(c.z for c in co)))
        mx = Vector((max(c.x for c in co), max(c.y for c in co), max(c.z for c in co)))
        out.append({"root": r, "faces": d["faces"], "mn": mn, "mx": mx, "c": (mn + mx) * 0.5})
    return out


def cluster_components(comps, tol):
    n = len(comps)
    parent = list(range(n))

    def find(a):
        while parent[a] != a:
            parent[a] = parent[parent[a]]
            a = parent[a]
        return a

    def gap(a0, a1, b0, b1):
        return max(0.0, a0 - b1, b0 - a1)

    for i in range(n):
        for j in range(i + 1, n):
            a, b = comps[i], comps[j]
            if (gap(a["mn"].x, a["mx"].x, b["mn"].x, b["mx"].x) <= tol and
                    gap(a["mn"].y, a["mx"].y, b["mn"].y, b["mx"].y) <= tol and
                    gap(a["mn"].z, a["mx"].z, b["mn"].z, b["mx"].z) <= tol):
                ra, rb = find(i), find(j)
                if ra != rb:
                    parent[rb] = ra
    groups = {}
    for i in range(n):
        groups.setdefault(find(i), []).append(comps[i])
    out = []
    for g in groups.values():
        faces = []
        for c in g:
            faces.extend(c["faces"])
        xs = [c["c"].x for c in g]
        ys = [c["c"].y for c in g]
        zs = [c["c"].z for c in g]
        out.append({"faces": faces, "center": Vector((sum(xs) / len(xs), sum(ys) / len(ys), sum(zs) / len(zs))),
                    "ncomp": len(g)})
    return out


def make_part(src, keep_faces, new_name, coll):
    """从 src 复制网格并只保留 keep_faces 的面（不删原面：每份面只属于一个新部件），原点移至包围盒中心。"""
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


def set_props(obj, stage, group, dist=(0.0, 0.0, 0.0), idx=None):
    obj["STAGE"] = stage
    obj["GROUP"] = group
    obj["DIST_X"] = float(dist[0])
    obj["DIST_Y"] = float(dist[1])
    obj["DIST_Z"] = float(dist[2])
    if idx is not None:
        obj["IDX"] = int(idx)


def add_box(verts, faces, center, half, off):
    """向 verts/faces 追加一个长方体（8 顶点 6 面），center 为世界坐标，off 为原点偏移。"""
    cx, cy, cz = center
    hx, hy, hz = half
    base = len(verts)
    for dx in (-hx, hx):
        for dy in (-hy, hy):
            for dz in (-hz, hz):
                verts.append((cx + dx - off[0], cy + dy - off[1], cz + dz - off[2]))
    idx = base
    faces.extend([
        (idx + 0, idx + 1, idx + 3, idx + 2),
        (idx + 4, idx + 6, idx + 7, idx + 5),
        (idx + 0, idx + 4, idx + 5, idx + 1),
        (idx + 2, idx + 3, idx + 7, idx + 6),
        (idx + 0, idx + 2, idx + 6, idx + 4),
        (idx + 1, idx + 5, idx + 7, idx + 3),
    ])


def make_mesh_object(name, verts, faces, mat, coll, smooth=False):
    me = bpy.data.meshes.new(name + "_mesh")
    me.from_pydata(verts, [], faces)
    me.update()
    if mat is not None:
        me.materials.append(mat)
    obj = bpy.data.objects.new(name, me)
    coll.objects.link(obj)
    if smooth:
        for p in me.polygons:
            p.use_smooth = True
    return obj


def build_torus(name, center, major_r, minor_r, axis="Y", mat=None, coll=None, major_seg=24, minor_seg=8):
    """围绕 axis 轴的圆环（用于轿杠插孔高亮环）。"""
    verts = []
    faces = []
    cx, cy, cz = center
    for i in range(major_seg):
        th = 2.0 * math.pi * i / major_seg
        for j in range(minor_seg):
            ph = 2.0 * math.pi * j / minor_seg
            rr = major_r + minor_r * math.cos(ph)
            if axis == "Y":
                # 圆环平面 XZ，轴沿 Y
                verts.append((cx + rr * math.cos(th), cy + minor_r * math.sin(ph), cz + rr * math.sin(th)))
            elif axis == "Z":
                verts.append((cx + rr * math.cos(th), cy + rr * math.sin(th), cz + minor_r * math.sin(ph)))
            else:
                verts.append((cx + minor_r * math.sin(ph), cy + rr * math.cos(th), cz + rr * math.sin(th)))
    for i in range(major_seg):
        i2 = (i + 1) % major_seg
        for j in range(minor_seg):
            j2 = (j + 1) % minor_seg
            faces.append((i * minor_seg + j, i2 * minor_seg + j, i2 * minor_seg + j2, i * minor_seg + j2))
    return make_mesh_object(name, verts, faces, mat, coll, smooth=True)


def main():
    log("Blender", bpy.app.version_string, "file", bpy.data.filepath, "out", OUT_BLEND)
    SCENE.render.fps = FPS
    SCENE.frame_start = FRAME_START
    SCENE.frame_end = FRAME_END
    if SCENE.camera:
        SCENE.camera = None
    # 清掉既有动画（原文件本来无动画）
    for o in bpy.data.objects:
        if o.animation_data:
            o.animation_data_clear()
    for act in list(bpy.data.actions):
        try:
            bpy.data.actions.remove(act)
        except Exception:  # noqa: BLE001
            pass

    top = ensure_coll("SC_Explode")
    coll_s1 = ensure_coll("SC_Stage1_Pavilion", top)
    coll_s2 = ensure_coll("SC_Stage2_Eave", top)
    coll_s3 = ensure_coll("SC_Stage3_Body", top)
    coll_s4 = ensure_coll("SC_Stage4_Base", top)
    coll_ctrl = ensure_coll("SC_Control", top)
    coll_hl = ensure_coll("SC_Highlight", top)
    coll_lbl = ensure_coll("SC_Label", top)
    coll_cam = ensure_coll("SC_Camera", top)

    # ---------------------------------------------------------------- 1) 控制对象
    ctrl = bpy.data.objects.new("SC_EXPLODE_CTRL", None)
    ctrl.empty_display_type = "PLAIN_AXES"
    ctrl.empty_display_size = 0.15
    coll_ctrl.objects.link(ctrl)
    defaults = {
        "explode_factor": (0.0, 0.0, 1.0, "总拆解进度：0 合体，1 完全展开"),
        "stage_count": (4, 2, 4, "拆解层级数（牌楼 / 花板排穗 / 围板玻璃龙头 / 轿杠）"),
        "stage_delay": (12.0, 4.0, 36.0, "相邻层级错峰（帧等效，默认 12；当前节奏已烘焙进各层窗口）"),
        "speed": (0.35, 0.05, 1.0, "构件沿拆解轴移动速度（米/秒；当前节奏已烘焙进 explode_factor 曲线）"),
        "dist_scale": (1.0, 0.2, 2.0, "所有拆解距离的总倍率；只调某一级时改对应对象的 DIST_X/Y/Z"),
        "hold_time": (2.0, 0.0, 6.0, "完全展开后停留时间（秒，对应 420–480 帧）"),
        "reset_time": (1.5, 0.5, 6.0, "复位时长（秒，对应 480–525 帧）"),
        "reset_ease": ("ease_in_out", None, None, "复位曲线：ease_in_out / linear / ease_out"),
        "highlight_strength": (HIGHLIGHT_STRENGTH, 0.0, 10.0, "关键部件高亮自发光强度"),
        "label_visible": (1, 0, 1, "是否显示标注（1 显示，0 隐藏）"),
        "label_offset": (0.03, 0.0, 0.2, "标注文字与部件的间距（米）"),
        "board_stagger": (BOARD_STAGGER_DEFAULT, 0.0, 12.0, "16 块花板依次弹出的错峰帧数（默认 3 帧）"),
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
    ctrl["refinement_note"] = "T18-4 精修：牌楼中央/魁星延后 0.05 ef、玻璃延后 0.025 ef、角饰延后 0.035 ef；hold 2.0 s / reset 1.5 s；高亮 0.88 / 标注 0.84"
    try:
        ctrl.id_properties_ui("highlight_rgb").update(subtype="COLOR", min=0.0, max=1.0,
                                                     description="关键部件高亮色 #FFB300")
    except Exception as exc:  # noqa: BLE001
        log("ui prop skip highlight_rgb", exc)

    # ---------------------------------------------------------------- 2) 直接重命名的整件
    rename_map = {
        "Pavilion_C": ("SC_Pavilion_C", coll_s1, 1, "Pavilion"),
        "Pavilion_L1": ("SC_Pavilion_L1", coll_s1, 1, "Pavilion"),
        "Pavilion_L2": ("SC_Pavilion_L2", coll_s1, 1, "Pavilion"),
        "Pavilion_R1": ("SC_Pavilion_R1", coll_s1, 1, "Pavilion"),
        "Pavilion_R2": ("SC_Pavilion_R2", coll_s1, 1, "Pavilion"),
        "KuiXing": ("SC_KuiXing", coll_s1, 1, "Pavilion"),
        "Base_Board": ("SC_BaseBoard", coll_s4, 4, "Base"),
    }
    for old, (new, coll, stage, grp) in rename_map.items():
        o = bpy.data.objects[old]
        o.name = new
        move_to_coll(o, coll)
        reorigin(o)
        if new == "SC_Pavilion_C":
            set_props(o, stage, grp, (0, 0, D_PAV_C))
        elif new == "SC_KuiXing":
            set_props(o, stage, grp, (0, 0, D_PAV_C))
        elif grp == "Pavilion":
            set_props(o, stage, grp, (0, 0, D_PAV_SIDE))
        else:
            set_props(o, stage, grp, (0, 0, 0))
            o["FIXED"] = 1

    # 牌楼与魁星：+Z 升（ef 0~0.25）；T18-4 精修：中央牌楼与魁星同层延后 0.05 ef（约 0.6 s），窗口 0.20 收在同一 5 s 节点
    for n in ("SC_Pavilion_C", "SC_Pavilion_L1", "SC_Pavilion_L2", "SC_Pavilion_R1", "SC_Pavilion_R2", "SC_KuiXing"):
        o = bpy.data.objects[n]
        if n in ("SC_Pavilion_C", "SC_KuiXing"):
            o["SC_DELAY"] = 0.05
            expr = "(ef - 0.05) / 0.20"
        else:
            o["SC_DELAY"] = 0.0
            expr = "ef / %.4f" % W_PAV[1]
        drive_part(o, ctrl, expr, [])
        log("pavilion driver", n, "base", tuple(round(v, 4) for v in o.location), "DIST_Z", o["DIST_Z"], "delay", o["SC_DELAY"])

    # 花板：16 个独立对象 -> SC_Eave_01..16（按顺时针 Board_01..16），并重设原点为包围盒中心
    boards = []
    for i in range(1, 17):
        o = bpy.data.objects["Board_%02d" % i]
        new = "SC_Eave_%02d" % i
        o.name = new
        o.data.name = new + "_mesh"
        move_to_coll(o, coll_s2)
        reorigin(o)
        # 法线方向：01–04 前(+Y)、05–08 右(+X)、09–12 后(-Y)、13–16 左(-X)
        if i <= 4:
            normal = Vector((0.0, 1.0, 0.0))
        elif i <= 8:
            normal = Vector((1.0, 0.0, 0.0))
        elif i <= 12:
            normal = Vector((0.0, -1.0, 0.0))
        else:
            normal = Vector((-1.0, 0.0, 0.0))
        dist = normal * D_EAVE
        set_props(o, 2, "Eave", tuple(dist), idx=i - 1)
        boards.append(o)
        time_expr = "(ef - (%.6f + idx * bs * %.8f)) / %.6f" % (W_EAVE[0], EF_PER_FRAME, W_EAVE[1])
        drive_part(o, ctrl, time_expr, [("bs", ctrl, '["board_stagger"]'), ("idx", o, '["IDX"]')])
        log("eave driver", new, "center", tuple(round(v, 4) for v in o.location), "normal", tuple(normal), "faces", len(o.data.polygons))

    # 排穗：聚类成 16 串 -> 匹配最近花板 -> SC_Tassel_01..16
    src_tassels = bpy.data.objects["Tassels"]
    tassel_clusters = cluster_components(components_of(src_tassels), 0.005)
    log("tassel clusters:", len(tassel_clusters))
    assert len(tassel_clusters) == 16, "排穗聚类数不是 16：%d" % len(tassel_clusters)
    board_centers = [(b, b.location.copy()) for b in boards]
    used_boards = set()
    for cl in tassel_clusters:
        cx, cy = cl["center"].x, cl["center"].y
        best = None
        best_d = 1e9
        for b, c in board_centers:
            d = (c.x - cx) ** 2 + (c.y - cy) ** 2
            if d < best_d:
                best_d = d
                best = b
        bi = int(best.name.split("_")[-1])
        assert bi not in used_boards, "排穗重复匹配花板 %02d" % bi
        used_boards.add(bi)
        new = "SC_Tassel_%02d" % bi
        part = make_part(src_tassels, cl["faces"], new, coll_s2)
        b = boards[bi - 1]
        dist = Vector((b["DIST_X"], b["DIST_Y"], b["DIST_Z"])) * (D_TASSEL / D_EAVE)
        set_props(part, 2, "Tassel", tuple(dist), idx=bi - 1)
        time_expr = "(ef - (%.6f + idx * bs * %.8f)) / %.6f" % (W_EAVE[0], EF_PER_FRAME, W_EAVE[1])
        drive_part(part, ctrl, time_expr, [("bs", ctrl, '["board_stagger"]'), ("idx", part, '["IDX"]')])
    bpy.data.objects.remove(src_tassels, do_unlink=True)
    log("tassels split:", len(used_boards))

    # 四面围板：按面中心所属面（归一化 |x| vs |y|）拆分 Body_Panels -> SC_Panel_F/B/L/R
    src_body = bpy.data.objects["Body_Panels"]
    me = src_body.data
    faces_by_side = {"F": [], "B": [], "L": [], "R": []}
    for p in me.polygons:
        c = p.center
        nx = abs(c.x) / 0.49
        ny = abs(c.y) / 0.765
        if ny >= nx:
            faces_by_side["F" if c.y > 0 else "B"].append(p.index)
        else:
            faces_by_side["R" if c.x > 0 else "L"].append(p.index)
    log("body faces by side:", {k: len(v) for k, v in faces_by_side.items()}, "total", sum(len(v) for v in faces_by_side.values()))
    panel_normals = {"F": (0.0, 1.0, 0.0), "B": (0.0, -1.0, 0.0), "R": (1.0, 0.0, 0.0), "L": (-1.0, 0.0, 0.0)}
    for side in ("F", "B", "L", "R"):
        part = make_part(src_body, faces_by_side[side], "SC_Panel_" + side, coll_s3)
        nrm = Vector(panel_normals[side])
        set_props(part, 3, "Panel", tuple(nrm * D_PANEL))
        part["SC_DELAY"] = 0.0
        drive_part(part, ctrl, "(ef - %.6f) / %.6f" % W_BODY, [])
        log("panel", part.name, "faces", len(part.data.polygons), "center", tuple(round(v, 4) for v in part.location))
    bpy.data.objects.remove(src_body, do_unlink=True)

    # 彩绘玻璃：12 片 -> SC_Glass_01..12（前 3、右 3、后 3、左 3，顺时针）
    src_glass = bpy.data.objects["Glass_Panels"]
    glass_comps = components_of(src_glass)
    log("glass components:", len(glass_comps))
    assert len(glass_comps) == 12, "玻璃片数不是 12：%d" % len(glass_comps)
    side_quads = {"F": [], "R": [], "B": [], "L": []}
    for c in glass_comps:
        ctr = c["c"]
        nx = abs(ctr.x) / 0.422
        ny = abs(ctr.y) / 0.642
        if ny >= nx:
            side_quads["F" if ctr.y > 0 else "B"].append(c)
        else:
            side_quads["R" if ctr.x > 0 else "L"].append(c)
    # 顺时针排序：前 x 升序；右 y 降序（由前向后）；后 x 降序；左 y 升序
    side_quads["F"].sort(key=lambda c: c["c"].x)
    side_quads["R"].sort(key=lambda c: -c["c"].y)
    side_quads["B"].sort(key=lambda c: -c["c"].x)
    side_quads["L"].sort(key=lambda c: c["c"].y)
    gidx = 0
    glass_list = []
    for side in ("F", "R", "B", "L"):
        nrm = Vector(panel_normals[side])
        for c in side_quads[side]:
            gidx += 1
            part = make_part(src_glass, c["faces"], "SC_Glass_%02d" % gidx, coll_s3)
            set_props(part, 3, "Glass", tuple(nrm * D_GLASS), idx=gidx - 1)
            part["SIDE"] = side
            part["SC_DELAY"] = 0.025
            drive_part(part, ctrl, "(ef - %.6f) / %.6f" % (W_BODY[0] + 0.025, W_BODY[1] - 0.025), [])
            glass_list.append(part)
            log("glass", part.name, "side", side, "center", tuple(round(v, 4) for v in part.location))
    bpy.data.objects.remove(src_glass, do_unlink=True)

    # 四角龙头花板与角饰：按角点分四组 -> SC_DragonHead_01..04 / SC_Ornament_01..04
    corner_order = [("FR", 1, 1), ("BR", 1, -1), ("BL", -1, -1), ("FL", -1, 1)]

    def corner_name(sx, sy):
        for nm, ax, ay in corner_order:
            if sx * ax > 0 and sy * ay > 0:
                return nm
        return None

    for src_name, prefix, grp, dist_len in (("Dragon_Heads", "SC_DragonHead", "Dragon", D_DRAGON),
                                           ("Ornaments", "SC_Ornament", "Ornament", D_ORNAMENT)):
        src = bpy.data.objects[src_name]
        comps = components_of(src)
        buckets = {"FR": [], "BR": [], "BL": [], "FL": []}
        for c in comps:
            nm = corner_name(1 if c["c"].x > 0 else -1, 1 if c["c"].y > 0 else -1)
            buckets[nm].extend(c["faces"])
        for idx, (nm, ax, ay) in enumerate(corner_order, start=1):
            assert buckets[nm], "空角点 " + nm
            part = make_part(src, buckets[nm], "%s_%02d" % (prefix, idx), coll_s3)
            nrm = Vector((ax / math.sqrt(2.0), ay / math.sqrt(2.0), 0.0))
            set_props(part, 3, grp, tuple(nrm * dist_len), idx=idx - 1)
            part["CORNER"] = nm
            if grp == "Ornament":
                part["SC_DELAY"] = 0.035
                drive_part(part, ctrl, "(ef - %.6f) / %.6f" % (W_DRAGON[0] + 0.035, W_DRAGON[1] - 0.035), [])
            else:
                part["SC_DELAY"] = 0.0
                drive_part(part, ctrl, "(ef - %.6f) / %.6f" % W_DRAGON, [])
            log(prefix, part.name, "corner", nm, "faces", len(part.data.polygons), "center", tuple(round(v, 4) for v in part.location))
        bpy.data.objects.remove(src, do_unlink=True)

    # 两根轿杠：按 x 正负拆 Poles -> SC_Pole_L / SC_Pole_R（左杠沿 -Y、右杠沿 +Y 各外抽 0.40 m）
    src_poles = bpy.data.objects["Poles"]
    comps = components_of(src_poles)
    left_faces = [f for c in comps if c["c"].x < 0 for f in c["faces"]]
    right_faces = [f for c in comps if c["c"].x >= 0 for f in c["faces"]]
    for nm, faces, dist in (("SC_Pole_L", left_faces, (0.0, -D_POLE, 0.0)), ("SC_Pole_R", right_faces, (0.0, D_POLE, 0.0))):
        part = make_part(src_poles, faces, nm, coll_s4)
        set_props(part, 4, "Pole", dist)
        part["SC_DELAY"] = 0.0
        drive_part(part, ctrl, "(ef - %.6f) / %.6f" % W_POLE, [])
        log("pole", nm, "faces", len(part.data.polygons), "center", tuple(round(v, 4) for v in part.location), "dist", dist)
    bpy.data.objects.remove(src_poles, do_unlink=True)

    # ---------------------------------------------------------------- 3) 榫头（新增小几何，随花板移动）
    wood_mat = bpy.data.materials.get("M_Sedan_Wood")
    tenon_objs = []
    for i, b in enumerate(boards, start=1):
        me_b = b.data
        xs = [v.co.x for v in me_b.vertices]
        ys = [v.co.y for v in me_b.vertices]
        zs = [v.co.z for v in me_b.vertices]
        cx = (min(xs) + max(xs)) * 0.5
        cy = (min(ys) + max(ys)) * 0.5
        zmin, zmax = min(zs), max(zs)
        ctr = b.location
        off = (ctr.x, ctr.y, ctr.z)
        normal = Vector((b["DIST_X"], b["DIST_Y"], b["DIST_Z"]))
        if abs(normal.x) > 0.5:
            half = (0.009, 0.016, 0.013)   # 侧面花板：厚度沿 X
        else:
            half = (0.016, 0.009, 0.013)   # 前后花板：厚度沿 Y
        # 局部坐标（相对花板原点）：上下各一枚榫头（zmin/zmax 是网格局部坐标，要加上花板原点 ctr.z）
        top_w = Vector((ctr.x + cx, ctr.y + cy, ctr.z + zmax + 0.006))
        bot_w = Vector((ctr.x + cx, ctr.y + cy, ctr.z + zmin - 0.006))
        for tag, obj_name, inflate in (("SC_Tenon_%02d" % i, "wood", 0.0), ("HL_Tenon_%02d" % i, "hl", 0.006)):
            verts = []
            faces = []
            h = (half[0] + inflate, half[1] + inflate, half[2] + inflate)
            add_box(verts, faces, top_w, h, off)
            add_box(verts, faces, bot_w, h, off)
            if obj_name == "wood":
                t = make_mesh_object("SC_Tenon_%02d" % i, verts, faces, wood_mat, coll_s2)
                t.parent = b
                t.matrix_parent_inverse = Matrix.Identity(4)
                t.location = (0.0, 0.0, 0.0)
                t["STAGE"] = 2
                t["GROUP"] = "Tenon"
                t["DIST_X"] = 0.0
                t["DIST_Y"] = 0.0
                t["DIST_Z"] = 0.0
                t["FIXED"] = 1
                t["FOLLOW"] = b.name
                tenon_objs.append(t)
                tenon_mat = wood_mat
            else:
                hl_mat = bpy.data.materials.get("M_Highlight_SC")
                if hl_mat is None:
                    hl_mat, _ = make_emission_mat("M_Highlight_SC", HIGHLIGHT_LINEAR, HIGHLIGHT_STRENGTH)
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
                hl = make_mesh_object("HL_Tenon_%02d" % i, verts, faces, hl_mat, coll_hl)
                hl.parent = b
                hl.matrix_parent_inverse = Matrix.Identity(4)
                hl.location = (0.0, 0.0, 0.0)
                hl["HL_FOR"] = "SC_Tenon_%02d" % i
                add_visibility_driver(hl, ctrl, "0.0 if ef > %.2f else 1.0" % HL_SHOW_EF)
                HL_OBJS.append(hl)
    log("tenons:", len(tenon_objs), "HL_Tenon:", len(HL_OBJS))

    # ---------------------------------------------------------------- 4) 高亮相貌（牌楼、插孔环）
    hl_mat = bpy.data.materials["M_Highlight_SC"]
    # 中央牌楼高亮副本 HL_Pavilion_C
    src = bpy.data.objects["SC_Pavilion_C"]
    hl = src.copy()
    hl.data = src.data.copy()
    hl.animation_data_clear()
    hl.name = "HL_Pavilion_C"
    hl.data.name = "HL_Pavilion_C_mesh"
    coll_hl.objects.link(hl)
    for c in list(hl.users_collection):
        if c is not coll_hl:
            c.objects.unlink(hl)
    hl.parent = src
    hl.matrix_parent_inverse = Matrix.Identity(4)
    hl.location = (0.0, 0.0, 0.0)
    hl.rotation_euler = (0.0, 0.0, 0.0)
    hl.scale = (1.03, 1.03, 1.03)
    hl.data.materials.clear()
    hl.data.materials.append(hl_mat)
    for p in hl.data.polygons:
        p.material_index = 0
    hl["HL_FOR"] = "SC_Pavilion_C"
    add_visibility_driver(hl, ctrl, "0.0 if ef > %.2f else 1.0" % HL_SHOW_EF)
    HL_OBJS.append(hl)

    # 轿杠插孔高亮环：左右轿杠 × 前后承梁位置 (y=±0.34) 共 4 个
    socket_specs = [("HL_PoleSocket_01", -0.30, 0.725), ("HL_PoleSocket_02", 0.30, 0.725),
                    ("HL_PoleSocket_03", -0.30, -0.725), ("HL_PoleSocket_04", 0.30, -0.725)]
    for nm, x, y in socket_specs:
        ring = build_torus(nm, (x, y, 0.555), 0.050, 0.009, axis="Y", mat=hl_mat, coll=coll_hl)
        ring["HL_FOR"] = "SC_BaseBoard"
        add_visibility_driver(ring, ctrl, "0.0 if ef > %.2f else 1.0" % HL_SHOW_EF)
        HL_OBJS.append(ring)
    log("highlight objects:", len(HL_OBJS), [o.name for o in HL_OBJS])

    # ---------------------------------------------------------------- 5) 相机 SC_CAM 50mm
    cam_data = bpy.data.cameras.new("SC_CAM")
    cam_data.lens = 50.0
    cam_data.sensor_width = 36.0
    cam_data.clip_start = 0.05
    cam_data.clip_end = 100.0
    cam = bpy.data.objects.new("SC_CAM", cam_data)
    coll_cam.objects.link(cam)
    SCENE.camera = cam

    cam_state = {"prev": None}

    def set_cam(frame, az_deg, el_deg, dist, tz):
        az = math.radians(az_deg)   # az=0 -> 相机在 +Y 正面
        el = math.radians(el_deg)
        target = Vector((0.0, 0.0, tz))
        pos = target + Vector((math.sin(az) * math.cos(el), math.cos(az) * math.cos(el), math.sin(el))) * dist
        cam.location = pos
        quat = (target - pos).to_track_quat("-Z", "Y")
        # 保持欧拉角连续，避免 ±150° 附近绕远路（否则环视 60° 会转 300°）
        eul = quat.to_euler("XYZ", cam_state["prev"]) if cam_state["prev"] is not None else quat.to_euler("XYZ")
        cam_state["prev"] = eul.copy()
        cam.rotation_euler = eul
        cam.keyframe_insert("location", frame=frame)
        cam.keyframe_insert("rotation_euler", frame=frame)

    shot = [
        (1, -30.0, 7.0, 5.70, 1.34),      # 正面偏 -30°
        (60, 30.0, 9.0, 5.50, 1.36),      # 2 s 环视 60° 到 +30°
        (120, 31.0, 11.0, 6.55, 1.58),    # 4 s 牌楼升起中段（中央/魁星略晚）
        (150, 32.0, 12.0, 6.90, 1.62),    # 5 s 牌楼升起到位
        (210, 33.0, 16.0, 7.25, 1.56),    # 7 s 花板顺时针展开中段
        (270, 34.0, 20.0, 7.60, 1.50),    # 9 s 花板展开
        (330, 35.0, 25.0, 8.05, 1.42),    # 11 s 围板/玻璃/龙头展开
        (360, 35.0, 27.0, 8.30, 1.38),    # 12 s 完全展开进入轿杠段
        (420, 35.0, 30.0, 8.50, 1.32),    # 14 s 轿杠抽出到位
        (450, 36.0, 30.5, 8.47, 1.315),  # 15 s 停留微移（略侧前俯视）
        (480, 36.0, 31.0, 8.45, 1.31),    # 16 s 停留结束
        (525, 30.0, 10.0, 5.90, 1.38),    # 17.5 s 复位
        (540, 24.0, 8.0, 5.60, 1.36),     # 18 s 收尾
    ]
    for f, az, el, dist, tz in shot:
        set_cam(f, az, el, dist, tz)

    # 保持停留段相机完全静止（420–480 帧）：中间不额外插帧，已由相同参数保证

    # ---------------------------------------------------------------- 6) 标注文字、底板、引线
    label_mat, _ = make_emission_mat("M_Label_SC", LABEL_RGB_LINEAR, LABEL_STRENGTH)
    bg_mat, _ = make_emission_mat("M_LabelBG_SC", BG_RGB_LINEAR, 1.0)
    leader_mat, _ = make_emission_mat("M_Leader_SC", LEADER_RGB_LINEAR, LEADER_STRENGTH)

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

    # 停留视角（36°,16°,7.8 m @ (0,0,1.56)）下：left=+X-Y 方向、right=-X+Y 方向
    az_h, el_h = math.radians(35.0), math.radians(30.0)
    right_v = Vector((-math.cos(az_h), math.sin(az_h), 0.0))
    up_v = Vector((-math.sin(az_h) * math.sin(el_h), -math.cos(az_h) * math.sin(el_h), math.cos(el_h)))
    left_v = -right_v
    # 中央牌楼展开后中心 z = 2.152 + 0.68 = 2.832，顶 3.122
    anchor1 = Vector((0.08, 0.06, 2.98))
    pos1 = anchor1 + left_v * 1.15 + Vector((0.0, 0.0, 0.30))
    # 花板：前左角 Board_01 展开后中心 y ≈ 0.75+0.30 = 1.05
    anchor2 = Vector((-0.356, 1.07, 1.77))
    pos2 = anchor2 + right_v * 0.85 + up_v * (-0.25)
    lead1 = [tuple(pos1 + right_v * 0.43 + up_v * 0.0),
             tuple(anchor1 + left_v * 0.40 + Vector((0, 0, 0.12))),
             tuple(anchor1)]
    lead2 = [tuple(pos2 - right_v * 0.54 + up_v * 0.0),
             tuple(anchor2 + right_v * 0.28 + up_v * 0.04),
             tuple(anchor2)]
    labels = [
        ("LBL_Joinery", "榫卯：全轿不用一枚钉子", tuple(pos1), "CENTER", LABEL_SIZE, lead1),
        ("LBL_Boards", "花板：数百片可拆卸，装箱运输", tuple(pos2), "CENTER", LABEL_SIZE, lead2),
    ]
    for name, text, pos, align, size, lead in labels:
        cu = bpy.data.curves.new(name, "FONT")
        cu.body = text
        cu.font = font
        cu.size = size
        cu.align_x = align
        cu.align_y = "CENTER"
        cu.extrude = 0.00015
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
        lc.bevel_depth = 0.004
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
        pad_x, pad_y = 0.055, 0.035
        x0, x1 = min(xs) - pad_x, max(xs) + pad_x
        y0, y1 = min(ys) - pad_y, max(ys) + pad_y
        me2 = bpy.data.meshes.new(tobj.name + "_BG")
        bm = bmesh.new()
        vs = [bm.verts.new((x0, y0, -0.004)), bm.verts.new((x1, y0, -0.004)),
              bm.verts.new((x1, y1, -0.004)), bm.verts.new((x0, y1, -0.004))]
        bm.faces.new(vs)
        bm.to_mesh(me2)
        bm.free()
        me2.materials.append(bg_mat)
        bg = bpy.data.objects.new(tobj.name + "_BG", me2)
        coll_lbl.objects.link(bg)
        bg.parent = tobj
        bg.location = (0.0, 0.0, 0.0)
        add_visibility_driver(bg, ctrl, "0.0 if (ef > %.2f and lv > 0.5) else 1.0" % LABEL_SHOW_EF,
                              extra_vars=[("lv", '["label_visible"]')])
    log("labels:", [(o.name, round(max(c[0] for c in o.bound_box) - min(c[0] for c in o.bound_box), 3),
                     round(max(c[1] for c in o.bound_box) - min(c[1] for c in o.bound_box), 3)) for o in LABEL_OBJS])

    # ---------------------------------------------------------------- 7) explode_factor 关键帧（唯一手 K 曲线）
    # 段内线性（保证 2–5 / 5–9 / 9–12 / 12–14 s 各阶段与 ef 窗口精确对齐）；
    # 复位段（480→525）用 BEZIER AUTO_CLAMPED 做平缓的 ease_in_out。
    keys = [(1, 0.0, "LINEAR"), (F_EXPAND_START, 0.0, "LINEAR"), (F_EXPAND_END, 1.0, "LINEAR"),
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

    # ---------------------------------------------------------------- 8) 渲染设置（保持原场景 AgX / 原灯光 / 原世界）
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

    # ---------------------------------------------------------------- 9) 验证驱动器
    bc = bpy.data.objects["SC_BaseBoard"].location.copy()
    watch = ["SC_Pavilion_C", "SC_Pavilion_L1", "SC_KuiXing", "SC_Eave_01", "SC_Eave_02", "SC_Eave_04", "SC_Eave_05",
             "SC_Eave_09", "SC_Eave_13", "SC_Eave_16", "SC_Tassel_01", "SC_Tassel_16", "SC_Panel_F", "SC_Panel_B",
             "SC_Panel_L", "SC_Panel_R", "SC_Glass_01", "SC_Glass_12", "SC_DragonHead_01", "SC_Ornament_01",
             "SC_Pole_L", "SC_Pole_R", "SC_BaseBoard", "SC_Tenon_01", "SC_Tenon_16"]
    SCENE.frame_set(1)
    bpy.context.view_layer.update()
    dg = bpy.context.evaluated_depsgraph_get()
    base_pos = {n: bpy.data.objects[n].evaluated_get(dg).matrix_world.translation.copy() for n in watch}
    for f in (1, 30, 60, 120, 150, 210, 270, 330, 360, 390, 420, 450, 480, 500, 525, 540):
        SCENE.frame_set(f)
        bpy.context.view_layer.update()
        dg = bpy.context.evaluated_depsgraph_get()
        row = {"f": f, "ef": round(ctrl["explode_factor"], 3)}
        sel = ["SC_Pavilion_C", "SC_KuiXing", "SC_Eave_01", "SC_Eave_16", "SC_Tassel_01", "SC_Panel_F", "SC_Panel_R",
               "SC_Glass_01", "SC_DragonHead_01", "SC_Pole_L", "SC_Pole_R", "SC_BaseBoard"]
        for n in sel:
            p = bpy.data.objects[n].evaluated_get(dg).matrix_world.translation
            d = p - base_pos[n]
            row[n] = [round(d.x, 3), round(d.y, 3), round(d.z, 3)]
        row["hl_hidden"] = bool(HL_OBJS[0].evaluated_get(dg).hide_render)
        row["lbl_hidden"] = bool(LABEL_OBJS[0].evaluated_get(dg).hide_render)
        log("check", row)

    # 统计与不变量
    part_names = [o.name for o in bpy.data.objects if o.type == "MESH" and o.name.startswith(
        ("SC_Pavilion", "SC_KuiXing", "SC_Eave", "SC_Tassel", "SC_Panel", "SC_Glass", "SC_DragonHead",
         "SC_Ornament", "SC_Pole", "SC_BaseBoard"))]
    total_faces = sum(len(bpy.data.objects[n].data.polygons) for n in part_names)
    tenon_faces = sum(len(o.data.polygons) for o in bpy.data.objects if o.name.startswith("SC_Tenon_"))
    log("parts:", len(part_names), "total faces (SC parts):", total_faces, "tenon faces:", tenon_faces,
        "tenon objs:", len([o for o in bpy.data.objects if o.name.startswith("SC_Tenon_")]))

    SCENE.frame_set(1)
    bpy.ops.wm.save_as_mainfile(filepath=OUT_BLEND)
    log("saved", OUT_BLEND)

    if "--render-stills" in sys.argv:
        stills = [
            (15, "sedan_chair_refined_01_assemble.png"),
            (120, "sedan_chair_refined_02_pavilion_lift.png"),
            (450, "sedan_chair_refined_03_full_highlight.png"),
            (502, "sedan_chair_refined_04_reset.png"),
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