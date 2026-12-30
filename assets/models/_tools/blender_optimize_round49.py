# -*- coding: utf-8 -*-
"""R49 七件主展品 Blender 优化脚本（只读打开原 .blend，导出 *_optimized.glb，不改原文件）。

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
    bpy.ops.wm.open_mainfile(filepath=str(src))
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
    out_glb = MODEL_DIR / f"{MODEL_ID}_optimized.glb"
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
