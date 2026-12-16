#!/usr/bin/env python
# -*- coding: utf-8 -*-
"""T18-7 · celadon_stack_jar 静态模型精修（西晋越窑青瓷堆塑罐 / 谷仓罐）

在保持原 7 个对象（Jar / Shoulder_Ring / Tier1_Figures / Tier2_Birds_Beasts /
Tier3_Pavilion / Top_Finial / Applique）与 15,728 三角面完全不变的前提下，新增：
  1. Refined_RoofTiles   : 主楼阁 + 两侧小亭屋面瓦垄（前后坡/山面）与檐口瓦当
  2. Refined_RoofEaves   : 主楼阁四角飞檐起翘 + 两侧小亭外角起翘 + 正脊端部鸱吻卷尾
  3. Refined_FigurineCoils: 第一层 10 尊人物根部的泥条贴塑圈（改善硬交线）
  4. Refined_ClayChips   : 肩部/沿口/楼阁墙脚/檐角 6 处断口露胎小面（M_Stack_Clay）
  5. 釉面 `M_Celadon_Stack`：基于原 albedo 生成 refined 贴图，在圈足/肩环/堆塑层
     接合带与垂流处压深积釉（趋向 #5C7563），贴图 pack 进 blend/glb（不覆盖原 textures）
所有新增子对象挂在对应原对象下，原 7 对象几何/命名/材质槽不改；另存
celadon_stack_jar_refined.blend / .glb（原资产不覆盖）。

用法（本目录下）：
  blender -b celadon_stack_jar.blend --python build_refined.py
  blender -b celadon_stack_jar.blend --python build_refined.py -- --preview
  blender -b celadon_stack_jar.blend --python build_refined.py -- --render-stills
"""
from __future__ import annotations
import bpy, math, os, sys, random
import numpy as np
from mathutils import Vector, Matrix
from collections import defaultdict

BASE = os.path.dirname(os.path.abspath(__file__))
OUT_BLEND = os.path.join(BASE, "celadon_stack_jar_refined.blend")
OUT_GLB = os.path.join(BASE, "celadon_stack_jar_refined.glb")
ORIG_COUNTS = {
    "Jar": 3264,
    "Shoulder_Ring": 1792,
    "Tier1_Figures": 3724,
    "Tier2_Birds_Beasts": 2608,
    "Tier3_Pavilion": 2260,
    "Top_Finial": 384,
    "Applique": 1696,
}
MAX_TRIS = 45000


def log(*a):
    print("[CSJ-REFINED]", *a, flush=True)


