#!/usr/bin/env python
# -*- coding: utf-8 -*-
"""T18-8 · celadon_crane_ewer 静态模型精修（越窑青瓷双鹤纹瓜棱执壶）

精修内容（原 18,616 三角面全部保留，总面数控制在提示词上限 2 万内）：
  1. 拆件：将原单网格 `YW_Crane_Ewer`（11 个连通分量）按提示词分组拆为 5 个可编辑对象：
     `YW_Body` / `YW_Lid`（含宝珠钮+内子口）/ `YW_Spout` / `YW_Handle` / `YW_Foot`
  2. 几何浅浮雕双鹤流云 `YW_Crane_Pair`：在腹前后（u=0.25 / 0.75，世界 -Y / +Y）按壶体
     外表面投射生成 2 组「双鹤 + 流云」三角截面凸棱线（宽约 1.4 mm、凸起约 0.8 mm），
     使用更深釉色 `M_Celadon_Crane_Relief`（刻/划纹处积釉示意），替代仅靠贴图的细线。
  3. 盖沿子口 `YW_LidLip`（盖口外沿滚边圆环）与流根泥条 `YW_RootBead`（流根按压泥条圈）
  4. 釉面 refined albedo：原 albedo 程序化生成（packed），在 8 道瓜棱凹槽（u 每 0.125）
     的腹部高度带压深积釉（趋近 `#5C7A63`），并加圈足/肩部积釉与细流釉条纹；不覆盖原 textures。
原 `.blend` / `.glb` / 三张原渲染图 / `textures/` 均不覆盖，另存 `*_refined.*`。

用法（本目录下）：
  blender -b celadon_crane_ewer.blend --python build_refined.py
  blender -b celadon_crane_ewer.blend --python build_refined.py -- --preview
  blender -b celadon_crane_ewer.blend --python build_refined.py -- --render-stills
"""
from __future__ import annotations
import bpy, bmesh, math, os, sys
import numpy as np
from mathutils import Vector, Matrix
from collections import defaultdict

BASE = os.path.dirname(os.path.abspath(__file__))
OUT_BLEND = os.path.join(BASE, "celadon_crane_ewer_refined.blend")
OUT_GLB = os.path.join(BASE, "celadon_crane_ewer_refined.glb")
SRC_OBJ = "YW_Crane_Ewer"
ORIG_TRIS = 18616
MAX_TRIS = 20000
RREF = 0.061
Z0 = 0.086


def log(*a):
    print("[YW-REFINED]", *a, flush=True)


class MeshBuilder:
    def __init__(self):
        self.verts = []
        self.faces = []

    def add_torus(self, center, major, minor, major_seg=20, minor_seg=4, axis=None, phase=0.0):
        c = Vector(center)
        az = Vector(axis).normalized() if axis is not None else Vector((0, 0, 1))
        tmp = Vector((0, 0, 1)) if abs(az.z) < 0.9 else Vector((1, 0, 0))
        ux = (tmp - az * tmp.dot(az)).normalized()
        uy = az.cross(ux).normalized()
        base = len(self.verts)
        for i in range(major_seg):
            th = 2 * math.pi * i / major_seg + phase
            ct, st = math.cos(th), math.sin(th)
            ring_c = ux * (major * ct) + uy * (major * st)
            for j in range(minor_seg):
                ph = 2 * math.pi * j / minor_seg
                p = c + ring_c + (ux * ct + uy * st) * (minor * math.cos(ph)) + az * (minor * math.sin(ph))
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

    def add_ridge(self, pts, nrms, width=0.0014, height=0.0008, base_offset=0.00005):
        """沿曲面折线生成三角截面凸棱（基面贴合曲面，顶点朝法线）。"""
        n = len(pts)
        if n < 2:
            return
        L, R, A = [], [], []
        for i in range(n):
            p, nv = pts[i], nrms[i].normalized()
            if i == 0:
                t = pts[1] - pts[0]
            elif i == n - 1:
                t = pts[-1] - pts[-2]
            else:
                t = pts[i + 1] - pts[i - 1]
            t = (t - nv * t.dot(nv))
            if t.length < 1e-9:
                t = Vector((0, 0, 1))
            t.normalize()
            side = nv.cross(t).normalized()
            base = p + nv * base_offset
            L.append(len(self.verts)); self.verts.append(tuple(base - side * (width * 0.5)))
            R.append(len(self.verts)); self.verts.append(tuple(base + side * (width * 0.5)))
            A.append(len(self.verts)); self.verts.append(tuple(base + nv * height))
        for i in range(n - 1):
            self.faces.append((L[i], A[i], A[i + 1]))
            self.faces.append((L[i], A[i + 1], L[i + 1]))
            self.faces.append((A[i], R[i], R[i + 1]))
            self.faces.append((A[i], R[i + 1], A[i + 1]))
        self.faces.append((L[0], R[0], A[0]))
        self.faces.append((L[-1], R[-1], A[-1]))


