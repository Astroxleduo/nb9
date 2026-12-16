#!/usr/bin/env python
# -*- coding: utf-8 -*-
"""T18-9 · changsha_ewer 静态模型精修（长沙窑青釉点彩执壶）

精修内容（原 27,204 三角面全部保留，不增面也不减面）：
  1. 拆件：原单网格 `CS_Changsha_Ewer`（13 个连通分量）按提示词分组拆为 6 个可编辑对象：
     `CS_Body` / `CS_Foot` / `CS_Spout` / `CS_Handle` / `CS_Lug_Front` / `CS_Lug_Back`
     （Rim/Neck 与 Body 为连续水密表面，不破坏拓扑强拆，README 记录）
  2. 多棱流棱线：`CS_Spout` 的 98 面改为平直着色（flat shading），在不加面的前提下
     让八角短流的八道棱线在渲染中读得出来（原 smooth shading 下几乎像圆管）
  3. 釉下彩重绘：由原 2048² albedo 程序化生成 packed refined albedo（不覆盖原 textures）：
     先以局部大半径模糊背景修复原散点/团花区域，再在腹前/后（u=0.25 / 0.75）各绘一组
     「褐彩鱼藻纹」——侧身游鱼（身、尾、背/腹/胸鳍、眼、鳃、鳞纹）+ 两侧水藻/水波弧线/气泡，
     笔触柔边 + 淡晕散模拟釉下彩（#6B4326），替换原偏散的圆点团花。
原 `.blend` / `.glb` / 三张原渲染图 / `textures/` 均不覆盖，另存 `*_refined.*`。
注：提示词历史三角面上限 1.5 万，原首版已为 27,204 面；本轮按「不删面、不减面」约束保持
    27,204 面不变并在 README 如实说明。

用法（本目录下）：
  blender -b changsha_ewer.blend --python build_refined.py
  blender -b changsha_ewer.blend --python build_refined.py -- --preview
  blender -b changsha_ewer.blend --python build_refined.py -- --render-stills
"""
from __future__ import annotations
import bpy, bmesh, math, os, sys
import numpy as np
from mathutils import Vector, Matrix
from collections import defaultdict

BASE = os.path.dirname(os.path.abspath(__file__))
OUT_BLEND = os.path.join(BASE, "changsha_ewer_refined.blend")
OUT_GLB = os.path.join(BASE, "changsha_ewer_refined.glb")
SRC_OBJ = "CS_Changsha_Ewer"
ORIG_FACES = 13480
ORIG_TRIS = 27204
SX = 0.068   # 纹样局部 1 单位 -> du（对 0.44 m 周长约 3.0 cm 横向）
SY = 0.072   # 纹样局部 1 单位 -> dv（对 0.216 m 高度约 1.6 cm 纵向）


def log(*a):
    print("[CSW-REFINED]", *a, flush=True)


def box_blur(a, r):
    """可分离盒式模糊（numpy，支持 2D 灰度或 3D RGB）。"""
    squeeze = (a.ndim == 2)
    if squeeze:
        a = a[..., None]
    a = a.astype(np.float32)
    pad = np.pad(a, ((r, r), (r, r), (0, 0)), mode="edge")
    cs = np.cumsum(pad, axis=0, dtype=np.float64)
    cs = np.pad(cs, ((1, 0), (0, 0), (0, 0)), mode="constant")
    out = (cs[2 * r + 1:, :, :] - cs[:-2 * r - 1, :, :]) / float(2 * r + 1)
    cs = np.cumsum(out, axis=1, dtype=np.float64)
    cs = np.pad(cs, ((0, 0), (1, 0), (0, 0)), mode="constant")
    out = (cs[:, 2 * r + 1:, :] - cs[:, :-2 * r - 1, :]) / float(2 * r + 1)
    out = out.astype(np.float32)
    return out[..., 0] if squeeze else out


