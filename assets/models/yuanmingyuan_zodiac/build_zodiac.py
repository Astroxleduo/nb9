#!/usr/bin/env python
# -*- coding: utf-8 -*-
"""NB9 · 圆明园十二兽首铜像建模（T23a 试点：马首 + 牛首）

用法（无头 Blender）：
  blender.exe -b --factory-startup --python build_zodiac.py -- --piece all --render
  blender.exe -b --factory-startup --python build_zodiac.py -- --piece horse --render
说明：
  - 程序化 loft（椭圆截面沿脊线放样）生成中空头颈外壳 + 内壁空腔 + 口部喷口 +
    耳 / 角 / 鬃毛 / 眼 / 鼻孔等部件；
  - 不删面不减面；每件独立 .blend/.glb/三视图；脚本可重复运行；
  - 仅生成模型对象；glb 导出只含 ZS_* 对象（不含相机/灯光/背景）。
"""
from __future__ import annotations
import bpy, bmesh, math, os, sys, argparse
from mathutils import Vector, Matrix

HERE = os.path.dirname(os.path.abspath(__file__))
PIECE_DIRS = {"horse": "horse", "ox": "ox", "rat": "rat", "tiger": "tiger", "rabbit": "rabbit", "monkey": "monkey", "pig": "pig", "dragon": "dragon", "snake": "snake", "goat": "goat", "rooster": "rooster", "dog": "dog"}
PREFIX = {"horse": "ZS_Horse", "ox": "ZS_Ox", "rat": "ZS_Rat", "tiger": "ZS_Tiger", "rabbit": "ZS_Rabbit", "monkey": "ZS_Monkey", "pig": "ZS_Pig", "dragon": "ZS_Dragon", "snake": "ZS_Snake", "goat": "ZS_Goat", "rooster": "ZS_Rooster", "dog": "ZS_Dog"}
FILE_STEM = {"horse": "圆明园十二兽首_马首", "ox": "圆明园十二兽首_牛首", "rat": "圆明园十二兽首_鼠首", "tiger": "圆明园十二兽首_虎首", "rabbit": "圆明园十二兽首_兔首", "monkey": "圆明园十二兽首_猴首", "pig": "圆明园十二兽首_猪首", "dragon": "圆明园十二兽首_龙首", "snake": "圆明园十二兽首_蛇首", "goat": "圆明园十二兽首_羊首", "rooster": "圆明园十二兽首_鸡首", "dog": "圆明园十二兽首_狗首"}

# ---------------------------------------------------------------- basic helpers
def srgb(hexstr: str):
    h = hexstr.lstrip('#')
    c = [int(h[i:i+2], 16) / 255.0 for i in (0, 2, 4)]
    return tuple((x / 12.92) if x <= 0.04045 else ((x + 0.055) / 1.055) ** 2.4 for x in c) + (1.0,)


def make_material(name, base_hex, metallic=0.93, rough=0.43, bump=0.22, interior=False):
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    nt = mat.node_tree
    nodes, links = nt.nodes, nt.links
    bsdf = nodes.get("Principled BSDF")
    bsdf.inputs["Base Color"].default_value = srgb(base_hex)
    bsdf.inputs["Metallic"].default_value = metallic
    bsdf.inputs["Roughness"].default_value = rough
    # subtle patina variation via Noise -> ColorRamp -> Base Color
    tex = nodes.new("ShaderNodeTexNoise"); tex.inputs["Scale"].default_value = 24.0
    tex.inputs["Detail"].default_value = 4.0; tex.inputs["Roughness"].default_value = 0.65
    ramp = nodes.new("ShaderNodeValToRGB")
    ramp.color_ramp.elements[0].position = 0.32
    ramp.color_ramp.elements[0].color = srgb(base_hex if not interior else "#1C1511")
    ramp.color_ramp.elements[1].position = 0.72
    ramp.color_ramp.elements[1].color = srgb("#51362A" if not interior else "#241811")
    links.new(tex.outputs["Fac"], ramp.inputs["Fac"])
    links.new(ramp.outputs["Color"], bsdf.inputs["Base Color"])
    # fine casting micro bump
    if bump > 0:
        n2 = nodes.new("ShaderNodeTexNoise"); n2.inputs["Scale"].default_value = 85.0
        n2.inputs["Detail"].default_value = 2.0; n2.inputs["Roughness"].default_value = 0.7
        bmp = nodes.new("ShaderNodeBump"); bmp.inputs["Strength"].default_value = bump
        bmp.inputs["Distance"].default_value = 0.003
        links.new(n2.outputs["Fac"], bmp.inputs["Height"])
        links.new(bmp.outputs["Normal"], bsdf.inputs["Normal"])
    return mat


def make_eye_material():
    mat = bpy.data.materials.new("M_Bronze_Eye")
    mat.use_nodes = True
    b = mat.node_tree.nodes.get("Principled BSDF")
    b.inputs["Base Color"].default_value = srgb("#4A3427")
    b.inputs["Metallic"].default_value = 0.92
    b.inputs["Roughness"].default_value = 0.28
    return mat


def new_mesh_obj(name, verts, faces, mat, collection=None, smooth=True, materials=None, face_mats=None):
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata(verts, [], faces)
    mesh.update()
    obj = bpy.data.objects.new(name, mesh)
    (collection or bpy.context.scene.collection).objects.link(obj)
    if materials:
        for m in materials:
            mesh.materials.append(m)
        if face_mats:
            for p, mi in zip(mesh.polygons, face_mats):
                p.material_index = mi
    elif mat is not None:
        mesh.materials.append(mat)
    if smooth:
        for p in mesh.polygons:
            p.use_smooth = True
    return obj


def catmull(points, samples_per_seg=4):
    """Catmull-Rom through control dicts with field 'c'=Vector and 'rx','ru' floats."""
    out = []
    n = len(points)
    for i in range(n - 1):
        p0 = points[max(i - 1, 0)]; p1 = points[i]; p2 = points[i + 1]; p3 = points[min(i + 2, n - 1)]
        for k in range(samples_per_seg):
            t = k / samples_per_seg
            t2, t3 = t * t, t * t * t
            def cr(a, b, c, d):
                return 0.5 * ((2 * b) + (-a + c) * t + (2 * a - 5 * b + 4 * c - d) * t2 + (-a + 3 * b - 3 * c + d) * t3)
            c = Vector(tuple(cr(p0['c'][j], p1['c'][j], p2['c'][j], p3['c'][j]) for j in range(3)))
            rx = cr(p0['rx'], p1['rx'], p2['rx'], p3['rx'])
            ru = cr(p0['ru'], p1['ru'], p2['ru'], p3['ru'])
            out.append({'c': c, 'rx': max(rx, 0.004), 'ru': max(ru, 0.004)})
    out.append(dict(points[-1]))
    return out


def ring_verts(center, tangent, rx, ru, segments=36, scale=1.0, offset_center=None):
    t = tangent.normalized()
    x = Vector((1, 0, 0))
    u = t.cross(x)
    if u.length < 1e-5:
        u = Vector((0, 1, 0))
    u.normalize()
    c = center if offset_center is None else offset_center
    verts = []
    for j in range(segments):
        a = 2 * math.pi * j / segments
        # rounded superellipse-ish cross-section (nearly ellipse)
        cs, sn = math.cos(a), math.sin(a)
        verts.append(c + x * (rx * scale * cs) + u * (ru * scale * sn))
    return verts


def loft_rings(rings, cap_start=False, cap_end=False, flip=False):
    n = len(rings); m = len(rings[0])
    verts = []
    for r in rings:
        verts.extend(r)
    faces = []
    for i in range(n - 1):
        for j in range(m):
            a = i * m + j; b = i * m + (j + 1) % m
            c = (i + 1) * m + (j + 1) % m; d = (i + 1) * m + j
            faces.append((a, b, c, d) if not flip else (a, d, c, b))
    if cap_start:
        ci = len(verts); verts.append(sum(rings[0], Vector()) / m)
        for j in range(m):
            a = j; b = (j + 1) % m
            faces.append((ci, b, a) if not flip else (ci, a, b))
    if cap_end:
        ci = len(verts); verts.append(sum(rings[-1], Vector()) / m)
        base = (n - 1) * m
        for j in range(m):
            a = base + j; b = base + (j + 1) % m
            faces.append((ci, a, b) if not flip else (ci, b, a))
    return verts, faces


def add_sweep(name, pts, radii_a, radii_b, material, segments=12, up_hint=Vector((0, 0, 1)), cap=True, collection=None):
    """Generic swept tube along a polyline. radii_a/b are lists or functions over normalized t."""
    n = len(pts)
    rings = []
    for i, p in enumerate(pts):
        if i == 0: t = pts[1] - pts[0]
        elif i == n - 1: t = pts[-1] - pts[-2]
        else: t = pts[i + 1] - pts[i - 1]
        t.normalize()
        hint = up_hint if abs(t.dot(up_hint)) < 0.92 else Vector((0, 1, 0))
        a = t.cross(hint)
        if a.length < 1e-5: a = t.cross(Vector((1, 0, 0)))
        a.normalize(); b = t.cross(a).normalized()
        ra = radii_a[i] if isinstance(radii_a, (list, tuple)) else radii_a(i / max(1, n - 1))
        rb = radii_b[i] if isinstance(radii_b, (list, tuple)) else radii_b(i / max(1, n - 1))
        rv = []
        for j in range(segments):
            ang = 2 * math.pi * j / segments
            rv.append(p + a * (ra * math.cos(ang)) + b * (rb * math.sin(ang)))
        rings.append(rv)
    verts, faces = loft_rings(rings, cap_start=cap, cap_end=cap)
    return new_mesh_obj(name, verts, faces, material, collection=collection)


def bezier_points(c1, c2, c3, c4, n=12):
    out = []
    for i in range(n + 1):
        t = i / n; mt = 1 - t
        p = c1 * (mt ** 3) + c2 * (3 * mt * mt * t) + c3 * (3 * mt * t * t) + c4 * (t ** 3)
        out.append(p)
    return out


def ellipse_sphere(name, center, radius, scale=(1, 1, 1), material=None, collection=None, seg=16, rings=8):
    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=seg, v_segments=rings, radius=radius)
    verts = [tuple(v.co) for v in bm.verts]
    faces = [tuple(v.index for v in f.verts) for f in bm.faces]
    bm.free()
    verts = [(x * scale[0] + center[0], y * scale[1] + center[1], z * scale[2] + center[2]) for x, y, z in verts]
    return new_mesh_obj(name, verts, faces, material, collection=collection)