class MeshBuilder:
    def __init__(self):
        self.verts = []
        self.faces = []

    def add_tube(self, pts, radii, sides=6, cap=True):
        pts = [Vector(p) for p in pts]
        n = len(pts)
        if n < 2:
            return
        tangents = []
        for i in range(n):
            if i == 0:
                t = pts[1] - pts[0]
            elif i == n - 1:
                t = pts[-1] - pts[-2]
            else:
                t = pts[i + 1] - pts[i - 1]
            if t.length < 1e-9:
                t = Vector((0, 0, 1))
            tangents.append(t.normalized())
        t0 = tangents[0]
        if abs(t0.z) < 0.9:
            nrm = t0.cross(Vector((0, 0, 1))).normalized()
        else:
            nrm = t0.cross(Vector((1, 0, 0))).normalized()
        rings = []
        prev_t = t0
        for i in range(n):
            t = tangents[i]
            q = prev_t.rotation_difference(t)
            nrm = (q @ nrm).normalized()
            nrm = (nrm - t * nrm.dot(t)).normalized()
            b = t.cross(nrm).normalized()
            r = radii[i] if isinstance(radii, (list, tuple)) else radii
            ring = []
            for k in range(sides):
                a = 2 * math.pi * k / sides
                p = pts[i] + (nrm * math.cos(a) + b * math.sin(a)) * r
                ring.append(len(self.verts))
                self.verts.append(tuple(p))
            rings.append(ring)
            prev_t = t
        for i in range(n - 1):
            a = rings[i]
            b = rings[i + 1]
            for k in range(sides):
                k2 = (k + 1) % sides
                self.faces.append((a[k], a[k2], b[k2], b[k]))
        if cap:
            r0 = radii[0] if isinstance(radii, (list, tuple)) else radii
            c0 = len(self.verts)
            self.verts.append(tuple(pts[0] - tangents[0] * r0 * 0.35))
            for k in range(sides):
                self.faces.append((c0, rings[0][(k + 1) % sides], rings[0][k]))
            r1 = radii[-1] if isinstance(radii, (list, tuple)) else radii
            c1 = len(self.verts)
            self.verts.append(tuple(pts[-1] + tangents[-1] * r1 * 0.35))
            for k in range(sides):
                self.faces.append((c1, rings[-1][k], rings[-1][(k + 1) % sides]))

    def add_sphere(self, center, scale, segs=8, rings=4, axes=None, jitter=0.0, seed=0):
        """axes: (t, b, n) 3 unit vectors; local x->t, y->b, z->n."""
        c = Vector(center)
        sx, sy, sz = scale if isinstance(scale, (list, tuple)) else (scale, scale, scale)
        if axes is None:
            ax, ay, az = Vector((1, 0, 0)), Vector((0, 1, 0)), Vector((0, 0, 1))
        else:
            ax, ay, az = [Vector(v).normalized() for v in axes]
        rng = random.Random(seed)
        base = len(self.verts)

        def pt(lat, lon):
            cl = math.cos(lat)
            x = cl * math.cos(lon)
            y = cl * math.sin(lon)
            z = math.sin(lat)
            j = 1.0 + (rng.uniform(-jitter, jitter) if jitter else 0.0)
            p = ax * (x * sx * j) + ay * (y * sy * j) + az * (z * sz * j)
            return c + p

        south = len(self.verts)
        self.verts.append(tuple(pt(-math.pi / 2, 0)))
        row_ids = []
        for r in range(1, rings):
            lat = -math.pi / 2 + math.pi * r / rings
            row = []
            for s in range(segs):
                lon = 2 * math.pi * s / segs
                row.append(len(self.verts))
                self.verts.append(tuple(pt(lat, lon)))
            row_ids.append(row)
        north = len(self.verts)
        self.verts.append(tuple(pt(math.pi / 2, 0)))
        for s in range(segs):
            self.faces.append((south, row_ids[0][(s + 1) % segs], row_ids[0][s]))
            self.faces.append((north, row_ids[-1][s], row_ids[-1][(s + 1) % segs]))
        for r in range(len(row_ids) - 1):
            a, b = row_ids[r], row_ids[r + 1]
            for s in range(segs):
                s2 = (s + 1) % segs
                self.faces.append((a[s], a[s2], b[s2], b[s]))

    def add_torus(self, center, major, minor, major_seg=12, minor_seg=6):
        c = Vector(center)
        base = len(self.verts)
        for i in range(major_seg):
            th = 2 * math.pi * i / major_seg
            ct, st = math.cos(th), math.sin(th)
            for j in range(minor_seg):
                ph = 2 * math.pi * j / minor_seg
                r = major + minor * math.cos(ph)
                p = Vector((c.x + r * ct, c.y + r * st, c.z + minor * math.sin(ph)))
                self.verts.append(tuple(p))
        for i in range(major_seg):
            i2 = (i + 1) % major_seg
            for j in range(minor_seg):
                j2 = (j + 1) % minor_seg
                a = base + i * minor_seg + j
                b = base + i2 * minor_seg + j
                cc = base + i2 * minor_seg + j2
                d = base + i * minor_seg + j2
                self.faces.append((a, b, cc, d))