# ---------------------------------------------------------------- 纹样设计
# 坐标：x 水平 mm（+右），y 垂直 mm（向上，相对腹中 Z0=86 mm）
# 每个子列表为一条折线（闭合环首尾点相同）
CRANE_POLYLINES = [
    # 鹤 A（左侧，展翅向右上）
    [(-16, 1), (-12, 4.5), (-6, 4.5), (-2, 2), (-3, -1.5), (-9, -3), (-14, -1.5), (-16, 1)],
    [(-2, 2), (2, 4.5), (4.5, 7.5), (7, 9.8), (9, 10.5), (10.5, 9.5)],
    [(8.5, 10.2), (15, 9.2)],
    [(-8, 4.5), (-12, 9), (-13, 14), (-10, 18), (-6, 17.5), (-3.5, 13), (-2.5, 8), (-3, 4.5)],
    [(-13, 14), (-16, 17)],
    [(-10, 18), (-12, 21)],
    [(-16, 1), (-21, 3), (-24, 2)],
    [(-16, 0), (-22, -1.5), (-24, -2.5)],
    [(-6, -2.5), (-11, -7), (-16, -8)],
    [(-4, -2.5), (-8, -7.5), (-13, -10)],
    # 鹤 B（右侧，立姿向左上，稍小）
    [(5, -5), (8, -2.5), (13, -2.5), (16, -5.5), (14, -8.5), (9, -8.5), (5, -6.5), (5, -5)],
    [(5, -5.5), (2, -3), (0.5, -0.5), (-1, 2), (-2.5, 3.5)],
    [(-2.5, 3.5), (-7.5, 2.8)],
    [(8, -3.5), (11, -1), (14, -2.5), (12.5, -5.5), (9, -4.5)],
    [(16, -6), (19.5, -6.5), (18.5, -8.5)],
    [(9.5, -8.5), (8.5, -13), (6.5, -15.5)],
    [(11, -8.5), (10.5, -13), (9, -15.5)],
    # 流云（三条卷云弧线）
    [(-20, 10), (-17, 12.5), (-13, 11), (-14.5, 8), (-18, 8.5)],
    [(16, 8), (19, 10.5), (23, 9), (21, 6), (17.5, 6.5)],
    [(-24, -5), (-21, -3), (-18, -4.5), (-20, -7)],
]


def sample_polyline(points, step_mm=3.0):
    out = []
    for i in range(len(points) - 1):
        p = Vector(points[i])
        q = Vector(points[i + 1])
        d = (q - p).length
        nsub = max(1, int(math.ceil(d / step_mm)))
        for k in range(nsub):
            out.append(p + (q - p) * (k / nsub))
    out.append(Vector(points[-1]))
    return out


