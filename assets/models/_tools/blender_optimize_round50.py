# -*- coding: utf-8 -*-
"""R50 七件主展品二次精修脚本（基于 R49，用 Blender MCP 实时执行；只读打开原 .blend，导出 *_optimized_v2.glb，不改原文件与 R49 版本）。

用法：
  blender.exe --background --factory-startup --python blender_optimize_round49.py -- \
      <id> <tex_dir> <model_dir> <out_render_path> [front_render_path]

七件：bronze_yue_rowing / celadon_chicken_ewer / celadon_pillow / pottery_eagle_dou /
      bamboo_maitreya / bamboo_deer_cup / bamboo_brushpot
"""
from __future__ import annotations
import sys, math, os, traceback
from pathlib import Path
import bpy, bmesh
from mathutils import Vector, Matrix, Euler

argv = sys.argv[sys.argv.index("--") + 1:]
MODEL_ID = argv[0]
TEX_DIR = Path(argv[1])
MODEL_DIR = Path(argv[2])
OUT_RENDER = Path(argv[3])
OUT_FRONT = Path(argv[4]) if len(argv) > 4 else None

# ------------------------------------------------------------------ 基础工具

def deselect_all():
    for o in bpy.context.selected_objects:
        o.select_set(False)


def set_active(obj):
    deselect_all()
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj


def bake_transform(obj):
    # 不依赖 depsgraph：直接用 loc/rot/scale 组合矩阵写入 mesh，避免 matrix_world 尚未刷新导致物体保持半径 1
    mat = Matrix.Translation(obj.location) @ obj.rotation_euler.to_matrix().to_4x4() @ Matrix.Diagonal((*obj.scale, 1.0))
    obj.data.transform(mat)
    obj.location = (0.0, 0.0, 0.0)
    obj.rotation_euler = Euler((0.0, 0.0, 0.0), "XYZ")
    obj.scale = (1.0, 1.0, 1.0)
    obj.matrix_world = Matrix.Identity(4)


def make_mat(name, prefix=None, color=(0.6, 0.6, 0.6), metallic=0.0, roughness=0.5,
             coat=0.0, coat_rough=0.05, alpha=1.0):
    mat = bpy.data.materials.get(name)
    if mat is not None:
        return mat
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    nt = mat.node_tree
    nodes = nt.nodes
    links = nt.links
    bsdf = nodes.get("Principled BSDF")
    if bsdf is None:
        return mat
    bsdf.inputs["Base Color"].default_value = (*color, 1.0)
    bsdf.inputs["Metallic"].default_value = metallic
    bsdf.inputs["Roughness"].default_value = roughness
    if "Coat Weight" in bsdf.inputs:
        bsdf.inputs["Coat Weight"].default_value = coat
        bsdf.inputs["Coat Roughness"].default_value = coat_rough
    if alpha < 1.0:
        bsdf.inputs["Alpha"].default_value = alpha
    if prefix:
        alb = TEX_DIR / f"{prefix}_albedo.png"
        if alb.exists():
            node = nodes.new("ShaderNodeTexImage")
            node.location = (-620, 260)
            node.image = bpy.data.images.load(str(alb), check_existing=True)
            links.new(node.outputs["Color"], bsdf.inputs["Base Color"])
        rough = TEX_DIR / f"{prefix}_rough.png"
        if rough.exists():
            node = nodes.new("ShaderNodeTexImage")
            node.location = (-620, -60)
            node.image = bpy.data.images.load(str(rough), check_existing=True)
            node.image.colorspace_settings.name = "Non-Color"
            links.new(node.outputs["Color"], bsdf.inputs["Roughness"])
        nrm = TEX_DIR / f"{prefix}_normal.png"
        if nrm.exists():
            node = nodes.new("ShaderNodeTexImage")
            node.location = (-620, -380)
            node.image = bpy.data.images.load(str(nrm), check_existing=True)
            node.image.colorspace_settings.name = "Non-Color"
            nmap = nodes.new("ShaderNodeNormalMap")
            nmap.location = (-300, -380)
            nmap.inputs["Strength"].default_value = 0.55
            links.new(node.outputs["Color"], nmap.inputs["Color"])
            links.new(nmap.outputs["Normal"], bsdf.inputs["Normal"])
    return mat


def assign_mat(obj, mat):
    obj.data.materials.clear()
    obj.data.materials.append(mat)


def smooth(obj):
    if obj.type != "MESH":
        return
    for p in obj.data.polygons:
        p.use_smooth = True


def ellipsoid(name, loc, scale, mat, rot=(0, 0, 0), segs=28, rings=14):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=segs, ring_count=rings, radius=1.0, location=loc)
    o = bpy.context.active_object
    o.name = name
    o.scale = scale
    o.rotation_euler = Euler(rot, "XYZ")
    bake_transform(o)
    assign_mat(o, mat)
    smooth(o)
    return o


def tube(name, pts, radius, mat, radii=None, cyclic=False, res=12, bevel_res=3, poly=False):
    cu = bpy.data.curves.new(name, "CURVE")
    cu.dimensions = "3D"
    cu.resolution_u = res
    cu.bevel_depth = radius * TUBE_SCALE
    cu.bevel_resolution = bevel_res
    cu.fill_mode = "FULL"
    if poly or len(pts) < 3:
        spl = cu.splines.new("POLY")
        spl.points.add(len(pts) - 1)
        for i, p in enumerate(pts):
            spl.points[i].co = (p[0], p[1], p[2], 1.0)
            if radii:
                spl.points[i].radius = radii[i]
        spl.use_cyclic_u = cyclic
    else:
        spl = cu.splines.new("BEZIER")
        spl.bezier_points.add(len(pts) - 1)
        for i, p in enumerate(pts):
            bp = spl.bezier_points[i]
            bp.co = p
            bp.handle_left_type = "AUTO"
            bp.handle_right_type = "AUTO"
            if radii:
                bp.radius = radii[i]
        spl.use_cyclic_u = cyclic
    o = bpy.data.objects.new(name, cu)
    bpy.context.collection.objects.link(o)
    set_active(o)
    bpy.ops.object.convert(target="MESH")
    o = bpy.context.active_object
    assign_mat(o, mat)
    smooth(o)
    return o


def torus(name, loc, major, minor, mat, rot=(0, 0, 0), major_seg=40, minor_seg=10, scale=(1, 1, 1)):
    bpy.ops.mesh.primitive_torus_add(major_radius=major, minor_radius=minor,
                                     major_segments=major_seg, minor_segments=minor_seg,
                                     location=loc, rotation=rot)
    o = bpy.context.active_object
    o.name = name
    o.scale = scale
    bake_transform(o)
    assign_mat(o, mat)
    smooth(o)
    return o


def delete_objects(names=(), pred=None, keep_names=()):
    for o in list(bpy.data.objects):
        if o.name in keep_names:
            continue
        if o.name in names or (pred is not None and pred(o)):
            bpy.data.objects.remove(o, do_unlink=True)


def delete_islands(obj, predicate, min_verts=20):
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    bm.verts.ensure_lookup_table()
    seen = set()
    to_del = []
    for v in bm.verts:
        if v.index in seen:
            continue
        stack = [v]
        seen.add(v.index)
        comp = []
        while stack:
            cur = stack.pop()
            comp.append(cur)
            for e in cur.link_edges:
                ov = e.other_vert(cur)
                if ov.index not in seen:
                    seen.add(ov.index)
                    stack.append(ov)
        if len(comp) < min_verts:
            continue
        mn = Vector((1e9, 1e9, 1e9))
        mx = Vector((-1e9, -1e9, -1e9))
        for vv in comp:
            p = obj.matrix_world @ vv.co
            for i in range(3):
                mn[i] = min(mn[i], p[i]); mx[i] = max(mx[i], p[i])
        center = (mn + mx) * 0.5
        size = mx - mn
        if predicate(len(comp), center, size):
            to_del.extend(comp)
    if to_del:
        bmesh.ops.delete(bm, geom=to_del, context="VERTS")
        bm.to_mesh(obj.data)
        obj.data.update()
    bm.free()


def join_objects(objs, name):
    objs = [o for o in objs if o is not None and o.name in bpy.data.objects]
    if not objs:
        return None
    # ensure world transforms are in mesh data
    for o in objs:
        set_active(o)
        if o.type != "MESH":
            bpy.ops.object.convert(target="MESH")
        bake_transform(o)
    deselect_all()
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    bpy.ops.object.join()
    out = bpy.context.active_object
    out.name = name
    smooth(out)
    return out


def apply_modifier(obj, mod):
    set_active(obj)
    bpy.ops.object.modifier_apply(modifier=mod.name)


def add_bevel(obj, width, segments=2, angle=35):
    mod = obj.modifiers.new("Bevel", "BEVEL")
    mod.width = width
    mod.segments = segments
    mod.limit_method = "ANGLE"
    mod.angle_limit = math.radians(angle)
    apply_modifier(obj, mod)


def revolve_profile(name, profile, mat, segs=96):
    """profile: list of (r,z)，r=0 表示中心点；绕 Z 轴旋转，带圆柱 UV。"""
    verts = []
    ring_index = []
    for r, z in profile:
        if abs(r) < 1e-9:
            idx = len(verts)
            verts.append((0.0, 0.0, z))
            ring_index.append(("center", [idx]))
        else:
            ids = []
            for j in range(segs):
                a = 2 * math.pi * j / segs
                ids.append(len(verts))
                verts.append((r * math.cos(a), r * math.sin(a), z))
            ring_index.append(("ring", ids))
    faces = []
    for i in range(len(profile) - 1):
        ta, ia = ring_index[i]
        tb, ib = ring_index[i + 1]
        if ta == "center" and tb == "ring":
            for j in range(segs):
                faces.append((ia[0], ib[(j + 1) % segs], ib[j]))
        elif ta == "ring" and tb == "center":
            for j in range(segs):
                faces.append((ia[j], ia[(j + 1) % segs], ib[0]))
        elif ta == "ring" and tb == "ring":
            for j in range(segs):
                faces.append((ia[j], ia[(j + 1) % segs], ib[(j + 1) % segs], ib[j]))
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata(verts, [], faces)
    mesh.update()
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    assign_mat(obj, mat)
    # cylindrical-ish UV
    uv = mesh.uv_layers.new(name="UVMap")
    zmin = min(p[1] for p in profile); zmax = max(p[1] for p in profile)
    span = max(1e-6, zmax - zmin)
    vmap = {}
    for vi, co in enumerate(verts):
        ang = math.atan2(co[1], co[0]) / (2 * math.pi) + 0.5
        vmap[vi] = (ang, (co[2] - zmin) / span)
    for poly in mesh.polygons:
        for li in poly.loop_indices:
            vi = mesh.loops[li].vertex_index
            uv.data[li].uv = vmap[vi]
    # recalc normals
    bm = bmesh.new(); bm.from_mesh(mesh)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(mesh); bm.free()
    smooth(obj)
    return obj


# ------------------------------------------------------------------ 材质缓存
M_CELADON = None
M_BRONZE = None
M_POTTERY = None
M_BAMBOO = None
M_BAMBOO_DARK = None
M_SILVER = None
M_DARK = None
M_LINGZHI = None
M_STUDIO = None
TUBE_SCALE = 1.0