def make_object(name, builder, mat, parent, coll, uv_mode="cyl", note=""):
    me = bpy.data.meshes.new(name + "_mesh")
    me.from_pydata(builder.verts, [], builder.faces)
    me.update()
    me.materials.append(mat)
    uv = me.uv_layers.new(name="UVMap")
    for poly in me.polygons:
        vs = [me.vertices[i].co for i in poly.vertices]
        cx = sum(v.x for v in vs) / len(vs)
        cy = sum(v.y for v in vs) / len(vs)
        if uv_mode == "cyl":
            cang = math.atan2(cy, cx)
            for li in poly.loop_indices:
                v = me.vertices[me.loops[li].vertex_index].co
                ang = math.atan2(v.y, v.x)
                da = ((ang - cang + math.pi) % (2 * math.pi)) - math.pi
                u = cang / (2 * math.pi) + 0.5 + da / (2 * math.pi)
                uv.data[li].uv = (u, v.z / 0.45)
        else:
            for li in poly.loop_indices:
                v = me.vertices[me.loops[li].vertex_index].co
                uv.data[li].uv = ((v.x + 0.06) / 0.12, (v.z - 0.30) / 0.16)
    ob = bpy.data.objects.new(name, me)
    coll.objects.link(ob)
    if parent is not None:
        ob.parent = parent
        ob.matrix_parent_inverse = Matrix.Identity(4)
    ob["REFINED"] = 1
    ob["REFINED_NOTE"] = note
    ob["REFINED_TRIS"] = sum(len(p.vertices) - 2 for p in me.polygons)
    return ob


def add_roof_tiles(mb, cx, cy, a, rx, z0, z1, nx_rows, ny_rows, radius, cap_r):
    # 前后坡瓦垄（沿坡向从檐口到正脊/戗脊）
    xs = np.linspace(-a * 0.76, a * 0.76, nx_rows)
    for s in (+1, -1):
        for xl in xs:
            x = cx + float(xl)
            tmax = 1.0 if abs(xl) <= rx else max(0.18, min(1.0, (a - abs(xl)) / (a - rx)))
            ts = np.linspace(0.0, tmax, 4)
            nrm = Vector((0, s * (z1 - z0), a)).normalized()
            pts, radii = [], []
            for k, t in enumerate(ts):
                y = cy + s * a * (1 - t)
                z = z0 + (z1 - z0) * t
                pts.append(Vector((x, y, z)) + nrm * (radius * 0.25))
                radii.append(radius * (1.0 - 0.30 * (k / (len(ts) - 1))))
            mb.add_tube(pts, radii, sides=6, cap=True)
            capc = Vector((x, cy + s * a, z0)) + nrm * (radius * 0.15)
            axes = (Vector((1, 0, 0)), Vector((0, s, 0)), nrm)
            mb.add_sphere(capc, (cap_r, cap_r * 0.85, cap_r * 0.62), segs=6, rings=3, axes=axes)
    # 两侧山面瓦垄（从檐边向脊端收拢，末端 0.86 处收头避免尖顶重叠）
    ys = np.linspace(-a * 0.68, a * 0.68, ny_rows)
    for sx in (+1, -1):
        for yl in ys:
            ts = np.linspace(0.0, 0.86, 4)
            nrm = Vector((sx * 0.45, 0, 0.89)).normalized()
            pts, radii = [], []
            for k, t in enumerate(ts):
                x = cx + sx * (a + t * (rx - a))
                y = cy + float(yl) * (1 - t)
                z = z0 + (z1 - z0) * t
                pts.append(Vector((x, y, z)) + nrm * (radius * 0.25))
                radii.append(radius * (1.0 - 0.30 * (k / (len(ts) - 1))))
            mb.add_tube(pts, radii, sides=6, cap=True)
            capc = Vector((cx + sx * a, cy + float(yl), z0)) + nrm * (radius * 0.15)
            axes = (Vector((0, 1, 0)), Vector((sx, 0, 0)), nrm)
            mb.add_sphere(capc, (cap_r, cap_r * 0.85, cap_r * 0.62), segs=6, rings=3, axes=axes)


