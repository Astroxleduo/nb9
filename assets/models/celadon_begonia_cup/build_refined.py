#!/usr/bin/env python
# -*- coding: utf-8 -*-
"""T18-11 · celadon_begonia_cup 静态模型精修（越窑划花卉海棠杯）

精修内容（原单网格 5,984 面 / 11,968 三角面全部保留，零增零减，≤15,000 上限）：
  1. 拆件：`YW_Begonia_Cup.001`（27 个连通分量）拆为 7 个可编辑对象：
     `YW_Cup_Body`（6,720 三角面）/ `YW_Foot_Ring`（640）/ `YW_StringLine`（1,920）/
     `YW_Flower_Front` / `YW_Flower_Back` / `YW_Flower_Left` / `YW_Flower_Right`（各 672）。
  2. 釉面 refined 贴图（packed，不覆盖原 textures）：
     - albedo：由原 albedo 大半径模糊去掉过密灰裂，压深并收敛到秘色青绿基调，叠加
       低对比积釉斑与更细、更稀疏的冰裂线（两条等值线噪声场）；
     - normal：由轻微釉面起伏 + 细冰裂沟槽高度场生成（斜率 RMS≈0.12）；
     - rough：釉面较润、裂隙略粗，配合材质 Map Range 0.10–0.28。
     材质 `M_Celadon_Begonia_Refined` 修正 Mix 线性色（#66866B 线性化）与比例，消除原版
     「泛白/过曝」观感。
  3. 划花凹刻读感：新增 `M_Celadon_Begonia_Carving` 积釉深色材质（深青绿、更光润、低次表面），
     赋予四朵划花与弦纹，使原凸线几何在视觉上读作「线内积釉偏深」的凹刻线。
原 `.blend` / `.glb` / 三张原图 / `textures/` 均不覆盖，另存 `*_refined.*`。

用法（本目录下）：
  blender -b celadon_begonia_cup.blend --python build_refined.py
  blender -b celadon_begonia_cup.blend --python build_refined.py -- --preview
  blender -b celadon_begonia_cup.blend --python build_refined.py -- --render-stills
"""
from __future__ import annotations
import bpy, bmesh, math, os, sys
import numpy as np
from mathutils import Vector, Matrix
from mathutils.bvhtree import BVHTree
from collections import defaultdict

BASE = os.path.dirname(os.path.abspath(__file__))
OUT_BLEND = os.path.join(BASE, "celadon_begonia_cup_refined.blend")
OUT_GLB = os.path.join(BASE, "celadon_begonia_cup_refined.glb")
SRC_OBJ = "YW_Begonia_Cup.001"
ORIG_FACES = 5984
ORIG_TRIS = 11968
TEX = 2048


def log(*a):
    print("[BGR-REFINED]", *a, flush=True)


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