def init_materials():
    global M_CELADON, M_BRONZE, M_POTTERY, M_BAMBOO, M_BAMBOO_DARK, M_SILVER, M_DARK, M_LINGZHI, M_STUDIO
    M_CELADON = make_mat("R49_CeladonGlaze", "celadon", (0.47, 0.66, 0.55), 0.0, 0.24, coat=0.65, coat_rough=0.05)
    M_BRONZE = make_mat("R49_BronzePatina", "bronze", (0.36, 0.30, 0.18), 0.78, 0.44, coat=0.1)
    M_POTTERY = make_mat("R49_Earthenware", "pottery", (0.67, 0.59, 0.47), 0.0, 0.86)
    M_BAMBOO = make_mat("R49_BambooRoot", "bamboo", (0.58, 0.40, 0.21), 0.0, 0.42, coat=0.18, coat_rough=0.25)
    M_BAMBOO_DARK = make_mat("R49_BambooCarvedLine", None, (0.075, 0.045, 0.020), 0.0, 0.72)
    M_SILVER = make_mat("R49_SilverFoil", "silver", (0.82, 0.82, 0.80), 0.55, 0.24)
    M_DARK = make_mat("R49_DarkGlaze", None, (0.035, 0.028, 0.02), 0.0, 0.28, coat=0.4)
    M_LINGZHI = make_mat("R49_Lingzhi", "lingzhi", (0.40, 0.24, 0.145), 0.0, 0.42, coat=0.2)
    M_STUDIO = make_mat("R49_StudioGround", None, (0.16, 0.17, 0.19), 0.0, 0.85)


# ------------------------------------------------------------------ 七件展品优化

def build_bronze_yue():
    delete_objects(pred=lambda o: o.name.startswith(("Dragon", "Rower", "Boat")))
    body = bpy.data.objects.get("Body")
    border = bpy.data.objects.get("Border")
    parts = [body, border]
    for o in parts:
        assign_mat(o, M_BRONZE)

    Y = -0.0046
    bronze_dark = make_mat("R49_BronzeRecess", None, (0.035, 0.028, 0.015), 0.0, 0.86)

    # 水波纹与云雷纹（贴合正面浅浮雕）
    for k in range(5):
        z0 = 0.034 + k * 0.0052
        pts = []
        for i in range(25):
            x = -0.042 + i * 0.0035
            z = z0 + math.sin(i * 0.9 + k * 1.3) * 0.0011
            pts.append((x, Y - 0.0001 * (k % 2), z))
        parts.append(tube(f"Water_{k}", pts, 0.00032, bronze_dark, bevel_res=2, res=4))

    # 双龙：左右对称的 S 形躯体 + 头/角/鳞/爪
    for s in (-1, 1):
        base_pts = [
            (s * 0.0195, Y, 0.076), (s * 0.0230, Y, 0.073), (s * 0.0262, Y, 0.067),
            (s * 0.0278, Y, 0.060), (s * 0.0270, Y, 0.053), (s * 0.0238, Y, 0.049),
            (s * 0.0213, Y, 0.052), (s * 0.0221, Y, 0.056), (s * 0.0246, Y, 0.055),
        ]
        parts.append(tube(f"DragonBody_{s}", base_pts, 0.00085, M_BRONZE,
                          radii=[1.0, 1.05, 1.0, 0.9, 0.8, 0.7, 0.6, 0.5, 0.35]))
        # 鳞片
        for i in range(1, len(base_pts) - 1):
            p = base_pts[i]
            parts.append(ellipsoid(f"Scale_{s}_{i}", (p[0], Y - 0.0003, p[2]),
                                   (0.0010, 0.00032, 0.00082), M_BRONZE, segs=12, rings=6))
        # 龙头
        hx, hz = s * 0.0185, 0.079
        parts.append(ellipsoid(f"DragonHead_{s}", (hx, Y, hz), (0.0028, 0.00085, 0.0022), M_BRONZE, segs=18, rings=8))
        parts.append(ellipsoid(f"DragonSnout_{s}", (hx - s * 0.0020, Y, hz - 0.0005),
                               (0.0014, 0.00075, 0.0010), M_BRONZE, segs=14, rings=7))
        parts.append(tube(f"DragonHorn_{s}", [(hx, Y, hz + 0.0014), (hx + s * 0.0014, Y, hz + 0.0035),
                                              (hx + s * 0.0040, Y, hz + 0.0044)], 0.00036, M_BRONZE,
                          radii=[1.0, 0.7, 0.25]))
        parts.append(tube(f"DragonWhisker_{s}", [(hx - s * 0.0018, Y, hz - 0.0006),
                                                 (hx - s * 0.0040, Y, hz - 0.0022),
                                                 (hx - s * 0.0065, Y, hz - 0.0015)], 0.00020, M_BRONZE))
        parts.append(ellipsoid(f"DragonEye_{s}", (hx + s * 0.0008, Y - 0.0007, hz + 0.0005),
                               (0.00045, 0.00028, 0.00030), bronze_dark, segs=10, rings=5))

    # 中部云雷回纹
    for s in (-1, 1):
        t = tube(f"CloudSpiral_{s}", [(s * 0.012, Y, 0.061), (s * 0.018, Y, 0.064),
                                      (s * 0.022, Y, 0.061), (s * 0.019, Y, 0.058),
                                      (s * 0.015, Y, 0.060)], 0.00065, bronze_dark)
        parts.append(t)

    # 龙舟与四个羽人竞渡
    boat_pts = [(-0.030, Y, 0.0145), (-0.022, Y, 0.0115), (-0.010, Y, 0.0095),
                (0.0, Y, 0.0090), (0.010, Y, 0.0095), (0.022, Y, 0.0115), (0.030, Y, 0.0145)]
    parts.append(tube("DugoutBoat", boat_pts, 0.00125, M_BRONZE,
                      radii=[0.35, 0.75, 0.95, 1.0, 0.95, 0.75, 0.35]))
    xs = [-0.022, -0.008, 0.008, 0.022]
    for i, x in enumerate(xs):
        parts.append(ellipsoid(f"RowerTorso_{i}", (x, Y, 0.0215), (0.0018, 0.0009, 0.0040), M_BRONZE, segs=14, rings=7))
        parts.append(ellipsoid(f"RowerHead_{i}", (x, Y, 0.0275), (0.0018, 0.0008, 0.0018), M_BRONZE, segs=14, rings=7))
        # 羽冠
        for k in (-1, 0, 1):
            parts.append(tube(f"RowerCrest_{i}_{k}", [(x + k * 0.0005, Y, 0.0288),
                                                      (x + k * 0.0014, Y, 0.0322)], 0.00032, M_BRONZE, poly=True))
        # 双臂与桨
        parts.append(tube(f"RowerArm_{i}", [(x - 0.001, Y, 0.0235), (x - 0.003, Y, 0.0195),
                                            (x - 0.006, Y, 0.0185)], 0.00055, M_BRONZE))
        parts.append(tube(f"RowerOar_{i}", [(x - 0.006, Y, 0.0185), (x - 0.0085, Y, 0.0145),
                                            (x - 0.0095, Y, 0.0120)], 0.00055, M_BRONZE,
                          radii=[1.0, 0.8, 1.25]))

    final = join_objects(parts + [o for o in bpy.data.objects if o.type == "MESH" and o not in parts and o != bpy.data.objects.get("Studio_Ground")],
                        "BronzeYueOptimized")
    add_bevel(final, 0.00045, 2, 35)
    return final, "bronze", dict(cam=(-0.55, -1.8, 0.85))


def build_celadon_chicken_ewer():
    ewer = bpy.data.objects.get("CW_Chicken_Ewer")
    # 移除旧鸡首/鸡冠/眼/颈，保留壶身、盘口、双系、柄、圈足
    delete_islands(ewer, lambda n, c, s: c.x > 0.050 and c.z > 0.118)
    assign_mat(ewer, M_CELADON)
    parts = [ewer]

    # 颈部：从肩部柔顺抬起
    parts.append(ellipsoid("NeckBase", (0.055, 0.0, 0.122), (0.020, 0.017, 0.020), M_CELADON, rot=(0, 0.35, 0)))
    parts.append(tube("NeckTube", [(0.057, 0.0, 0.126), (0.063, 0.0, 0.140), (0.070, 0.0, 0.152)],
                      0.0135, M_CELADON, radii=[1.0, 0.92, 0.82]))
    # 鸡头
    parts.append(ellipsoid("ChickenHead", (0.077, 0.0, 0.1635), (0.022, 0.0145, 0.0165), M_CELADON, rot=(0, 0.12, 0)))
    # 喙：上喙微勾、下喙收拢
    parts.append(tube("UpperBeak", [(0.092, 0.0, 0.166), (0.102, 0.0, 0.1645),
                                    (0.110, 0.0, 0.160), (0.112, 0.0, 0.154)], 0.0062, M_CELADON,
                      radii=[1.0, 0.78, 0.55, 0.18]))
    parts.append(tube("LowerBeak", [(0.091, 0.0, 0.1585), (0.101, 0.0, 0.1565),
                                    (0.107, 0.0, 0.153)], 0.0042, M_CELADON,
                      radii=[0.85, 0.55, 0.16]))
    # 肉冠：三瓣圆润鸡冠
    for i, (x, z, sx, sz) in enumerate([(0.062, 0.181, 0.0052, 0.0085),
                                        (0.0705, 0.1875, 0.0060, 0.0100),
                                        (0.0795, 0.182, 0.0052, 0.0085)]):
        parts.append(ellipsoid(f"Comb_{i}", (x, 0.0, z), (sx, 0.0032, sz), M_CELADON,
                               rot=(0, 0.18 if i == 2 else -0.12, 0)))
    # 双眼与眼睑
    for s in (-1, 1):
        parts.append(ellipsoid(f"Eye_{s}", (0.081, s * 0.0115, 0.1685), (0.0030, 0.0030, 0.0030), M_DARK, segs=18, rings=9))
        parts.append(tube(f"EyeBrow_{s}", [(0.074, s * 0.0132, 0.1735), (0.080, s * 0.0140, 0.1750),
                                          (0.086, s * 0.0125, 0.1725)], 0.0016, M_CELADON,
                          radii=[0.7, 1.0, 0.6]))
    # 肉垂
    parts.append(ellipsoid("Wattle", (0.084, 0.0, 0.1545), (0.0055, 0.0042, 0.0075), M_CELADON, rot=(0, -0.25, 0)))
    # 背部贴塑小尾/系耳羽饰，增加轮廓层次
    parts.append(ellipsoid("ShoulderFold", (0.050, 0.0, 0.113), (0.028, 0.023, 0.016), M_CELADON))

    final = join_objects(parts, "CeladonChickenEwerOptimized")
    return final, "celadon", dict(cam=(-0.75, -1.55, 0.72))