def ellipse(X, Y, cx, cy, rx, ry, ang_deg=0.0):
    th = math.radians(ang_deg)
    ct, st = math.cos(th), math.sin(th)
    dx, dy = X - cx, Y - cy
    u = dx * ct + dy * st
    v = -dx * st + dy * ct
    return ((u / rx) ** 2 + (v / ry) ** 2 <= 1.0).astype(np.float32)


def poly_mask(X, Y, pts):
    """向量化奇偶规则多边形填充。"""
    inside = np.zeros(X.shape, dtype=bool)
    n = len(pts)
    for i in range(n):
        x1, y1 = pts[i]
        x2, y2 = pts[(i + 1) % n]
        cond = ((y1 > Y) != (y2 > Y)) & (X < (x2 - x1) * (Y - y1) / (y2 - y1 + 1e-12) + x1)
        inside ^= cond
    return inside.astype(np.float32)


def stroke_mask(X, Y, pts, width, closed=False):
    """折线（或闭合环）距离场描边。width 为全宽。"""
    dmin = np.full(X.shape, 1e9, dtype=np.float32)
    n = len(pts)
    m = n if closed else n - 1
    for i in range(m):
        x1, y1 = pts[i]
        x2, y2 = pts[(i + 1) % n]
        vx, vy = x2 - x1, y2 - y1
        L2 = vx * vx + vy * vy + 1e-12
        t = np.clip(((X - x1) * vx + (Y - y1) * vy) / L2, 0.0, 1.0)
        dx = X - (x1 + t * vx)
        dy = Y - (y1 + t * vy)
        d = np.sqrt(dx * dx + dy * dy)
        dmin = np.minimum(dmin, d)
    return (dmin <= width * 0.5).astype(np.float32)


