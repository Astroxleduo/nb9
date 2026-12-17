#!/usr/bin/env python
# -*- coding: utf-8 -*-
"""T18-12 · celadon_mise_bowl 静态模型精修（越窑秘色瓷碗）

精修内容（原单网格 5,440 面 / 10,720 三角面全部保留，零增零减，≤12,000 预算）：
  1. 拆件：`YW_Mise_Bowl.001`（6 连通分量）拆为 7 个可编辑对象：
     `YW_Bowl_Glaze`（釉面杯体，含修正后的内底）、`YW_Foot_Band`（下腹/圈足露胎带）、
     `YW_SpurMark_01..05`（五枚支烧泥点，各 128 面 / 224 三角面）。
  2. 修正原网格两处缺陷（不删面、不减面，仅改材质归属与平移/缩放顶点）：
     - 原按中心高度一刀切分配釉/胎，导致内底下沉区（r<27 mm、法线朝上 1,200 面 / 2,400 面）
       被误赋露胎材质；现按法线 `z>0.15` 归回釉面，内底全上釉，只留外腹/圈足露胎带 1,000 面。
     - 原五枚支烧泥点（5×128 面）全部重叠堆在原点 (0,0,0)；现按 72° 五等分移到内底
       r=20 mm 的五个位置（XY 缩至 0.85，z 落在内底表面 +0.2 mm），真正形成五处支烧痕。
  3. 釉面 refined 贴图与校色（packed，不覆盖原 textures）：深秘色青绿、压去密灰裂，
     重绘极淡稀疏冰裂（σ=11 / 3.6 等值线），normal/rough 配套；Mix 线性色修正去泛白。
  4. 露胎带 refined 贴图：1024² 细砂胎质 albedo + 火石红/氧化暖斑 + 细颗粒 normal/rough，
     替换原纯色浅灰胎（原 #9C8F7B 线性值偏亮）。
原 `.blend` / `.glb` / 三张原图 / `textures/` 均不覆盖，另存 `*_refined.*`。

用法（本目录下）：
  blender -b celadon_mise_bowl.blend --python build_refined.py
  blender -b celadon_mise_bowl.blend --python build_refined.py -- --preview
  blender -b celadon_mise_bowl.blend --python build_refined.py -- --render-stills
"""
from __future__ import annotations
import bpy, bmesh, math, os, sys
import numpy as np
from mathutils import Vector, Matrix
from mathutils.bvhtree import BVHTree
from collections import defaultdict

BASE = os.path.dirname(os.path.abspath(__file__))
OUT_BLEND = os.path.join(BASE, "celadon_mise_bowl_refined.blend")
OUT_GLB = os.path.join(BASE, "celadon_mise_bowl_refined.glb")
SRC_OBJ = "YW_Mise_Bowl.001"
ORIG_FACES = 5440
ORIG_TRIS = 10720
BUDGET = 12000
TEX = 2048
TEX_B = 1024


def log(*a):
    print("[MSB-REFINED]", *a, flush=True)


def tri_count(mesh):
    return sum(len(p.vertices) - 2 for p in mesh.polygons)


def box_blur(a, r):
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


def fft_noise_2d(h, w, sigma, rng):
    p = rng.standard_normal((h, w)).astype(np.float32)
    F = np.fft.rfft2(p)
    fy = np.fft.fftfreq(h)[:, None]
    fx = np.fft.rfftfreq(w)[None, :]
    g = np.exp(-2.0 * (np.pi ** 2) * (sigma ** 2) * (fx * fx + fy * fy))
    q = np.fft.irfft2(F * g, s=(h, w)).astype(np.float32)
    q -= q.mean()
    q /= (q.std() + 1e-8)
    return q


def get_pixels(img):
    W, H = img.size
    buf = np.empty(W * H * 4, dtype=np.float32)
    img.pixels.foreach_get(buf)
    return buf.reshape(H, W, 4)


def make_packed_image(name, rgb, colorspace):
    if rgb.ndim == 2:
        rgb = np.repeat(rgb[..., None], 3, axis=2)
    H, W = rgb.shape[:2]
    img = bpy.data.images.new(name, width=W, height=H, alpha=False)
    img.colorspace_settings.name = colorspace
    rgba = np.ones((H, W, 4), dtype=np.float32)
    rgba[..., :3] = np.clip(rgb, 0.0, 1.0)
    img.pixels.foreach_set(rgba.reshape(-1))
    img.update()
    tmp = os.path.join(os.environ.get("TEMP", BASE), name)
    img.filepath_raw = tmp
    img.file_format = "PNG"
    img.save()
    img.pack()
    return img