def build_celadon_pillow():
    delete_objects(names=("Beast_Base",))
    board = bpy.data.objects.get("Foot_Board")
    top = bpy.data.objects.get("Pillow_Top")
    inlay = bpy.data.objects.get("Marbled_Inlay")
    for o in (board, top):
        assign_mat(o, M_CELADON)
    if inlay:
        # 保持绞胎顶点色材质，只微调粗糙度/清漆
        m = inlay.data.materials[0] if inlay.data.materials else None
        if m and m.use_nodes:
            b = m.node_tree.nodes.get("Principled BSDF")
            if b:
                b.inputs["Roughness"].default_value = 0.32
                if "Coat Weight" in b.inputs:
                    b.inputs["Coat Weight"].default_value = 0.25

    parts = [board, top, inlay]
    cel = M_CELADON
    # 伏兽身体
    parts.append(ellipsoid("BeastBody", (0.008, 0.0, 0.037), (0.052, 0.026, 0.022), cel))
    parts.append(ellipsoid("BeastChest", (0.040, 0.0, 0.041), (0.024, 0.024, 0.021), cel))
    parts.append(ellipsoid("BeastNeck", (0.055, 0.0, 0.046), (0.018, 0.019, 0.018), cel))
    parts.append(ellipsoid("BeastHead", (0.067, 0.0, 0.050), (0.020, 0.019, 0.0175), cel))
    parts.append(ellipsoid("BeastSnout", (0.083, 0.0, 0.043), (0.015, 0.0135, 0.0115), cel))
    parts.append(ellipsoid("BeastNose", (0.096, 0.0, 0.046), (0.0042, 0.0072, 0.0042), cel))
    # 眉弓、眼、鼻孔、耳
    for s in (-1, 1):
        parts.append(ellipsoid(f"BeastBrow_{s}", (0.071, s * 0.011, 0.0585), (0.009, 0.009, 0.004), cel, rot=(0, -0.15, 0)))
        parts.append(ellipsoid(f"BeastEye_{s}", (0.076, s * 0.0140, 0.0530), (0.0029, 0.0029, 0.0029), M_DARK, segs=16, rings=8))
        parts.append(ellipsoid(f"BeastEar_{s}", (0.055, s * 0.0175, 0.065), (0.009, 0.004, 0.011), cel, rot=(s * 0.35, 0.0, s * -0.25)))
        parts.append(ellipsoid(f"BeastNostril_{s}", (0.097, s * 0.0032, 0.0465), (0.0012, 0.0012, 0.0010), M_DARK, segs=10, rings=5))
        # 鬃毛卷
        for k, (x, y, z) in enumerate([(0.050, s * 0.019, 0.060), (0.042, s * 0.021, 0.052), (0.034, s * 0.022, 0.046)]):
            parts.append(ellipsoid(f"BeastMane_{s}_{k}", (x, y, z), (0.007, 0.005, 0.007), cel))
        # 前爪与后腿
        parts.append(ellipsoid(f"BeastFrontLeg_{s}", (0.044, s * 0.020, 0.0135), (0.019, 0.008, 0.0075), cel))
        parts.append(ellipsoid(f"BeastFrontPaw_{s}", (0.061, s * 0.020, 0.0135), (0.0085, 0.008, 0.0065), cel))
        for k in (-1, 1):
            parts.append(tube(f"BeastPawLine_{s}_{k}", [(0.064, s * 0.020 + k * 0.0028, 0.0175),
                                                         (0.067, s * 0.020 + k * 0.0028, 0.0135)], 0.00045, M_DARK, poly=True))
        parts.append(ellipsoid(f"BeastHaunch_{s}", (-0.030, s * 0.021, 0.025), (0.019, 0.013, 0.015), cel))
        parts.append(ellipsoid(f"BeastHindPaw_{s}", (-0.045, s * 0.021, 0.009), (0.014, 0.008, 0.006), cel))
    # 尾巴卷曲
    parts.append(tube("BeastTail", [(-0.047, 0.016, 0.030), (-0.058, 0.012, 0.043),
                                    (-0.055, 0.0, 0.054), (-0.046, -0.006, 0.052),
                                    (-0.043, -0.003, 0.045)], 0.0034, cel,
                      radii=[1.05, 1.0, 0.8, 0.55, 0.25]))
    # 枕面卷边
    rim_pts = []
    for j in range(24):
        a = 2 * math.pi * j / 24
        rim_pts.append((math.cos(a) * 0.0765, math.sin(a) * 0.0465, 0.0845))
    parts.append(tube("PillowRolledRim", rim_pts, 0.0026, cel, cyclic=True))

    final = join_objects(parts, "CeladonPillowOptimized")
    return final, "celadon", dict(cam=(1.15, -1.55, 0.80))


def build_pottery_eagle_dou():
    delete_objects(names=("G_Eagle_Head", "G_Eagle_Tail", "G_Wing_L", "G_Wing_R"))
    bowl = bpy.data.objects.get("G_Bowl")
    stem = bpy.data.objects.get("G_Stem")
    foot = bpy.data.objects.get("G_Foot")
    for o in (bowl, stem, foot):
        assign_mat(o, M_POTTERY)
    parts = [bowl, stem, foot]
    pot = M_POTTERY

    # 鹰首（盘前侧 +Y）
    parts.append(ellipsoid("EagleNeckBase", (0.0, 0.102, 0.156), (0.030, 0.026, 0.019), pot))
    parts.append(ellipsoid("EagleSkull", (0.0, 0.126, 0.174), (0.022, 0.030, 0.020), pot))
    parts.append(ellipsoid("EagleCheek_L", (-0.012, 0.130, 0.168), (0.015, 0.024, 0.016), pot))
    parts.append(ellipsoid("EagleCheek_R", (0.012, 0.130, 0.168), (0.015, 0.024, 0.016), pot))
    # 眉脊
    for s in (-1, 1):
        parts.append(ellipsoid(f"EagleBrow_{s}", (s * 0.012, 0.138, 0.184), (0.011, 0.019, 0.0045), pot, rot=(0.15, 0, s * -0.25)))
        parts.append(ellipsoid(f"EagleEye_{s}", (s * 0.0165, 0.146, 0.176), (0.0037, 0.0037, 0.0037), M_DARK, segs=16, rings=8))
        parts.append(torus(f"EagleEyeRim_{s}", (s * 0.0165, 0.1455, 0.176), 0.0047, 0.0012, pot,
                           rot=(math.radians(90), 0, 0), major_seg=20, minor_seg=6))
        # 耳羽簇
        parts.append(ellipsoid(f"EagleEarTuft_{s}", (s * 0.015, 0.114, 0.192), (0.005, 0.007, 0.010), pot,
                               rot=(0.1, 0, s * 0.35)))
    # 钩喙：上喙弯曲下钩
    beak_pts = [(0.0, 0.148, 0.178), (0.0, 0.164, 0.180), (0.0, 0.178, 0.174),
                (0.0, 0.185, 0.164), (0.0, 0.183, 0.154), (0.0, 0.176, 0.149)]
    parts.append(tube("EagleBeakUpper", beak_pts, 0.0102, pot, radii=[1.1, 1.0, 0.82, 0.62, 0.38, 0.12]))
    parts.append(tube("EagleBeakLower", [(0.0, 0.147, 0.166), (0.0, 0.162, 0.163),
                                         (0.0, 0.173, 0.158), (0.0, 0.176, 0.153)], 0.0062, pot,
                      radii=[0.9, 0.75, 0.5, 0.18]))
    # 喙根蜡膜
    parts.append(ellipsoid("EagleCere", (0.0, 0.151, 0.176), (0.011, 0.010, 0.008), pot))
    # 颈羽浅刻纹
    for s in (-1, 1):
        for k in range(2):
            parts.append(tube(f"EagleNeckLine_{s}_{k}", [(s * (0.006 + k * 0.008), 0.107 + k * 0.006, 0.160),
                                                          (s * (0.008 + k * 0.010), 0.114 + k * 0.008, 0.150)],
                              0.00055, M_DARK))

    # 双翼：肩部 + 两层羽毛
    for s in (-1, 1):
        parts.append(ellipsoid(f"WingBase_{s}", (s * 0.074, 0.006, 0.136), (0.034, 0.034, 0.009), pot,
                               rot=(0.0, s * 0.30, s * -0.12)))
        # 覆羽（短）
        for i in range(4):
            ang = math.radians(10 + i * 17)
            dx, dy = s * math.cos(ang), -math.sin(ang)
            cx = s * 0.064 + dx * 0.022
            cy = 0.012 + dy * 0.022
            cz = 0.140 - i * 0.002
            parts.append(ellipsoid(f"WingCovert_{s}_{i}", (cx, cy, cz), (0.020, 0.0070, 0.0032), pot,
                                   rot=(0, s * 0.08, math.atan2(dy, dx))))
        # 飞羽（长）
        for i in range(6):
            ang = math.radians(8 + i * 13)
            dx, dy = s * math.cos(ang), -math.sin(ang)
            length = 0.046 - i * 0.0022
            cx = s * 0.066 + dx * (0.024 + length * 0.45)
            cy = 0.014 + dy * (0.024 + length * 0.45)
            cz = 0.139 - i * 0.0038
            parts.append(ellipsoid(f"WingFeather_{s}_{i}", (cx, cy, cz),
                                   (length * 0.52, 0.0068 - i * 0.0004, 0.0030), pot,
                                   rot=(0, s * 0.06, math.atan2(dy, dx))))

    # 鹰尾：五片扇羽 + 尾基
    parts.append(ellipsoid("TailBase", (0.0, -0.095, 0.157), (0.030, 0.022, 0.014), pot))
    for i, spread in enumerate((-38, -19, 0, 19, 38)):
        a = math.radians(spread)
        dx, dy = math.sin(a), -math.cos(a)
        cx = dx * 0.038
        cy = -0.103 + dy * 0.038
        parts.append(ellipsoid(f"TailFeather_{i}", (cx, cy, 0.158 + 0.003 * (2 - abs(i - 2))),
                               (0.0072, 0.030, 0.0030), pot, rot=(0, 0, a)))

    final = join_objects(parts, "PotteryEagleDouOptimized")
    add_bevel(final, 0.00045, 2, 32)
    return final, "pottery", dict(cam=(-0.95, -1.65, 0.78))


def make_child(parts, prefix, head_pos, body_scale=(0.0065, 0.0055, 0.0095), facing=-1.0,
               arms_to=None, legs_to=None, hair=True):
    hx, hy, hz = head_pos
    pot = M_BAMBOO
    # 头
    parts.append(ellipsoid(f"{prefix}_Head", (hx, hy, hz), (0.0073, 0.0068, 0.0072), pot, segs=24, rings=12))
    # 身体
    by = hy + facing * 0.0015
    bz = hz - 0.0115
    parts.append(ellipsoid(f"{prefix}_Body", (hx, by, bz), body_scale, pot))
    # 面部：闭眼弯线 + 微笑 + 鼻
    ey = hy + facing * 0.0061
    for s in (-1, 1):
        parts.append(tube(f"{prefix}_Eye_{s}", [(hx + s * 0.0012, ey, hz + 0.0008),
                                                (hx + s * 0.0026, ey + facing * 0.0003, hz - 0.0001),
                                                (hx + s * 0.0040, ey, hz + 0.0008)], 0.00042, M_BAMBOO_DARK))
    parts.append(ellipsoid(f"{prefix}_Nose", (hx, ey + facing * 0.0002, hz - 0.0015), (0.0009, 0.0008, 0.0008), pot, segs=10, rings=5))
    parts.append(tube(f"{prefix}_Mouth", [(hx - 0.0018, ey, hz - 0.0032), (hx, ey + facing * 0.0002, hz - 0.0038),
                                          (hx + 0.0018, ey, hz - 0.0032)], 0.00038, M_BAMBOO_DARK))
    # 发髻
    if hair:
        parts.append(ellipsoid(f"{prefix}_HairTuft", (hx, hy + 0.0002, hz + 0.0065), (0.0032, 0.0030, 0.0028), pot, segs=14, rings=7))
        for s in (-1, 1):
            parts.append(ellipsoid(f"{prefix}_HairBun_{s}", (hx + s * 0.0032, hy, hz + 0.0060), (0.0024, 0.0024, 0.0022), pot, segs=12, rings=6))
    # 四肢（曲线）
    sh_z = bz + 0.004
    if arms_to:
        for i, (tx, ty, tz) in enumerate(arms_to):
            parts.append(tube(f"{prefix}_Arm_{i}", [(hx + (0.004 if i == 0 else -0.004), by, sh_z),
                                                    ((hx + tx) * 0.5, (by + ty) * 0.5, (sh_z + tz) * 0.5 + 0.002),
                                                    (tx, ty, tz)], 0.0020, pot, radii=[1.05, 0.9, 0.8]))
            parts.append(ellipsoid(f"{prefix}_Hand_{i}", (tx, ty, tz), (0.0022, 0.0020, 0.0020), pot, segs=12, rings=6))
    if legs_to:
        for i, (tx, ty, tz) in enumerate(legs_to):
            parts.append(tube(f"{prefix}_Leg_{i}", [(hx + (0.003 if i == 0 else -0.003), by, bz - 0.006),
                                                    ((hx + tx) * 0.5, (by + ty) * 0.5, (bz + tz) * 0.5),
                                                    (tx, ty, tz)], 0.0021, pot, radii=[1.0, 0.85, 0.75]))
            parts.append(ellipsoid(f"{prefix}_Foot_{i}", (tx, ty, tz), (0.0024, 0.0028, 0.0018), pot, segs=12, rings=6))