def make_backdrop_and_lights():
    scene = bpy.context.scene
    scene.render.engine = 'CYCLES'
    scene.cycles.samples = 96
    scene.cycles.use_denoising = True
    scene.cycles.device = 'CPU'
    scene.render.resolution_x = 1400
    scene.render.resolution_y = 1000
    scene.render.resolution_percentage = 100
    scene.render.image_settings.file_format = 'PNG'
    scene.render.film_transparent = False
    try:
        scene.view_settings.view_transform = 'AgX'
        scene.view_settings.look = 'AgX - Medium High Contrast'
    except Exception:
        pass
    scene.view_settings.exposure = 0.0
    # world dark blue-grey
    world = bpy.data.worlds.new("ZodiacWorld"); world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    bg.inputs[0].default_value = (0.018, 0.022, 0.030, 1.0)
    bg.inputs[1].default_value = 0.85
    scene.world = world
    # backdrop floor plane (dark matte)
    mesh = bpy.data.meshes.new("Studio_Floor")
    mesh.from_pydata([(-3, -3, -0.002), (3, -3, -0.002), (3, 3, -0.002), (-3, 3, -0.002)], [], [(0, 1, 2, 3)])
    floor = bpy.data.objects.new("Studio_Floor", mesh); scene.collection.objects.link(floor)
    fm = bpy.data.materials.new("M_Studio_Floor"); fm.use_nodes = True
    fb = fm.node_tree.nodes.get("Principled BSDF")
    fb.inputs["Base Color"].default_value = (0.035, 0.040, 0.048, 1.0)
    fb.inputs["Roughness"].default_value = 0.72
    mesh.materials.append(fm)
    # lights
    def area(name, loc, energy, size, color, target):
        ld = bpy.data.lights.new(name, 'AREA'); ld.energy = energy; ld.shape = 'DISK'; ld.size = size; ld.color = color
        ob = bpy.data.objects.new(name, ld); scene.collection.objects.link(ob)
        ob.location = loc
        ob.rotation_euler = (Vector(target) - Vector(loc)).to_track_quat('-Z', 'Y').to_euler()
        return ob
    area("Light_Key", (0.55, 0.65, 0.85), 62.0, 0.60, (1.0, 0.94, 0.86), (0, 0.02, 0.22))
    area("Light_Fill", (-0.65, 0.45, 0.38), 24.0, 0.85, (0.78, 0.86, 1.0), (0, 0.02, 0.2))
    area("Light_Rim", (-0.15, -0.55, 0.70), 42.0, 0.50, (0.9, 0.95, 1.0), (0, 0.02, 0.26))


def make_camera(name="CAM_Zodiac"):
    camd = bpy.data.cameras.new(name); camd.lens = 85.0; camd.sensor_width = 36.0
    cam = bpy.data.objects.new(name, camd); bpy.context.scene.collection.objects.link(cam)
    cam.rotation_mode = 'XYZ'
    bpy.context.scene.camera = cam
    return cam


def aim_cam(cam, loc, target):
    cam.location = Vector(loc)
    cam.rotation_euler = (Vector(target) - Vector(loc)).to_track_quat('-Z', 'Y').to_euler()


def stats_and_bounds(objs):
    tris = 0; verts = 0; mn = Vector((9, 9, 9)); mx = Vector((-9, -9, -9))
    for ob in objs:
        me = ob.data; tris += sum(len(p.vertices) - 2 for p in me.polygons); verts += len(me.vertices)
        for v in me.vertices:
            p = ob.matrix_world @ v.co
            for k in range(3):
                mn[k] = min(mn[k], p[k]); mx[k] = max(mx[k], p[k])
    return tris, verts, tuple(round(x, 4) for x in mx - mn), tuple(round(x, 4) for x in mn), tuple(round(x, 4) for x in mx)


def build_head_and_cavity(prefix, controls, mat_skin, mat_interior, seg=36, samples=3, split_z=0.12, wall=0.006):
    rings_data = catmull(controls, samples_per_seg=samples)
    n = len(rings_data)
    centers = [r['c'] for r in rings_data]
    outer_rings = []
    for i, r in enumerate(rings_data):
        if i == 0: tan = centers[1] - centers[0]
        elif i == n - 1: tan = centers[-1] - centers[-2]
        else: tan = centers[i + 1] - centers[i - 1]
        outer_rings.append(ring_verts(r['c'], tan, r['rx'], r['ru'], seg))
    # split index: first ring at/above split_z minus 1
    split = 0
    for i, r in enumerate(rings_data):
        if r['c'].z >= split_z:
            split = max(0, i - 1); break
    # outer Head (split..end) & Neck (0..split inclusive) with one-ring overlap
    hv, hf = loft_rings(outer_rings[split:], cap_start=False, cap_end=False)
    head = new_mesh_obj(prefix + "_Head", hv, hf, mat_skin)
    nv, nf = loft_rings(outer_rings[:split + 1], cap_start=False, cap_end=False)
    neck = new_mesh_obj(prefix + "_Neck", nv, nf, mat_skin)
    # inner cavity: same centers, radii shrunk by wall, flipped normals, with rim strips bridging both ends
    inner_rings = []
    for i, r in enumerate(rings_data):
        if i == 0: tan = centers[1] - centers[0]
        elif i == n - 1: tan = centers[-1] - centers[-2]
        else: tan = centers[i + 1] - centers[i - 1]
        inner_rings.append(ring_verts(r['c'], tan, max(r['rx'] - wall, 0.006), max(r['ru'] - wall, 0.006), seg))
    iv, ifaces = loft_rings(inner_rings, cap_start=False, cap_end=False, flip=True)
    m = seg
    # rim strips at start and end
    def add_rim(verts, faces, ring_out, ring_in, base_out, base_in, offset):
        # create new verts copies so indexing is clean
        v0 = len(verts)
        verts.extend(ring_out); verts.extend(ring_in)
        n = len(ring_out)
        for j in range(n):
            a = v0 + j; b = v0 + (j + 1) % n
            c = v0 + n + (j + 1) % n; d = v0 + n + j
            faces.append((a, b, c, d))
    # compute rim face count to assign material index (interior faces first, rim faces second)
    inner_faces_count = len(ifaces)
    add_rim(iv, ifaces, outer_rings[0], inner_rings[0], 0, 0, 0)
    add_rim(iv, ifaces, outer_rings[-1], inner_rings[-1], 0, 0, 0)
    fm = [0] * inner_faces_count + [1] * (len(ifaces) - inner_faces_count)
    cavity = new_mesh_obj(prefix + "_Cavity", iv, ifaces, None, materials=[mat_interior, mat_skin], face_mats=fm)
    # spout collar: short flared ring at muzzle end
    last = rings_data[-1]; prev = rings_data[-2]
    t = (last['c'] - prev['c']).normalized()
    r0 = outer_rings[-1]
    c0 = last['c']
    ring_a = r0
    ring_b = [c0 + t * 0.007 + (p - c0) * 1.07 for p in r0]
    ring_c = [c0 + t * 0.012 + (p - c0) * 0.93 for p in r0]
    sv, sf = loft_rings([ring_a, ring_b, ring_c], cap_start=False, cap_end=False)
    spout = new_mesh_obj(prefix + "_Spout", sv, sf, mat_skin)
    # head/muzzle tangent/normal helpers for accessories
    info = {
        "rings": rings_data, "outer_rings": outer_rings, "split": split,
        "muzzle": last, "muzzle_tan": t,
    }
    return [head, neck, cavity, spout], info


def add_eyes_and_nostrils(prefix, mat_eye, mat_interior, eye_positions, eye_scale, nostril_positions, nostril_scale, nostril_rot=None):
    objs = []
    for side, pos in eye_positions.items():
        objs.append(ellipse_sphere(f"{prefix}_Eye_{side}", pos, 1.0, scale=eye_scale, material=mat_eye, seg=16, rings=8))
    for side, pos in nostril_positions.items():
        objs.append(ellipse_sphere(f"{prefix}_Nostril_{side}", pos, 1.0, scale=nostril_scale, material=mat_interior, seg=12, rings=6))
    return objs


def make_ear(prefix, side, base, tip, width, thick, mat, bend=0.02):
    sign = 1 if side == "R" else -1
    base = Vector(base); tip = Vector(tip)
    mid = base.lerp(tip, 0.55) + Vector((sign * bend * 0.4, bend * 0.3, 0))
    pts = bezier_points(base, base.lerp(mid, 0.6), mid, tip, 10)
    n = len(pts)
    widths = [width * (0.40 + 0.60 * math.sin(math.pi * (i / (n - 1)) * 0.88 + 0.06) ** 0.75) for i in range(n)]
    widths[0] = width * 0.35; widths[-1] = width * 0.04
    ths = [thick * (0.55 + 0.45 * math.sin(math.pi * i / (n - 1))) for i in range(n)]
    return add_sweep(f"{prefix}_Ear_{side}", pts, widths, ths, mat, segments=12, up_hint=Vector((0, 1, 0)), cap=True)