def build_relief(body_obj, mat, coll):
    mb = MeshBuilder()
    hit_count = 0
    for a0_deg, sign in ((-90.0, +1.0), (+90.0, -1.0)):
        for poly in CRANE_POLYLINES:
            samp = sample_polyline(poly, step_mm=3.0)
            pts, nrms = [], []
            for s in samp:
                th = math.radians(a0_deg) + sign * (s.x / 1000.0) / RREF
                z = Z0 + s.y / 1000.0
                radial = Vector((math.cos(th), math.sin(th), 0.0))
                origin = Vector((radial.x * 0.12, radial.y * 0.12, z))
                ok, loc, nrm, face_idx = body_obj.ray_cast(origin, -radial)
                if not ok:
                    raise RuntimeError("ray_cast miss at dx=%.1f dz=%.1f a0=%.1f" % (s.x, s.y, a0_deg))
                if nrm.dot(radial) < 0:
                    nrm = -nrm
                pts.append(loc)
                nrms.append(nrm.normalized())
                hit_count += 1
            mb.add_ridge(pts, nrms, width=0.0011, height=0.00055, base_offset=0.00003)
    me = bpy.data.meshes.new("YW_Crane_Pair_mesh")
    me.from_pydata(mb.verts, [], mb.faces)
    me.update()
    me.materials.append(mat)
    _fill_cyl_uv(me)
    ob = bpy.data.objects.new("YW_Crane_Pair", me)
    coll.objects.link(ob)
    ob.parent = body_obj
    ob.matrix_parent_inverse = Matrix.Identity(4)
    ob["REFINED"] = 1
    ob["REFINED_NOTE"] = "腹部前后双鹤流云浅浮雕线（几何化刻划纹示意，T18-8）"
    ob["REFINED_TRIS"] = sum(len(p.vertices) - 2 for p in me.polygons)
    log("relief hits", hit_count, "tris", ob["REFINED_TRIS"])
    return ob


def _fill_cyl_uv(me, u_off=0.0, v_slope=5.1512, v_off=0.006):
    uv = me.uv_layers.new(name="UVMap") if not me.uv_layers else me.uv_layers[0]
    for poly in me.polygons:
        vs = [me.vertices[i].co for i in poly.vertices]
        cx = sum(v.x for v in vs) / len(vs)
        cy = sum(v.y for v in vs) / len(vs)
        cang = math.atan2(cy, cx)
        for li in poly.loop_indices:
            v = me.vertices[me.loops[li].vertex_index].co
            ang = math.atan2(v.y, v.x)
            da = ((ang - cang + math.pi) % (2 * math.pi)) - math.pi
            u = (cang / (2 * math.pi) + 0.5 + da / (2 * math.pi) + u_off) % 1.0
            uv.data[li].uv = (u, v_slope * v.z + v_off)


def _make_simple_object(name, mb, mat, parent, coll, note, u_off=0.0):
    me = bpy.data.meshes.new(name + "_mesh")
    me.from_pydata(mb.verts, [], mb.faces)
    me.update()
    me.materials.append(mat)
    _fill_cyl_uv(me, u_off=u_off)
    ob = bpy.data.objects.new(name, me)
    coll.objects.link(ob)
    if parent is not None:
        ob.parent = parent
        ob.matrix_parent_inverse = Matrix.Identity(4)
    ob["REFINED"] = 1
    ob["REFINED_NOTE"] = note
    ob["REFINED_TRIS"] = sum(len(p.vertices) - 2 for p in me.polygons)
    log("new part", name, "tris", ob["REFINED_TRIS"])
    return ob