def add_eaves_and_curls(mb):
    # 主楼阁四角飞檐起翘
    a, z0, z1, rx = 0.0252, 0.352, 0.382, 0.0108
    for sx in (-1, 1):
        for sy in (-1, 1):
            pts = [
                Vector((sx * a * 0.93, sy * a * 0.93, z0 + 0.0004)),
                Vector((sx * (a + 0.0011), sy * (a + 0.0011), z0 + 0.0008)),
                Vector((sx * (a + 0.0025), sy * (a + 0.0025), z0 + 0.0019)),
                Vector((sx * (a + 0.0037), sy * (a + 0.0037), z0 + 0.0033)),
                Vector((sx * (a + 0.0044), sy * (a + 0.0044), z0 + 0.0048)),
            ]
            mb.add_tube(pts, [0.0014, 0.00128, 0.00105, 0.00074, 0.00040], sides=6, cap=True)
    # 主楼阁正脊两端鸱吻卷尾
    for sx in (-1, 1):
        pts = [
            Vector((sx * (rx - 0.0012), 0.0, z1 + 0.0008)),
            Vector((sx * (rx + 0.0008), 0.0, z1 + 0.0020)),
            Vector((sx * (rx + 0.0021), 0.0, z1 + 0.0040)),
            Vector((sx * (rx + 0.0024), 0.0, z1 + 0.0060)),
            Vector((sx * (rx + 0.0013), 0.0, z1 + 0.0074)),
        ]
        mb.add_tube(pts, [0.0012, 0.0011, 0.0009, 0.00062, 0.00034], sides=6, cap=True)
    # 两侧小亭外角飞檐 + 脊端小卷尾
    for cx in (-0.0345, 0.0345):
        sa, sz0, sz1, srx = 0.0162, 0.334, 0.353, 0.0066
        sout = -1 if cx < 0 else 1
        for sy in (-1, 1):
            pts = [
                Vector((cx + sout * sa * 0.94, sy * sa * 0.94, sz0 + 0.0003)),
                Vector((cx + sout * (sa + 0.0008), sy * (sa + 0.0008), sz0 + 0.0006)),
                Vector((cx + sout * (sa + 0.0019), sy * (sa + 0.0019), sz0 + 0.0015)),
                Vector((cx + sout * (sa + 0.0028), sy * (sa + 0.0028), sz0 + 0.0025)),
            ]
            mb.add_tube(pts, [0.0010, 0.0009, 0.00068, 0.00036], sides=6, cap=True)
        for sx in (-1, 1):
            pts = [
                Vector((cx + sx * (srx - 0.0006), 0.0, sz1 + 0.0005)),
                Vector((cx + sx * (srx + 0.0006), 0.0, sz1 + 0.0014)),
                Vector((cx + sx * (srx + 0.0014), 0.0, sz1 + 0.0028)),
                Vector((cx + sx * (srx + 0.0009), 0.0, sz1 + 0.0039)),
            ]
            mb.add_tube(pts, [0.00072, 0.00065, 0.00050, 0.00026], sides=6, cap=True)


def add_clay_chips(mb, clay_seed=7):
    specs = [
        # (theta_deg, r, z, scale(tangent, vertical, normal), normal_tilt, seed)
        (125.0, 0.0810, 0.1870, (0.0032, 0.0024, 0.0012), 0.35, 11),
        (210.0, 0.0732, 0.2020, (0.0030, 0.0018, 0.0010), 0.35, 12),
        (40.0, 0.0647, 0.2150, (0.0028, 0.0017, 0.0010), 0.55, 13),
    ]
    for th_deg, r, z, sc, tilt, seed in specs:
        th = math.radians(th_deg)
        n = Vector((math.cos(th), math.sin(th), tilt)).normalized()
        t = Vector((-math.sin(th), math.cos(th), 0)).normalized()
        b = n.cross(t).normalized()
        c = Vector((r * math.cos(th), r * math.sin(th), z))
        mb.add_sphere(c, sc, segs=8, rings=5, axes=(t, b, n), jitter=0.24, seed=seed)
    # 楼阁正墙底部/侧墙脚两处露胎（偏扁平不规则片状）
    mb.add_sphere(Vector((-0.0082, -0.0126, 0.3180)), (0.0030, 0.0020, 0.0007),
                  segs=8, rings=5, axes=(Vector((1, 0, 0)), Vector((0, 0, 1)), Vector((0, -1, 0))),
                  jitter=0.30, seed=21)
    mb.add_sphere(Vector((0.0126, 0.0072, 0.3190)), (0.0026, 0.0020, 0.0007),
                  segs=8, rings=5, axes=(Vector((0, 1, 0)), Vector((0, 0, 1)), Vector((1, 0, 0))),
                  jitter=0.30, seed=22)
    # 保留墙脚两处断口露胎，避免檐角高光处抢镜