def build_horse():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    prefix = "ZS_Horse"
    mat_skin = make_material("M_Bronze_Skin", "#3F2920", 0.94, 0.44, 0.24)
    mat_in = make_material("M_Bronze_Interior", "#1B1410", 0.82, 0.70, 0.15, interior=True)
    mat_eye_obj = make_eye_material()
    # path from neck bottom (origin) up & back then forward/down to muzzle; total ~0.40 m
    controls = [
        {'c': Vector((0, 0.004, 0.000)), 'rx': 0.064, 'ru': 0.056},
        {'c': Vector((0, 0.000, 0.045)), 'rx': 0.056, 'ru': 0.051},
        {'c': Vector((0, -0.008, 0.095)), 'rx': 0.051, 'ru': 0.048},
        {'c': Vector((0, -0.020, 0.155)), 'rx': 0.053, 'ru': 0.050},
        {'c': Vector((0, -0.030, 0.218)), 'rx': 0.057, 'ru': 0.052},
        {'c': Vector((0, -0.014, 0.274)), 'rx': 0.055, 'ru': 0.050},
        {'c': Vector((0, 0.040, 0.313)), 'rx': 0.047, 'ru': 0.045},
        {'c': Vector((0, 0.100, 0.301)), 'rx': 0.040, 'ru': 0.040},
        {'c': Vector((0, 0.160, 0.255)), 'rx': 0.034, 'ru': 0.035},
        {'c': Vector((0, 0.218, 0.204)), 'rx': 0.029, 'ru': 0.030},
        {'c': Vector((0, 0.262, 0.163)), 'rx': 0.027, 'ru': 0.024},
        {'c': Vector((0, 0.290, 0.136)), 'rx': 0.023, 'ru': 0.019},
        {'c': Vector((0, 0.304, 0.123)), 'rx': 0.020, 'ru': 0.016},
    ]
    objs, info = build_head_and_cavity(prefix, controls, mat_skin, mat_in, seg=40, samples=3, split_z=0.12, wall=0.006)
    # ears (upright leaf shaped; right = +X, left = -X; model faces +Y)
    objs += [make_ear(prefix, "R", (0.048, -0.002, 0.310), (0.096, -0.018, 0.366), 0.018, 0.008, mat_skin, bend=0.010)]
    objs += [make_ear(prefix, "L", (-0.048, -0.002, 0.310), (-0.096, -0.018, 0.363), 0.018, 0.008, mat_skin, bend=0.010)]
    # eyes (almond, brown sphere partially embedded) and nostril cavities on muzzle sides
    eye_pos = {"R": (0.048, 0.082, 0.284), "L": (-0.048, 0.082, 0.284)}
    nostril_pos = {"R": (0.016, 0.282, 0.151), "L": (-0.016, 0.282, 0.151)}
    objs += add_eyes_and_nostrils(prefix, mat_eye_obj, mat_in, eye_pos, (0.0115, 0.0125, 0.0085), nostril_pos, (0.0055, 0.004, 0.0075))
    # mane locks: swept flattened strands from poll/forehead down the back of the neck
    mane_parts = []
    # crown locks flowing back from poll to neck
    crown = [
        [(-0.012, 0.075, 0.330), (-0.030, 0.030, 0.342), (-0.044, -0.018, 0.316), (-0.050, -0.068, 0.242)],
        [(0.000, 0.070, 0.338), (0.000, 0.022, 0.352), (0.000, -0.040, 0.326), (0.004, -0.088, 0.248)],
        [(0.012, 0.075, 0.330), (0.030, 0.030, 0.342), (0.044, -0.018, 0.316), (0.050, -0.068, 0.242)],
        [(-0.026, 0.102, 0.306), (-0.045, 0.060, 0.314), (-0.058, 0.010, 0.288), (-0.058, -0.040, 0.216)],
        [(0.026, 0.102, 0.306), (0.045, 0.060, 0.314), (0.058, 0.010, 0.288), (0.058, -0.040, 0.216)],
        [(-0.038, -0.018, 0.306), (-0.050, -0.052, 0.270), (-0.056, -0.084, 0.208), (-0.054, -0.086, 0.148)],
        [(0.038, -0.018, 0.306), (0.050, -0.052, 0.270), (0.056, -0.084, 0.208), (0.054, -0.086, 0.148)],
        [(-0.022, -0.052, 0.332), (-0.032, -0.088, 0.298), (-0.038, -0.100, 0.235), (-0.036, -0.094, 0.172)],
        [(0.022, -0.052, 0.332), (0.032, -0.088, 0.298), (0.038, -0.100, 0.235), (0.036, -0.094, 0.172)],
    ]
    # build each lock and join into one manifold-ish Mane object
    all_v = []; all_f = []
    def append_sweep(ctrl, w, th):
        pts = bezier_points(Vector(ctrl[0]), Vector(ctrl[1]), Vector(ctrl[2]), Vector(ctrl[3]), 12)
        n = len(pts); rings = []
        for i, p in enumerate(pts):
            if i == 0: tan = pts[1] - pts[0]
            elif i == n - 1: tan = pts[-1] - pts[-2]
            else: tan = pts[i + 1] - pts[i - 1]
            tan.normalize(); hint = Vector((1, 0, 0))
            if abs(tan.dot(hint)) > 0.92: hint = Vector((0, 1, 0))
            a = tan.cross(hint).normalized(); b = tan.cross(a).normalized()
            ra = w * (0.5 + 0.5 * math.sin(math.pi * i / (n - 1)) ** 0.65)
            rb = th * (0.5 + 0.5 * math.sin(math.pi * i / (n - 1)) ** 0.65)
            rv = []
            for j in range(8):
                ang = 2 * math.pi * j / 8
                rv.append(p + a * ra * math.cos(ang) + b * rb * math.sin(ang))
            rings.append(rv)
        v, f = loft_rings(rings, cap_start=True, cap_end=True)
        base = len(all_v); all_v.extend(v); all_f.extend([tuple(i + base for i in face) for face in f])
    append_sweep(crown[0], 0.013, 0.007); append_sweep(crown[1], 0.016, 0.008); append_sweep(crown[2], 0.013, 0.007)
    append_sweep(crown[3], 0.012, 0.006); append_sweep(crown[4], 0.012, 0.006)
    append_sweep(crown[5], 0.012, 0.006); append_sweep(crown[6], 0.012, 0.006)
    append_sweep(crown[7], 0.013, 0.006); append_sweep(crown[8], 0.013, 0.006)
    mane = new_mesh_obj(prefix + "_Mane", all_v, all_f, mat_skin)
    objs.append(mane)
    # fix bbox/scale to target measured size 40.7(L,Y) x 27.3(W,X) x 39.3(H,Z) cm approximately
    return finalize_piece("horse", objs, info)


def build_ox():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    prefix = "ZS_Ox"
    mat_skin = make_material("M_Bronze_Skin", "#3B261D", 0.94, 0.45, 0.24)
    mat_in = make_material("M_Bronze_Interior", "#1B1410", 0.82, 0.70, 0.15, interior=True)
    mat_eye_obj = make_eye_material()
    controls = [
        {'c': Vector((0, 0.000, 0.000)), 'rx': 0.078, 'ru': 0.068},
        {'c': Vector((0, 0.000, 0.055)), 'rx': 0.083, 'ru': 0.073},
        {'c': Vector((0, -0.004, 0.120)), 'rx': 0.086, 'ru': 0.075},
        {'c': Vector((0, -0.008, 0.190)), 'rx': 0.083, 'ru': 0.072},
        {'c': Vector((0, 0.000, 0.255)), 'rx': 0.078, 'ru': 0.068},
        {'c': Vector((0, 0.028, 0.310)), 'rx': 0.068, 'ru': 0.060},
        {'c': Vector((0, 0.072, 0.336)), 'rx': 0.060, 'ru': 0.055},
        {'c': Vector((0, 0.120, 0.322)), 'rx': 0.052, 'ru': 0.047},
        {'c': Vector((0, 0.165, 0.290)), 'rx': 0.049, 'ru': 0.042},
        {'c': Vector((0, 0.198, 0.260)), 'rx': 0.048, 'ru': 0.037},
        {'c': Vector((0, 0.218, 0.236)), 'rx': 0.041, 'ru': 0.031},
    ]
    objs, info = build_head_and_cavity(prefix, controls, mat_skin, mat_in, seg=40, samples=3, split_z=0.14, wall=0.006)
    # horns: thick crescent sweeping out from forehead sides, forward and slightly curling
    def make_horn(side):
        s = 1 if side == "R" else -1
        pts_ctrl = [
            Vector((s * 0.050, 0.045, 0.332)),
            Vector((s * 0.086, 0.048, 0.364)),
            Vector((s * 0.130, 0.054, 0.382)),
            Vector((s * 0.172, 0.072, 0.374)),
            Vector((s * 0.202, 0.105, 0.350)),
        ]
        pts = bezier_points(pts_ctrl[0], pts_ctrl[1], pts_ctrl[2], pts_ctrl[3], 8) + bezier_points(pts_ctrl[1], pts_ctrl[2], pts_ctrl[3], pts_ctrl[4], 8)[1:]
        n = len(pts)
        radii = [0.0225 * (1 - i / (n - 1)) ** 0.72 + 0.0060 * (i / (n - 1)) for i in range(n)]
        return add_sweep(f"{prefix}_Horn_{side}", pts, radii, [r * 0.92 for r in radii], mat_skin, segments=12, up_hint=Vector((0, 0, 1)), cap=True)
    objs += [make_horn("R"), make_horn("L")]
    # ears: big flat leaf-shaped extending sideways slightly down
    objs += [make_ear(prefix, "R", (0.074, 0.008, 0.320), (0.174, -0.022, 0.300), 0.027, 0.007, mat_skin, bend=0.008)]
    objs += [make_ear(prefix, "L", (-0.074, 0.008, 0.320), (-0.174, -0.022, 0.300), 0.027, 0.007, mat_skin, bend=0.008)]
    # eyes & nostrils (big round eyes, wide muzzle nostrils on front face)
    eye_pos = {"R": (0.058, 0.075, 0.300), "L": (-0.058, 0.075, 0.300)}
    nostril_pos = {"R": (0.021, 0.236, 0.250), "L": (-0.021, 0.236, 0.250)}
    objs += add_eyes_and_nostrils(prefix, mat_eye_obj, mat_in, eye_pos, (0.0135, 0.0135, 0.010), nostril_pos, (0.0075, 0.005, 0.007))
    return finalize_piece("ox", objs, info)



def merge_sweeps(name, ctrls, mat, segments=10, wscale=0.022, tscale=0.010):
    all_v = []; all_f = []
    for pts in ctrls:
        n = len(pts); rings = []
        for i, p in enumerate(pts):
            if i == 0: tan = pts[1] - pts[0]
            elif i == n - 1: tan = pts[-1] - pts[-2]
            else: tan = pts[i + 1] - pts[i - 1]
            tan.normalize()
            hint = Vector((0, 0, 1)) if abs(tan.z) < 0.85 else Vector((0, 1, 0))
            a = tan.cross(hint).normalized(); b = tan.cross(a).normalized()
            k = 0.5 + 0.5 * math.sin(math.pi * i / max(1, n - 1)) ** 0.65
            ra, rb = wscale * k, tscale * k
            rings.append([p + a * ra * math.cos(2 * math.pi * j / segments) + b * rb * math.sin(2 * math.pi * j / segments) for j in range(segments)])
        v, f = loft_rings(rings, cap_start=True, cap_end=True)
        base = len(all_v); all_v.extend(v); all_f.extend([tuple(q + base for q in face) for face in f])
    return new_mesh_obj(name, all_v, all_f, mat)


def _species_base(piece, controls, split_z=0.12, wall=0.006, mat_hex="#3F2920"):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    prefix = PREFIX[piece]
    mat_skin = make_material("M_Bronze_Skin", mat_hex, 0.94, 0.44, 0.24)
    mat_in = make_material("M_Bronze_Interior", "#1B1410", 0.82, 0.70, 0.15, interior=True)
    mat_eye_obj = make_eye_material()
    objs, info = build_head_and_cavity(prefix, controls, mat_skin, mat_in, seg=40, samples=3, split_z=split_z, wall=wall)
    return prefix, mat_skin, mat_in, mat_eye_obj, objs, info