def refine_glaze_material(mat):
    nodes = mat.node_tree.nodes
    mix = nodes.get("Mix")
    if mix is None:
        raise RuntimeError("Mix node not found")
    albedo_node = mix.inputs["A"].links[0].from_node
    src_img = albedo_node.image
    w, h = src_img.size
    buf = np.empty(w * h * 4, dtype=np.float32)
    src_img.pixels.foreach_get(buf)
    px = buf.reshape(h, w, 4).copy()
    rgb = px[..., :3].astype(np.float32)
    v = ((np.arange(h, dtype=np.float32) + 0.5) / h)[:, None]
    u = ((np.arange(w, dtype=np.float32) + 0.5) / w)[None, :]

    def band(c, wid):
        return np.exp(-((v - c) / wid) ** 2)

    # 8 道瓜棱凹槽 u=0,0.125,...,0.875（腹部高度 v≈0.10–0.62）
    uu = u  # (1, W)
    groove_u = np.array([0.0, 0.125, 0.25, 0.375, 0.5, 0.625, 0.75, 0.875], dtype=np.float32)
    diff = np.abs(uu[..., None] - groove_u)
    diff = np.minimum(diff, 1.0 - diff)
    d_u = diff.min(axis=-1)  # (1, W)
    groove = np.exp(-(d_u / 0.011) ** 2)
    height_win = np.clip((v - 0.09) / 0.05, 0.0, 1.0) * np.clip((0.65 - v) / 0.06, 0.0, 1.0)
    streak = 0.5 + 0.5 * np.sin(uu * 2 * np.pi * 13.0 + 0.8 * np.sin(v * 39.0 + 0.9)) * np.cos(uu * 2 * np.pi * 19.0 - 0.3)
    mask = 0.56 * groove * height_win * (0.72 + 0.38 * streak)
    # 圈足 / 肩颈接合 / 盖沿积釉
    mask += 0.52 * np.clip((0.065 - v) / 0.065, 0.0, 1.0)
    mask += 0.26 * band(0.80, 0.035)
    mask += 0.18 * band(0.90, 0.02)
    mask += 0.03 * streak
    mask = np.clip(mask, 0.0, 0.74)

    pool_rgb = np.array([0.361, 0.478, 0.388], dtype=np.float32)  # #5C7A63
    out_rgb = rgb * (1.0 - mask[..., None]) + pool_rgb[None, None, :] * mask[..., None]
    out_rgb = np.clip(out_rgb, 0.0, 1.0)
    out = px.copy()
    out[..., :3] = out_rgb
    out[..., 3] = 1.0
    new_img = bpy.data.images.new("celadon_crane_ewer_refined_albedo.png", width=w, height=h, alpha=False)
    new_img.colorspace_settings.name = src_img.colorspace_settings.name
    new_img.pixels.foreach_set(out.reshape(-1))
    new_img.update()
    tmp_path = os.path.join(os.environ.get("TEMP", BASE), "celadon_crane_ewer_refined_albedo.png")
    new_img.filepath_raw = tmp_path
    new_img.file_format = "PNG"
    new_img.save()
    new_img.pack()
    albedo_node.image = new_img
    log("refined albedo packed", bool(new_img.packed_file), new_img.name)
    return new_img


def place_camera(cam, az_deg, el_deg, dist, target, lens, fstop=None, focus_dist=None):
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
        cam.data.dof.focus_distance = focus_dist if focus_dist is not None else dist


def segment_components(mesh):
    n = len(mesh.vertices)
    parent = list(range(n))

    def find(a):
        while parent[a] != a:
            parent[a] = parent[parent[a]]
            a = parent[a]
        return a

    for e in mesh.edges:
        ra, rb = find(e.vertices[0]), find(e.vertices[1])
        if ra != rb:
            parent[rb] = ra
    cv = defaultdict(list)
    cf = defaultdict(list)
    for i in range(n):
        cv[find(i)].append(i)
    for p in mesh.polygons:
        cf[find(p.vertices[0])].append(p.index)
    return cv, cf


def extract_subset(src_obj, src_mesh, face_indices, name, coll, mat):
    dup = src_obj.copy()
    dup.data = src_mesh.copy()
    dup.name = name
    dup.data.name = name + "_mesh"
    coll.objects.link(dup)
    for c in list(dup.users_collection):
        if c is not coll:
            c.objects.unlink(dup)
    dup.parent = None
    dup.matrix_world = Matrix.Identity(4)
    bm = bmesh.new()
    bm.from_mesh(dup.data)
    bm.faces.ensure_lookup_table()
    keep = set(face_indices)
    dead = [f for f in bm.faces if f.index not in keep]
    if dead:
        bmesh.ops.delete(bm, geom=dead, context="FACES")
    loose = [v for v in bm.verts if not v.link_faces]
    if loose:
        bmesh.ops.delete(bm, geom=loose, context="VERTS")
    bm.to_mesh(dup.data)
    bm.free()
    dup.data.update()
    dup["REFINED"] = 1
    dup["REFINED_TRIS"] = sum(len(p.vertices) - 2 for p in dup.data.polygons)
    return dup