def build_bamboo_maitreya():
    delete_objects(pred=lambda o: o.name.startswith("Child_"))
    base = bpy.data.objects.get("Base")
    belly = bpy.data.objects.get("Belly")
    mai = bpy.data.objects.get("Maitreya")
    for o in (base, belly, mai):
        assign_mat(o, M_BAMBOO)
    parts = [base, belly, mai]
    pot = M_BAMBOO

    # 面部（面朝 -Y，约 y=-0.0185）
    Yf = -0.0192
    for s in (-1, 1):
        # 眯眼笑
        parts.append(tube(f"EyeClosed_{s}", [(s * 0.0038, Yf, 0.0960), (s * 0.0072, Yf - 0.0007, 0.0974),
                                             (s * 0.0106, Yf, 0.0958)], 0.00062, M_BAMBOO_DARK))
        # 眉
        parts.append(tube(f"Brow_{s}", [(s * 0.0030, Yf + 0.0003, 0.1015), (s * 0.0070, Yf, 0.1030),
                                        (s * 0.0115, Yf + 0.0004, 0.1018)], 0.00055, M_BAMBOO_DARK))
    # 鼻
    parts.append(ellipsoid("Nose", (0.0, Yf - 0.0012, 0.0912), (0.0030, 0.0025, 0.0050), pot, segs=20, rings=10))
    # 微笑嘴
    parts.append(tube("MouthSmile", [(-0.0078, Yf + 0.0008, 0.0870), (-0.0040, Yf - 0.0001, 0.0856),
                                     (0.0, Yf - 0.0004, 0.0852), (0.0040, Yf - 0.0001, 0.0856),
                                     (0.0078, Yf + 0.0008, 0.0870)], 0.00075, M_BAMBOO_DARK))
    # 肚脐
    parts.append(torus("BellyButton", (0.0, -0.0365, 0.0445), 0.0027, 0.0009, M_BAMBOO_DARK,
                       rot=(math.radians(90), 0, 0), major_seg=20, minor_seg=6))
    # 衣褶由原雕塑形体承担，不再叠加悬空线条
    # 耳垂
    for s in (-1, 1):
        parts.append(ellipsoid(f"EarLobe_{s}", (s * 0.0205, -0.002, 0.084), (0.0045, 0.0055, 0.0095), pot))

    # 五个童子（约 20mm 高，攀附在肩、臂、腹侧与底座）
    # 1 右肩
    make_child(parts, "KidShoulderR", (0.029, -0.006, 0.0975), facing=-1.0,
               arms_to=[(0.038, -0.010, 0.092), (0.018, -0.018, 0.088)],
               legs_to=[(0.036, -0.018, 0.078), (0.025, -0.022, 0.080)])
    # 2 左肩
    make_child(parts, "KidShoulderL", (-0.028, 0.002, 0.095), facing=-1.0,
               arms_to=[(-0.040, 0.000, 0.089), (-0.016, -0.012, 0.088)],
               legs_to=[(-0.036, -0.014, 0.078), (-0.022, -0.020, 0.081)])
    # 3 右侧腹（抱住大肚）
    make_child(parts, "KidBellyR", (0.0255, -0.031, 0.047), facing=-1.0,
               arms_to=[(0.008, -0.038, 0.043), (0.018, -0.041, 0.035)],
               legs_to=[(0.034, -0.034, 0.032), (0.017, -0.038, 0.030)])
    # 4 底座前左
    make_child(parts, "KidBase", (-0.012, -0.031, 0.030), body_scale=(0.0060, 0.0052, 0.0080), facing=-1.0,
               arms_to=[(-0.023, -0.034, 0.026), (-0.001, -0.035, 0.024)],
               legs_to=[(-0.006, -0.036, 0.014), (-0.020, -0.034, 0.014)])
    # 5 左后侧探头
    make_child(parts, "KidBackL", (-0.029, 0.018, 0.062), facing=-1.0,
               arms_to=[(-0.023, 0.004, 0.058), (-0.018, 0.000, 0.050)],
               legs_to=[(-0.034, 0.006, 0.046), (-0.030, 0.004, 0.040)])

    final = join_objects(parts, "BambooMaitreyaOptimized")
    return final, "bamboo", dict(cam=(-0.95, -1.55, 0.78))


def build_bamboo_deer_cup():
    keep = ["Deer", "Cup_Cavity", "Deer_Antler", "Deer_Eye_L", "Deer_Eye_R",
            "Lingzhi_Cap", "Lingzhi_Stem", "Seal", "Silver_Foil"]
    parts = []
    for n in keep:
        o = bpy.data.objects.get(n)
        if not o:
            continue
        if n in ("Silver_Foil",):
            assign_mat(o, M_SILVER)
        elif n in ("Deer_Eye_L", "Deer_Eye_R"):
            assign_mat(o, M_DARK)
        elif n in ("Lingzhi_Cap", "Lingzhi_Stem"):
            assign_mat(o, M_LINGZHI)
        elif n == "Deer_Antler":
            # 用新的分叉鹿角替换旧角
            bpy.data.objects.remove(o, do_unlink=True)
            continue
        else:
            assign_mat(o, M_BAMBOO)
        parts.append(o)

    # 新鹿角：两束主枝 + 分叉
    for s in (-1, 1):
        base = (0.024, s * 0.006, 0.0545)
        main = [base, (0.030, s * 0.011, 0.059), (0.036, s * 0.014, 0.063),
                (0.043, s * 0.016, 0.061), (0.048, s * 0.016, 0.057)]
        parts.append(tube(f"AntlerMain_{s}", main, 0.0017, M_BAMBOO, radii=[1.15, 1.05, 0.9, 0.65, 0.25]))
        parts.append(tube(f"AntlerTineA_{s}", [(0.031, s * 0.0115, 0.060), (0.033, s * 0.012, 0.066),
                                               (0.035, s * 0.012, 0.071)], 0.0012, M_BAMBOO,
                          radii=[0.9, 0.65, 0.22]))
        parts.append(tube(f"AntlerTineB_{s}", [(0.039, s * 0.015, 0.062), (0.042, s * 0.017, 0.067),
                                               (0.044, s * 0.018, 0.072)], 0.0011, M_BAMBOO,
                          radii=[0.8, 0.55, 0.2]))

    # 耳朵、鼻、嘴、尾
    for s in (-1, 1):
        parts.append(ellipsoid(f"DeerEar_{s}", (0.011, s * 0.0175, 0.0565), (0.0035, 0.0085, 0.0022), M_BAMBOO,
                               rot=(s * 0.5, 0.2, s * 0.35)))
    parts.append(ellipsoid("DeerNose", (0.003, 0.0, 0.048), (0.0048, 0.0068, 0.0040), M_DARK, segs=18, rings=9))
    parts.append(tube("DeerMouth", [(0.002, 0.0, 0.047), (-0.006, 0.0, 0.046), (-0.012, 0.0, 0.0455)], 0.0009, M_DARK))
    parts.append(ellipsoid("DeerTail", (-0.052, 0.0, 0.039), (0.0065, 0.0085, 0.0048), M_BAMBOO))
    # 银箔口沿（高光金属）
    rim_pts = []
    for j in range(28):
        a = 2 * math.pi * j / 28
        rim_pts.append((0.006 + math.cos(a) * 0.0455, math.sin(a) * 0.0155, 0.0415))
    parts.append(tube("SilverCupRim", rim_pts, 0.0012, M_SILVER, cyclic=True))
    # 尾部与足部细节保持原模型

    final = join_objects(parts, "BambooDeerCupOptimized")
    return final, "bamboo", dict(cam=(-1.05, -1.6, 0.72))