def build_rat():
    controls = [
        {'c': Vector((0, 0.005, 0.000)), 'rx': 0.052, 'ru': 0.048},
        {'c': Vector((0, 0.002, 0.055)), 'rx': 0.048, 'ru': 0.045},
        {'c': Vector((0, -0.004, 0.115)), 'rx': 0.046, 'ru': 0.044},
        {'c': Vector((0, -0.010, 0.175)), 'rx': 0.046, 'ru': 0.044},
        {'c': Vector((0, -0.006, 0.235)), 'rx': 0.048, 'ru': 0.045},
        {'c': Vector((0, 0.018, 0.282)), 'rx': 0.046, 'ru': 0.042},
        {'c': Vector((0, 0.062, 0.312)), 'rx': 0.042, 'ru': 0.039},
        {'c': Vector((0, 0.110, 0.312)), 'rx': 0.036, 'ru': 0.034},
        {'c': Vector((0, 0.155, 0.288)), 'rx': 0.028, 'ru': 0.028},
        {'c': Vector((0, 0.192, 0.252)), 'rx': 0.022, 'ru': 0.023},
        {'c': Vector((0, 0.220, 0.220)), 'rx': 0.016, 'ru': 0.017},
        {'c': Vector((0, 0.236, 0.202)), 'rx': 0.011, 'ru': 0.011},
    ]
    prefix, mat_skin, mat_in, mat_eye_obj, objs, info = _species_base("rat", controls, split_z=0.11, mat_hex="#3E2A20")
    # round thin ears (cup-like discs) on sides
    for side, sx in (("R", 1), ("L", -1)):
        objs.append(ellipse_sphere(f"{prefix}_Ear_{side}", (sx * 0.055, 0.038, 0.305), 1.0, scale=(0.010, 0.034, 0.036), material=mat_skin, seg=18, rings=10))
    eye_pos = {"R": (0.039, 0.112, 0.312), "L": (-0.039, 0.112, 0.312)}
    nostril_pos = {"R": (0.006, 0.242, 0.205), "L": (-0.006, 0.242, 0.205)}
    objs += add_eyes_and_nostrils(prefix, mat_eye_obj, mat_in, eye_pos, (0.008, 0.009, 0.0075), nostril_pos, (0.0035, 0.003, 0.004))
    return finalize_piece("rat", objs, info)


def build_tiger():
    controls = [
        {'c': Vector((0, 0.000, 0.000)), 'rx': 0.086, 'ru': 0.074},
        {'c': Vector((0, 0.000, 0.055)), 'rx': 0.086, 'ru': 0.075},
        {'c': Vector((0, -0.004, 0.115)), 'rx': 0.085, 'ru': 0.076},
        {'c': Vector((0, -0.006, 0.175)), 'rx': 0.083, 'ru': 0.073},
        {'c': Vector((0, -0.004, 0.235)), 'rx': 0.081, 'ru': 0.070},
        {'c': Vector((0, 0.018, 0.288)), 'rx': 0.076, 'ru': 0.066},
        {'c': Vector((0, 0.062, 0.332)), 'rx': 0.068, 'ru': 0.060},
        {'c': Vector((0, 0.112, 0.332)), 'rx': 0.060, 'ru': 0.050},
        {'c': Vector((0, 0.156, 0.298)), 'rx': 0.051, 'ru': 0.041},
        {'c': Vector((0, 0.190, 0.255)), 'rx': 0.047, 'ru': 0.035},
        {'c': Vector((0, 0.212, 0.225)), 'rx': 0.040, 'ru': 0.028},
    ]
    prefix, mat_skin, mat_in, mat_eye_obj, objs, info = _species_base("tiger", controls, split_z=0.13, mat_hex="#3B281F")
    # small rounded-triangle ears
    objs += [make_ear(prefix, "R", (0.048, 0.020, 0.330), (0.086, 0.012, 0.372), 0.020, 0.010, mat_skin, bend=0.008)]
    objs += [make_ear(prefix, "L", (-0.048, 0.020, 0.330), (-0.086, 0.012, 0.372), 0.020, 0.010, mat_skin, bend=0.008)]
    # flared lion-like ruff around neck/cheeks (solid lofted mane collar)
    ruff_specs = [(0.315, 0.070, 0.060), (0.275, 0.094, 0.076), (0.225, 0.112, 0.088), (0.175, 0.104, 0.082), (0.135, 0.074, 0.062)]
    rings = []
    for zz, rxx, ruu in ruff_specs:
        ring = []
        for j in range(28):
            a_ = 2 * math.pi * j / 28
            ring.append(Vector((math.cos(a_) * rxx, -0.004 + math.sin(a_) * ruu, zz)))
        rings.append(ring)
    rv, rf = loft_rings(rings, cap_start=False, cap_end=False)
    objs.append(new_mesh_obj(prefix + "_Mane", rv, rf, mat_skin))
    eye_pos = {"R": (0.054, 0.118, 0.315), "L": (-0.054, 0.118, 0.315)}
    nostril_pos = {"R": (0.018, 0.228, 0.247), "L": (-0.018, 0.228, 0.247)}
    objs += add_eyes_and_nostrils(prefix, mat_eye_obj, mat_in, eye_pos, (0.0105, 0.011, 0.009), nostril_pos, (0.0065, 0.0045, 0.007))
    # forehead "王" mark: 3 horizontal + 1 vertical dark bronze thin ellipsoid strips
    bars = [
        ((0, 0.161, 0.356), (0.028, 0.0034, 0.0036)),
        ((0, 0.168, 0.344), (0.022, 0.0034, 0.0034)),
        ((0, 0.173, 0.332), (0.018, 0.0034, 0.0032)),
        ((0, 0.166, 0.344), (0.0034, 0.0034, 0.023)),
    ]
    bv = []; bf = []
    for c, sc in bars:
        ob = ellipse_sphere(prefix + "_Mark_tmp", c, 1.0, scale=sc, material=mat_in, seg=10, rings=6)
        me = ob.data; base = len(bv)
        bv.extend([tuple(v.co) for v in me.vertices]); bf.extend([tuple(i + base for i in p.vertices) for p in me.polygons])
        bpy.data.objects.remove(ob, do_unlink=True)
    objs.append(new_mesh_obj(prefix + "_Mark", bv, bf, mat_in))
    return finalize_piece("tiger", objs, info)


def build_rabbit():
    controls = [
        {'c': Vector((0, 0.004, 0.000)), 'rx': 0.054, 'ru': 0.050},
        {'c': Vector((0, 0.002, 0.045)), 'rx': 0.051, 'ru': 0.047},
        {'c': Vector((0, -0.002, 0.100)), 'rx': 0.050, 'ru': 0.046},
        {'c': Vector((0, -0.006, 0.155)), 'rx': 0.050, 'ru': 0.046},
        {'c': Vector((0, -0.004, 0.210)), 'rx': 0.050, 'ru': 0.046},
        {'c': Vector((0, 0.012, 0.258)), 'rx': 0.050, 'ru': 0.046},
        {'c': Vector((0, 0.050, 0.298)), 'rx': 0.049, 'ru': 0.045},
        {'c': Vector((0, 0.092, 0.312)), 'rx': 0.045, 'ru': 0.041},
        {'c': Vector((0, 0.134, 0.294)), 'rx': 0.040, 'ru': 0.036},
        {'c': Vector((0, 0.168, 0.266)), 'rx': 0.033, 'ru': 0.030},
        {'c': Vector((0, 0.188, 0.244)), 'rx': 0.025, 'ru': 0.023},
    ]
    prefix, mat_skin, mat_in, mat_eye_obj, objs, info = _species_base("rabbit", controls, split_z=0.11, mat_hex="#3F2A20")
    # long upright ears slightly swept back
    objs += [make_ear(prefix, "R", (0.030, 0.020, 0.300), (0.056, -0.022, 0.440), 0.022, 0.010, mat_skin, bend=0.008)]
    objs += [make_ear(prefix, "L", (-0.030, 0.020, 0.300), (-0.056, -0.022, 0.438), 0.022, 0.010, mat_skin, bend=0.008)]
    eye_pos = {"R": (0.044, 0.130, 0.305), "L": (-0.044, 0.130, 0.305)}
    nostril_pos = {"R": (0.007, 0.196, 0.255), "L": (-0.007, 0.196, 0.255)}
    objs += add_eyes_and_nostrils(prefix, mat_eye_obj, mat_in, eye_pos, (0.0115, 0.012, 0.0105), nostril_pos, (0.0035, 0.003, 0.0045))
    # two small incisors peeking in the slightly open mouth
    for side, sx in (("R", 1), ("L", -1)):
        objs.append(ellipse_sphere(f"{prefix}_Teeth_{side}", (sx * 0.0045, 0.205, 0.238), 1.0, scale=(0.0048, 0.0040, 0.0080), material=mat_eye_obj, seg=10, rings=6))
    return finalize_piece("rabbit", objs, info)


def build_monkey():
    controls = [
        {'c': Vector((0, 0.004, 0.000)), 'rx': 0.046, 'ru': 0.044},
        {'c': Vector((0, 0.002, 0.045)), 'rx': 0.045, 'ru': 0.042},
        {'c': Vector((0, -0.002, 0.100)), 'rx': 0.044, 'ru': 0.042},
        {'c': Vector((0, -0.004, 0.155)), 'rx': 0.046, 'ru': 0.043},
        {'c': Vector((0, -0.002, 0.210)), 'rx': 0.048, 'ru': 0.045},
        {'c': Vector((0, 0.010, 0.262)), 'rx': 0.050, 'ru': 0.046},
        {'c': Vector((0, 0.042, 0.304)), 'rx': 0.051, 'ru': 0.047},
        {'c': Vector((0, 0.086, 0.328)), 'rx': 0.049, 'ru': 0.045},
        {'c': Vector((0, 0.128, 0.314)), 'rx': 0.044, 'ru': 0.040},
        {'c': Vector((0, 0.160, 0.286)), 'rx': 0.037, 'ru': 0.033},
        {'c': Vector((0, 0.182, 0.260)), 'rx': 0.031, 'ru': 0.027},
        {'c': Vector((0, 0.194, 0.244)), 'rx': 0.025, 'ru': 0.022},
    ]
    prefix, mat_skin, mat_in, mat_eye_obj, objs, info = _species_base("monkey", controls, split_z=0.11, mat_hex="#402A1F")
    for side, sx in (("R", 1), ("L", -1)):
        objs.append(ellipse_sphere(f"{prefix}_Ear_{side}", (sx * 0.056, 0.035, 0.302), 1.0, scale=(0.010, 0.025, 0.028), material=mat_skin, seg=16, rings=8))
    eye_pos = {"R": (0.025, 0.168, 0.302), "L": (-0.025, 0.168, 0.302)}
    nostril_pos = {"R": (0.008, 0.184, 0.282), "L": (-0.008, 0.184, 0.282)}
    objs += add_eyes_and_nostrils(prefix, mat_eye_obj, mat_in, eye_pos, (0.0125, 0.011, 0.0115), nostril_pos, (0.0045, 0.004, 0.0045))
    objs.append(ellipse_sphere(prefix + "_Brow", (0.0, 0.146, 0.326), 1.0, scale=(0.047, 0.021, 0.012), material=mat_skin, seg=18, rings=10))
    # small flat nose pad + brow ridge (subtle)
    objs.append(ellipse_sphere(prefix + "_Nose", (0.0, 0.176, 0.286), 1.0, scale=(0.014, 0.010, 0.009), material=mat_skin, seg=14, rings=8))
    return finalize_piece("monkey", objs, info)