def draw_fish_weeds(rgb, u0, v0):
    H, W = rgb.shape[:2]
    cu, cv = u0 * W, v0 * H
    hw = int(1.28 * SX * W)
    hh = int(1.28 * SY * H)
    x0, x1 = int(cu) - hw, int(cu) + hw
    y0, y1 = int(cv) - hh, int(cv) + hh
    x0, x1 = max(0, x0), min(W, x1)
    y0, y1 = max(0, y0), min(H, y1)
    xs = np.arange(x0, x1, dtype=np.float32) + 0.5
    ys = np.arange(y0, y1, dtype=np.float32) + 0.5
    X, Y = np.meshgrid((xs - cu) / (SX * W), (ys - cv) / (SY * H))

    M = np.zeros(X.shape, dtype=np.float32)  # 褐彩主体
    D = np.zeros(X.shape, dtype=np.float32)  # 深色细节（眼/鳃/鳞/轮廓）
    Cloud = np.zeros(X.shape, dtype=np.float32)

    # ---- 鱼身（侧身游向右）
    M = np.maximum(M, ellipse(X, Y, 0.02, 0.0, 0.57, 0.215, -4.0))
    # 尾鳍（分叉扇形）
    M = np.maximum(M, poly_mask(X, Y, [(-0.40, 0.04), (-0.94, 0.45), (-0.76, 0.02),
                                       (-0.76, -0.02), (-0.94, -0.45), (-0.40, -0.04)]))
    # 背鳍 / 腹鳍 / 胸鳍
    M = np.maximum(M, poly_mask(X, Y, [(-0.20, 0.17), (0.02, 0.44), (0.26, 0.36), (0.32, 0.17)]))
    M = np.maximum(M, poly_mask(X, Y, [(0.02, -0.17), (0.18, -0.42), (0.33, -0.30), (0.29, -0.17)]))
    M = np.maximum(M, ellipse(X, Y, 0.04, -0.06, 0.17, 0.06, -24.0))
    M = np.maximum(M, ellipse(X, Y, 0.50, 0.02, 0.13, 0.10, -8.0))
    # 鱼眼外圈浅留白（先不画，再画深色眼珠/眼圈）
    eye_d = np.sqrt((X - 0.365) ** 2 + (Y - 0.045) ** 2)
    D = np.maximum(D, ((eye_d > 0.042) & (eye_d < 0.072)).astype(np.float32))
    D = np.maximum(D, (eye_d <= 0.030).astype(np.float32))
    # 鳃盖弧线
    D = np.maximum(D, stroke_mask(X, Y, [(0.22, 0.16), (0.165, 0.075), (0.155, 0.0),
                                         (0.175, -0.075), (0.22, -0.16)], 0.036))
    # 嘴线
    D = np.maximum(D, stroke_mask(X, Y, [(0.52, 0.015), (0.60, -0.015)], 0.03))
    # 鳞纹：3 排弧线/斜线
    for sx in (-0.28, -0.12, 0.04):
        for sy in (-0.10, 0.0, 0.10):
            if sx < -0.24 and abs(sy) > 0.08:
                continue
            D = np.maximum(D, stroke_mask(X, Y, [(sx - 0.05, sy + 0.065), (sx + 0.04, sy),
                                                  (sx - 0.05, sy - 0.065)], 0.026))
    # 尾鳍纹
    D = np.maximum(D, stroke_mask(X, Y, [(-0.46, 0.02), (-0.80, 0.20)], 0.024))
    D = np.maximum(D, stroke_mask(X, Y, [(-0.46, -0.02), (-0.80, -0.20)], 0.024))

    # ---- 水藻 / 水波 / 气泡
    # 左右两丛水藻（波状茎 + 叶片）
    for side, xbase in ((-1.0, -0.93), (1.0, 0.96)):
        stem_pts = [(xbase + 0.055 * math.sin(t * 4.0 + side), -0.90 + t * 1.30) for t in np.linspace(0, 1, 10)]
        Cloud = np.maximum(Cloud, stroke_mask(X, Y, stem_pts, 0.055))
        for k, (ly, ang) in enumerate(((-0.58, 38 * side), (-0.34, -38 * side),
                                       (-0.08, 38 * side), (0.20, -38 * side))):
            lx = xbase + (0.10 * side if k % 2 == 0 else -0.10 * side)
            Cloud = np.maximum(Cloud, ellipse(X, Y, lx, ly, 0.155, 0.060, ang))
    # 水波弧线（鱼下方）
    for yy, wid, wd in ((-0.52, 0.32, 0.045), (-0.68, 0.40, 0.04), (-0.83, 0.34, 0.035)):
        arc = [(-wid * math.cos(t), yy - 0.06 * math.sin(t)) for t in np.linspace(0.25, math.pi - 0.25, 8)]
        Cloud = np.maximum(Cloud, stroke_mask(X, Y, arc, wd))
    # 气泡（空心圆环）
    for (bx, by, br) in ((0.72, 0.22, 0.055), (0.86, 0.34, 0.042), (0.78, 0.44, 0.034),
                         (0.66, 0.05, 0.032)):
        rr = np.sqrt((X - bx) ** 2 + (Y - by) ** 2)
        Cloud = np.maximum(Cloud, ((rr < br) & (rr > br * 0.55)).astype(np.float32))

    # ---- 柔边/晕散（釉下彩）
    sub = rgb[y0:y1, x0:x1]
    M_s = np.clip(box_blur(M, 2) * 1.15, 0.0, 1.0)
    D_s = np.clip(box_blur(D, 1) * 1.20, 0.0, 1.0)
    C_s = np.clip(box_blur(Cloud, 2) * 1.15, 0.0, 1.0)
    halo_all = box_blur(np.maximum(np.maximum(M, D), Cloud), 6)
    # 笔触浓淡变化（手绘感）
    brush = 0.90 + 0.08 * np.sin(X * 9.0 + Y * 5.0) * np.cos(Y * 11.0 - X * 3.0)
    brown = np.array([0.300, 0.160, 0.085], dtype=np.float32)   # 褐彩（趋近 #6B4326 加深）
    dark = np.array([0.200, 0.100, 0.050], dtype=np.float32)
    algae = np.array([0.205, 0.205, 0.100], dtype=np.float32)   # 偏黄褐藻色
    # 淡晕底层（釉下彩轻微晕散）
    a_halo = np.clip(0.22 * halo_all, 0.0, 0.32)[..., None]
    sub = sub * (1 - a_halo) + brown * a_halo
    # 鱼身/鳍主体
    a_m = np.clip(0.98 * M_s * brush, 0.0, 0.96)[..., None]
    sub = sub * (1 - a_m) + brown * a_m
    # 水藻/气泡
    a_c = np.clip(0.88 * C_s * (0.86 + 0.10 * np.sin(X * 13.0)), 0.0, 0.94)[..., None]
    sub = sub * (1 - a_c) + algae * a_c
    # 深色细节
    a_d = np.clip(0.94 * D_s, 0.0, 0.97)[..., None]
    sub = sub * (1 - a_d) + dark * a_d
    rgb[y0:y1, x0:x1] = np.clip(sub, 0.0, 1.0)