def build_bamboo_brushpot():
    global TUBE_SCALE
    TUBE_SCALE = 0.72
    delete_objects(pred=lambda o: o.type == "MESH" and o.name != "Studio_Ground")
    parts = []
    pot = M_BAMBOO
    dark = M_BAMBOO_DARK
    profile = [(0.0, 0.0), (0.0435, 0.0), (0.0450, 0.0035), (0.0450, 0.1365),
               (0.0435, 0.1400), (0.0410, 0.1400), (0.0400, 0.1370), (0.0400, 0.0125),
               (0.0375, 0.0105), (0.0, 0.0105)]
    parts.append(revolve_profile("BrushpotBody", profile, pot, segs=96))

    R = 0.0452
    def cp(theta_deg, z, off=0.0):
        a = math.radians(theta_deg)
        r = R + off
        return (r * math.sin(a), -r * math.cos(a), z)

    def line(name, pts, rad=0.00095, mat=dark):
        out = []
        for p in pts:
            if isinstance(p[0], tuple):
                out.append(p)
            else:
                out.append(p)
        parts.append(tube(name, out, rad, mat, bevel_res=2, res=5))

    # 底边起伏的坡岸
    base_pts = [cp(-72 + i * 4.5, 0.027 + 0.004 * math.sin(i * 0.55) + 0.002 * math.cos(i * 1.7)) for i in range(33)]
    parts.append(tube("LandGround", base_pts, 0.0010, dark, bevel_res=2))

    # 左侧山石（-68° ~ -46°）
    mountain = [cp(-68, 0.030), cp(-66, 0.050), cp(-63, 0.042), cp(-60, 0.060), cp(-57, 0.046), cp(-54, 0.055), cp(-51, 0.036), cp(-47, 0.029)]
    parts.append(tube("Rockery", mountain, 0.0012, dark, bevel_res=2))
    parts.append(tube("RockeryInner", [cp(-63, 0.042), cp(-60, 0.037), cp(-56, 0.040)], 0.0008, dark))

    # 老媪（-36° 附近）持扇
    # 裙袍轮廓
    parts.append(tube("LadyRobe", [cp(-38, 0.073), cp(-40, 0.062), cp(-43, 0.047), cp(-45, 0.034), cp(-34, 0.034), cp(-36, 0.048), cp(-38, 0.062), cp(-38, 0.073)], 0.0010, dark, bevel_res=2))
    # 头与发髻
    parts.append(tube("LadyHead", [cp(-38, 0.078), cp(-36.5, 0.083), cp(-37, 0.089), cp(-39.5, 0.090), cp(-41, 0.084), cp(-40, 0.078), cp(-38, 0.078)], 0.0010, dark, bevel_res=2))
    parts.append(tube("LadyBun", [cp(-39, 0.090), cp(-38, 0.094), cp(-37, 0.091)], 0.0010, dark))
    # 袖子与举扇的手
    parts.append(tube("LadyArm", [cp(-37, 0.071), cp(-33, 0.078), cp(-28, 0.086)], 0.0010, dark, bevel_res=2))
    # 扇面圆与扇骨
    fan_pts = []
    for j in range(18):
        a = 2 * math.pi * j / 18
        # 在切平面上近似画圆
        dtheta = math.degrees(math.cos(a) * 0.014 / R)
        z = 0.091 + math.sin(a) * 0.014
        fan_pts.append(cp(-24 + dtheta, z, 0.0004))
    parts.append(tube("LadyFan", fan_pts, 0.0011, dark, cyclic=True, bevel_res=2))
    for k in (-1, 1):
        parts.append(tube(f"LadyFanRib_{k}", [cp(-28, 0.086), cp(-24 + k * 0.012 / R * 57.3, 0.091 + k * 0.002)], 0.00055, dark))
    parts.append(tube("LadyFanRibMid", [cp(-28, 0.086), cp(-24, 0.104)], 0.00055, dark))

    # 王羲之伏案（+22° 附近）
    parts.append(tube("WangRobe", [cp(18, 0.073), cp(16, 0.060), cp(14, 0.046), cp(20, 0.037), cp(26, 0.038), cp(25, 0.052), cp(22, 0.064), cp(18, 0.073)], 0.0010, dark, bevel_res=2))
    parts.append(tube("WangHead", [cp(22, 0.075), cp(24, 0.080), cp(23.5, 0.087), cp(21, 0.089), cp(19, 0.083), cp(19.5, 0.077), cp(22, 0.075)], 0.0010, dark, bevel_res=2))
    parts.append(tube("WangTopknot", [cp(22.5, 0.088), cp(22.5, 0.093), cp(21.5, 0.090)], 0.0010, dark))
    # 伸向书案的手臂与毛笔
    parts.append(tube("WangArm", [cp(21, 0.067), cp(16, 0.062), cp(11, 0.055)], 0.0010, dark, bevel_res=2))
    parts.append(tube("Brush", [cp(11, 0.055), cp(8, 0.052), cp(5.5, 0.0505)], 0.00072, dark))
    # 书案与纸
    parts.append(tube("DeskTop", [cp(2, 0.050), cp(14, 0.050)], 0.0011, dark, poly=True))
    parts.append(tube("DeskLegL", [cp(3, 0.050), cp(3, 0.033)], 0.0009, dark, poly=True))
    parts.append(tube("DeskLegR", [cp(13, 0.050), cp(13, 0.033)], 0.0009, dark, poly=True))
    parts.append(tube("PaperLine1", [cp(5, 0.052), cp(11, 0.052)], 0.0005, dark, poly=True))
    parts.append(tube("PaperLine2", [cp(4.5, 0.054), cp(10.5, 0.054)], 0.00045, dark, poly=True))
    parts.append(tube("InkStone", [cp(0, 0.051), cp(3, 0.051), cp(3, 0.049), cp(0, 0.049), cp(0, 0.051)], 0.0007, dark))

    # 桥栏（+44° ~ +68°）
    for z in (0.036, 0.043):
        parts.append(tube(f"BridgeRail_{z}", [cp(44, z), cp(56, z), cp(68, z)], 0.0009, dark, bevel_res=2))
    for th in (44, 50, 56, 62, 68):
        parts.append(tube(f"BridgePost_{th}", [cp(th, 0.028), cp(th, 0.047)], 0.00085, dark, poly=True))
    parts.append(tube("BridgeArch", [cp(42, 0.028), cp(55, 0.031), cp(70, 0.028)], 0.00095, dark))

    # 竹丛（左右与背面）
    def bamboo(th, base_z, top_z, lean=0.0, leaves=4):
        pts = []
        for i in range(6):
            t = i / 5
            pts.append(cp(th + lean * t, base_z + (top_z - base_z) * t))
        parts.append(tube(f"BambooStalk_{th}_{top_z:.2f}", pts, 0.00105, dark, bevel_res=2, poly=True))
        for i in range(1, 6):
            z = base_z + (top_z - base_z) * i / 5
            # 竹节
            parts.append(tube(f"BambooNode_{th}_{i}", [cp(th + lean * i / 5 - 1.8, z), cp(th + lean * i / 5 + 1.8, z)], 0.00075, dark, poly=True))
        # 竹叶
        for k in range(leaves):
            z = base_z + (top_z - base_z) * (0.55 + 0.1 * k)
            side = -1 if k % 2 == 0 else 1
            parts.append(tube(f"BambooLeaf_{th}_{k}", [cp(th + lean * 0.7, z),
                                                       cp(th + side * 6, z + 0.007),
                                                       cp(th + side * 11, z + 0.010)], 0.00075, dark,
                              radii=[0.7, 1.0, 0.2], bevel_res=2))
    bamboo(-55, 0.030, 0.088, -2.0, 3)
    bamboo(35, 0.030, 0.075, 1.5, 3)
    bamboo(58, 0.030, 0.060, 2.0, 2)
    bamboo(130, 0.030, 0.100, 3.0, 4)
    bamboo(180, 0.030, 0.112, -2.0, 5)
    bamboo(230, 0.030, 0.095, 2.0, 4)

    # 远山线（正面 + 背面）
    far_pts = [cp(-58 + i * 11.6, 0.072 + 0.008 * math.sin(i * 0.8)) for i in range(11)]
    parts.append(tube("FarHillsFront", far_pts, 0.0008, dark, bevel_res=2))
    far2 = [cp(105 + i * 12.5, 0.086 + 0.009 * math.sin(i * 0.9)) for i in range(11)]
    parts.append(tube("FarHillsBack", far2, 0.0008, dark, bevel_res=2))

    final = join_objects(parts, "BambooBrushpotOptimized")
    TUBE_SCALE = 1.0
    return final, "bamboo", dict(cam=(-0.85, -1.75, 0.75))




# ================================================================== R50 二次精修覆盖

def init_materials():
    global M_CELADON, M_BRONZE, M_POTTERY, M_BAMBOO, M_BAMBOO_DARK, M_SILVER, M_DARK, M_LINGZHI, M_STUDIO
    global M_BRONZE_PATINA, M_BRONZE_MOTIF, M_BRONZE_RECESS
    M_CELADON = make_mat("R50_CeladonGlaze", None, (0.305, 0.465, 0.395), 0.0, 0.13, coat=0.55, coat_rough=0.035)
    M_BRONZE_PATINA = make_mat("R50_BronzePatina", None, (0.145, 0.275, 0.215), 0.30, 0.56, coat=0.05)
    M_BRONZE_MOTIF = make_mat("R50_BronzeMotif", None, (0.46, 0.34, 0.155), 0.82, 0.36)
    M_BRONZE_RECESS = make_mat("R50_BronzeRecess", None, (0.045, 0.085, 0.065), 0.15, 0.72)
    M_BRONZE = M_BRONZE_PATINA
    M_POTTERY = make_mat("R50_Earthenware", None, (0.355, 0.305, 0.245), 0.0, 0.78, coat=0.04)
    M_BAMBOO = make_mat("R50_BambooRoot", None, (0.385, 0.225, 0.090), 0.0, 0.34, coat=0.28, coat_rough=0.18)
    M_BAMBOO_DARK = make_mat("R50_BambooCarvedLine", None, (0.155, 0.085, 0.032), 0.0, 0.56)
    M_SILVER = make_mat("R50_SilverFoil", None, (0.80, 0.79, 0.74), 0.90, 0.22)
    M_DARK = make_mat("R50_DarkGlaze", None, (0.035, 0.028, 0.020), 0.0, 0.25, coat=0.5)
    M_LINGZHI = make_mat("R50_Lingzhi", None, (0.285, 0.145, 0.075), 0.0, 0.42, coat=0.25)
    M_STUDIO = make_mat("R50_StudioGround", None, (0.14, 0.15, 0.17), 0.0, 0.86)


def build_bronze_yue():
    delete_objects(pred=lambda o: o.name.startswith(("Dragon", "Rower", "Boat", "Water_", "CloudSpiral_")))
    body = bpy.data.objects.get("Body")
    border = bpy.data.objects.get("Border")
    parts = [body, border]
    for o in parts:
        assign_mat(o, M_BRONZE_PATINA)
    Y = -0.0048
    # 主体纹饰用浅金铜色浮雕，与青绿锈底形成层次
    for k in range(4):
        z0 = 0.036 + k * 0.0058
        pts = []
        for i in range(21):
            x = -0.036 + i * 0.0036
            z = z0 + math.sin(i * 0.85 + k * 1.2) * 0.0009
            pts.append((x, Y - 0.00015 * (k % 2), z))
        parts.append(tube(f"Water_{k}", pts, 0.00028, M_BRONZE_RECESS, bevel_res=2, res=4))
    for s in (-1, 1):
        base_pts = [
            (s * 0.0180, Y, 0.0745), (s * 0.0212, Y, 0.0715), (s * 0.0238, Y, 0.0660),
            (s * 0.0250, Y, 0.0595), (s * 0.0244, Y, 0.0535), (s * 0.0216, Y, 0.0500),
            (s * 0.0195, Y, 0.0525), (s * 0.0204, Y, 0.0560), (s * 0.0227, Y, 0.0550),
        ]
        parts.append(tube(f"DragonBody_{s}", base_pts, 0.00070, M_BRONZE_MOTIF,
                          radii=[1.0, 1.05, 0.98, 0.88, 0.78, 0.66, 0.55, 0.45, 0.30]))
        for i in range(1, len(base_pts) - 1):
            p = base_pts[i]
            parts.append(ellipsoid(f"Scale_{s}_{i}", (p[0], Y - 0.00015, p[2]),
                                   (0.00082, 0.00026, 0.00068), M_BRONZE_MOTIF, segs=10, rings=5))
        hx, hz = s * 0.0168, 0.0775
        parts.append(ellipsoid(f"DragonHead_{s}", (hx, Y, hz), (0.0025, 0.00075, 0.0019), M_BRONZE_MOTIF, segs=16, rings=8))
        parts.append(ellipsoid(f"DragonSnout_{s}", (hx - s * 0.0018, Y, hz - 0.0004),
                               (0.00125, 0.00066, 0.0009), M_BRONZE_MOTIF, segs=14, rings=7))
        parts.append(tube(f"DragonHorn_{s}", [(hx, Y, hz + 0.0012), (hx + s * 0.0012, Y, hz + 0.0031),
                                              (hx + s * 0.0034, Y, hz + 0.0039)], 0.00030, M_BRONZE_MOTIF,
                          radii=[1.0, 0.65, 0.22]))
        parts.append(tube(f"DragonWhisker_{s}", [(hx - s * 0.0016, Y, hz - 0.0005),
                                                 (hx - s * 0.0035, Y, hz - 0.0018),
                                                 (hx - s * 0.0055, Y, hz - 0.0012)], 0.00017, M_BRONZE_MOTIF))
        parts.append(ellipsoid(f"DragonEye_{s}", (hx + s * 0.0007, Y - 0.0006, hz + 0.0004),
                               (0.00038, 0.00024, 0.00026), M_BRONZE_RECESS, segs=10, rings=5))
    for s in (-1, 1):
        parts.append(tube(f"CloudSpiral_{s}", [(s * 0.0110, Y, 0.0605), (s * 0.0165, Y, 0.0635),
                                              (s * 0.0202, Y, 0.0605), (s * 0.0174, Y, 0.0578),
                                              (s * 0.0138, Y, 0.0598)], 0.00052, M_BRONZE_MOTIF))
    boat_pts = [(-0.029, Y, 0.0138), (-0.021, Y, 0.0110), (-0.010, Y, 0.0092),
                (0.0, Y, 0.0088), (0.010, Y, 0.0092), (0.021, Y, 0.0110), (0.029, Y, 0.0138)]
    parts.append(tube("DugoutBoat", boat_pts, 0.00105, M_BRONZE_MOTIF,
                      radii=[0.35, 0.72, 0.92, 1.0, 0.92, 0.72, 0.35]))
    xs = [-0.021, -0.0075, 0.0075, 0.021]
    for i, x in enumerate(xs):
        parts.append(ellipsoid(f"RowerTorso_{i}", (x, Y, 0.0205), (0.00165, 0.0008, 0.0037), M_BRONZE_MOTIF, segs=14, rings=7))
        parts.append(ellipsoid(f"RowerHead_{i}", (x, Y, 0.0260), (0.00155, 0.00072, 0.00155), M_BRONZE_MOTIF, segs=14, rings=7))
        for k in (-1, 0, 1):
            parts.append(tube(f"RowerCrest_{i}_{k}", [(x + k * 0.00045, Y, 0.0272),
                                                      (x + k * 0.00125, Y, 0.0302)], 0.00028, M_BRONZE_MOTIF, poly=True))
        parts.append(tube(f"RowerArm_{i}", [(x - 0.001, Y, 0.0225), (x - 0.0028, Y, 0.0190),
                                            (x - 0.0055, Y, 0.0180)], 0.00048, M_BRONZE_MOTIF))
        parts.append(tube(f"RowerOar_{i}", [(x - 0.0055, Y, 0.0180), (x - 0.0078, Y, 0.0145),
                                            (x - 0.0088, Y, 0.0120)], 0.00048, M_BRONZE_MOTIF,
                          radii=[1.0, 0.78, 1.2]))
    # 边缘一圈凸起金铜线，增强器形轮廓
    parts.append(tube("EdgeLower", [(-0.046, Y, 0.030), (-0.031, Y, 0.021), (0.0, Y, 0.015),
                                    (0.031, Y, 0.021), (0.046, Y, 0.030)], 0.00075, M_BRONZE_MOTIF, bevel_res=2))
    final = join_objects(parts + [o for o in bpy.data.objects if o.type == "MESH" and o not in parts and o != bpy.data.objects.get("Studio_Ground")],
                        "BronzeYueOptimizedV2")
    add_bevel(final, 0.00040, 2, 35)
    return final, "bronze", dict(cam=(-0.38, -1.85, 0.70))