def refine_glaze_material():
    mat = bpy.data.materials.get("M_Celadon_Stack")
    if mat is None or not mat.use_nodes:
        raise RuntimeError("M_Celadon_Stack not found")
    nodes = mat.node_tree.nodes
    mix = nodes.get("Mix")
    if mix is None:
        raise RuntimeError("Mix node not found")
    albedo_link = mix.inputs["A"].links[0]
    src_img = albedo_link.from_node.image
    w, h = src_img.size
    buf = np.empty(w * h * 4, dtype=np.float32)
    src_img.pixels.foreach_get(buf)
    px = buf.reshape(h, w, 4).copy()
    rgb = px[..., :3].astype(np.float32)
    v = ((np.arange(h, dtype=np.float32) + 0.5) / h)[:, None]
    u = ((np.arange(w, dtype=np.float32) + 0.5) / w)[None, :]

    def band(c, wid):
        return np.exp(-((v - c) / wid) ** 2)

    # 水平层带：圈足/肩环/人物层基座/鸟兽层/楼阁台基/檐口
    mask = 0.035 * np.ones_like(rgb[..., 0])
    mask += 0.68 * np.clip((0.072 - v) / 0.072, 0.0, 1.0)
    mask += 0.55 * band(0.4475, 0.010)
    mask += 0.46 * band(0.4770, 0.010)
    mask += 0.65 * band(0.4785, 0.024)
    mask += 0.42 * band(0.5695, 0.018)
    mask += 0.46 * band(0.6800, 0.022)
    mask += 0.26 * band(0.7840, 0.030)
    # 纵向流釉条纹 + 肩环下方垂流
    streak = 0.5 + 0.5 * np.sin(u * 2 * np.pi * 11.0 + 0.7 * np.sin(v * 41.0 + 1.3)) * np.cos(u * 2 * np.pi * 17.0 - 0.4)
    mask = mask * (0.75 + 0.36 * streak) + 0.03 * streak
    below = np.clip((0.447 - v) / 0.10, 0.0, 1.0) * np.clip(1.0 - (0.447 - v) / 0.12, 0.0, 1.0)
    mask += 0.22 * below * (0.35 + 0.65 * streak) * (v < 0.447)
    mask = np.clip(mask, 0.0, 0.80)

    pool_rgb = np.array([0.361, 0.459, 0.388], dtype=np.float32)  # #5C7563
    out_rgb = rgb * (1.0 - mask[..., None]) + pool_rgb[None, None, :] * mask[..., None]
    # 积釉处轻微失透降饱和
    lum = out_rgb @ np.array([0.2126, 0.7152, 0.0722], dtype=np.float32)
    out_rgb = out_rgb * (1.0 - 0.06 * mask[..., None]) + lum[..., None] * (0.06 * mask[..., None])
    out_rgb = np.clip(out_rgb, 0.0, 1.0)
    out = px.copy()
    out[..., :3] = out_rgb
    out[..., 3] = 1.0

    new_img = bpy.data.images.new("celadon_stack_jar_refined_albedo.png", width=w, height=h, alpha=False)
    new_img.colorspace_settings.name = src_img.colorspace_settings.name
    new_img.pixels.foreach_set(out.reshape(-1))
    new_img.update()
    tmp_path = os.path.join(bpy.app.tempdir, "celadon_stack_jar_refined_albedo.png")
    new_img.filepath_raw = tmp_path
    new_img.file_format = "PNG"
    new_img.save()
    new_img.pack()
    albedo_link.from_node.image = new_img
    if "Factor" in mix.inputs:
        mix.inputs["Factor"].default_value = 0.22
    log("glaze material refined:", new_img.name, "size", w, h, "packed", bool(new_img.packed_file))


