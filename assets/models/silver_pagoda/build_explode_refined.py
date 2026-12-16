"""silver_pagoda「绍兴十四年」铭银塔 可拆解展示装配（T18-3 精修版 · ST，另存 *_refined*）

基于同目录 silver_pagoda.blend（既有 323 个网格 / 9 层分组：Base、Tier_1..7、Finial、Chains，
合计 9,455 面；原始对象命名已按 ST_* 规范）重建可拆解动画：不删面、不减面、不覆盖原文件。

- 控制对象 ST_EXPLODE_CTRL（SP 参数组 + layer_gap）
- 层级沿 +Z 抬升（layer_gap × dist_scale × DIST × ease_out），DIST：Tier2 0.03 / Tier3 0.045 /
  Tier4 0.06 / Tier5 0.075 / Tier6 0.09 / Tier7 0.105 m；塔刹 Finial 再抬 0.08 m；相轮五重沿轴
  依次再分开 0.02 m（Be/Spike 随最上层 +0.08）；六条垂链下移 0.03 m 并略外张；Tier1 与 Base 固定。
- 450 帧 @30 fps：0–1 s 合体环视；1–3 s 塔刹先升；3–9 s 自第七层向下逐层错峰 12 帧升起；
  9–11 s 停留（HL_Finial_* / HL_FirstTier_Panel* 高亮 #FFB300 强度 2.0；LBL_Finial / LBL_FirstTier
  + LDR_* 引线 + 深色底板，面向 ST_CAM）；11–14 s 逆序复位（比展开快约 20%）；14–15 s 收尾。
- T18-3 精修：展开段 1–8.5 s（f30–255 LINEAR）→ 停留 2.7 s（f255–336）→ 复位 3.0 s（f336–426 BEZIER）
  → 收尾 0.8 s；塔刹 0–0.26 先升、Tier7→Tier2 窗口 0.35 逐层错峰 12 帧（ef 0.26–0.877），高亮 0.88/标注 0.84。
- 另存 silver_pagoda_explode_refined.blend（.blend 被 .gitignore 忽略，仅本地交付）；--render-stills 渲染 4 张 refined 验证帧。

用法（本目录下）：
  blender -b silver_pagoda.blend --python build_explode.py
  blender -b silver_pagoda.blend --python build_explode.py -- --render-stills
"""

import bpy
import math
import os
import sys
from mathutils import Matrix, Vector

BASE = os.path.dirname(os.path.abspath(__file__))
OUT_BLEND = os.path.join(BASE, "silver_pagoda_explode_refined.blend")
BLEND_FILE = os.path.join(BASE, "silver_pagoda.blend")
SCENE = bpy.context.scene

FPS = 30
FRAME_START = 1
FRAME_END = 450
F_EXPLODE_START = 30      # 1.0 s
F_EXPLODE_END = 255       # 8.5 s（1–8.5 s 展开，7.5 s）
F_HOLD_END = 336          # 11.2 s（停留 2.7 s）
F_RESET_END = 426         # 14.2 s（复位 3.0 s）
TIER_WINDOW = 0.35        # 每层窗口（6 层 × 12 帧错峰刚好在 ef 0.877 完成）
TIER_START = 0.26         # 塔刹 0~0.26，层自 0.26 起逐级错峰
STAGE_SPACING_AT_12 = 0.0044444   # 12 帧 / 225 帧（1–8.5 s）再由 stage_delay=12 乘回 0.05333 ef
FINIAL_WINDOW = 0.26      # 塔刹 1–3 s（ef 0~0.26）
RING_WINDOW = 0.42        # 相轮散开 ef 0.26~0.68（3–6.5 s）
CHAIN_START = 0.10        # 垂链 ef 0.10~0.60
CHAIN_WINDOW = 0.50
HIGHLIGHT_RGB = [1.0, 0.702, 0.0]   # #FFB300（sRGB）
# 本场景沿用原文件的 Standard 视图（无色调映射）：Emission 颜色取 #FFB300 线性值 (1.0, 0.451, 0.024) × 0.5，
# 乘 strength 2.0 后输出线性 (1.0, 0.451, 0.024) 不被截断，显示正好是 #FFB300 琥珀色（否则 G 通道溢出会偏白）
HIGHLIGHT_LINEAR = (0.5, 0.2255, 0.012, 1.0)
HIGHLIGHT_STRENGTH = 2.0
LABEL_RGB_LINEAR = (1.0, 0.86, 0.60, 1.0)
LABEL_STRENGTH = 2.4
LABEL_SIZE = 0.012
LABEL_SHOW_EF = 0.84
HL_SHOW_EF = 0.88
FONT_CANDIDATES = [r"C:\Windows\Fonts\msyh.ttc", r"C:\Windows\Fonts\simhei.ttf", r"C:\Windows\Fonts\msyhbd.ttc"]
TIER_DIST = {7: 0.105, 6: 0.09, 5: 0.075, 4: 0.06, 3: 0.045, 2: 0.03}
FINIAL_EXTRA = 0.08
RING_STEP = 0.02
CHAIN_DROP = 0.03
CHAIN_BOW = 0.012