def refine_material(base_mat, normal_strength=0.35):
    nodes = base_mat.node_tree.nodes
    alb_node = rough_node = norm_node = mix_node = range_node = normal_map = None
    principled = None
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
        elif n.type == "BSDF_PRINCIPLED":
            principled = n
    if not all([alb_node, rough_node, norm_node, mix_node, range_node, normal_map, principled]):
        raise RuntimeError("material nodes not all found")
    W, H = TEX, TEX
    src = get_pixels(alb_node.image)[..., :3].astype(np.float32)
    base = box_blur(src, 18)
    mean = src.mean(axis=(0, 1))
    log("orig albedo mean sRGB", np.round(mean, 4).tolist())

    rng = np.random.default_rng(20261216)
    pool = fft_noise_2d(H, W, 46.0, rng)
    pool = np.clip((pool - 0.10) / 1.55, 0.0, 1.0)
    mottle = fft_noise_2d(H, W, 12.0, rng)
    warm = fft_noise_2d(H, W, 64.0, rng)

    # 压深并收敛到秘色青绿（保留原釉面基底的不均匀）
    glaze = base * np.array([0.78, 0.89, 0.83], dtype=np.float32)
    glaze *= (1.0 - 0.12 * pool[..., None])
    glaze[..., 0] *= (1.0 + 0.020 * warm)
    glaze[..., 2] *= (1.0 - 0.025 * warm)

    # 冰裂线：两条高斯随机场等值线（粗疏主裂 + 细次裂），比原贴图更细更淡
    f1 = fft_noise_2d(H, W, 9.5, rng)
    f2 = fft_noise_2d(H, W, 3.3, rng)
    l1 = np.exp(-(f1 / 0.055) ** 2)
    l2 = np.exp(-(f2 / 0.065) ** 2)
    crack = np.clip(0.82 * l1 + 0.36 * l2, 0.0, 1.0)
    crack_color = glaze * np.array([0.74, 0.80, 0.76], dtype=np.float32)
    a_crack = (0.42 * crack)[..., None]
    albedo = glaze * (1.0 - a_crack) + crack_color * a_crack
    albedo = np.clip(albedo, 0.0, 1.0).astype(np.float32)

    # 法线：轻微釉面起伏 + 细裂沟槽
    hfield = (0.30 * fft_noise_2d(H, W, 13.0, rng) + 0.20 * mottle
              - 0.55 * crack + 0.35 * pool)
    hfield = (hfield - hfield.mean()) / (hfield.std() + 1e-8)
    gy, gx = np.gradient(hfield)
    slope = math.sqrt(float((gx * gx + gy * gy).mean()))
    scale = 0.12 / (slope + 1e-8)
    nx = -gx * scale; ny = -gy * scale; nz = np.ones_like(nx)
    ln = np.sqrt(nx * nx + ny * ny + nz * nz)
    nx /= ln; ny /= ln; nz /= ln
    normal_rgb = np.stack([nx * 0.5 + 0.5, ny * 0.5 + 0.5, nz * 0.5 + 0.5], axis=-1).astype(np.float32)

    rough = 0.40 + 0.30 * crack + 0.14 * mottle + 0.10 * pool
    rough = np.clip(rough, 0.05, 0.95).astype(np.float32)

    img_alb = make_packed_image("celadon_begonia_cup_refined_albedo.png", albedo, "sRGB")
    img_nor = make_packed_image("celadon_begonia_cup_refined_normal.png", normal_rgb, "Non-Color")
    img_rgh = make_packed_image("celadon_begonia_cup_refined_rough.png", rough, "Non-Color")
    log("refined textures packed", bool(img_alb.packed_file), bool(img_nor.packed_file), bool(img_rgh.packed_file))

    alb_node.image = img_alb
    rough_node.image = img_rgh
    norm_node.image = img_nor
    normal_map.inputs["Strength"].default_value = normal_strength
    # Mix：线性化 #66866B 基调并压低泛白
    mix_node.inputs[0].default_value = 0.25
    mix_node.inputs[7].default_value = (0.125, 0.225, 0.150, 1.0)
    range_node.inputs["To Min"].default_value = 0.10
    range_node.inputs["To Max"].default_value = 0.28
    base_mat["REFINED"] = 1
    base_mat["REFINED_NOTE"] = "T18-11 秘色青绿釉面/疏细冰裂/积釉 refined 贴图（packed，不覆盖原 textures）"
    return img_alb, img_nor, img_rgh


def make_carving_material(base_mat, image_map):
    m = base_mat.copy()
    m.name = "M_Celadon_Begonia_Carving"
    nodes = m.node_tree.nodes
    mix = next(n for n in nodes if n.type == "MIX")
    rr = next(n for n in nodes if n.type == "MAP_RANGE")
    bsdf = next(n for n in nodes if n.type == "BSDF_PRINCIPLED")
    nm = next(n for n in nodes if n.type == "NORMAL_MAP")
    mix.inputs[0].default_value = 0.55
    mix.inputs[7].default_value = (0.050, 0.105, 0.068, 1.0)   # 深青绿积釉
    rr.inputs["To Min"].default_value = 0.06
    rr.inputs["To Max"].default_value = 0.20
    nm.inputs["Strength"].default_value = 0.28
    bsdf.inputs["Coat Weight"].default_value = 0.42
    bsdf.inputs["Coat Roughness"].default_value = 0.06
    bsdf.inputs["Subsurface Weight"].default_value = 0.14
    m["REFINED"] = 1
    m["REFINED_NOTE"] = "T18-11 划花/弦纹积釉深色材质（近似凹刻线积釉读感）"
    return m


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
    dup.data.materials.clear()
    dup.data.materials.append(mat)
    dup["REFINED"] = 1
    dup["REFINED_TRIS"] = tri_count(dup.data)
    return dup