def build_pig():
    controls = [
        {'c': Vector((0, 0.000, 0.000)), 'rx': 0.080, 'ru': 0.070},
        {'c': Vector((0, 0.000, 0.055)), 'rx': 0.081, 'ru': 0.072},
        {'c': Vector((0, -0.004, 0.120)), 'rx': 0.083, 'ru': 0.073},
        {'c': Vector((0, -0.006, 0.185)), 'rx': 0.081, 'ru': 0.070},
        {'c': Vector((0, -0.002, 0.245)), 'rx': 0.078, 'ru': 0.066},
        {'c': Vector((0, 0.018, 0.292)), 'rx': 0.072, 'ru': 0.060},
        {'c': Vector((0, 0.058, 0.326)), 'rx': 0.064, 'ru': 0.054},
        {'c': Vector((0, 0.102, 0.322)), 'rx': 0.056, 'ru': 0.046},
        {'c': Vector((0, 0.142, 0.294)), 'rx': 0.050, 'ru': 0.040},
        {'c': Vector((0, 0.172, 0.264)), 'rx': 0.045, 'ru': 0.036},
        {'c': Vector((0, 0.195, 0.236)), 'rx': 0.041, 'ru': 0.031},
        {'c': Vector((0, 0.210, 0.216)), 'rx': 0.035, 'ru': 0.027},
    ]
    prefix, mat_skin, mat_in, mat_eye_obj, objs, info = _species_base("pig", controls, split_z=0.14, mat_hex="#3A271E")
    # big drooping leaf ears along cheeks
    objs += [make_ear(prefix, "R", (0.050, 0.045, 0.322), (0.086, 0.030, 0.165), 0.032, 0.011, mat_skin, bend=0.010)]
    objs += [make_ear(prefix, "L", (-0.050, 0.045, 0.322), (-0.086, 0.030, 0.165), 0.032, 0.011, mat_skin, bend=0.010)]
    # protruding flat snout disc above the open mouth
    objs.append(ellipse_sphere(prefix + "_Snout", (0.0, 0.246, 0.267), 1.0, scale=(0.038, 0.030, 0.025), material=mat_skin, seg=20, rings=12))
    eye_pos = {"R": (0.050, 0.128, 0.312), "L": (-0.050, 0.128, 0.312)}
    nostril_pos = {"R": (0.013, 0.276, 0.268), "L": (-0.013, 0.276, 0.268)}
    objs += add_eyes_and_nostrils(prefix, mat_eye_obj, mat_in, eye_pos, (0.0085, 0.0085, 0.0075), nostril_pos, (0.008, 0.005, 0.010))
    # upward-curving tusks from lower jaw corners
    for side, sx, suffix in (("R", 1, "Tusk_R"), ("L", -1, "Tusk_L")):
        pts = bezier_points(Vector((sx * 0.040, 0.214, 0.214)), Vector((sx * 0.050, 0.226, 0.220)), Vector((sx * 0.058, 0.234, 0.234)), Vector((sx * 0.056, 0.236, 0.254)), 8)
        n = len(pts); rad = [0.0095 * (1 - i / (n - 1)) + 0.0025 for i in range(n)]
        objs.append(add_sweep(prefix + "_" + suffix, pts, rad, rad, mat_eye_obj, segments=10, up_hint=Vector((0, 1, 0)), cap=True))
    return finalize_piece("pig", objs, info)



def combine_tubes(name, tube_specs, mat, segments=10):
    """Merge multiple swept tubes into one mesh. tube_specs = [(pts, ra_list, rb_list), ...]"""
    all_v = []; all_f = []
    for pts, ra_s, rb_s in tube_specs:
        n = len(pts)
        ra_list = [ra_s] * n if isinstance(ra_s, (int, float)) else list(ra_s)
        rb_list = [rb_s] * n if isinstance(rb_s, (int, float)) else list(rb_s)
        rings = []
        for i, p in enumerate(pts):
            if i == 0: tan = pts[1] - pts[0]
            elif i == n - 1: tan = pts[-1] - pts[-2]
            else: tan = pts[i + 1] - pts[i - 1]
            tan.normalize()
            hint = Vector((0, 0, 1)) if abs(tan.z) < 0.85 else Vector((0, 1, 0))
            a = tan.cross(hint).normalized(); b = tan.cross(a).normalized()
            ra, rb = ra_list[i], rb_list[i]
            rings.append([p + a * ra * math.cos(2 * math.pi * j / segments) + b * rb * math.sin(2 * math.pi * j / segments) for j in range(segments)])
        v, f = loft_rings(rings, cap_start=True, cap_end=True)
        base = len(all_v); all_v.extend(v); all_f.extend([tuple(q + base for q in face) for face in f])
    return new_mesh_obj(name, all_v, all_f, mat)


def catmull_vec(points, samples=6):
    out = []; n = len(points)
    for i in range(n - 1):
        p0 = points[max(i - 1, 0)]; p1 = points[i]; p2 = points[i + 1]; p3 = points[min(i + 2, n - 1)]
        for k in range(samples):
            tt = k / samples; t2 = tt * tt; t3 = t2 * tt
            out.append(0.5 * ((2 * p1) + (-p0 + p2) * tt + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t2 + (-p0 + 3 * p1 - 3 * p2 + p3) * t3))
    out.append(points[-1])
    return out


def combine_ellipsoids(name, specs, mat, seg=12, rings=6):
    bv = []; bf = []
    for center, scale in specs:
        ob = ellipse_sphere(name + "_tmp", center, 1.0, scale=scale, material=mat, seg=seg, rings=rings)
        me = ob.data; base = len(bv)
        bv.extend([tuple(v.co) for v in me.vertices])
        bf.extend([tuple(i + base for i in poly.vertices) for poly in me.polygons])
        bpy.data.objects.remove(ob, do_unlink=True)
    return new_mesh_obj(name, bv, bf, mat)


def build_dragon():
    controls = [
        {'c': Vector((0, 0.000, 0.000)), 'rx': 0.078, 'ru': 0.068},
        {'c': Vector((0, 0.000, 0.060)), 'rx': 0.075, 'ru': 0.064},
        {'c': Vector((0, -0.004, 0.130)), 'rx': 0.072, 'ru': 0.062},
        {'c': Vector((0, -0.002, 0.200)), 'rx': 0.070, 'ru': 0.060},
        {'c': Vector((0, 0.012, 0.260)), 'rx': 0.072, 'ru': 0.060},
        {'c': Vector((0, 0.040, 0.310)), 'rx': 0.070, 'ru': 0.056},
        {'c': Vector((0, 0.082, 0.342)), 'rx': 0.064, 'ru': 0.052},
        {'c': Vector((0, 0.128, 0.350)), 'rx': 0.058, 'ru': 0.046},
        {'c': Vector((0, 0.176, 0.342)), 'rx': 0.052, 'ru': 0.041},
        {'c': Vector((0, 0.218, 0.330)), 'rx': 0.048, 'ru': 0.038},
        {'c': Vector((0, 0.238, 0.305)), 'rx': 0.043, 'ru': 0.032},
        {'c': Vector((0, 0.226, 0.278)), 'rx': 0.040, 'ru': 0.027},
    ]
    prefix, mat_skin, mat_in, mat_eye_obj, objs, info = _species_base("dragon", controls, split_z=0.13, mat_hex="#3A2820")
    # branched antler-like short horns sweeping back/up
    for side, s in (("R", 1), ("L", -1)):
        main = catmull_vec([Vector((s * 0.045, 0.085, 0.352)), Vector((s * 0.068, 0.062, 0.400)), Vector((s * 0.092, 0.025, 0.445)), Vector((s * 0.118, -0.025, 0.468)), Vector((s * 0.132, -0.060, 0.462))], 5)
        tine1 = catmull_vec([Vector((s * 0.076, 0.050, 0.418)), Vector((s * 0.096, 0.040, 0.448)), Vector((s * 0.112, 0.018, 0.478)), Vector((s * 0.122, -0.004, 0.496))], 4)
        tine2 = catmull_vec([Vector((s * 0.096, 0.020, 0.448)), Vector((s * 0.080, -0.010, 0.462)), Vector((s * 0.060, -0.035, 0.462)), Vector((s * 0.046, -0.052, 0.450))], 4)
        specs = []
        for pts, r0, r1 in [(main, 0.017, 0.008), (tine1, 0.012, 0.005), (tine2, 0.011, 0.005)]:
            n = len(pts); rr = [r0 + (r1 - r0) * i / (n - 1) for i in range(n)]
            specs.append((pts, rr, rr))
        objs.append(combine_tubes(f"{prefix}_Horn_{side}", specs, mat_eye_obj, segments=10))
    # long flowing whiskers from snout sides
    for side, s in (("R", 1), ("L", -1)):
        pts = catmull_vec([Vector((s * 0.040, 0.212, 0.303)), Vector((s * 0.095, 0.246, 0.297)), Vector((s * 0.152, 0.214, 0.268)), Vector((s * 0.188, 0.140, 0.232)), Vector((s * 0.195, 0.060, 0.205)), Vector((s * 0.165, 0.005, 0.198))], 6)
        n = len(pts); rad = [0.008 + (0.0018 - 0.008) * i / (n - 1) for i in range(n)]
        objs.append(add_sweep(f"{prefix}_Whisker_{side}", pts, rad, rad, mat_eye_obj, segments=10, up_hint=Vector((0, 0, 1)), cap=True))
    # bulging eyes, nostrils, brow ridges and mane plates behind head/neck
    eye_pos = {"R": (0.048, 0.132, 0.354), "L": (-0.048, 0.132, 0.354)}
    nostril_pos = {"R": (0.017, 0.255, 0.332), "L": (-0.017, 0.255, 0.332)}
    objs += add_eyes_and_nostrils(prefix, mat_eye_obj, mat_in, eye_pos, (0.013, 0.013, 0.0125), nostril_pos, (0.007, 0.004, 0.008))
    for side, s in (("R", 1), ("L", -1)):
        objs.append(ellipse_sphere(f"{prefix}_Brow_{side}", (s * 0.046, 0.128, 0.372), 1.0, scale=(0.020, 0.014, 0.008), material=mat_skin, seg=14, rings=8))
    # conical teeth around mouth rim
    teeth = []
    for k in range(8):
        a = 2 * math.pi * (k + 0.5) / 8
        x = math.cos(a) * 0.030; z = 0.278 + math.sin(a) * 0.021
        yy = 0.232 if math.sin(a) > 0 else 0.226
        sc = (0.0045, 0.011, 0.0058) if math.sin(a) > 0 else (0.0040, 0.009, 0.0050)
        teeth.append(((x, yy, z), sc))
    objs.append(combine_ellipsoids(f"{prefix}_Teeth", teeth, mat_eye_obj, seg=10, rings=6))
    # mane: layered fin/scale plates from behind head down neck sides and back
    plates = []
    plate_ctrl = [
        [(0, 0.020, 0.365), (0, -0.025, 0.390), (0, -0.078, 0.392)],
        [(0, -0.020, 0.310), (0, -0.070, 0.322), (0, -0.112, 0.295)],
        [(0, -0.030, 0.250), (0, -0.082, 0.250), (0, -0.118, 0.212)],
        [(0, -0.030, 0.185), (0, -0.075, 0.185), (0, -0.105, 0.145)],
        [(0.036, 0.020, 0.335), (0.066, -0.020, 0.340), (0.086, -0.062, 0.305)],
        [(-0.036, 0.020, 0.335), (-0.066, -0.020, 0.340), (-0.086, -0.062, 0.305)],
        [(0.040, 0.005, 0.275), (0.072, -0.030, 0.265), (0.086, -0.070, 0.225)],
        [(-0.040, 0.005, 0.275), (-0.072, -0.030, 0.265), (-0.086, -0.070, 0.225)],
        [(0.035, -0.005, 0.210), (0.062, -0.035, 0.195), (0.072, -0.066, 0.155)],
        [(-0.035, -0.005, 0.210), (-0.062, -0.035, 0.195), (-0.072, -0.066, 0.155)],
        [(0.050, 0.065, 0.300), (0.074, 0.030, 0.275), (0.070, -0.010, 0.238)],
        [(-0.050, 0.065, 0.300), (-0.074, 0.030, 0.275), (-0.070, -0.010, 0.238)],
    ]
    for ctrl in plate_ctrl:
        plates.append(bezier_points(Vector(ctrl[0]), Vector(ctrl[0]).lerp(Vector(ctrl[1]), 0.7), Vector(ctrl[1]), Vector(ctrl[2]), 8))
    objs.append(merge_sweeps(prefix + "_Mane", plates, mat_skin, segments=8, wscale=0.021, tscale=0.009))
    return finalize_piece("dragon", objs, info)