def log(*a):
    print("[ST-EXPLODE]", *a)


def ensure_coll(name, parent=None):
    c = bpy.data.collections.get(name)
    if c is None:
        c = bpy.data.collections.new(name)
    target = parent or SCENE.collection
    if c.name not in [x.name for x in target.children]:
        target.children.link(c)
    return c


def bbox_world(obj):
    co = [obj.matrix_world @ Vector(c) for c in obj.bound_box]
    mn = Vector((min(c.x for c in co), min(c.y for c in co), min(c.z for c in co)))
    mx = Vector((max(c.x for c in co), max(c.y for c in co), max(c.z for c in co)))
    return mn, mx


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
    """variables: list of (name, target_id, data_path)"""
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


def main():
    log("Blender", bpy.app.version_string, "file", bpy.data.filepath, "out", OUT_BLEND)
    SCENE.render.fps = FPS
    SCENE.frame_start = FRAME_START
    SCENE.frame_end = FRAME_END

    # 0) 清掉既有动画（旧 360 帧三段动画；保留对象与静止姿态）
    for o in bpy.data.objects:
        if o.animation_data:
            o.animation_data_clear()
    for act in list(bpy.data.actions):
        try:
            bpy.data.actions.remove(act)
        except Exception:  # noqa: BLE001
            pass
    # 清掉旧驱动器（若有）
    for o in bpy.data.objects:
        if o.animation_data and o.animation_data.drivers:
            for d in list(o.animation_data.drivers):
                o.driver_remove(d.data_path, d.array_index)

    top = ensure_coll("ST_Explode")
    coll_ctrl = ensure_coll("ST_Control", top)
    coll_hl = ensure_coll("ST_Highlight", top)
    coll_lbl = ensure_coll("ST_Label", top)
    coll_cam = ensure_coll("ST_Camera", top)

    # 1) 控制对象
    ctrl = bpy.data.objects.new("ST_EXPLODE_CTRL", None)
    ctrl.empty_display_type = "PLAIN_AXES"
    ctrl.empty_display_size = 0.05
    coll_ctrl.objects.link(ctrl)
    defaults = {
        "explode_factor": (0.0, 0.0, 1.0, "总拆解进度：0 合体，1 完全展开"),
        "stage_count": (7, 2, 7, "分几个层级展开（塔刹 + Tier7..Tier2，共 7 个动画层级；Tier1/Base 固定）"),
        "stage_delay": (12.0, 4.0, 24.0, "相邻层级错峰（帧等效，默认 12）"),
        "speed": (0.35, 0.05, 1.0, "构件沿拆解轴移动速度（米/秒；当前节奏已烘焙进 explode_factor 曲线）"),
        "dist_scale": (1.0, 0.2, 2.0, "所有拆解距离的总倍率；只调某一级时改对应对象的 DIST_*"),
        "layer_gap": (1.0, 0.0, 2.0, "层间距倍率（乘在 Tier2..Tier7 的抬升距离上）"),
        "hold_time": (2.7, 0.0, 6.0, "完全展开后停留时间（秒，对应 255–336 帧）"),
        "reset_time": (3.0, 0.5, 6.0, "复位时长（秒，对应 336–426 帧）"),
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
    ctrl["label_show_ef"] = 0.84
    ctrl["highlight_show_ef"] = 0.88
    try:
        ctrl.id_properties_ui("highlight_rgb").update(subtype="COLOR", min=0.0, max=1.0,
                                                     description="关键部件高亮色 #FFB300")
    except Exception as exc:  # noqa: BLE001
        log("ui prop skip highlight_rgb", exc)

    # 2) 层级空物体驱动：Tier_7..Tier_2 沿 +Z 抬升（layer_gap × dist_scale × DIST）
    #    STAGE：Tier7=1, Tier6=2, ..., Tier2=6；起点 = TIER_START + (STAGE-1)*stage_delay*0.0041667
    for tier in range(7, 1, -1):
        name = "Tier_%d" % tier
        o = bpy.data.objects[name]
        stage = 8 - tier
        dist = TIER_DIST[tier]
        o["TIER"] = tier
        o["STAGE"] = stage
        o["ST_DELAY"] = 0.0
        o["DIST_X"] = 0.0
        o["DIST_Y"] = 0.0
        o["DIST_Z"] = dist
        inner = clamp01("(ef - (%.3f + (st - 1.0) * sd * %.7f)) / %.3f" % (TIER_START, STAGE_SPACING_AT_12, TIER_WINDOW))
        expr = "0.0 + (d * lg * ds * %s)" % eout(inner)
        add_loc_driver(o, 2, expr, [
            ("ef", ctrl, '["explode_factor"]'), ("ds", ctrl, '["dist_scale"]'),
            ("lg", ctrl, '["layer_gap"]'), ("sd", ctrl, '["stage_delay"]'),
            ("st", o, '["STAGE"]'), ("d", o, '["DIST_Z"]'),
        ])
        log("tier driver", name, "stage", stage, "dist", dist)

    # 塔刹 Finial（父级 Tier_7）：额外再抬 0.08 m，ef 0~0.25（1–3 s 先升）
    finial = bpy.data.objects["Finial"]
    finial["STAGE"] = 0
    finial["ST_DELAY"] = 0.0
    finial["DIST_Z"] = FINIAL_EXTRA
    inner = clamp01("ef / %.3f" % FINIAL_WINDOW)
    add_loc_driver(finial, 2, "0.0 + (0.08 * ds * %s)" % eout(inner), [
        ("ef", ctrl, '["explode_factor"]'), ("ds", ctrl, '["dist_scale"]'),
    ])
    log("finial driver: +0.08 m, ef 0~0.25")

    # 相轮五重：Ring01..05 沿轴依次再分开 0.02 m（Ring01 不动，Ring02 +0.02 … Ring05 +0.08）
    # 宝珠与尖顶随最上层相轮同抬 +0.08；刹座不动
    for i in range(1, 6):
        if i == 1:
            continue
        o = bpy.data.objects["ST_Finial_Ring%02d" % i]
        extra = (i - 1) * RING_STEP
        o["STAGE"] = 0
        o["ST_DELAY"] = 0.0
        o["DIST_Z"] = extra
        inner = clamp01("(ef - %.3f) / %.3f" % (TIER_START, RING_WINDOW))
        add_loc_driver(o, 2, "%.5f + (%.4f * ds * %s)" % (o.location.z, extra, eout(inner)), [
            ("ef", ctrl, '["explode_factor"]'), ("ds", ctrl, '["dist_scale"]'),
        ])
    for n in ("ST_Finial_Bead", "ST_Finial_Spike"):
        o = bpy.data.objects[n]
        o["STAGE"] = 0
        o["ST_DELAY"] = 0.0
        o["DIST_Z"] = 4 * RING_STEP
        inner = clamp01("(ef - %.3f) / %.3f" % (TIER_START, RING_WINDOW))
        add_loc_driver(o, 2, "%.5f + (%.4f * ds * %s)" % (o.location.z, 4 * RING_STEP, eout(inner)), [
            ("ef", ctrl, '["explode_factor"]'), ("ds", ctrl, '["dist_scale"]'),
        ])

    # 六条垂链（84 个环，父级 Tier_7）：每条链沿中心向外的径向略外张 + 下移 0.03 m
    chain_counts = 0
    for c in range(1, 7):
        rings = [bpy.data.objects["ST_Chain_%02d_Ring%02d" % (c, k)] for k in range(1, 15)]
        r1 = rings[0].location
        norm = max((r1.x * r1.x + r1.y * r1.y) ** 0.5, 1e-6)
        ux, uy = r1.x / norm, r1.y / norm
        for k, o in enumerate(rings):
            i = k + 1
            bow = CHAIN_BOW * math.sin(math.pi * k / 13.0) + 0.003
            o["STAGE"] = 0
            o["ST_DELAY"] = 0.0
            o["CHAIN"] = c
            o["DIST_X"] = ux * bow
            o["DIST_Y"] = uy * bow
            o["DIST_Z"] = -CHAIN_DROP
            inner = clamp01("(ef - %.3f) / %.3f" % (CHAIN_START, CHAIN_WINDOW))
            for axis, key in enumerate(("DIST_X", "DIST_Y", "DIST_Z")):
                expr = "%.5f + (d * ds * %s)" % (o.location[axis], eout(inner))
                add_loc_driver(o, axis, expr, [
                    ("ef", ctrl, '["explode_factor"]'), ("ds", ctrl, '["dist_scale"]'),
                    ("d", o, '["%s"]' % key),
                ])
            chain_counts += 1
    log("chain rings driven:", chain_counts)

    # Tier_1 与 Base 固定对照（记录标记属性，便于检查）
    for n in ("Tier_1", "Base"):
        bpy.data.objects[n]["STAGE"] = 7
        bpy.data.objects[n]["FIXED"] = 1
    bpy.data.objects["Tier_1"]["DIST_Z"] = 0.0
    bpy.data.objects["Base"]["DIST_Z"] = 0.0

    # 3) 高亮材质 + 高亮副本
    hl_mat, hl_em = make_emission_mat("M_Highlight_ST", HIGHLIGHT_LINEAR, HIGHLIGHT_STRENGTH)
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

    hl_objects = []

    def make_hl_copy(src_name, hl_name, local_offset=(0.0, 0.0, 0.0), scale=1.05):
        src = bpy.data.objects[src_name]
        hl = src.copy()
        hl.data = src.data.copy()
        hl.animation_data_clear()   # 不能继承原对象的 location 驱动器，否则相对父对象会叠加两次位移
        hl.name = hl_name
        coll_hl.objects.link(hl)
        hl.parent = src
        hl.matrix_parent_inverse = Matrix.Identity(4)
        hl.location = local_offset
        hl.rotation_euler = (0.0, 0.0, 0.0)
        hl.scale = (scale, scale, scale)
        hl.data.materials.clear()
        hl.data.materials.append(hl_mat)
        for p in hl.data.polygons:
            p.material_index = 0
        hl["HL_FOR"] = src_name
        add_visibility_driver(hl, ctrl, "0.0 if ef > %.2f else 1.0" % HL_SHOW_EF)
        hl_objects.append(hl)
        return hl

    # 塔刹高亮：相轮五重 + 宝珠 + 尖顶 + 刹座（跟随各自原始对象运动）
    for n in ("ST_Finial_Base", "ST_Finial_Ring01", "ST_Finial_Ring02", "ST_Finial_Ring03",
              "ST_Finial_Ring04", "ST_Finial_Ring05", "ST_Finial_Bead", "ST_Finial_Spike"):
        make_hl_copy(n, "HL_" + n.replace("ST_Finial_", "Finial_"))
    # 首层刻文面高亮：4 块刻文面板（沿局部法线外移 0.6 mm 防止 z-fighting）
    for i in range(1, 5):
        make_hl_copy("ST_Tier1_InsPanel%d" % i, "HL_FirstTier_Panel%d" % i, local_offset=(0.0, 0.0, 0.0006), scale=1.04)
    log("highlight objects:", len(hl_objects), [o.name for o in hl_objects])

    # 4) 相机（先建，供标注朝向约束）：85 mm 竖构图
    cam_data = bpy.data.cameras.new("ST_CAM")
    cam_data.lens = 85.0
    cam_data.sensor_width = 36.0
    cam_data.clip_start = 0.01
    cam_data.clip_end = 100.0
    cam = bpy.data.objects.new("ST_CAM", cam_data)
    coll_cam.objects.link(cam)
    SCENE.camera = cam

    prev_e = None
    def set_cam(frame, az_deg, el_deg, dist, tz):
        nonlocal prev_e
        az = math.radians(az_deg)
        el = math.radians(el_deg)
        target = Vector((0.0, 0.0, tz))
        pos = target + Vector((math.sin(az) * math.cos(el), -math.cos(az) * math.cos(el), math.sin(el))) * dist
        cam.location = pos
        quat = (target - pos).to_track_quat("-Z", "Y")
        eul = quat.to_euler("XYZ", prev_e) if prev_e is not None else quat.to_euler("XYZ")
        cam.rotation_euler = eul
        prev_e = eul.copy()
        cam.keyframe_insert("location", frame=frame)
        cam.keyframe_insert("rotation_euler", frame=frame)

    shot = [
        (1, -15.0, 8.0, 0.95, 0.148),
        (30, 15.0, 8.0, 0.95, 0.148),
        (60, 18.0, 12.0, 1.08, 0.185),
        (90, 20.0, 14.0, 1.30, 0.220),
        (150, 22.0, 16.0, 1.56, 0.255),
        (210, 24.0, 18.0, 1.68, 0.280),
        (255, 26.0, 20.0, 1.72, 0.290),
        (295, 27.0, 21.0, 1.72, 0.290),
        (336, 28.0, 21.0, 1.72, 0.290),
        (380, 24.0, 18.0, 1.62, 0.270),
        (426, 20.0, 14.0, 1.38, 0.215),
        (450, 16.0, 11.0, 1.00, 0.155),
    ]
    for f, az, el, dist, tz in shot:
        set_cam(f, az, el, dist, tz)

    # 5) 标注文字、底板、引线
    label_mat, _ = make_emission_mat("M_Label_ST", LABEL_RGB_LINEAR, LABEL_STRENGTH)
    bg_mat, _ = make_emission_mat("M_LabelBG_ST", (0.012, 0.016, 0.028, 1.0), 1.0)
    leader_mat, _ = make_emission_mat("M_Leader_ST", (1.0, 0.42, 0.02, 1.0), 1.6)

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

    # 展开状态（ef=1）下：塔刹顶 = 0.2874 + 0.105 + 0.08 + 0.08 = 0.5524；首层刻文面 z 0.0245–0.0535
    labels = [
        ("LBL_Finial", "塔刹：相轮五重，象征层层上升", (-0.252, -0.06, 0.505), "LEFT", 0.0115,
         [(-0.088, -0.06, 0.505), (-0.048, -0.025, 0.498), (-0.012, 0.0, 0.482)]),
        ("LBL_FirstTier", "首层刻文：绍兴十四年发愿文，共 64 字", (-0.252, -0.11, 0.10), "LEFT", 0.0110,
         [(-0.062, -0.11, 0.10), (-0.042, -0.06, 0.078), (-0.033, -0.005, 0.048)]),
    ]
    label_objects = []
    for name, text, pos, align, size, lead in labels:
        cu = bpy.data.curves.new(name, "FONT")
        cu.body = text
        cu.font = font
        cu.size = size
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
        lc.bevel_depth = 0.0007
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
    for tobj in label_objects:
        xs = [c[0] for c in tobj.bound_box]
        ys = [c[1] for c in tobj.bound_box]
        x0, x1 = min(xs) - 0.007, max(xs) + 0.007
        y0, y1 = min(ys) - 0.005, max(ys) + 0.005
        me = bpy.data.meshes.new(tobj.name + "_BG")
        import bmesh as _bm
        bm = _bm.new()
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
    log("labels:", [(o.name, round(max(c[0] for c in o.bound_box) - min(c[0] for c in o.bound_box), 4))
                    for o in label_objects])

    # 6) explode_factor 关键帧（唯一手 K 曲线）：0–1 s 0；1–9 s 0→1；9–11 s 1；11–14 s 1→0；14–15 s 0
    keys = [(1, 0.0), (F_EXPLODE_START, 0.0), (F_EXPLODE_END, 1.0), (F_HOLD_END, 1.0),
            (F_RESET_END, 0.0), (FRAME_END, 0.0)]
    for f, v in keys:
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
    interp_by_frame = {1: "CONSTANT", 30: "LINEAR", 255: "LINEAR", 336: "BEZIER", 426: "CONSTANT", 450: "CONSTANT"}
    for fc in fcurves:
        for kp in fc.keyframe_points:
            fr = round(kp.co.x)
            kp.interpolation = interp_by_frame.get(fr, "BEZIER")
            if kp.interpolation == "BEZIER":
                kp.handle_left_type = "AUTO_CLAMPED"
                kp.handle_right_type = "AUTO_CLAMPED"
        fc.update()
    log("explode_factor fcurves:", len(fcurves))

    # 7) 渲染设置（保持原场景浅灰渐变世界 / Standard 视图 / 原灯光，仅定竖构图分辨率与采样）
    SCENE.render.engine = "CYCLES"
    SCENE.cycles.device = "CPU"
    SCENE.cycles.samples = 96
    SCENE.cycles.use_denoising = True
    SCENE.render.resolution_x = 1200
    SCENE.render.resolution_y = 1600
    SCENE.render.resolution_percentage = 100
    SCENE.render.image_settings.media_type = "IMAGE"
    SCENE.render.image_settings.file_format = "PNG"
    SCENE.render.image_settings.color_mode = "RGB"

    # 8) 验证驱动器
    def check_at(frame):
        SCENE.frame_set(frame)
        bpy.context.view_layer.update()
        dg = bpy.context.evaluated_depsgraph_get()
        res = {"frame": frame, "ef": round(ctrl["explode_factor"], 4)}
        for n in ("Tier_7", "Tier_6", "Tier_2", "Finial", "ST_Finial_Ring03", "ST_Finial_Bead", "ST_Finial_Spike",
                  "ST_Chain_01_Ring01", "ST_Chain_01_Ring07", "ST_Chain_01_Ring14", "Tier_1", "Base"):
            o = bpy.data.objects[n]
            oe = o.evaluated_get(dg)
            base = o.location.copy()
            d = oe.matrix_world.translation - (o.parent.evaluated_get(dg).matrix_world.translation if o.parent else Vector((0, 0, 0))) if False else None
            # 用可见世界 z 与原始世界 z 比较
            res[n] = [round(v, 4) for v in oe.matrix_world.translation]
        hl = hl_objects[0]
        lb = label_objects[0]
        res["hl_hidden"] = bool(hl.evaluated_get(dg).hide_render)
        res["label_hidden"] = bool(lb.evaluated_get(dg).hide_render)
        return res

    # 原始世界坐标快照（frame1）用于输出位移
    SCENE.frame_set(1)
    bpy.context.view_layer.update()
    dg = bpy.context.evaluated_depsgraph_get()
    snap_names = ["Tier_7", "Tier_6", "Tier_2", "Finial", "ST_Finial_Ring03", "ST_Finial_Ring05", "ST_Finial_Bead",
                  "ST_Finial_Spike", "ST_Chain_01_Ring01", "ST_Chain_01_Ring07", "ST_Chain_01_Ring14", "Tier_1", "Base"]
    base_pos = {n: bpy.data.objects[n].evaluated_get(dg).matrix_world.translation.copy() for n in snap_names}
    for f in (1, 15, 30, 60, 90, 120, 150, 200, 228, 255, 295, 336, 380, 426, 450):
        SCENE.frame_set(f)
        bpy.context.view_layer.update()
        dg = bpy.context.evaluated_depsgraph_get()
        row = {"frame": f, "ef": round(ctrl["explode_factor"], 4)}
        for n in snap_names:
            p = bpy.data.objects[n].evaluated_get(dg).matrix_world.translation
            row[n] = round((p - base_pos[n]).z, 4)
        hl = hl_objects[0].evaluated_get(dg).hide_render
        lb = label_objects[0].evaluated_get(dg).hide_render
        row["hl_hidden"] = bool(hl)
        row["label_hidden"] = bool(lb)
        log("check", row)

    SCENE.frame_set(1)
    bpy.ops.wm.save_as_mainfile(filepath=OUT_BLEND)
    log("saved", OUT_BLEND)

    if "--render-stills" in sys.argv:
        stills = [
            (15, "silver_pagoda_refined_01_assemble.png"),
            (100, "silver_pagoda_refined_02_finial_lift.png"),
            (295, "silver_pagoda_refined_03_full_highlight.png"),
            (370, "silver_pagoda_refined_04_reset.png"),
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