def refine_albedo(mat):
    nodes = mat.node_tree.nodes
    albedo_node = None
    out_link = mat.node_tree.links
    for l in out_link:
        if l.to_node.type == "BSDF_PRINCIPLED" and l.to_socket.name == "Base Color":
            albedo_node = l.from_node
            break
    if albedo_node is None or albedo_node.type != "TEX_IMAGE":
        raise RuntimeError("albedo image node not found")
    src = albedo_node.image
    W, H = src.size
    buf = np.empty(W * H * 4, dtype=np.float32)
    src.pixels.foreach_get(buf)
    px = buf.reshape(H, W, 4).copy()
    rgb = px[..., :3].astype(np.float32)

    # 1) 清理原散点/团花/褐色涂抹（以 lum<0.485 检出，局部大模糊背景修复）
    lum = rgb.mean(axis=2)
    mask = (lum < 0.485).astype(np.float32)
    log("old paint mask frac", round(float(mask.mean()), 4))
    bg = box_blur(rgb, 30)
    soft_m = box_blur(mask, 4)
    alpha = np.clip(soft_m * 6.0, 0.0, 1.0)
    rgb = rgb * (1.0 - alpha[..., None]) + bg * alpha[..., None]

    # 2) 重绘腹前/后褐彩鱼藻纹
    draw_fish_weeds(rgb, 0.25, 0.480)
    draw_fish_weeds(rgb, 0.75, 0.480)

    out = px.copy()
    out[..., :3] = np.clip(rgb, 0.0, 1.0)
    out[..., 3] = 1.0
    new_img = bpy.data.images.new("changsha_ewer_refined_albedo.png", width=W, height=H, alpha=False)
    new_img.colorspace_settings.name = src.colorspace_settings.name
    new_img.pixels.foreach_set(out.reshape(-1))
    new_img.update()
    tmp_path = os.path.join(os.environ.get("TEMP", BASE), "changsha_ewer_refined_albedo.png")
    new_img.filepath_raw = tmp_path
    new_img.file_format = "PNG"
    new_img.save()
    new_img.pack()
    albedo_node.image = new_img
    log("refined albedo packed", bool(new_img.packed_file), new_img.name, "size", W, H)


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


def extract_subset(src_obj, src_mesh, face_indices, name, coll):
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