def normal_from_height(h, rms_slope):
    h = (h - h.mean()) / (h.std() + 1e-8)
    gy, gx = np.gradient(h)
    slope = math.sqrt(float((gx * gx + gy * gy).mean()))
    scale = rms_slope / (slope + 1e-8)
    nx = -gx * scale; ny = -gy * scale; nz = np.ones_like(nx)
    ln = np.sqrt(nx * nx + ny * ny + nz * nz)
    nx /= ln; ny /= ln; nz /= ln
    return np.stack([nx * 0.5 + 0.5, ny * 0.5 + 0.5, nz * 0.5 + 0.5], axis=-1).astype(np.float32)


def refine_glaze_material(glaze_mat):
    nodes = glaze_mat.node_tree.nodes
    alb_node = rough_node = norm_node = mix_node = range_node = normal_map = None
    for n in nodes:
        if n.type == "TEX_IMAGE" and n.image:
            nm = n.image.name.lower()
            if "albedo" in nm:
                alb_node = n
            elif "rough" in nm:
                rough_node = n
            elif "normal" in nm:
                norm_node = n
        elif n.type == "MIX":
            mix_node = n
        elif n.type == "MAP_RANGE":
            range_node = n
        elif n.type == "NORMAL_MAP":
            normal_map = n
    if not all([alb_node, rough_node, norm_node, mix_node, range_node, normal_map]):
        raise RuntimeError("glaze material nodes missing")
    src = get_pixels(alb_node.image)[..., :3].astype(np.float32)
    log("orig glaze albedo mean sRGB", np.round(src.mean(axis=(0, 1)), 4).tolist())
    base = box_blur(src, 18)
    rng = np.random.default_rng(20261216)
    pool = np.clip((fft_noise_2d(TEX, TEX, 48.0, rng) - 0.15) / 1.5, 0.0, 1.0)
    mottle = fft_noise_2d(TEX, TEX, 12.0, rng)
    warm = fft_noise_2d(TEX, TEX, 64.0, rng)

    # 深秘色青绿：压深 + 略偏青绿
    glaze = base * np.array([0.73, 0.85, 0.79], dtype=np.float32)
    glaze *= (1.0 - 0.11 * pool[..., None])
    glaze[..., 0] *= (1.0 + 0.020 * warm)
    glaze[..., 2] *= (1.0 - 0.025 * warm)

    # 秘色瓷极淡稀疏冰裂：两条等值线场，透明度低于 T18-11 海棠杯
    f1 = fft_noise_2d(TEX, TEX, 11.0, rng)
    f2 = fft_noise_2d(TEX, TEX, 3.6, rng)
    l1 = np.exp(-(f1 / 0.050) ** 2)
    l2 = np.exp(-(f2 / 0.060) ** 2)
    crack = np.clip(0.75 * l1 + 0.28 * l2, 0.0, 1.0)
    crack_color = glaze * np.array([0.78, 0.84, 0.80], dtype=np.float32)
    a_crack = (0.32 * crack)[..., None]
    albedo = glaze * (1.0 - a_crack) + crack_color * a_crack
    albedo = np.clip(albedo, 0.0, 1.0).astype(np.float32)

    hfield = 0.30 * fft_noise_2d(TEX, TEX, 13.0, rng) + 0.20 * mottle - 0.50 * crack + 0.35 * pool
    normal_rgb = normal_from_height(hfield, 0.10)
    rough = np.clip(0.40 + 0.28 * crack + 0.14 * mottle + 0.10 * pool, 0.05, 0.95).astype(np.float32)

    img_alb = make_packed_image("celadon_mise_bowl_refined_albedo.png", albedo, "sRGB")
    img_nor = make_packed_image("celadon_mise_bowl_refined_normal.png", normal_rgb, "Non-Color")
    img_rgh = make_packed_image("celadon_mise_bowl_refined_rough.png", rough, "Non-Color")
    log("glaze textures packed", bool(img_alb.packed_file), bool(img_nor.packed_file), bool(img_rgh.packed_file))

    alb_node.image = img_alb
    rough_node.image = img_rgh
    norm_node.image = img_nor
    normal_map.inputs["Strength"].default_value = 0.30
    # Mix：原 B (0.34,0.46,0.38) 线性偏亮 → 线性化 #57755F ≈ (0.095,0.176,0.114)
    mix_node.inputs[0].default_value = 0.26
    mix_node.inputs[7].default_value = (0.095, 0.176, 0.114, 1.0)
    range_node.inputs["To Min"].default_value = 0.08
    range_node.inputs["To Max"].default_value = 0.26
    glaze_mat["REFINED"] = 1
    glaze_mat["REFINED_NOTE"] = "T18-12 深秘色青绿/极淡冰裂 refined 釉面贴图（packed）"
    return img_alb, img_nor, img_rgh