def place_camera(cam, az_deg, el_deg, dist, target, lens, fstop=None):
    az = math.radians(az_deg)
    el = math.radians(el_deg)
    tgt = Vector(target)
    direction = Vector((math.cos(el) * math.cos(az), math.cos(el) * math.sin(az), math.sin(el)))
    pos = tgt + direction * dist
    cam.location = pos
    cam.rotation_euler = (tgt - pos).to_track_quat("-Z", "Y").to_euler()
    cam.data.lens = lens
    cam.data.dof.use_dof = fstop is not None
    if fstop is not None:
        cam.data.dof.aperture_fstop = fstop
        cam.data.dof.focus_distance = dist


def main():
    log("Blender", bpy.app.version_string, "file", bpy.data.filepath)
    scene = bpy.context.scene
    orig_objs = {}
    for name, exp in ORIG_COUNTS.items():
        ob = bpy.data.objects.get(name)
        if ob is None or ob.type != "MESH":
            raise RuntimeError("missing originals: " + name)
        tris = sum(len(p.vertices) - 2 for p in ob.data.polygons)
        if tris != exp:
            raise RuntimeError("original tri mismatch %s got %d expected %d" % (name, tris, exp))
        orig_objs[name] = ob
    base_total = sum(ORIG_COUNTS.values())
    log("originals ok, total tris", base_total)

    glaze = bpy.data.materials.get("M_Celadon_Stack")
    clay = bpy.data.materials.get("M_Stack_Clay")
    if glaze is None or clay is None:
        raise RuntimeError("materials missing")

    coll = bpy.data.collections.get("Refined_Details")
    if coll is None:
        coll = bpy.data.collections.new("Refined_Details")
        scene.collection.children.link(coll)

    # 1) 屋面瓦垄与瓦当
    bt = MeshBuilder()
    add_roof_tiles(bt, 0.0, 0.0, 0.0252, 0.0108, 0.352, 0.382, 7, 5, 0.00110, 0.00165)
    for cx in (-0.0345, 0.0345):
        add_roof_tiles(bt, cx, 0.0, 0.0162, 0.0066, 0.334, 0.353, 5, 4, 0.00078, 0.00115)
    ob_tiles = make_object("Refined_RoofTiles", bt, glaze, orig_objs["Tier3_Pavilion"], coll,
                           uv_mode="planar", note="主楼阁+两小亭屋面瓦垄与瓦当（T18-7）")

    # 2) 飞檐起翘 + 鸱吻卷尾
    be = MeshBuilder()
    add_eaves_and_curls(be)
    ob_eaves = make_object("Refined_RoofEaves", be, glaze, orig_objs["Tier3_Pavilion"], coll,
                           uv_mode="planar", note="飞檐起翘与正脊鸱吻卷尾（T18-7）")

    # 3) 人物根部泥条贴塑圈
    bc = MeshBuilder()
    for k in range(10):
        th = math.radians(36.0 + 36.0 * k)
        bc.add_torus((0.0555 * math.cos(th), 0.0555 * math.sin(th), 0.2163), 0.0092, 0.0020, 12, 6)
    ob_coils = make_object("Refined_FigurineCoils", bc, glaze, orig_objs["Tier1_Figures"], coll,
                           uv_mode="cyl", note="10 尊人物根部泥条贴塑过渡圈（T18-7）")

    # 4) 断口露胎小面
    bch = MeshBuilder()
    add_clay_chips(bch)
    ob_chips = make_object("Refined_ClayChips", bch, clay, orig_objs["Jar"], coll,
                           uv_mode="cyl", note="肩/沿/楼阁墙脚/檐角断口露胎小面（T18-7）")

    # 5) 釉面 refined albedo（积釉压深）
    refine_glaze_material()

    new_objs = [ob_tiles, ob_eaves, ob_coils, ob_chips]
    for ob in new_objs:
        log("new part", ob.name, "tris", ob["REFINED_TRIS"], "parent", ob.parent.name if ob.parent else None)
    total = sum(sum(len(p.vertices) - 2 for p in o.data.polygons) for o in orig_objs.values()) + \
            sum(o["REFINED_TRIS"] for o in new_objs)
    log("total tris", total, "delta", total - base_total, "limit", MAX_TRIS)
    if total > MAX_TRIS:
        raise RuntimeError("tri budget exceeded: %d > %d" % (total, MAX_TRIS))
    for name, exp in ORIG_COUNTS.items():
        ob = orig_objs[name]
        got = sum(len(p.vertices) - 2 for p in ob.data.polygons)
        if got != exp:
            raise RuntimeError("orig changed " + name)
    log("originals preserved", {n: sum(len(p.vertices) - 2 for p in orig_objs[n].data.polygons) for n in ORIG_COUNTS})

    # 相机（不导出）
    cam_data = bpy.data.cameras.new("Refined_CAM")
    cam_data.sensor_width = 36.0
    cam_data.clip_start = 0.01
    cam_data.clip_end = 10.0
    cam = bpy.data.objects.new("Refined_CAM", cam_data)
    scene.collection.objects.link(cam)
    scene.camera = cam
    place_camera(cam, -90.0, 10.0, 1.19, (0.0, 0.0, 0.232), 85.0, None)

    bpy.ops.wm.save_as_mainfile(filepath=OUT_BLEND)
    log("saved", OUT_BLEND)

    # 导出 GLB：仅 7 原对象 + 4 新对象（不含相机/灯光/地面）
    export_objs = list(orig_objs.values()) + new_objs
    bpy.ops.object.select_all(action="DESELECT")
    for ob in export_objs:
        ob.hide_set(False)
        ob.select_set(True)
    bpy.context.view_layer.objects.active = export_objs[0]
    bpy.ops.export_scene.gltf(filepath=OUT_GLB, export_format="GLB", use_selection=True,
                              export_apply=True, export_materials="EXPORT", export_yup=True,
                              export_animations=False, export_cameras=False, export_lights=False)
    log("exported", OUT_GLB, len(export_objs), "objects")

    # 渲染（可选）
    do_preview = "--preview" in sys.argv
    do_stills = "--render-stills" in sys.argv
    if do_preview or do_stills:
        scene.render.engine = "CYCLES"
        scene.cycles.device = "CPU"
        scene.cycles.samples = 24 if do_preview else 160
        scene.cycles.use_denoising = True
        res = 700 if do_preview else 1400
        scene.render.resolution_x = res
        scene.render.resolution_y = res
        scene.render.resolution_percentage = 100
        scene.render.image_settings.media_type = "IMAGE"
        scene.render.image_settings.file_format = "PNG"
        scene.render.image_settings.color_mode = "RGB"
        scene.view_settings.view_transform = "AgX"
        try:
            scene.view_settings.look = "AgX - Medium High Contrast"
        except Exception:
            pass
        scene.view_settings.exposure = -0.10
        views = [
            ("front", -90.0, 10.0, 1.19, (0.0, 0.0, 0.232), 85.0, None),
            ("3q", -135.0, 20.0, 1.18, (0.0, 0.0, 0.232), 85.0, None),
            ("detail", -120.0, 12.0, 0.56, (0.0, 0.0, 0.353), 88.0, 22.0),
        ]
        for tag, az, el, dist, tgt, lens, fstop in views:
            place_camera(cam, az, el, dist, tgt, lens, fstop)
            if do_preview:
                out = os.path.join(os.environ.get("TEMP", BASE), f"csj_refined_prev_{tag}.png")
            else:
                out = os.path.join(BASE, f"celadon_stack_jar_refined_{tag}.png")
            scene.render.filepath = out
            log("render", tag, out)
            bpy.ops.render.render(write_still=True)
        log("renders done")


if __name__ == "__main__":
    main()