def add_bottom_cap(parts, mat, scene):
    """原网格内底中心缺失（射线检测 x=0 无命中），补一片浅碟形内底盖板并与内壁搭接。"""
    body = parts["YW_Cup_Body"]
    me = body.data
    bvh = BVHTree.FromPolygons([v.co.copy() for v in me.vertices], [list(p.vertices) for p in me.polygons])
    N = 48
    ring_fracs = [0.28, 0.55, 0.80, 1.0]
    boundary = []
    for i in range(N):
        ang = 2.0 * math.pi * i / N
        ca, sa = math.cos(ang), math.sin(ang)
        rb = zb = None
        for k in range(60):
            r = 0.006 + k * 0.001
            loc, nor, idx, dist = bvh.ray_cast(Vector((r * ca, r * sa, 0.2)), Vector((0, 0, -1)))
            if loc is not None and loc.z > 0.0045:
                rb, zb = r, loc.z
                break
        if rb is None:
            raise RuntimeError("bottom boundary not found at angle %d" % i)
        # 向外搭接 1.5 mm 并略压到壁面下，保证与内壁贴合不露缝
        rb_out = rb + 0.0015
        zb_out = zb - 0.0002
        boundary.append((ca, sa, rb_out, zb_out))
    boundary_z = [b[3] for b in boundary]
    center_z = sum(boundary_z) / len(boundary_z) - 0.0018  # 浅碟底下凹约 1.8 mm
    verts = [(0.0, 0.0, center_z)]
    ring_starts = []
    for frac in ring_fracs:
        ring_starts.append(len(verts))
        for (ca, sa, rb_out, zb_out) in boundary:
            r = rb_out * frac
            z = center_z + (zb_out - center_z) * (frac ** 2.0)
            verts.append((r * ca, r * sa, z))
    faces = []
    first = ring_starts[0]
    for j in range(N):
        j2 = (j + 1) % N
        faces.append((0, first + j, first + j2))
    for ri in range(len(ring_fracs) - 1):
        a = ring_starts[ri]; b = ring_starts[ri + 1]
        for j in range(N):
            j2 = (j + 1) % N
            faces.append((a + j, b + j, b + j2, a + j2))
    mesh = bpy.data.meshes.new("Refined_BottomCap_mesh")
    mesh.from_pydata(verts, [], faces)
    mesh.update()
    uvl = mesh.uv_layers.new(name="UVMap")
    for poly in mesh.polygons:
        poly.use_smooth = True
        for li in poly.loop_indices:
            co = mesh.vertices[mesh.loops[li].vertex_index].co
            uvl.data[li].uv = ((co.x + 0.080) / 0.160, (co.y + 0.060) / 0.120)
    mesh.materials.append(mat)
    ob = bpy.data.objects.new("Refined_BottomCap", mesh)
    coll = bpy.data.collections.get("Refined_Details")
    if coll is None:
        coll = bpy.data.collections.new("Refined_Details")
        scene.collection.children.link(coll)
    coll.objects.link(ob)
    ob.parent = body
    ob.matrix_parent_inverse = body.matrix_world.inverted()
    ob["REFINED"] = 1
    ob["REFINED_NOTE"] = "T18-11 补原网格缺失的内底中心（48 边浅碟形，搭接内壁 1.5 mm）"
    ob["REFINED_TRIS"] = tri_count(mesh)
    log("bottomcap tris", tri_count(mesh), "center_z", round(center_z, 5),
        "zb range", round(min(boundary_z), 5), round(max(boundary_z), 5))
    return ob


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
        raise RuntimeError("source object not found")
    me = src.data
    faces_n = len(me.polygons); tris_n = tri_count(me)
    log("baseline faces", faces_n, "tris", tris_n, "mats", [m.name for m in me.materials if m])
    if faces_n != ORIG_FACES or tris_n != ORIG_TRIS:
        raise RuntimeError("baseline mismatch")
    base_mat = me.materials[0]
    base_mat.name = "M_Celadon_Begonia_Refined"
    img_map = refine_material(base_mat)
    carve_mat = make_carving_material(base_mat, img_map)

    cv, cf = segment_components(me)
    comps = []
    for root, fids in cf.items():
        co = [me.vertices[i].co for i in cv[root]]
        mn = [min(c[k] for c in co) for k in range(3)]
        mx = [max(c[k] for c in co) for k in range(3)]
        ctr = [sum(c[k] for c in co) / len(co) for k in range(3)]
        tris = sum(len(me.polygons[i].vertices) - 2 for i in fids)
        comps.append({"fids": fids, "fc": len(fids), "tris": tris, "mn": mn, "mx": mx, "ctr": ctr})
    log("components", len(comps))
    centers = {
        "YW_Flower_Front": (0.0, -0.0391),
        "YW_Flower_Back": (0.0, 0.0391),
        "YW_Flower_Left": (-0.0605, 0.0),
        "YW_Flower_Right": (0.0605, 0.0),
    }
    groups = defaultdict(list)
    for c in comps:
        fc = c["fc"]
        if fc == 3360:
            g = "YW_Cup_Body"
        elif fc == 960:
            g = "YW_StringLine"
        elif fc == 320:
            g = "YW_Foot_Ring"
        elif fc in (96, 48):
            cx, cy = c["ctr"][0], c["ctr"][1]
            g = min(centers.keys(), key=lambda k: (cx - centers[k][0]) ** 2 + (cy - centers[k][1]) ** 2)
        else:
            raise RuntimeError("unclassified component faces=%d" % fc)
        groups[g].extend(c["fids"])
    if sum(len(v) for v in groups.values()) != faces_n:
        raise RuntimeError("face assignment mismatch")
    target_coll = src.users_collection[0] if src.users_collection else scene.collection
    names = ["YW_Cup_Body", "YW_Foot_Ring", "YW_StringLine",
             "YW_Flower_Front", "YW_Flower_Back", "YW_Flower_Left", "YW_Flower_Right"]
    parts = {}
    for nm in names:
        if not groups.get(nm):
            raise RuntimeError("empty group " + nm)
        mat = base_mat if nm in ("YW_Cup_Body", "YW_Foot_Ring") else carve_mat
        parts[nm] = extract_subset(src, me, groups[nm], nm, target_coll, mat)
    bpy.data.objects.remove(src, do_unlink=True)
    tot_f = tot_t = 0
    for nm, ob in parts.items():
        f = len(ob.data.polygons); t = tri_count(ob.data)
        tot_f += f; tot_t += t
        log("part", nm, "faces", f, "tris", t, "mat", ob.data.materials[0].name)
    log("split total faces", tot_f, "tris", tot_t)
    if tot_f != ORIG_FACES or tot_t != ORIG_TRIS:
        raise RuntimeError("split mismatch")
    cap = add_bottom_cap(parts, base_mat, scene)
    parts["Refined_BottomCap"] = cap
    tot_t2 = tot_t + tri_count(cap.data)
    log("with bottomcap total tris", tot_t2)
    if tot_t2 > 15000:
        raise RuntimeError("budget exceeded")

    cam_data = bpy.data.cameras.new("Refined_CAM")
    cam_data.sensor_width = 36.0
    cam_data.clip_start = 0.005
    cam_data.clip_end = 20.0
    cam = bpy.data.objects.new("Refined_CAM", cam_data)
    scene.collection.objects.link(cam)
    scene.camera = cam
    place_camera(cam, -82.0, 10.0, 0.42, (0.0, 0.0, 0.020), 85.0, None)

    bpy.ops.wm.save_as_mainfile(filepath=OUT_BLEND)
    log("saved", OUT_BLEND)

    export_objs = list(parts.values())
    bpy.ops.object.select_all(action="DESELECT")
    for ob in export_objs:
        ob.hide_set(False)
        ob.select_set(True)
    bpy.context.view_layer.objects.active = parts["YW_Cup_Body"]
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
            ("front", -82.0, 10.0, 0.42, (0.0, 0.0, 0.020), 85.0, None, None),
            ("3q", -50.0, 26.0, 0.40, (0.0, 0.0, 0.021), 75.0, None, None),
            ("detail", 105.0, 36.0, 0.15, (0.0, -0.036, 0.022), 90.0, 22.0, 0.145),
        ]
        for tag, az, el, dist, tgt, lens, fstop, fd in views:
            place_camera(cam, az, el, dist, tgt, lens, fstop, fd)
            if do_preview:
                out = os.path.join(os.environ.get("TEMP", BASE), f"bgr_refined_prev_{tag}.png")
            else:
                out = os.path.join(BASE, f"celadon_begonia_cup_refined_{tag}.png")
            scene.render.filepath = out
            log("render", tag, out)
            bpy.ops.render.render(write_still=True)
        log("renders done")


if __name__ == "__main__":
    main()