def build_celadon_pillow():
    delete_objects(names=("Beast_Base",))
    board = bpy.data.objects.get("Foot_Board")
    top = bpy.data.objects.get("Pillow_Top")
    inlay = bpy.data.objects.get("Marbled_Inlay")
    for o in (board, top):
        assign_mat(o, M_CELADON)
    if inlay:
        assign_mat(inlay, M_CELADON)
    parts = [board, top]
    cel = M_CELADON
    # 伏兽：压低身体、拉长头颈，避免圆熊感
    parts.append(ellipsoid("BeastBody", (0.002, 0.0, 0.036), (0.056, 0.024, 0.0195), cel))
    parts.append(ellipsoid("BeastChest", (0.038, 0.0, 0.040), (0.024, 0.021, 0.0185), cel))
    parts.append(ellipsoid("BeastNeck", (0.056, 0.0, 0.0445), (0.016, 0.0155, 0.0155), cel))
    parts.append(ellipsoid("BeastHead", (0.069, 0.0, 0.0490), (0.0170, 0.0145, 0.0128), cel, rot=(0, 0.10, 0)))
    parts.append(ellipsoid("BeastSnout", (0.083, 0.0, 0.0418), (0.0140, 0.0092, 0.0072), cel, rot=(0, 0.12, 0)))
    parts.append(ellipsoid("BeastJaw", (0.079, 0.0, 0.0365), (0.0105, 0.0080, 0.0048), cel))
    for s in (-1, 1):
        # 眉脊、细长闭眼线、耳与鼻孔
        parts.append(ellipsoid(f"BeastBrow_{s}", (0.074, s * 0.0092, 0.0560), (0.0075, 0.0078, 0.0030), cel, rot=(0, -0.18, s * 0.12)))
        parts.append(tube(f"BeastEyeLine_{s}", [(0.0790, s * 0.0112, 0.0515), (0.0812, s * 0.0122, 0.0504),
                                                (0.0838, s * 0.0106, 0.0504)], 0.00045, M_BRONZE_RECESS))
        parts.append(ellipsoid(f"BeastEar_{s}", (0.0575, s * 0.0148, 0.0600), (0.0062, 0.0032, 0.0092), cel,
                               rot=(s * 0.35, 0.10, s * -0.30)))
        parts.append(ellipsoid(f"BeastNostril_{s}", (0.0958, s * 0.0024, 0.0428), (0.0010, 0.0010, 0.0008), M_BRONZE_RECESS, segs=10, rings=5))
        # 卷鬃沿颈侧向后
        for k, (x, y, z) in enumerate([(0.056, s * 0.0160, 0.0580), (0.049, s * 0.0185, 0.0520),
                                       (0.041, s * 0.0205, 0.0470), (0.033, s * 0.0215, 0.0435)]):
            parts.append(ellipsoid(f"BeastMane_{s}_{k}", (x, y, z), (0.0062, 0.0042, 0.0060), cel))
        # 前爪收拢
        parts.append(ellipsoid(f"BeastFrontLeg_{s}", (0.043, s * 0.0185, 0.0132), (0.019, 0.0072, 0.0064), cel))
        parts.append(ellipsoid(f"BeastFrontPaw_{s}", (0.060, s * 0.0185, 0.0125), (0.0082, 0.0068, 0.0052), cel))
        for k in (-1, 1):
            parts.append(tube(f"BeastPawLine_{s}_{k}", [(0.063, s * 0.0185 + k * 0.0026, 0.0162),
                                                         (0.066, s * 0.0185 + k * 0.0026, 0.0125)], 0.00040, M_BRONZE_RECESS, poly=True))
        parts.append(ellipsoid(f"BeastHaunch_{s}", (-0.032, s * 0.0195, 0.0225), (0.0195, 0.0115, 0.0135), cel))
        parts.append(ellipsoid(f"BeastHindPaw_{s}", (-0.047, s * 0.0195, 0.0090), (0.0125, 0.0072, 0.0052), cel))
    # 背脊起线
    parts.append(tube("BeastSpine", [(-0.044, 0.0, 0.049), (-0.020, 0.0, 0.0535), (0.004, 0.0, 0.0545),
                                     (0.028, 0.0, 0.0535)], 0.0010, cel, radii=[0.5, 0.9, 1.0, 0.8]))
    parts.append(tube("BeastTail", [(-0.049, 0.012, 0.028), (-0.060, 0.008, 0.041),
                                    (-0.058, 0.0, 0.052), (-0.049, -0.005, 0.050),
                                    (-0.045, -0.003, 0.043)], 0.0030, cel,
                      radii=[1.05, 1.0, 0.78, 0.52, 0.22]))
    rim_pts = []
    for j in range(32):
        a = 2 * math.pi * j / 32
        rim_pts.append((math.cos(a) * 0.0765, math.sin(a) * 0.0465, 0.0845))
    parts.append(tube("PillowRolledRim", rim_pts, 0.0020, cel, cyclic=True))
    final = join_objects(parts, "CeladonPillowOptimizedV2")
    return final, "celadon", dict(cam=(1.10, -1.55, 0.78))


def build_pottery_eagle_dou():
    delete_objects(names=("G_Eagle_Head", "G_Eagle_Tail", "G_Wing_L", "G_Wing_R"))
    bowl = bpy.data.objects.get("G_Bowl")
    stem = bpy.data.objects.get("G_Stem")
    foot = bpy.data.objects.get("G_Foot")
    for o in (bowl, stem, foot):
        assign_mat(o, M_POTTERY)
    parts = [bowl, stem, foot]
    pot = M_POTTERY
    dark = M_BRONZE_RECESS
    # 鹰首（盘前侧 +Y），略放大更醒目
    parts.append(ellipsoid("EagleNeckBase", (0.0, 0.104, 0.158), (0.032, 0.028, 0.021), pot))
    parts.append(ellipsoid("EagleSkull", (0.0, 0.130, 0.179), (0.025, 0.033, 0.023), pot))
    for s in (-1, 1):
        parts.append(ellipsoid(f"EagleCheek_{s}", (s * 0.014, 0.133, 0.172), (0.016, 0.026, 0.017), pot))
        parts.append(ellipsoid(f"EagleBrow_{s}", (s * 0.0135, 0.143, 0.190), (0.0125, 0.020, 0.0050), pot, rot=(0.15, 0, s * -0.28)))
        parts.append(ellipsoid(f"EagleEye_{s}", (s * 0.0178, 0.153, 0.181), (0.0040, 0.0040, 0.0040), M_DARK, segs=16, rings=8))
        parts.append(torus(f"EagleEyeRim_{s}", (s * 0.0178, 0.1525, 0.181), 0.0052, 0.0014, pot,
                           rot=(math.radians(90), 0, 0), major_seg=20, minor_seg=6))
        parts.append(ellipsoid(f"EagleEarTuft_{s}", (s * 0.017, 0.117, 0.199), (0.0055, 0.0075, 0.0115), pot,
                               rot=(0.1, 0, s * 0.35)))
    beak_pts = [(0.0, 0.153, 0.184), (0.0, 0.171, 0.188), (0.0, 0.188, 0.181),
                (0.0, 0.197, 0.169), (0.0, 0.194, 0.156), (0.0, 0.185, 0.150)]
    parts.append(tube("EagleBeakUpper", beak_pts, 0.0112, pot, radii=[1.15, 1.0, 0.80, 0.58, 0.34, 0.10]))
    parts.append(tube("EagleBeakLower", [(0.0, 0.152, 0.170), (0.0, 0.169, 0.167),
                                         (0.0, 0.181, 0.160), (0.0, 0.185, 0.154)], 0.0066, pot,
                      radii=[0.9, 0.72, 0.48, 0.15]))
    parts.append(ellipsoid("EagleCere", (0.0, 0.157, 0.181), (0.012, 0.011, 0.0085), pot))
    for s in (-1, 1):
        for k in range(2):
            parts.append(tube(f"EagleNeckLine_{s}_{k}", [(s * (0.006 + k * 0.009), 0.108 + k * 0.006, 0.164),
                                                          (s * (0.008 + k * 0.011), 0.116 + k * 0.008, 0.152)],
                              0.00055, dark))
    # 双翼：贴盘沿向后上方张开，羽片叠层
    for s in (-1, 1):
        parts.append(ellipsoid(f"WingShoulder_{s}", (s * 0.070, 0.002, 0.150), (0.027, 0.030, 0.0135), pot,
                               rot=(0.20, s * 0.55, s * -0.12)))
        for i in range(4):
            y = 0.030 - i * 0.019
            x = s * (0.080 + i * 0.0025)
            z = 0.156 + 0.0015 * i
            parts.append(ellipsoid(f"WingCovert_{s}_{i}", (x, y, z), (0.0065, 0.0215, 0.0044), pot,
                                   rot=(0.38, s * 0.42, s * -0.28)))
        for i in range(5):
            y = 0.012 - i * 0.017
            x = s * (0.088 + i * 0.0020)
            z = 0.146 - i * 0.0042
            parts.append(ellipsoid(f"WingFeather_{s}_{i}", (x, y, z), (0.0058, 0.030 - i * 0.0018, 0.0032), pot,
                                   rot=(0.52, s * 0.50, s * -0.35)))
    # 鹰尾：五片扇羽收低贴后
    parts.append(ellipsoid("TailBase", (0.0, -0.097, 0.150), (0.028, 0.020, 0.012), pot))
    for i, spread in enumerate((-36, -18, 0, 18, 36)):
        a = math.radians(spread)
        dx, dy = math.sin(a), -math.cos(a)
        cx = dx * 0.034
        cy = -0.104 + dy * 0.034
        parts.append(ellipsoid(f"TailFeather_{i}", (cx, cy, 0.149 + 0.0025 * (2 - abs(i - 2))),
                               (0.0065, 0.028, 0.0028), pot, rot=(0, 0, a)))
    final = join_objects(parts, "PotteryEagleDouOptimizedV2")
    add_bevel(final, 0.00040, 2, 32)
    return final, "pottery", dict(cam=(-0.78, -1.70, 0.82))