def build_snake():
    controls = [
        {'c': Vector((0, 0.000, 0.000)), 'rx': 0.062, 'ru': 0.052},
        {'c': Vector((0, -0.004, 0.065)), 'rx': 0.058, 'ru': 0.048},
        {'c': Vector((0, -0.006, 0.135)), 'rx': 0.056, 'ru': 0.046},
        {'c': Vector((0, 0.004, 0.205)), 'rx': 0.060, 'ru': 0.048},
        {'c': Vector((0, 0.018, 0.260)), 'rx': 0.070, 'ru': 0.050},
        {'c': Vector((0, 0.042, 0.295)), 'rx': 0.095, 'ru': 0.044},
        {'c': Vector((0, 0.078, 0.305)), 'rx': 0.082, 'ru': 0.036},
        {'c': Vector((0, 0.118, 0.300)), 'rx': 0.060, 'ru': 0.030},
        {'c': Vector((0, 0.155, 0.285)), 'rx': 0.042, 'ru': 0.026},
        {'c': Vector((0, 0.183, 0.268)), 'rx': 0.032, 'ru': 0.024},
        {'c': Vector((0, 0.195, 0.254)), 'rx': 0.030, 'ru': 0.022},
    ]
    prefix, mat_skin, mat_in, mat_eye_obj, objs, info = _species_base("snake", controls, split_z=0.12, mat_hex="#2F2620")
    # wide thin cobra hood behind head
    objs.append(ellipse_sphere(prefix + "_Hood", (0.0, 0.038, 0.292), 1.0, scale=(0.134, 0.032, 0.068), material=mat_skin, seg=24, rings=12))
    # long curved upper fangs + forked tongue
    for side, s in (("R", 1), ("L", -1)):
        pts = catmull_vec([Vector((s * 0.024, 0.182, 0.270)), Vector((s * 0.032, 0.198, 0.262)), Vector((s * 0.030, 0.204, 0.244)), Vector((s * 0.024, 0.196, 0.228))], 5)
        n = len(pts); rr = [0.0075 + (0.0016 - 0.0075) * i / (n - 1) for i in range(n)]
        objs.append(add_sweep(f"{prefix}_Fang_{side}", pts, rr, rr, mat_eye_obj, segments=10, up_hint=Vector((1, 0, 0)), cap=True))
    main = catmull_vec([Vector((0, 0.180, 0.252)), Vector((0, 0.210, 0.246)), Vector((0, 0.232, 0.240))], 5)
    forkR = catmull_vec([Vector((0, 0.232, 0.240)), Vector((0.009, 0.250, 0.238)), Vector((0.018, 0.264, 0.234))], 4)
    forkL = catmull_vec([Vector((0, 0.232, 0.240)), Vector((-0.009, 0.250, 0.238)), Vector((-0.018, 0.264, 0.234))], 4)
    specs = []
    for pts, r0, r1 in [(main, 0.0055, 0.0035), (forkR, 0.0035, 0.0012), (forkL, 0.0035, 0.0012)]:
        n = len(pts); rr = [r0 + (r1 - r0) * i / (n - 1) for i in range(n)]; specs.append((pts, rr, rr))
    objs.append(combine_tubes(prefix + "_Tongue", specs, mat_eye_obj, segments=8))
    # eyes on sides-front with vertical slit pupils, nostrils
    eye_pos = {"R": (0.046, 0.126, 0.302), "L": (-0.046, 0.126, 0.302)}
    nostril_pos = {"R": (0.010, 0.198, 0.270), "L": (-0.010, 0.198, 0.270)}
    objs += add_eyes_and_nostrils(prefix, mat_eye_obj, mat_in, eye_pos, (0.0115, 0.012, 0.011), nostril_pos, (0.004, 0.0035, 0.004))
    for side, s in (("R", 1), ("L", -1)):
        objs.append(ellipse_sphere(f"{prefix}_Pupil_{side}", (s * 0.055, 0.129, 0.302), 1.0, scale=(0.003, 0.005, 0.009), material=mat_in, seg=10, rings=6))
    # subtle rhombic scale relief on head top
    scales = []
    for row, (yy, zz, halfw) in enumerate([(0.072, 0.336, 0.050), (0.102, 0.331, 0.044), (0.132, 0.317, 0.034), (0.160, 0.303, 0.024)]):
        for k in range(-1, 2):
            x = k * halfw * 0.55
            dz = -0.004 * abs(k)
            scales.append(((x, yy, zz + dz), (0.012 - row * 0.001, 0.010, 0.0045)))
    objs.append(combine_ellipsoids(prefix + "_Scales", scales, mat_skin, seg=8, rings=5))
    return finalize_piece("snake", objs, info)