def build_biscuit_material(mat, images):
    nodes = mat.node_tree.nodes
    links = mat.node_tree.links
    bsdf = next(n for n in nodes if n.type == "BSDF_PRINCIPLED")
    for nd in list(nodes):
        if nd.type in ("TEX_IMAGE", "NORMAL_MAP", "MAP_RANGE"):
            nodes.remove(nd)
    x0 = -700.0
    t_alb = nodes.new("ShaderNodeTexImage"); t_alb.image = images["albedo"]; t_alb.location = (x0, 300)
    t_rgh = nodes.new("ShaderNodeTexImage"); t_rgh.image = images["rough"]; t_rgh.location = (x0, 0)
    t_nor = nodes.new("ShaderNodeTexImage"); t_nor.image = images["normal"]; t_nor.location = (x0, -300)
    mr = nodes.new("ShaderNodeMapRange"); mr.location = (-300, 0)
    mr.inputs["To Min"].default_value = 0.70
    mr.inputs["To Max"].default_value = 0.92
    nm = nodes.new("ShaderNodeNormalMap"); nm.location = (-300, -300)
    nm.inputs["Strength"].default_value = 0.60
    links.new(t_alb.outputs["Color"], bsdf.inputs["Base Color"])
    links.new(t_rgh.outputs["Color"], mr.inputs["Value"])
    links.new(mr.outputs["Result"], bsdf.inputs["Roughness"])
    links.new(t_nor.outputs["Color"], nm.inputs["Color"])
    links.new(nm.outputs["Normal"], bsdf.inputs["Normal"])
    bsdf.inputs["Metallic"].default_value = 0.0
    mat["REFINED"] = 1
    mat["REFINED_NOTE"] = "T18-12 细砂胎质 + 火石红暖斑 refined 露胎贴图（1024² packed）"


def generate_biscuit_textures():
    S = TEX_B
    rng = np.random.default_rng(20261217)
    # 细砂颗粒：多尺度噪声 + 逐像素微粒
    fine = rng.standard_normal((S, S)).astype(np.float32)
    sand = 0.55 * fine + 0.40 * fft_noise_2d(S, S, 1.0, rng) + 0.25 * fft_noise_2d(S, S, 3.0, rng)
    sand = (sand - sand.mean()) / (sand.std() + 1e-8)
    warm_low = fft_noise_2d(S, S, 34.0, rng)
    fire = np.clip((warm_low - 0.35) / 1.3, 0.0, 1.0)  # 局部火石红/氧化暖斑
    mott = fft_noise_2d(S, S, 9.0, rng)
    base = np.array([0.615, 0.560, 0.482], dtype=np.float32)  # sRGB ≈ #9D8F7B
    tone = 1.0 + 0.065 * np.clip(sand, -2.5, 2.5) + 0.030 * mott - 0.025 * fire
    alb = base[None, None, :] * tone[..., None]
    # 火石红：暖橙褐薄晕（+R, -B），最高约 16%
    alb[..., 0] *= (1.0 + 0.10 * fire)
    alb[..., 1] *= (1.0 + 0.01 * fire)
    alb[..., 2] *= (1.0 - 0.09 * fire)
    alb = np.clip(alb, 0.0, 1.0).astype(np.float32)

    h = 0.65 * sand + 0.25 * fft_noise_2d(S, S, 2.2, rng) + 0.20 * fire
    nor = normal_from_height(h, 0.32)
    rough = np.clip(0.80 + 0.06 * np.clip(sand, -2, 2) / 2.0 + 0.04 * fire, 0.55, 0.95).astype(np.float32)
    img_alb = make_packed_image("celadon_mise_bowl_refined_biscuit_albedo.png", alb, "sRGB")
    img_nor = make_packed_image("celadon_mise_bowl_refined_biscuit_normal.png", nor, "Non-Color")
    img_rgh = make_packed_image("celadon_mise_bowl_refined_biscuit_rough.png", rough, "Non-Color")
    log("biscuit textures packed", bool(img_alb.packed_file), bool(img_nor.packed_file), bool(img_rgh.packed_file))
    return {"albedo": img_alb, "normal": img_nor, "rough": img_rgh}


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
    cv = defaultdict(list); cf = defaultdict(list)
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
    dup.data.materials.clear()
    dup.data.materials.append(mat)
    for poly in dup.data.polygons:
        poly.material_index = 0
    dup["REFINED"] = 1
    dup["REFINED_TRIS"] = tri_count(dup.data)
    return dup