def make_child(parts, prefix, head_pos, body_scale=(0.0065, 0.0055, 0.0095), facing=-1.0,
               arms_to=None, legs_to=None, hair=True):
    hx, hy, hz = head_pos
    pot = M_BAMBOO
    k = 0.82
    hs = (0.0073 * k, 0.0068 * k, 0.0072 * k)
    parts.append(ellipsoid(f"{prefix}_Head", (hx, hy, hz), hs, pot, segs=24, rings=12))
    by = hy + facing * 0.0013
    bz = hz - 0.0102
    parts.append(ellipsoid(f"{prefix}_Body", (hx, by, bz), (body_scale[0] * k, body_scale[1] * k, body_scale[2] * k), pot))
    ey = hy + facing * hs[1] * 0.92
    for s in (-1, 1):
        parts.append(tube(f"{prefix}_Eye_{s}", [(hx + s * 0.0010, ey, hz + 0.0006),
                                                (hx + s * 0.0021, ey + facing * 0.00025, hz - 0.0001),
                                                (hx + s * 0.0033, ey, hz + 0.0006)], 0.00032, M_BAMBOO_DARK))
    parts.append(ellipsoid(f"{prefix}_Nose", (hx, ey + facing * 0.00018, hz - 0.0014), (0.00075, 0.00065, 0.00065), pot, segs=10, rings=5))
    parts.append(tube(f"{prefix}_Mouth", [(hx - 0.0015, ey, hz - 0.0027), (hx, ey + facing * 0.00018, hz - 0.0032),
                                          (hx + 0.0015, ey, hz - 0.0027)], 0.00030, M_BAMBOO_DARK))
    if hair:
        parts.append(ellipsoid(f"{prefix}_HairTuft", (hx, hy + 0.00015, hz + hs[2] * 0.92), (0.0026, 0.0025, 0.0023), pot, segs=14, rings=7))
        for s in (-1, 1):
            parts.append(ellipsoid(f"{prefix}_HairBun_{s}", (hx + s * 0.0026, hy, hz + hs[2] * 0.86), (0.0019, 0.0019, 0.0018), pot, segs=12, rings=6))
    sh_z = bz + 0.0035
    if arms_to:
        for i, (tx, ty, tz) in enumerate(arms_to):
            sx = hx + (0.0032 if i == 0 else -0.0032)
            mx, my, mz = (sx + tx) * 0.5, (by + ty) * 0.5, (sh_z + tz) * 0.5 + 0.0015
            parts.append(tube(f"{prefix}_Arm_{i}", [(sx, by, sh_z), (mx, my, mz), (tx, ty, tz)],
                              0.00165, pot, radii=[1.0, 0.88, 0.76]))
            parts.append(ellipsoid(f"{prefix}_Hand_{i}", (tx, ty, tz), (0.0018, 0.0017, 0.0017), pot, segs=12, rings=6))
    if legs_to:
        for i, (tx, ty, tz) in enumerate(legs_to):
            sx = hx + (0.0026 if i == 0 else -0.0026)
            parts.append(tube(f"{prefix}_Leg_{i}", [(sx, by, bz - 0.0055),
                                                    ((sx + tx) * 0.5, (by + ty) * 0.5, (bz + tz) * 0.5),
                                                    (tx, ty, tz)], 0.00175, pot, radii=[1.0, 0.84, 0.72]))
            parts.append(ellipsoid(f"{prefix}_Foot_{i}", (tx, ty, tz), (0.0021, 0.0024, 0.0016), pot, segs=12, rings=6))


def build_bamboo_deer_cup():
    # 从零重建整只伏卧衔芝鹿杯，避免原鹿身土豆状块面
    delete_objects(pred=lambda o: o.type == "MESH" and o.name != "Studio_Ground")
    parts = []
    pot = M_BAMBOO
    dark = M_BAMBOO_DARK
    # 鹿身伏卧
    parts.append(ellipsoid("DeerTorso", (-0.008, 0.0, 0.0305), (0.050, 0.0200, 0.0185), pot))
    parts.append(ellipsoid("DeerChest", (0.026, 0.0, 0.0355), (0.025, 0.0180, 0.0180), pot))
    parts.append(ellipsoid("DeerRump", (-0.039, 0.0, 0.0315), (0.0215, 0.0195, 0.0175), pot))
    # 抬颈与头
    parts.append(tube("DeerNeck", [(0.033, 0.0, 0.040), (0.045, 0.0, 0.050), (0.053, 0.0, 0.060)],
                      0.0125, pot, radii=[1.25, 1.05, 0.88]))
    parts.append(ellipsoid("DeerHead", (0.060, 0.0, 0.0635), (0.0180, 0.0105, 0.0105), pot, rot=(0, 0.12, 0)))
    parts.append(ellipsoid("DeerMuzzle", (0.0755, 0.0, 0.0568), (0.0105, 0.0066, 0.0055), pot, rot=(0, 0.10, 0)))
    parts.append(ellipsoid("DeerNose", (0.0840, 0.0, 0.0560), (0.0028, 0.0038, 0.0025), M_DARK, segs=16, rings=8))
    parts.append(tube("DeerMouth", [(0.083, 0.0, 0.0535), (0.074, 0.0, 0.0528), (0.066, 0.0, 0.0540)], 0.00042, dark))
    for s in (-1, 1):
        parts.append(ellipsoid(f"DeerEye_{s}", (0.0665, s * 0.0088, 0.0658), (0.0020, 0.0020, 0.0020), M_DARK, segs=16, rings=8))
        parts.append(ellipsoid(f"DeerBrow_{s}", (0.0645, s * 0.0086, 0.0682), (0.0048, 0.0036, 0.0016), pot))
        parts.append(ellipsoid(f"DeerEar_{s}", (0.0505, s * 0.0120, 0.0705), (0.0030, 0.0066, 0.0024), pot,
                               rot=(s * 0.45, 0.15, s * 0.35)))
        # 分叉鹿角
        base = (0.0555, s * 0.0055, 0.0690)
        main = [base, (0.0580, s * 0.0085, 0.0750), (0.0605, s * 0.0110, 0.0805),
                (0.0640, s * 0.0120, 0.0850), (0.0685, s * 0.0128, 0.0865)]
        parts.append(tube(f"AntlerMain_{s}", main, 0.00165, pot, radii=[1.15, 1.05, 0.90, 0.66, 0.24]))
        parts.append(tube(f"AntlerTineA_{s}", [(0.0592, s * 0.0092, 0.0768), (0.0615, s * 0.0105, 0.0825),
                                               (0.0638, s * 0.0112, 0.0880)], 0.00115, pot, radii=[0.9, 0.62, 0.22]))
        parts.append(tube(f"AntlerTineB_{s}", [(0.0630, s * 0.0115, 0.0830), (0.0660, s * 0.0130, 0.0870),
                                               (0.0698, s * 0.0142, 0.0890)], 0.00105, pot, radii=[0.85, 0.55, 0.20]))
        parts.append(tube(f"AntlerTineC_{s}", [(0.0572, s * 0.0080, 0.0740), (0.0560, s * 0.0092, 0.0800),
                                               (0.0574, s * 0.0100, 0.0848)], 0.00095, pot, radii=[0.8, 0.55, 0.2]))
        # 收拢的前后腿
        parts.append(ellipsoid(f"DeerFrontLeg_{s}", (0.033, s * 0.0140, 0.0135), (0.020, 0.0058, 0.0058), pot, rot=(0, 0.10, 0)))
        parts.append(ellipsoid(f"DeerFrontHoof_{s}", (0.052, s * 0.0136, 0.0130), (0.0075, 0.0054, 0.0052), pot))
        parts.append(ellipsoid(f"DeerHindLeg_{s}", (-0.031, s * 0.0150, 0.0135), (0.022, 0.0064, 0.0064), pot))
        parts.append(ellipsoid(f"DeerHindHoof_{s}", (-0.051, s * 0.0146, 0.0130), (0.0072, 0.0056, 0.0052), pot))
        parts.append(tube(f"DeerHoofLine_{s}", [(0.0535, s * 0.0134, 0.0160), (0.0535, s * 0.0134, 0.0115)], 0.00035, dark, poly=True))
    parts.append(ellipsoid("DeerTail", (-0.057, 0.0, 0.0365), (0.0060, 0.0050, 0.0040), pot, rot=(0, -0.5, 0)))
    # 背部杯口（内壁深釉 + 银箔口沿）
    cup_c = (-0.006, 0.0, 0.0505)
    parts.append(ellipsoid("CupInterior", (cup_c[0], 0.0, cup_c[2] + 0.0005), (0.032, 0.0130, 0.0052), M_DARK))
    rim_pts = []
    for j in range(40):
        a = 2 * math.pi * j / 40
        rim_pts.append((cup_c[0] + math.cos(a) * 0.0345, math.sin(a) * 0.0145, 0.0522))
    parts.append(tube("SilverCupRim", rim_pts, 0.00135, M_SILVER, cyclic=True))
    rim2 = []
    for j in range(40):
        a = 2 * math.pi * j / 40
        rim2.append((cup_c[0] + math.cos(a) * 0.0370, math.sin(a) * 0.0165, 0.0512))
    parts.append(tube("CupOuterLip", rim2, 0.0011, pot, cyclic=True))
    # 灵芝（杯旁小枝）与印章
    parts.append(tube("LingzhiStem", [(-0.036, 0.006, 0.0475), (-0.038, 0.010, 0.0550),
                                      (-0.037, 0.012, 0.0610)], 0.00145, M_LINGZHI, radii=[1.0, 0.85, 0.65]))
    parts.append(ellipsoid("LingzhiCap", (-0.037, 0.012, 0.0630), (0.0088, 0.0078, 0.0034), M_LINGZHI, rot=(0.2, 0.0, 0.15)))
    parts.append(ellipsoid("LingzhiCap2", (-0.045, 0.009, 0.0575), (0.0058, 0.0048, 0.0024), M_LINGZHI, rot=(0.1, 0.2, -0.4)))
    parts.append(tube("LingzhiBranch", [(-0.038, 0.010, 0.0550), (-0.043, 0.009, 0.0568)], 0.0010, M_LINGZHI))
    # 小印章（侧面浅浮雕方印）
    parts.append(ellipsoid("Seal", (-0.020, -0.0200, 0.0300), (0.0060, 0.0018, 0.0075), pot))
    final = join_objects(parts, "BambooDeerCupOptimizedV2")
    return final, "bamboo", dict(cam=(-0.95, -1.55, 0.78))