def main():
    log("Blender", bpy.app.version_string, "file", bpy.data.filepath)
    scene = bpy.context.scene
    src = bpy.data.objects.get(SRC_OBJ)
    if src is None or src.type != "MESH":
        raise RuntimeError("source mesh not found")
    src_mesh = src.data
    faces_n = len(src_mesh.polygons)
    tris_n = sum(len(p.vertices) - 2 for p in src_mesh.polygons)
    log("baseline faces", faces_n, "tris", tris_n)
    if faces_n != ORIG_FACES or tris_n != ORIG_TRIS:
        raise RuntimeError("baseline mismatch faces=%d tris=%d" % (faces_n, tris_n))
    src_mat = src_mesh.materials[0]

    cv, cf = segment_components(src_mesh)
    groups = defaultdict(list)
    for root, fids in cf.items():
        fc = len(fids)
        co = [src_mesh.vertices[i].co for i in cv[root]]
        ctrx = sum(c.x for c in co) / len(co)
        ctry = sum(c.y for c in co) / len(co)
        ctrz = sum(c.z for c in co) / len(co)
        if fc == 8064:
            g = "CS_Body"
        elif fc == 386:
            g = "CS_Foot"
        elif fc == 2016:
            g = "CS_Lug_Front" if ctry > 0 else "CS_Lug_Back"
        elif fc == 840:
            g = "CS_Handle"
        elif fc in (66, 32):
            g = "CS_Spout"
        elif fc == 10:
            if ctry > 0.04:
                g = "CS_Lug_Front"
            elif ctry < -0.04:
                g = "CS_Lug_Back"
            else:
                g = "CS_Handle"
        else:
            raise RuntimeError("unclassified comp faces=%d ctr=(%.4f,%.4f,%.4f)" % (fc, ctrx, ctry, ctrz))
        groups[g].extend(fids)
    if sum(len(v) for v in groups.values()) != faces_n:
        raise RuntimeError("face assignment mismatch")
    target_coll = src.users_collection[0] if src.users_collection else scene.collection
    parts = {}
    for name in ["CS_Body", "CS_Foot", "CS_Spout", "CS_Handle", "CS_Lug_Front", "CS_Lug_Back"]:
        if not groups.get(name):
            raise RuntimeError("empty group " + name)
        parts[name] = extract_subset(src, src_mesh, groups[name], name, target_coll)
    bpy.data.objects.remove(src, do_unlink=True)
    tot_f = tot_t = 0
    for name, ob in parts.items():
        f = len(ob.data.polygons)
        t = sum(len(p.vertices) - 2 for p in ob.data.polygons)
        tot_f += f; tot_t += t
        log("part", name, "faces", f, "tris", t)
    log("split total faces", tot_f, "tris", tot_t)
    if tot_f != ORIG_FACES or tot_t != ORIG_TRIS:
        raise RuntimeError("split count mismatch")

    # 多棱流：平直着色显棱线（不加面）
    spout = parts["CS_Spout"]
    for p in spout.data.polygons:
        p.use_smooth = False
    spout["REFINED_NOTE"] = "八角短流平直着色，强调多棱棱线（T18-9）"

    # 材质精修
    old_name = src_mat.name
    src_mat.name = "M_Changsha_Refined"
    log("material renamed", old_name, "->", src_mat.name)
    refine_albedo(src_mat)

    cam_data = bpy.data.cameras.new("Refined_CAM")
    cam_data.sensor_width = 36.0
    cam_data.clip_start = 0.01
    cam_data.clip_end = 10.0
    cam = bpy.data.objects.new("Refined_CAM", cam_data)
    scene.collection.objects.link(cam)
    scene.camera = cam
    place_camera(cam, -90.0, 8.0, 0.56, (0.015, 0.0, 0.108), 85.0, None)

    bpy.ops.wm.save_as_mainfile(filepath=OUT_BLEND)
    log("saved", OUT_BLEND)

    export_objs = list(parts.values())
    bpy.ops.object.select_all(action="DESELECT")
    for ob in export_objs:
        ob.hide_set(False)
        ob.select_set(True)
    bpy.context.view_layer.objects.active = parts["CS_Body"]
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
        scene.view_settings.exposure = -0.10
        views = [
            ("front", -90.0, 8.0, 0.56, (0.015, 0.0, 0.108), 85.0, None, None),
            ("3q", -122.0, 16.0, 0.52, (0.010, 0.0, 0.106), 85.0, None, None),
            ("detail", -90.0, 4.0, 0.33, (0.0, 0.0, 0.103), 120.0, 22.0, 0.262),
        ]
        for tag, az, el, dist, tgt, lens, fstop, fd in views:
            place_camera(cam, az, el, dist, tgt, lens, fstop, fd)
            out = os.path.join(os.environ.get("TEMP", BASE), f"csw_refined_prev_{tag}.png") if do_preview else os.path.join(BASE, f"changsha_ewer_refined_{tag}.png")
            scene.render.filepath = out
            log("render", tag, out)
            bpy.ops.render.render(write_still=True)
        log("renders done")


if __name__ == "__main__":
    main()