def place_camera(cam, az_deg, el_deg, dist, target, lens, fstop=None, focus_dist=None):
    az = math.radians(az_deg); el = math.radians(el_deg)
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
    me = src.data
    faces_n = len(me.polygons); tris_n = tri_count(me)
    log("baseline faces", faces_n, "tris", tris_n, "mats", [m.name for m in me.materials if m])
    if faces_n != ORIG_FACES or tris_n != ORIG_TRIS:
        raise RuntimeError("baseline mismatch")
    glaze_mat = me.materials[0]
    biscuit_mat = me.materials[1]
    glaze_mat.name = "M_Mise_Glaze_Refined"
    biscuit_mat.name = "M_Mise_Biscuit_Refined"
    refine_glaze_material(glaze_mat)
    biscuit_imgs = generate_biscuit_textures()
    build_biscuit_material(biscuit_mat, biscuit_imgs)

    cv, cf = segment_components(me)
    comps = sorted(cf.items(), key=lambda kv: -len(kv[1]))
    body_faces = comps[0][1]
    spur_comps = [fids for _, fids in comps[1:]]
    if len(body_faces) != 4800 or len(spur_comps) != 5 or any(len(s) != 128 for s in spur_comps):
        raise RuntimeError("unexpected component layout: %d body, %d spurs" % (len(body_faces), len(spur_comps)))
    log("components", len(comps), "body faces", len(body_faces), "spur faces", [len(s) for s in spur_comps])

    # 修正原材质误分：内底朝上（normal.z>0.15）的露胎面归回釉面；其余原胎面为外腹/圈足露胎带
    inner_fixed = [i for i in body_faces if me.polygons[i].material_index == 1 and me.polygons[i].normal.z > 0.15]
    glaze_faces = [i for i in body_faces if me.polygons[i].material_index == 0] + inner_fixed
    foot_faces = [i for i in body_faces if me.polygons[i].material_index == 1 and me.polygons[i].normal.z <= 0.15]
    log("material fix: inner_biscuit_to_glaze faces", len(inner_fixed),
        "tris", sum(len(me.polygons[i].vertices) - 2 for i in inner_fixed),
        "| glaze faces", len(glaze_faces), "foot faces", len(foot_faces))

    # 修正原内底零壁厚缺陷：内底中心原与器底同为 z=0（与展台共面，顶视会被台面遮成暗斑）。
    # 按半径平滑上抬内底顶点（中心 +4.5 mm，r=27.5 mm 处衰减为 0），不改拓扑与面数。
    inner_verts = set()
    for fi in inner_fixed:
        inner_verts.update(me.polygons[fi].vertices)
    moved = 0
    for vi in inner_verts:
        co = me.vertices[vi].co
        r = math.hypot(co.x, co.y)
        if r < 0.0275:
            co.z += 0.0045 * max(0.0, 1.0 - (r / 0.0275) ** 2)
            moved += 1
    me.update()
    log("inner floor lifted verts", moved, "of", len(inner_verts),
        "center z", round(max(me.vertices[vi].co.z for vi in inner_verts), 5))

    # BVH（在内底上抬后重建）用于支烧痕落位到内底表面
    bvh = BVHTree.FromPolygons([v.co.copy() for v in me.vertices], [list(p.vertices) for p in me.polygons])

    target_coll = src.users_collection[0] if src.users_collection else scene.collection
    parts = {}
    parts["YW_Bowl_Glaze"] = extract_subset(src, me, glaze_faces, "YW_Bowl_Glaze", target_coll, glaze_mat)
    parts["YW_Foot_Band"] = extract_subset(src, me, foot_faces, "YW_Foot_Band", target_coll, biscuit_mat)

    # 五枚支烧泥点：从原点重叠状态移到 r=20 mm 五等分位置，XY×0.85
    ring_r = 0.020
    scale_xy = 0.85
    for k, fids in enumerate(spur_comps):
        nm = f"YW_SpurMark_{k+1:02d}"
        ob = extract_subset(src, me, fids, nm, target_coll, biscuit_mat)
        theta = math.radians(90.0 + 72.0 * k)
        tx, ty = ring_r * math.cos(theta), ring_r * math.sin(theta)
        loc, nor, idx, dist = bvh.ray_cast(Vector((tx, ty, 0.2)), Vector((0, 0, -1)))
        if loc is None:
            raise RuntimeError("spur floor hit failed")
        tz = loc.z + 0.0002
        ct, st = math.cos(theta), math.sin(theta)
        for v in ob.data.vertices:
            x, y, z = v.co.x * scale_xy, v.co.y * scale_xy, v.co.z
            v.co.x = tx + x * ct - y * st
            v.co.y = ty + x * st + y * ct
            v.co.z = tz + z
        ob.data.update()
        ob["REFINED_NOTE"] = "原重叠于原点的支烧泥点移正至内底五等分环（XY×0.85，面数不变）"
        parts[nm] = ob
        log("spur", nm, "pos", round(tx, 4), round(ty, 4), round(tz, 5), "tris", tri_count(ob.data))

    bpy.data.objects.remove(src, do_unlink=True)
    tot_f = sum(len(o.data.polygons) for o in parts.values())
    tot_t = sum(tri_count(o.data) for o in parts.values())
    for nm, ob in parts.items():
        log("part", nm, "faces", len(ob.data.polygons), "tris", tri_count(ob.data), "mat", ob.data.materials[0].name)
    log("split total faces", tot_f, "tris", tot_t)
    if tot_f != ORIG_FACES or tot_t != ORIG_TRIS:
        raise RuntimeError("split mismatch")
    if tot_t > BUDGET:
        raise RuntimeError("budget exceeded")

    cam_data = bpy.data.cameras.new("Refined_CAM")
    cam_data.sensor_width = 36.0
    cam_data.clip_start = 0.005
    cam_data.clip_end = 20.0
    cam = bpy.data.objects.new("Refined_CAM", cam_data)
    scene.collection.objects.link(cam)
    scene.camera = cam
    place_camera(cam, -88.0, 12.0, 0.46, (0.0, 0.0, 0.026), 85.0, None)

    bpy.ops.wm.save_as_mainfile(filepath=OUT_BLEND)
    log("saved", OUT_BLEND)

    export_objs = list(parts.values())
    bpy.ops.object.select_all(action="DESELECT")
    for ob in export_objs:
        ob.hide_set(False)
        ob.select_set(True)
    bpy.context.view_layer.objects.active = parts["YW_Bowl_Glaze"]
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
            ("front", -88.0, 12.0, 0.46, (0.0, 0.0, 0.026), 85.0, None, None),
            ("3q", -52.0, 28.0, 0.44, (0.0, 0.0, 0.026), 75.0, None, None),
            ("detail", -90.0, 76.0, 0.35, (0.0, 0.0, 0.012), 70.0, 22.0, 0.330),
        ]
        for tag, az, el, dist, tgt, lens, fstop, fd in views:
            place_camera(cam, az, el, dist, tgt, lens, fstop, fd)
            if do_preview:
                out = os.path.join(os.environ.get("TEMP", BASE), f"msb_refined_prev_{tag}.png")
            else:
                out = os.path.join(BASE, f"celadon_mise_bowl_refined_{tag}.png")
            scene.render.filepath = out
            log("render", tag, out)
            bpy.ops.render.render(write_still=True)
        log("renders done")


if __name__ == "__main__":
    main()