def build_bamboo_brushpot():
    global TUBE_SCALE
    TUBE_SCALE = 0.52
    delete_objects(pred=lambda o: o.type == "MESH" and o.name != "Studio_Ground")
    parts = []
    pot = M_BAMBOO
    dark = M_BAMBOO_DARK
    profile = [(0.0, 0.0), (0.0445, 0.0), (0.0460, 0.0035), (0.0460, 0.1390),
               (0.0448, 0.1430), (0.0420, 0.1430), (0.0408, 0.1398), (0.0408, 0.0125),
               (0.0380, 0.0105), (0.0, 0.0105)]
    parts.append(revolve_profile("BrushpotBody", profile, pot, segs=96))
    # 口沿和底足浅刻弦纹（竹节感）
    for z, r in ((0.1395, 0.0458), (0.0160, 0.0452), (0.0060, 0.0445)):
        pts = []
        for j in range(72):
            a = 2 * math.pi * j / 72
            pts.append((r * math.cos(a), r * math.sin(a), z))
        parts.append(tube(f"Band_{z:.3f}", pts, 0.00055, dark, cyclic=True, bevel_res=2))
    R = 0.0462
    def cp(theta_deg, z, off=0.0):
        a = math.radians(theta_deg)
        r = R + off
        return (r * math.sin(a), -r * math.cos(a), z)
    def line(name, pts, rad=0.00062, mat=dark):
        parts.append(tube(name, pts, rad, mat, bevel_res=2, res=5))
    # 坡岸
    line("LandGround", [cp(-72 + i * 4.5, 0.026 + 0.003 * math.sin(i * 0.55) + 0.0015 * math.cos(i * 1.7)) for i in range(33)])
    # 左侧山石
    line("Rockery", [cp(-68, 0.029), cp(-66, 0.047), cp(-63, 0.040), cp(-60, 0.056), cp(-57, 0.044), cp(-54, 0.052), cp(-51, 0.035), cp(-47, 0.028)], 0.00075)
    line("RockeryInner", [cp(-63, 0.040), cp(-60, 0.036), cp(-56, 0.038)], 0.00050)
    # 老媪持扇
    line("LadyRobe", [cp(-38, 0.070), cp(-40, 0.060), cp(-43, 0.046), cp(-45, 0.033), cp(-34, 0.033), cp(-36, 0.046), cp(-38, 0.060), cp(-38, 0.070)], 0.00065)
    line("LadyHead", [cp(-38, 0.075), cp(-36.6, 0.080), cp(-37, 0.086), cp(-39.3, 0.087), cp(-40.7, 0.081), cp(-39.8, 0.075), cp(-38, 0.075)], 0.00065)
    line("LadyBun", [cp(-39, 0.087), cp(-38, 0.0905), cp(-37, 0.088)], 0.00062)
    line("LadyArm", [cp(-37, 0.068), cp(-33, 0.074), cp(-28, 0.081)], 0.00062)
    fan_pts = []
    for j in range(20):
        a = 2 * math.pi * j / 20
        dtheta = math.degrees(math.cos(a) * 0.013 / R)
        fan_pts.append(cp(-24 + dtheta, 0.086 + math.sin(a) * 0.013, 0.0002))
    parts.append(tube("LadyFan", fan_pts, 0.00072, dark, cyclic=True, bevel_res=2))
    for k in (-1, 1):
        line(f"LadyFanRib_{k}", [cp(-28, 0.081), cp(-24 + k * 0.011 / R * 57.3, 0.086 + k * 0.002)], 0.00038)
    line("LadyFanRibMid", [cp(-28, 0.081), cp(-24, 0.099)], 0.00038)
    # 王羲之伏案
    line("WangRobe", [cp(18, 0.070), cp(16, 0.058), cp(14, 0.045), cp(20, 0.036), cp(26, 0.037), cp(25, 0.050), cp(22, 0.062), cp(18, 0.070)], 0.00065)
    line("WangHead", [cp(22, 0.0725), cp(24, 0.077), cp(23.5, 0.084), cp(21, 0.086), cp(19, 0.080), cp(19.5, 0.074), cp(22, 0.0725)], 0.00065)
    line("WangTopknot", [cp(22.5, 0.085), cp(22.5, 0.090), cp(21.5, 0.087)], 0.00062)
    line("WangArm", [cp(21, 0.065), cp(16, 0.060), cp(11, 0.053)], 0.00062)
    line("Brush", [cp(11, 0.053), cp(8, 0.050), cp(5.5, 0.049)], 0.00046)
    for nm, pts in [("DeskTop", [cp(2, 0.049), cp(14, 0.049)]), ("DeskLegL", [cp(3, 0.049), cp(3, 0.032)]),
                    ("DeskLegR", [cp(13, 0.049), cp(13, 0.032)]), ("PaperLine1", [cp(5, 0.051), cp(11, 0.051)]),
                    ("PaperLine2", [cp(4.5, 0.053), cp(10.5, 0.053)])]:
        line(nm, pts, 0.00055)
    # 桥栏
    for z in (0.035, 0.042):
        line(f"BridgeRail_{z}", [cp(44, z), cp(56, z), cp(68, z)], 0.00058)
    for th in (44, 50, 56, 62, 68):
        line(f"BridgePost_{th}", [cp(th, 0.027), cp(th, 0.046)], 0.00055)
    line("BridgeArch", [cp(42, 0.027), cp(55, 0.030), cp(70, 0.027)], 0.00060)
    # 竹丛
    def bamboo(th, base_z, top_z, lean=0.0, leaves=4):
        pts = []
        for i in range(6):
            t = i / 5
            pts.append(cp(th + lean * t, base_z + (top_z - base_z) * t))
        parts.append(tube(f"BambooStalk_{th}_{top_z:.2f}", pts, 0.00068, dark, bevel_res=2, poly=True))
        for i in range(1, 6):
            z = base_z + (top_z - base_z) * i / 5
            line(f"BambooNode_{th}_{i}", [cp(th + lean * i / 5 - 1.8, z), cp(th + lean * i / 5 + 1.8, z)], 0.00048)
        for k in range(leaves):
            z = base_z + (top_z - base_z) * (0.55 + 0.1 * k)
            side = -1 if k % 2 == 0 else 1
            parts.append(tube(f"BambooLeaf_{th}_{k}", [cp(th + lean * 0.7, z),
                                                       cp(th + side * 6, z + 0.006),
                                                       cp(th + side * 11, z + 0.009)], 0.00055, dark,
                              radii=[0.65, 1.0, 0.18], bevel_res=2))
    bamboo(-55, 0.029, 0.084, -2.0, 3)
    bamboo(35, 0.029, 0.072, 1.5, 3)
    bamboo(58, 0.029, 0.058, 2.0, 2)
    bamboo(130, 0.029, 0.096, 3.0, 4)
    bamboo(180, 0.029, 0.108, -2.0, 5)
    bamboo(230, 0.029, 0.092, 2.0, 4)
    # 远山线
    line("FarHillsFront", [cp(-58 + i * 11.6, 0.070 + 0.007 * math.sin(i * 0.8)) for i in range(11)], 0.00062)
    line("FarHillsBack", [cp(105 + i * 12.5, 0.084 + 0.008 * math.sin(i * 0.9)) for i in range(11)], 0.00062)
    final = join_objects(parts, "BambooBrushpotOptimizedV2")
    TUBE_SCALE = 1.0
    return final, "bamboo", dict(cam=(-0.85, -1.75, 0.75))


BUILDERS = {
    "bronze_yue_rowing": build_bronze_yue,
    "celadon_chicken_ewer": build_celadon_chicken_ewer,
    "celadon_pillow": build_celadon_pillow,
    "pottery_eagle_dou": build_pottery_eagle_dou,
    "bamboo_maitreya": build_bamboo_maitreya,
    "bamboo_deer_cup": build_bamboo_deer_cup,
    "bamboo_brushpot": build_bamboo_brushpot,
}


# ------------------------------------------------------------------ 渲染与导出

def setup_render_and_capture(obj, mat_prefix, out_path, cam_vec):
    scene = bpy.context.scene
    # delete all other objects except obj
    for o in list(bpy.data.objects):
        if o != obj:
            bpy.data.objects.remove(o, do_unlink=True)
    # bounds
    verts = [obj.matrix_world @ v.co for v in obj.data.vertices]
    mn = Vector((min(v.x for v in verts), min(v.y for v in verts), min(v.z for v in verts)))
    mx = Vector((max(v.x for v in verts), max(v.y for v in verts), max(v.z for v in verts)))
    center = (mn + mx) * 0.5
    size = max((mx - mn).x, (mx - mn).y, (mx - mn).z)
    # ground
    bpy.ops.mesh.primitive_plane_add(size=size * 8.0, location=(center.x, center.y, mn.z - size * 0.02))
    ground = bpy.context.active_object
    ground.name = "PreviewGround"
    assign_mat(ground, M_STUDIO)
    # camera
    bpy.ops.object.camera_add()
    cam = bpy.context.active_object
    cam.name = "PreviewCamera"
    d = Vector(cam_vec).normalized()
    cam.location = center + d * size * 2.55
    cam.rotation_euler = (center - cam.location).to_track_quat("-Z", "Y").to_euler()
    cam.data.lens = 58
    cam.data.clip_start = 0.001
    cam.data.clip_end = 50
    scene.camera = cam
    # world
    scene.world = scene.world or bpy.data.worlds.new("PreviewWorld")
    scene.world.use_nodes = True
    bg = scene.world.node_tree.nodes.get("Background")
    if bg:
        bg.inputs[0].default_value = (0.055, 0.062, 0.075, 1.0)
        bg.inputs[1].default_value = 0.55
    # lights
    def area(name, pos, energy, sz, color):
        ld = bpy.data.lights.new(name, "AREA")
        ld.energy = energy
        ld.size = sz
        ld.color = color
        lo = bpy.data.objects.new(name, ld)
        bpy.context.collection.objects.link(lo)
        lo.location = pos
        lo.rotation_euler = (center - Vector(pos)).to_track_quat("-Z", "Y").to_euler()
    area("Key", center + Vector((-0.9, -1.2, 1.4)) * size * 1.9, 7.0 * (size / 0.15) ** 2, size * 1.3, (1.0, 0.91, 0.80))
    area("Fill", center + Vector((1.3, -0.9, 0.7)) * size * 1.9, 3.0 * (size / 0.15) ** 2, size * 1.4, (0.78, 0.86, 1.0))
    area("Rim", center + Vector((0.3, 1.4, 1.0)) * size * 1.9, 5.0 * (size / 0.15) ** 2, size * 1.0, (1.0, 0.86, 0.68))
    # render
    try:
        scene.render.engine = "BLENDER_EEVEE_NEXT"
    except Exception:
        scene.render.engine = "BLENDER_EEVEE"
    try:
        scene.eevee.taa_render_samples = 24
    except Exception:
        pass
    scene.render.resolution_x = 1000
    scene.render.resolution_y = 1000
    scene.render.resolution_percentage = 100
    scene.render.image_settings.file_format = "PNG"
    scene.view_settings.look = "AgX - Medium High Contrast" if "AgX - Medium High Contrast" in [l.name for l in getattr(bpy.types.ColorManagedViewSettings.bl_rna.properties["look"], "enum_items", [])] else scene.view_settings.look
    scene.render.filepath = str(out_path)
    bpy.ops.render.render(write_still=True)


def main():
    src = MODEL_DIR / f"{MODEL_ID}.blend"
    # 在 Blender MCP 实时会话中：先由 MCP 单独打开原始 .blend（只读，不保存），再执行本脚本构建/导出/渲染
    if os.path.abspath(bpy.data.filepath) != os.path.abspath(str(src)):
        raise RuntimeError("请先通过 Blender MCP 打开原始文件（不保存）：" + str(src))
    init_materials()
    # remove studio ground & camera & lights before building
    for o in list(bpy.data.objects):
        if o.type in {"CAMERA", "LIGHT"} or o.name == "Studio_Ground":
            bpy.data.objects.remove(o, do_unlink=True)
    final, mat_prefix, opts = BUILDERS[MODEL_ID]()
    set_active(final)
    # UV check: ensure at least one UV layer on final
    if not final.data.uv_layers:
        final.data.uv_layers.new(name="UVMap")
    # export GLB with only final object selected
    out_glb = MODEL_DIR / f"{MODEL_ID}_optimized_v2.glb"
    deselect_all()
    final.select_set(True)
    bpy.context.view_layer.objects.active = final
    bpy.ops.export_scene.gltf(filepath=str(out_glb), export_format="GLB", use_selection=True,
                              export_apply=True, export_yup=True, export_animations=False)
    print("EXPORTED", out_glb, out_glb.stat().st_size)
    # render 3q
    setup_render_and_capture(final, mat_prefix, OUT_RENDER, opts["cam"])
    print("RENDERED", OUT_RENDER)


if __name__ == "__main__":
    try:
        main()
    except Exception:
        traceback.print_exc()
        sys.exit(1)