def build_goat():
    controls = [
        {'c': Vector((0, 0.000, 0.000)), 'rx': 0.060, 'ru': 0.052},
        {'c': Vector((0, 0.000, 0.060)), 'rx': 0.057, 'ru': 0.050},
        {'c': Vector((0, -0.003, 0.120)), 'rx': 0.055, 'ru': 0.048},
        {'c': Vector((0, -0.004, 0.180)), 'rx': 0.058, 'ru': 0.050},
        {'c': Vector((0, 0.000, 0.235)), 'rx': 0.060, 'ru': 0.052},
        {'c': Vector((0, 0.014, 0.285)), 'rx': 0.058, 'ru': 0.050},
        {'c': Vector((0, 0.046, 0.330)), 'rx': 0.055, 'ru': 0.046},
        {'c': Vector((0, 0.086, 0.355)), 'rx': 0.050, 'ru': 0.042},
        {'c': Vector((0, 0.130, 0.345)), 'rx': 0.044, 'ru': 0.037},
        {'c': Vector((0, 0.170, 0.315)), 'rx': 0.036, 'ru': 0.032},
        {'c': Vector((0, 0.195, 0.285)), 'rx': 0.028, 'ru': 0.026},
        {'c': Vector((0, 0.207, 0.266)), 'rx': 0.022, 'ru': 0.021},
    ]
    prefix, mat_skin, mat_in, mat_eye_obj, objs, info = _species_base("goat", controls, split_z=0.12, mat_hex="#3C2A20")
    # thick spiral horns with transverse ridges
    for side, s in (("R", 1), ("L", -1)):
        ctrl = [
            Vector((s * 0.035, 0.060, 0.350)),
            Vector((s * 0.066, 0.055, 0.410)),
            Vector((s * 0.112, 0.045, 0.450)),
            Vector((s * 0.154, 0.025, 0.438)),
            Vector((s * 0.174, 0.000, 0.384)),
            Vector((s * 0.160, 0.020, 0.330)),
            Vector((s * 0.128, 0.060, 0.305)),
            Vector((s * 0.100, 0.098, 0.326)),
        ]
        if side == "L":
            ctrl = [Vector((q.x * 1.02, q.y, q.z + 0.004)) for q in ctrl]
        pts = catmull_vec(ctrl, 6)
        n = len(pts)
        rad = []
        for i in range(n):
            base_r = 0.026 + (0.010 - 0.026) * i / (n - 1)
            ridge = 1.0 + 0.085 * math.sin(i * 1.6)
            rad.append(base_r * ridge)
        objs.append(add_sweep(f"{prefix}_Horn_{side}", pts, rad, rad, mat_skin, segments=12, up_hint=Vector((0, 1, 0)), cap=True))
    # drooping leaf ears below horns
    objs += [make_ear(prefix, "R", (0.046, 0.042, 0.300), (0.108, 0.032, 0.248), 0.026, 0.010, mat_skin, bend=0.008)]
    objs += [make_ear(prefix, "L", (-0.046, 0.042, 0.300), (-0.108, 0.032, 0.248), 0.026, 0.010, mat_skin, bend=0.008)]
    eye_pos = {"R": (0.038, 0.126, 0.334), "L": (-0.038, 0.126, 0.334)}
    nostril_pos = {"R": (0.008, 0.198, 0.278), "L": (-0.008, 0.198, 0.278)}
    objs += add_eyes_and_nostrils(prefix, mat_eye_obj, mat_in, eye_pos, (0.0095, 0.010, 0.0095), nostril_pos, (0.004, 0.0035, 0.0055))
    # goatee under chin (3 hanging strands)
    beard_pts = [
        catmull_vec([Vector((0.000, 0.184, 0.250)), Vector((0.000, 0.184, 0.205)), Vector((0.000, 0.178, 0.155))], 6),
        catmull_vec([Vector((0.012, 0.180, 0.250)), Vector((0.018, 0.178, 0.205)), Vector((0.014, 0.174, 0.168))], 6),
        catmull_vec([Vector((-0.012, 0.180, 0.250)), Vector((-0.018, 0.178, 0.205)), Vector((-0.014, 0.174, 0.168))], 6),
    ]
    bspecs = []
    for j, pts in enumerate(beard_pts):
        n = len(pts); r0 = 0.011 if j == 0 else 0.008
        rr = [r0 + (0.0018 - r0) * i / (n - 1) for i in range(n)]
        bspecs.append((pts, rr, rr))
    objs.append(combine_tubes(prefix + "_Beard", bspecs, mat_skin, segments=8))
    # curly wool clumps on forehead and neck sides
    wool = [
        ((0.000, 0.062, 0.382), (0.026, 0.024, 0.020)),
        ((0.028, 0.058, 0.376), (0.022, 0.022, 0.019)),
        ((-0.028, 0.058, 0.376), (0.022, 0.022, 0.019)),
        ((0.044, 0.088, 0.355), (0.020, 0.020, 0.017)),
        ((-0.044, 0.088, 0.355), (0.020, 0.020, 0.017)),
        ((0.032, 0.020, 0.318), (0.022, 0.022, 0.019)),
        ((-0.032, 0.020, 0.318), (0.022, 0.022, 0.019)),
        ((0.050, -0.005, 0.270), (0.020, 0.022, 0.019)),
        ((-0.050, -0.005, 0.270), (0.020, 0.022, 0.019)),
        ((0.046, 0.000, 0.220), (0.018, 0.020, 0.018)),
        ((-0.046, 0.000, 0.220), (0.018, 0.020, 0.018)),
        ((0.040, 0.005, 0.170), (0.016, 0.018, 0.016)),
        ((-0.040, 0.005, 0.170), (0.016, 0.018, 0.016)),
    ]
    objs.append(combine_ellipsoids(prefix + "_Wool", wool, mat_skin, seg=12, rings=6))
    return finalize_piece("goat", objs, info)


def build_rooster():
    controls = [
        {'c': Vector((0, 0.000, 0.000)), 'rx': 0.062, 'ru': 0.054},
        {'c': Vector((0, 0.000, 0.060)), 'rx': 0.060, 'ru': 0.052},
        {'c': Vector((0, -0.003, 0.120)), 'rx': 0.058, 'ru': 0.050},
        {'c': Vector((0, -0.004, 0.180)), 'rx': 0.058, 'ru': 0.050},
        {'c': Vector((0, 0.000, 0.240)), 'rx': 0.060, 'ru': 0.052},
        {'c': Vector((0, 0.012, 0.292)), 'rx': 0.060, 'ru': 0.053},
        {'c': Vector((0, 0.038, 0.332)), 'rx': 0.055, 'ru': 0.048},
        {'c': Vector((0, 0.076, 0.350)), 'rx': 0.048, 'ru': 0.042},
        {'c': Vector((0, 0.116, 0.334)), 'rx': 0.042, 'ru': 0.036},
        {'c': Vector((0, 0.146, 0.304)), 'rx': 0.034, 'ru': 0.030},
        {'c': Vector((0, 0.163, 0.282)), 'rx': 0.028, 'ru': 0.025},
    ]
    prefix, mat_skin, mat_in, mat_eye_obj, objs, info = _species_base("rooster", controls, split_z=0.12, mat_hex="#3F2820")
    # single serrated comb plate facing front (extruded XZ outline, centered at y=0.065)
    outline = [(-0.058, 0.345), (-0.060, 0.405), (-0.045, 0.382), (-0.032, 0.455), (-0.018, 0.405), (-0.004, 0.475), (0.010, 0.408), (0.024, 0.452), (0.038, 0.400), (0.050, 0.430), (0.060, 0.375), (0.062, 0.345), (0.030, 0.332), (0.000, 0.328), (-0.030, 0.332)]
    n = len(outline); yc = 0.065; half = 0.009
    verts = [(x, yc - half, z) for x, z in outline] + [(x, yc + half, z) for x, z in outline]
    faces = [tuple(range(n))[::-1], tuple(range(n, 2 * n))]
    for i in range(n):
        j = (i + 1) % n
        faces.append((i, j, n + j, n + i))
    comb = new_mesh_obj(prefix + "_Comb", verts, faces, mat_skin, smooth=False)
    bm = bmesh.new(); bm.from_mesh(comb.data); bmesh.ops.recalc_face_normals(bm, faces=bm.faces); bmesh.ops.triangulate(bm, faces=bm.faces); bm.to_mesh(comb.data); bm.free()
    objs.append(comb)
    # beak: upper + lower curved pointed cones from mouth rim
    upper = catmull_vec([Vector((0, 0.152, 0.296)), Vector((0, 0.196, 0.292)), Vector((0, 0.232, 0.278)), Vector((0, 0.252, 0.262))], 5)
    lower = catmull_vec([Vector((0, 0.152, 0.274)), Vector((0, 0.190, 0.268)), Vector((0, 0.218, 0.254)), Vector((0, 0.230, 0.244))], 5)
    specs = []
    for pts, r0, r1 in [(upper, 0.017, 0.0035), (lower, 0.013, 0.0028)]:
        nn = len(pts); rr = [r0 + (r1 - r0) * i / (nn - 1) for i in range(nn)]; specs.append((pts, rr, rr))
    objs.append(combine_tubes(prefix + "_Beak", specs, mat_eye_obj, segments=10))
    # wattles: two fleshy lobes hanging under lower beak
    wattle = [((0.016, 0.170, 0.242), (0.011, 0.014, 0.032)), ((-0.016, 0.170, 0.242), (0.011, 0.014, 0.032))]
    objs.append(combine_ellipsoids(prefix + "_Wattle", wattle, mat_skin, seg=14, rings=8))
    # eyes + nostrils
    eye_pos = {"R": (0.036, 0.124, 0.314), "L": (-0.036, 0.124, 0.314)}
    nostril_pos = {"R": (0.009, 0.158, 0.307), "L": (-0.009, 0.158, 0.307)}
    objs += add_eyes_and_nostrils(prefix, mat_eye_obj, mat_in, eye_pos, (0.0095, 0.010, 0.010), nostril_pos, (0.0035, 0.0035, 0.0035))
    # layered lanceolate neck feathers (3 rows around sides/back)
    feathers = []
    for row, (zbase, rx, ru, length, yshift) in enumerate([(0.315, 0.052, 0.046, 0.10, 0.010), (0.275, 0.058, 0.050, 0.12, 0.000), (0.230, 0.062, 0.052, 0.13, -0.004)]):
        count = 9
        for k in range(count):
            ang = math.radians(-155 + k * 310 / (count - 1))
            cx, sy = math.cos(ang), math.sin(ang)
            if sy > 0.35: continue
            base = Vector((cx * rx, 0.005 + sy * ru + yshift, zbase))
            out = Vector((cx * 0.040, sy * 0.030, -length * 0.55))
            mid = base + out * 0.55 + Vector((0, 0, -length * 0.18))
            tip = base + out + Vector((0, 0, -length * 0.55))
            feathers.append(bezier_points(base, base.lerp(mid, 0.55), mid, tip, 8))
    objs.append(merge_sweeps(prefix + "_Neck_Feathers", feathers, mat_skin, segments=8, wscale=0.018, tscale=0.006))
    return finalize_piece("rooster", objs, info)


def build_dog():
    controls = [
        {'c': Vector((0, 0.000, 0.000)), 'rx': 0.080, 'ru': 0.070},
        {'c': Vector((0, 0.000, 0.060)), 'rx': 0.080, 'ru': 0.070},
        {'c': Vector((0, -0.003, 0.120)), 'rx': 0.079, 'ru': 0.067},
        {'c': Vector((0, -0.003, 0.180)), 'rx': 0.078, 'ru': 0.064},
        {'c': Vector((0, 0.000, 0.235)), 'rx': 0.078, 'ru': 0.062},
        {'c': Vector((0, 0.016, 0.285)), 'rx': 0.076, 'ru': 0.060},
        {'c': Vector((0, 0.052, 0.330)), 'rx': 0.070, 'ru': 0.056},
        {'c': Vector((0, 0.100, 0.342)), 'rx': 0.063, 'ru': 0.050},
        {'c': Vector((0, 0.148, 0.316)), 'rx': 0.055, 'ru': 0.044},
        {'c': Vector((0, 0.188, 0.286)), 'rx': 0.047, 'ru': 0.036},
        {'c': Vector((0, 0.216, 0.262)), 'rx': 0.041, 'ru': 0.030},
        {'c': Vector((0, 0.228, 0.242)), 'rx': 0.033, 'ru': 0.025},
    ]
    prefix, mat_skin, mat_in, mat_eye_obj, objs, info = _species_base("dog", controls, split_z=0.13, mat_hex="#3E251D")
    # semi-erect pointed ears
    objs += [make_ear(prefix, "R", (0.050, 0.030, 0.322), (0.082, 0.012, 0.392), 0.028, 0.010, mat_skin, bend=0.008)]
    objs += [make_ear(prefix, "L", (-0.050, 0.030, 0.322), (-0.082, 0.012, 0.392), 0.028, 0.010, mat_skin, bend=0.008)]
    # thick neck ruff / short mane collar
    ruff_specs = [(0.315, 0.068, 0.058), (0.270, 0.092, 0.076), (0.215, 0.098, 0.080), (0.160, 0.086, 0.070), (0.115, 0.070, 0.060)]
    rings = []
    for zz, rxx, ruu in ruff_specs:
        ring = []
        for j in range(26):
            aa = 2 * math.pi * j / 26
            ring.append(Vector((math.cos(aa) * rxx, -0.004 + math.sin(aa) * ruu, zz)))
        rings.append(ring)
    rv, rf = loft_rings(rings, cap_start=False, cap_end=False)
    objs.append(new_mesh_obj(prefix + "_Mane", rv, rf, mat_skin))
    # large glossy nose pad with nostrils
    objs.append(ellipse_sphere(prefix + "_Nose", (0.0, 0.248, 0.268), 1.0, scale=(0.021, 0.014, 0.015), material=mat_eye_obj, seg=18, rings=10))
    eye_pos = {"R": (0.046, 0.146, 0.320), "L": (-0.046, 0.146, 0.320)}
    nostril_pos = {"R": (0.0085, 0.261, 0.270), "L": (-0.0085, 0.261, 0.270)}
    objs += add_eyes_and_nostrils(prefix, mat_eye_obj, mat_in, eye_pos, (0.0125, 0.012, 0.0115), nostril_pos, (0.005, 0.0035, 0.005))
    for side, s in (("R", 1), ("L", -1)):
        objs.append(ellipse_sphere(f"{prefix}_Brow_{side}", (s * 0.042, 0.138, 0.338), 1.0, scale=(0.018, 0.013, 0.008), material=mat_skin, seg=12, rings=8))
    # tongue + small teeth in half-open mouth
    objs.append(ellipse_sphere(prefix + "_Tongue", (0.0, 0.236, 0.227), 1.0, scale=(0.014, 0.020, 0.007), material=mat_eye_obj, seg=14, rings=8))
    teeth = []
    for k in range(6):
        a = 2 * math.pi * (k + 0.5) / 6
        x = math.cos(a) * 0.025; z = 0.242 + math.sin(a) * 0.018
        yy = 0.238 if math.sin(a) > 0 else 0.230
        teeth.append(((x, yy, z), (0.0045, 0.008, 0.0065)))
    objs.append(combine_ellipsoids(prefix + "_Teeth", teeth, mat_eye_obj, seg=10, rings=6))
    return finalize_piece("dog", objs, info)