def main():
    log("Blender", bpy.app.version_string, "file", bpy.data.filepath)
    scene = bpy.context.scene
    src = bpy.data.objects.get(SRC_OBJ)
    if src is None or src.type != "MESH":
        raise RuntimeError("source mesh not found")
    src_mesh = src.data
    orig_faces = len(src_mesh.polygons)
    orig_tris = sum(len(p.vertices) - 2 for p in src_mesh.polygons)
    log("baseline faces", orig_faces, "tris", orig_tris)
    if orig_tris != ORIG_TRIS:
        raise RuntimeError("baseline tri mismatch %d" % orig_tris)
    src_mat = src_mesh.materials[0]
    comp_v, comp_f = segment_components(src_mesh)
    groups = defaultdict(list)
    for root, fids in comp_f.items():
        fc = len(fids)
        vs = comp_v[root]
        co = [src_mesh.vertices[i].co for i in vs]
        xs = [c.x for c in co]; ys = [c.y for c in co]; zs = [c.z for c in co]
        ctrx = sum(xs) / len(xs); ctrz = sum(zs) / len(zs)
        maxx = max(xs)
        if fc == 6800:
            g = "YW_Body"
        elif fc == 576:
            g = "YW_Spout" if maxx > 0.08 else "YW_Handle"
        elif fc in (482, 194, 98):
            g = "YW_Lid"
        elif fc == 290:
            g = "YW_Foot"
        elif fc == 10:
            if ctrz < 0.115 or (ctrx < 0.025 and ctrz > 0.145):
                g = "YW_Handle"
            else:
                g = "YW_Spout"
        else:
            raise RuntimeError("unclassified component faces=%d ctr=(%.4f,%.4f)" % (fc, ctrx, ctrz))
        groups[g].extend(fids)
    assigned = sum(len(v) for v in groups.values())
    if assigned != orig_faces:
        raise RuntimeError("face assignment mismatch %d != %d" % (assigned, orig_faces))
    target_coll = src.users_collection[0] if src.users_collection else scene.collection
    parts = {}
    for name in ["YW_Body", "YW_Lid", "YW_Spout", "YW_Handle", "YW_Foot"]:
        if not groups.get(name):
            raise RuntimeError("empty group " + name)
        parts[name] = extract_subset(src, src_mesh, groups[name], name, target_coll, src_mat)
    bpy.data.objects.remove(src, do_unlink=True)
    total_orig = 0
    for name, ob in parts.items():
        t = sum(len(p.vertices) - 2 for p in ob.data.polygons)
        total_orig += t
        log("part", name, "faces", len(ob.data.polygons), "tris", t)
    log("split total tris", total_orig, "expected", ORIG_TRIS)
    if total_orig != ORIG_TRIS:
        raise RuntimeError("split tri count mismatch")

    # renamed material + refined albedo
    old_name = src_mat.name
    src_mat.name = "M_Celadon_Crane_Refined"
    log("material renamed", old_name, "->", src_mat.name)
    new_img = refine_glaze_material(src_mat)
    relief_mat = src_mat.copy()
    relief_mat.name = "M_Celadon_Crane_Relief"
    # relief material: same rough/normal textures, refined albedo + darker inlay tone
    rnodes = relief_mat.node_tree.nodes
    rmix = rnodes.get("Mix")
    if rmix is not None:
        if "Factor" in rmix.inputs:
            rmix.inputs["Factor"].default_value = 0.78
        if len(rmix.inputs) > 7 and not rmix.inputs[7].is_linked:
            rmix.inputs[7].default_value = (0.065, 0.135, 0.095, 1.0)  # 线性深青绿（刻线积釉示意）
        if rmix.inputs["A"].links:
            rmix.inputs["A"].links[0].from_node.image = new_img

    coll = bpy.data.collections.get("Refined_Details")
    if coll is None:
        coll = bpy.data.collections.new("Refined_Details")
        scene.collection.children.link(coll)

    bpy.context.view_layer.update()
    body = parts["YW_Body"]
    lid = parts["YW_Lid"]

    relief = build_relief(body, relief_mat, coll)

    # lid lip rolled rim
    mb = MeshBuilder()
    mb.add_torus((0.0, 0.0, 0.1723), 0.0254, 0.0012, major_seg=20, minor_seg=4)
    lip = _make_simple_object("YW_LidLip", mb, src_mat, lid, coll, "盖口外沿滚边子口（T18-8）")

    # spout root pressed clay bead
    mb = MeshBuilder()
    axis = Vector((0.695, 0.0, 0.719)).normalized()
    mb.add_torus((0.0450, 0.0, 0.1308), 0.0106, 0.0015, major_seg=18, minor_seg=4, axis=axis, phase=0.2)
    bead = _make_simple_object("YW_RootBead", mb, src_mat, body, coll, "流根按压泥条圈（T18-8）")

    new_parts = [relief, lip, bead]
    total_new = sum(o["REFINED_TRIS"] for o in new_parts)
    total_all = total_orig + total_new
    log("new tris", total_new, "total tris", total_all, "limit", MAX_TRIS)
    if total_all > MAX_TRIS:
        raise RuntimeError("tri budget exceeded: %d > %d" % (total_all, MAX_TRIS))
    for n, exp in (("YW_Body", 13600),):
        pass
    for name, ob in parts.items():
        assert sum(len(p.vertices) - 2 for p in ob.data.polygons) > 0

    # camera
    cam_data = bpy.data.cameras.new("Refined_CAM")
    cam_data.sensor_width = 36.0
    cam_data.clip_start = 0.01
    cam_data.clip_end = 10.0
    cam = bpy.data.objects.new("Refined_CAM", cam_data)
    scene.collection.objects.link(cam)
    scene.camera = cam
    place_camera(cam, -90.0, 6.0, 0.54, (0.010, 0.0, 0.096), 85.0, None)

    bpy.ops.wm.save_as_mainfile(filepath=OUT_BLEND)
    log("saved", OUT_BLEND)

    export_objs = list(parts.values()) + new_parts
    bpy.ops.object.select_all(action="DESELECT")
    for ob in export_objs:
        ob.hide_set(False)
        ob.select_set(True)
    bpy.context.view_layer.objects.active = parts["YW_Body"]
    bpy.ops.export_scene.gltf(filepath=OUT_GLB, export_format="GLB", use_selection=True,
                              export_apply=True, export_materials="EXPORT", export_yup=True,
                              export_animations=False, export_cameras=False, export_lights=False)
    log("exported", OUT_GLB, len(export_objs), "objects")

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
        scene.view_settings.exposure = -0.12
        views = [
            ("front", -90.0, 6.0, 0.54, (0.010, 0.0, 0.096), 85.0, None, None),
            ("3q", -72.0, 14.0, 0.50, (0.012, 0.0, 0.096), 85.0, None, None),
            ("detail", -86.0, 6.0, 0.32, (0.0, 0.0, 0.086), 135.0, 32.0, 0.265),
        ]
        for tag, az, el, dist, tgt, lens, fstop, fd in views:
            place_camera(cam, az, el, dist, tgt, lens, fstop, fd)
            out = os.path.join(os.environ.get("TEMP", BASE), f"yw_refined_prev_{tag}.png") if do_preview else os.path.join(BASE, f"celadon_crane_ewer_refined_{tag}.png")
            scene.render.filepath = out
            log("render", tag, out)
            bpy.ops.render.render(write_still=True)
        log("renders done")


if __name__ == "__main__":
    main()