TARGET_DIMS = {"horse": (0.273, 0.407, 0.393), "ox": (0.40, 0.32, 0.42), "rat": (0.25, 0.32, 0.42), "tiger": (0.36, 0.36, 0.44), "rabbit": (0.22, 0.30, 0.45), "monkey": (0.21, 0.30, 0.43), "pig": (0.28, 0.36, 0.42), "dragon": (0.34, 0.36, 0.46), "snake": (0.26, 0.34, 0.42), "goat": (0.34, 0.33, 0.45), "rooster": (0.22, 0.30, 0.42), "dog": (0.26, 0.32, 0.43)}

def finalize_piece(piece, objs, info):
    spawn = bpy.context.scene
    # join small parts? keep named objects; clean names duplicate suffix
    for i, ob in enumerate(objs):
        if ob.name.endswith('.001'):
            ob.name = ob.name[:-4]
    # set origin/parent collection
    col = bpy.data.collections.new("ZS_" + piece.capitalize())
    spawn.collection.children.link(col)
    for ob in objs:
        for c in list(ob.users_collection):
            c.objects.unlink(ob)
        col.objects.link(ob)
    # scale to target overall dimensions (exact measured horse: 40.7 x 27.3 x 39.3 cm; ox illustrative)
    tris, verts, dims, mn, mx = stats_and_bounds(objs)
    target_dims = TARGET_DIMS[piece]
    ks = [target_dims[i] / max(dims[i], 1e-6) for i in range(3)]
    for ob in objs:
        for v in ob.data.vertices:
            v.co.x *= ks[0]; v.co.y *= ks[1]; v.co.z *= ks[2]
        ob.data.update()
    # recenter x to 0 and put min z at 0; origin at neck bottom center (model object origins at world 0)
    tris, verts, dims, mn, mx = stats_and_bounds(objs)
    dz = -mn[2]
    for ob in objs:
        for v in ob.data.vertices:
            v.co.z += dz
        ob.data.update()
    # final stats
    tris, verts, dims, mn, mx = stats_and_bounds(objs)
    print(f"[{piece}] objs={len(objs)} tris={tris} verts={verts} dims(m)={dims} min={mn} max={mx}", flush=True)
    return objs, {"tris": tris, "verts": verts, "dims": dims}


def setup_studio(piece):
    scene = bpy.context.scene
    make_backdrop_and_lights()
    cam = make_camera("CAM_Zodiac")
    cam_tg = {
        "horse": {"full": ((0.0, 1.55, 0.225), (0.0, 0.07, 0.195)), "3q": ((0.85, 1.25, 0.40), (0.0, 0.06, 0.19)), "detail": ((0.52, 0.72, 0.33), (0.0, 0.16, 0.245))},
        "ox": {"full": ((0.0, 1.78, 0.24), (0.0, 0.06, 0.215)), "3q": ((0.96, 1.38, 0.44), (0.0, 0.06, 0.21)), "detail": ((0.55, 0.78, 0.37), (0.0, 0.15, 0.28))},
        "rat": {"full": ((0.0, 1.95, 0.22), (0.0, 0.06, 0.21)), "3q": ((1.05, 1.55, 0.42), (0.0, 0.05, 0.205)), "detail": ((0.52, 0.72, 0.32), (0.0, 0.15, 0.24))},
        "tiger": {"full": ((0.0, 2.12, 0.24), (0.0, 0.06, 0.22)), "3q": ((1.10, 1.66, 0.44), (0.0, 0.06, 0.22)), "detail": ((0.55, 0.80, 0.36), (0.0, 0.16, 0.265))},
        "rabbit": {"full": ((0.0, 2.12, 0.25), (0.0, 0.04, 0.225)), "3q": ((1.05, 1.58, 0.46), (0.0, 0.04, 0.225)), "detail": ((0.52, 0.72, 0.36), (0.0, 0.13, 0.28))},
        "monkey": {"full": ((0.0, 2.02, 0.24), (0.0, 0.06, 0.215)), "3q": ((1.00, 1.50, 0.44), (0.0, 0.06, 0.215)), "detail": ((0.50, 0.70, 0.35), (0.0, 0.13, 0.27))},
        "pig": {"full": ((0.0, 2.08, 0.24), (0.0, 0.07, 0.21)), "3q": ((1.06, 1.58, 0.44), (0.0, 0.06, 0.21)), "detail": ((0.55, 0.78, 0.36), (0.0, 0.16, 0.26))},
        "dragon": {"full": ((0.0, 2.25, 0.25), (0.0, 0.07, 0.23)), "3q": ((1.20, 1.75, 0.46), (0.0, 0.07, 0.23)), "detail": ((0.62, 0.86, 0.38), (0.0, 0.18, 0.30))},
        "snake": {"full": ((0.0, 2.05, 0.23), (0.0, 0.06, 0.205)), "3q": ((1.05, 1.55, 0.42), (0.0, 0.06, 0.205)), "detail": ((0.50, 0.72, 0.34), (0.0, 0.15, 0.265))},
        "goat": {"full": ((0.0, 2.20, 0.25), (0.0, 0.05, 0.225)), "3q": ((1.15, 1.70, 0.44), (0.0, 0.05, 0.225)), "detail": ((0.60, 0.84, 0.38), (0.0, 0.13, 0.30))},
        "rooster": {"full": ((0.0, 2.05, 0.24), (0.0, 0.05, 0.215)), "3q": ((1.05, 1.55, 0.43), (0.0, 0.05, 0.215)), "detail": ((0.50, 0.72, 0.36), (0.0, 0.12, 0.28))},
        "dog": {"full": ((0.0, 2.10, 0.24), (0.0, 0.06, 0.215)), "3q": ((1.08, 1.60, 0.44), (0.0, 0.06, 0.215)), "detail": ((0.55, 0.78, 0.36), (0.0, 0.15, 0.27))},
    }
    return cam, cam_tg[piece]


def render_views(piece, cam, targets, outdir, samples=96, res=(1400, 1000), views=("full", "3q", "detail"), prefix=None):
    scene = bpy.context.scene
    scene.cycles.samples = samples
    scene.render.resolution_x, scene.render.resolution_y = res
    for view in views:
        loc, tgt = targets[view]
        aim_cam(cam, loc, tgt)
        path = os.path.join(outdir, f"{prefix or piece}_{view}.png")
        scene.render.filepath = path
        bpy.ops.render.render(write_still=True)
        print("RENDERED", path, flush=True)


def export_and_save(piece, objs, outdir, render=True, preview=False):
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(outdir, FILE_STEM[piece] + ".blend"))
    # export glb only model objects
    bpy.ops.object.select_all(action='DESELECT')
    for ob in objs:
        ob.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    glb = os.path.join(outdir, FILE_STEM[piece] + ".glb")
    bpy.ops.export_scene.gltf(filepath=glb, export_format='GLB', use_selection=True,
                              export_apply=True, export_materials='EXPORT', export_yup=True)
    print("EXPORTED", glb, flush=True)


def main():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    ap = argparse.ArgumentParser()
    ap.add_argument("--piece", default="all", choices=["all", "horse", "ox", "rat", "tiger", "rabbit", "monkey", "pig", "dragon", "snake", "goat", "rooster", "dog"])
    ap.add_argument("--render", action="store_true")
    ap.add_argument("--preview", action="store_true")
    ap.add_argument("--samples", type=int, default=96)
    args = ap.parse_args(argv)
    pieces = ["horse", "ox", "rat", "tiger", "rabbit", "monkey", "pig", "dragon", "snake", "goat", "rooster", "dog"] if args.piece == "all" else [args.piece]
    builders = {"horse": build_horse, "ox": build_ox, "rat": build_rat, "tiger": build_tiger, "rabbit": build_rabbit, "monkey": build_monkey, "pig": build_pig, "dragon": build_dragon, "snake": build_snake, "goat": build_goat, "rooster": build_rooster, "dog": build_dog}
    for piece in pieces:
        objs = builders[piece]()
        obj_list = objs if isinstance(objs, tuple) else objs
        if isinstance(objs, tuple): obj_list = objs[0]
        outdir = os.path.join(HERE, PIECE_DIRS[piece]); os.makedirs(outdir, exist_ok=True)
        cam, targets = setup_studio(piece)
        export_and_save(piece, obj_list, outdir, render=args.render)
        if args.render:
            if args.preview:
                render_views(piece, cam, targets, outdir, samples=16, res=(700, 500), prefix=piece + "_preview")
            else:
                render_views(piece, cam, targets, outdir, samples=args.samples, res=(1400, 1000), prefix=piece)
    print("DONE", flush=True)


if __name__ == "__main__":
    main()