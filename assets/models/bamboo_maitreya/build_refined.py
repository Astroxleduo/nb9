#!/usr/bin/env python
# -*- coding: utf-8 -*-
"""T18-10 · bamboo_maitreya 静态模型精修（圆雕五子戏弥勒）

精修内容（原 8 个模型对象 27,688 三角面全部保留，不删面不减面；新增 1,360 面 ≤2,312 余量）：
  1. 竹材贴图重制（不覆盖原 textures，生成新贴图并 pack 入 blend / GLB）：
     - refined albedo：放弃原 texgen 的大圈涡纹/瘤木纹，改为细直竖向竹纤维（多层不同粗细
       纤维束 + 轻微自然摆动 + 深浅色带），叠加低对比包浆斑与少量斜向刀削浅痕，保持原
       `#A98B5F` 暖黄褐基调（基于原 albedo 均值派生明暗）。
     - refined normal：由同一高度场（竹纤维沟槽 + 刀削浅面 + 包浆起伏）求梯度生成切线空间法线，
       让竖向竹丝和刀痕在侧光下读得出来；原粗糙度贴图数值风格保留并依据纤维凹凸微调。
  2. 少量几何细节（`REFINED=1` 新对象，挂对应原对象/`Refined_Details` 集合）：
     - 五童子头顶各加一枚小发髻 `Refined_Child_{1..5}_HairKnot`（icosphere subdiv2 80 面×5=400），
       半嵌入头顶，改善「头=球」的读感；
     - 弥勒胸前与肩侧衣襟/袍纹加 12 条浅浮衣褶 `Refined_RobeFolds`（80 面×12=960），
       全部经 `ray_cast` 贴合原 Maitreya 表面并沿法线半嵌入，不悬空、不遮面部。
原 `bamboo_maitreya.blend` / `.glb` / 三张原渲染图 / `textures/` 均不覆盖，另存 `*_refined.*`。

用法（本目录下）：
  blender -b bamboo_maitreya.blend --python build_refined.py
  blender -b bamboo_maitreya.blend --python build_refined.py -- --preview
  blender -b bamboo_maitreya.blend --python build_refined.py -- --render-stills
"""
from __future__ import annotations
import bpy, bmesh, math, os, sys
import numpy as np
from mathutils import Vector, Matrix

BASE = os.path.dirname(os.path.abspath(__file__))
OUT_BLEND = os.path.join(BASE, "bamboo_maitreya_refined.blend")
OUT_GLB = os.path.join(BASE, "bamboo_maitreya_refined.glb")
MODEL_OBJS = ["Maitreya", "Belly", "Child_1", "Child_2", "Child_3", "Child_4", "Child_5", "Base"]
ORIG_TRIS = {"Maitreya": 12186, "Belly": 4462, "Child_1": 2228, "Child_2": 1792,
             "Child_3": 2324, "Child_4": 2016, "Child_5": 2296, "Base": 384}
ORIG_TOTAL = 27688
MAX_TOTAL = 30000
TEX_SIZE = 2048


def log(*a):
    print("[BMR-REFINED]", *a, flush=True)


def tri_count(mesh):
    return sum(len(p.vertices) - 2 for p in mesh.polygons)


# ----------------------------------------------------------------------------
# 程序化竹材 refined 贴图
# ----------------------------------------------------------------------------
def fft_noise_1d(n, sigma, rng):
    p = rng.standard_normal(n).astype(np.float32)
    f = np.fft.rfftfreq(n)
    g = np.exp(-2.0 * (np.pi * sigma * f) ** 2)
    q = np.fft.irfft(np.fft.rfft(p) * g, n).astype(np.float32)
    q -= q.mean()
    q /= (q.std() + 1e-8)
    return q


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


def generate_bamboo_textures(rng_seed=20261216):
    W = H = TEX_SIZE
    rng = np.random.default_rng(rng_seed)
    yy = np.arange(H, dtype=np.float32)[:, None]
    xx = np.arange(W, dtype=np.int32)[None, :]
    vv = (yy + 0.5) / H

    # 轻微自然摆动（让直纤维不完全机械垂直）
    row_shift = (2.2 * np.sin(2.0 * np.pi * (3.0 * vv) + 0.4) +
                 1.3 * np.sin(2.0 * np.pi * (7.0 * vv) + 1.3) +
                 0.8 * np.sin(2.0 * np.pi * (13.0 * vv) + 2.1))
    idx = np.floor((xx + row_shift) % W).astype(np.int32)

    def shifted_profile(sigma, seed):
        return fft_noise_1d(W, sigma, np.random.default_rng(seed))[idx]

    f_fine1 = shifted_profile(0.85, 101)
    f_fine2 = shifted_profile(1.60, 102)
    f_mid = shifted_profile(4.5, 103)
    f_broad = shifted_profile(13.0, 104)
    fibers = 0.58 * f_fine1 + 0.34 * f_fine2 + 0.30 * f_mid + 0.22 * f_broad
    fibers = (fibers - fibers.mean()) / (fibers.std() + 1e-8)

    # 节状深色细纤维（稀疏纵向暗丝）
    streak_imp = np.zeros(W, dtype=np.float32)
    pos = rng.integers(0, W, size=170)
    streak_imp[pos] = rng.uniform(0.5, 1.0, size=len(pos))
    fs = np.fft.rfftfreq(W)
    cut = np.exp(-2.0 * (np.pi * 1.15 * fs) ** 2) * (1.0 - np.exp(-2.0 * (np.pi * 0.35 * fs) ** 2))
    streak = np.fft.irfft(np.fft.rfft(streak_imp) * cut, W).astype(np.float32)
    streak = np.roll(streak, 0)
    streak = streak[idx]
    streak /= (streak.std() + 1e-8)

    # 低对比包浆/氧化斑（避免大圈瘤纹，只留不规则柔和色斑）
    patina = fft_noise_2d(H, W, 38.0, rng)
    patina = np.clip((patina - 0.15) / 1.1, 0.0, 1.0)
    mottle = fft_noise_2d(H, W, 9.0, rng)
    micro = fft_noise_2d(H, W, 1.15, rng)
    low_warm = fft_noise_2d(H, W, 60.0, rng)

    # 高度场（竖向纤维沟槽 + 包浆微起伏 + 刀削浅面）
    height = 0.62 * fibers + 0.28 * f_broad + 0.14 * micro - 0.22 * streak
    height = (height - height.mean()) / (height.std() + 1e-8)
    height = np.clip(height, -2.5, 2.5)

    # 斜向刀削浅痕（短而浅的平面削痕，加入高度与明暗）
    knife = np.zeros((H, W), dtype=np.float32)
    knife_tone = np.zeros((H, W), dtype=np.float32)
    n_strokes = 74
    for _ in range(n_strokes):
        cx = rng.uniform(0, W); cy = rng.uniform(0, H)
        ang = rng.choice([rng.uniform(-1.15, -0.25), rng.uniform(0.25, 1.15)])  # 斜向（相对水平）
        L = rng.uniform(26.0, 82.0); Wd = rng.uniform(2.2, 5.2)
        rad = int(max(L, Wd)) + 4
        x0 = int(cx) - rad; x1 = int(cx) + rad
        y0 = int(cy) - rad; y1 = int(cy) + rad
        xs = np.arange(x0, x1, dtype=np.float32) + 0.5
        ys = np.arange(y0, y1, dtype=np.float32) + 0.5
        X, Y = np.meshgrid(xs, ys)
        px, py = X - cx, Y - cy
        ca, sa = math.cos(ang), math.sin(ang)
        u = px * ca + py * sa
        w = -px * sa + py * ca
        mask = (np.abs(u) <= L * 0.5) & (np.abs(w) <= Wd * 0.5)
        if not mask.any():
            continue
        # 浅平面：垂直刀痕方向线性斜面 + 边缘柔化
        ramp = np.clip(w / (Wd * 0.5 + 0.4), -1.0, 1.0)
        soft = np.clip((1.0 - np.maximum(np.abs(u) / (L * 0.5), np.abs(w) / (Wd * 0.5))) * 5.0, 0.0, 1.0)
        amp = rng.uniform(0.16, 0.32)
        iy0, iy1 = y0 % H, (y1 % H) + 1 if y0 % H + (y1 - y0) <= H else H
        # 不跨边界，简化：仅写入未越界区域
        if x0 < 0 or x1 > W or y0 < 0 or y1 > H:
            continue
        knife[y0:y1, x0:x1] += amp * soft * ramp * mask
        knife_tone[y0:y1, x0:x1] += mask.astype(np.float32) * rng.uniform(-1.0, 1.0) * soft

    height = height + 1.15 * knife
    height = (height - height.mean()) / (height.std() + 1e-8)

    # 法线贴图（OpenGL 约定：+X 右 / +Y 上）
    gy, gx = np.gradient(height)
    slope = math.sqrt(float((gx * gx + gy * gy).mean()))
    scale = 0.38 / (slope + 1e-8)
    nx = -gx * scale
    ny = -gy * scale
    nz = np.ones_like(nx)
    ln = np.sqrt(nx * nx + ny * ny + nz * nz)
    nx /= ln; ny /= ln; nz /= ln
    normal_rgb = np.stack([nx * 0.5 + 0.5, ny * 0.5 + 0.5, nz * 0.5 + 0.5], axis=-1).astype(np.float32)

    # 粗糙度贴图（0..1，材质 Map Range 再映射 0.44–0.66 / 0.52–0.76）
    rough = 0.50 - 0.07 * np.clip(height, -2.0, 2.0) / 2.0 + 0.05 * mottle + 0.03 * micro
    rough = np.clip(rough, 0.05, 0.95).astype(np.float32)

    # 反照率（读取原 albedo 均值作为基调，保持 #A98B5F 暖黄褐观感）
    return fibers, streak, patina, mottle, low_warm, height, knife_tone, normal_rgb, rough


def get_pixel_array(img):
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


def refine_textures(materials):
    # 读取原 albedo 均值（任一材质）
    albedo_old = None
    for m in materials:
        for n in m.node_tree.nodes:
            if n.type == "TEX_IMAGE" and n.image and "albedo" in n.image.name.lower():
                albedo_old = n.image
                break
        if albedo_old:
            break
    if albedo_old is None:
        raise RuntimeError("original albedo not found")
    src = get_pixel_array(albedo_old)[..., :3]
    base_mean = src.mean(axis=(0, 1)).astype(np.float32)
    log("orig albedo mean sRGB", np.round(base_mean, 4).tolist())

    (fibers, streak, patina, mottle, low_warm, height,
     knife_tone, normal_rgb, rough) = generate_bamboo_textures()

    # 反照率：沟槽较深、脊部较亮，叠加包浆与刀削明暗
    t = np.clip(0.50 + 0.165 * np.clip(fibers, -2.4, 2.4) + 0.045 * mottle, 0.0, 1.0)
    tone = 0.70 + 0.60 * t                    # 0.70..1.30 × 原均值
    tone -= 0.16 * np.clip(streak, 0, 2.2) / 2.2
    tone *= (1.0 - 0.27 * patina)
    tone += 0.085 * knife_tone
    tone = np.clip(tone, 0.48, 1.38)
    albedo = base_mean[None, None, :] * tone[..., None]
    # 轻微冷暖变化（低对比，避免色斑过大）
    albedo[..., 0] *= (1.0 + 0.025 * low_warm)
    albedo[..., 2] *= (1.0 - 0.030 * low_warm)
    albedo = np.clip(albedo, 0.0, 1.0).astype(np.float32)

    img_albedo = make_packed_image("bamboo_maitreya_refined_albedo.png", albedo, "sRGB")
    img_normal = make_packed_image("bamboo_maitreya_refined_normal.png", normal_rgb, "Non-Color")
    img_rough = make_packed_image("bamboo_maitreya_refined_rough.png", rough, "Non-Color")
    log("refined textures packed", bool(img_albedo.packed_file), bool(img_normal.packed_file),
        bool(img_rough.packed_file))

    for m in materials:
        for n in m.node_tree.nodes:
            if n.type != "TEX_IMAGE" or not n.image:
                continue
            nm = n.image.name.lower()
            if "albedo" in nm:
                n.image = img_albedo
            elif "normal" in nm:
                n.image = img_normal
            elif "rough" in nm:
                n.image = img_rough
        m["REFINED"] = 1
        m["REFINED_NOTE"] = "T18-10 竹纤维竖向直纹/刀削浅痕/包浆 refined 贴图（packed，不覆盖原 textures）"


# ----------------------------------------------------------------------------
# 几何细节
# ----------------------------------------------------------------------------
def add_ellipsoid_to_bm(bm, center, scale, rot_mat):
    M = Matrix.Translation(Vector(center)) @ rot_mat.to_4x4() @ Matrix.Diagonal(Vector((scale[0], scale[1], scale[2], 1.0)))
    bmesh.ops.create_icosphere(bm, subdivisions=2, radius=1.0, matrix=M)


def new_mesh_obj(name, bm, mat, coll, parent):
    mesh = bpy.data.meshes.new(name + "_mesh")
    bm.to_mesh(mesh)
    bm.free()
    for p in mesh.polygons:
        p.use_smooth = True
    # 与原模型一致的圆柱投影 UV（u=atan2(-y,-x)/2π×1.6, v=z/0.12），保证 GLB 里可采样竹材贴图
    uvl = mesh.uv_layers.new(name="UVMap")
    loops = mesh.loops
    verts = mesh.vertices
    for li in range(len(loops)):
        co = verts[loops[li].vertex_index].co
        u = (math.atan2(-co.y, -co.x) / (2.0 * math.pi)) * 1.6
        v = co.z / 0.12
        uvl.data[li].uv = (u, v)
    mesh.materials.append(mat)
    ob = bpy.data.objects.new(name, mesh)
    coll.objects.link(ob)
    ob.parent = parent
    ob.matrix_parent_inverse = parent.matrix_world.inverted()
    ob["REFINED"] = 1
    ob["REFINED_TRIS"] = tri_count(mesh)
    return ob


def add_hair_knots(materials, coll):
    mat = materials[0]
    new_objs = []
    for cname in ["Child_1", "Child_2", "Child_3", "Child_4", "Child_5"]:
        ob = bpy.data.objects[cname]
        vs = [v.co for v in ob.data.vertices]
        zmax = max(v.z for v in vs)
        top = [v for v in vs if v.z >= zmax - 0.0018]
        cx = sum(v.x for v in top) / len(top)
        cy = sum(v.y for v in top) / len(top)
        # 小发髻：半嵌入头顶（底半在头内），略椭圆，微随机倾斜
        ang = (0.16 * (int(cname[-1]) - 3), 0.10 * ((int(cname[-1]) % 2) * 2 - 1), 0.5 * int(cname[-1]))
        rot = (Matrix.Rotation(ang[0], 3, "X") @ Matrix.Rotation(ang[1], 3, "Y") @ Matrix.Rotation(ang[2], 3, "Z"))
        bm = bmesh.new()
        add_ellipsoid_to_bm(bm, (cx, cy, zmax + 0.0006), (0.0031, 0.0031, 0.0027), rot)
        name = f"Refined_{cname}_HairKnot"
        no = new_mesh_obj(name, bm, mat, coll, ob)
        no["REFINED_NOTE"] = "童子发髻小体块（半嵌入头顶，T18-10）"
        new_objs.append(no)
        log("hairknot", name, "top", [round(cx, 4), round(cy, 4), round(zmax, 4)], "tris", no["REFINED_TRIS"])
    return new_objs


def ray_front(obj, x, z):
    inv = obj.matrix_world.inverted()
    origin = inv @ Vector((x, -0.20, z))
    direction = (inv.to_3x3() @ Vector((0.0, 1.0, 0.0))).normalized()
    hit, loc, nor, idx = obj.ray_cast(origin, direction)
    if not hit:
        return None
    wloc = obj.matrix_world @ loc
    wnor = (obj.matrix_world.to_3x3() @ nor).normalized()
    return wloc, wnor


def add_robe_folds(materials, coll):
    mai = bpy.data.objects["Maitreya"]
    mat = materials[0]
    bm = bmesh.new()
    polylines = [
        [(0.0260, 0.0615), (0.0225, 0.0675), (0.0185, 0.0735), (0.0145, 0.0805), (0.0100, 0.0875)],
        [(-0.0260, 0.0615), (-0.0225, 0.0675), (-0.0185, 0.0735), (-0.0145, 0.0805), (-0.0100, 0.0875)],
        [(0.0315, 0.0595), (0.0280, 0.0665), (0.0240, 0.0735)],
        [(-0.0315, 0.0595), (-0.0280, 0.0665), (-0.0240, 0.0735)],
    ]
    seg = 0
    for line in polylines:
        hits = []
        for (x, z) in line:
            r = ray_front(mai, x, z)
            if r is None:
                log("WARN ray miss", x, z); continue
            hits.append(r)
        for i in range(len(hits) - 1):
            p0, n0 = hits[i]; p1, n1 = hits[i + 1]
            center = (p0 + p1) * 0.5
            nor = (n0 + n1) * 0.5
            if nor.length < 1e-6:
                nor = n0
            nor.normalize()
            seg_vec = p1 - p0
            seg_len = seg_vec.length
            if seg_len < 1e-6:
                continue
            t = seg_vec.normalized()
            # 沿法线略微外抬（半嵌入：椭圆厚 0.0018，中心抬 0.0002）
            center = center + nor * 0.0001
            b = nor.cross(t).normalized()
            rot = Matrix((t, b, nor)).transposed()  # 列向量为 t,b,nor
            semi_len = max(seg_len * 0.5 * 1.32, 0.0038)
            add_ellipsoid_to_bm(bm, center, (semi_len, 0.0020, 0.0014), rot)
            seg += 1
    name = "Refined_RobeFolds"
    ob = new_mesh_obj(name, bm, mat, coll, mai)
    ob["REFINED_NOTE"] = f"衣襟/袍纹浅浮衣褶 {seg} 段（贴合原 Maitreya 表面半嵌入，T18-10）"
    log("robfolds", name, "segments", seg, "tris", ob["REFINED_TRIS"])
    return [ob]


# ----------------------------------------------------------------------------
# 相机/渲染
# ----------------------------------------------------------------------------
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
    originals = {}
    for nm in MODEL_OBJS:
        ob = bpy.data.objects.get(nm)
        if ob is None or ob.type != "MESH":
            raise RuntimeError("missing model object " + nm)
        t = tri_count(ob.data)
        if t != ORIG_TRIS[nm]:
            raise RuntimeError("baseline mismatch %s tris=%d expected %d" % (nm, t, ORIG_TRIS[nm]))
        originals[nm] = ob
    tot0 = sum(tri_count(o.data) for o in originals.values())
    log("baseline objects", len(originals), "tris", tot0)
    if tot0 != ORIG_TOTAL:
        raise RuntimeError("baseline total mismatch")

    # 材质：M_Bamboo（主体/童子/腹）、M_Bamboo_Base（底座）
    m_bamboo = bpy.data.materials.get("M_Bamboo")
    m_base = bpy.data.materials.get("M_Bamboo_Base")
    if m_bamboo is None or m_base is None:
        raise RuntimeError("materials not found")
    refine_textures([m_bamboo, m_base])

    # 新细节集合（挂原场景 collection 便于管理）
    ref_coll = bpy.data.collections.get("Refined_Details")
    if ref_coll is None:
        ref_coll = bpy.data.collections.new("Refined_Details")
        scene.collection.children.link(ref_coll)
    new_objs = []
    new_objs += add_hair_knots([m_bamboo], ref_coll)
    new_objs += add_robe_folds([m_bamboo], ref_coll)

    new_tris = sum(tri_count(o.data) for o in new_objs)
    total = tot0 + new_tris
    log("new objects", [(o.name, tri_count(o.data)) for o in new_objs])
    log("new tris", new_tris, "total tris", total, "budget", MAX_TOTAL)
    if total > MAX_TOTAL:
        raise RuntimeError("budget exceeded %d > %d" % (total, MAX_TOTAL))

    # 相机（不导出）
    cam_data = bpy.data.cameras.new("Refined_CAM")
    cam_data.sensor_width = 36.0
    cam_data.clip_start = 0.005
    cam_data.clip_end = 20.0
    cam = bpy.data.objects.new("Refined_CAM", cam_data)
    scene.collection.objects.link(cam)
    scene.camera = cam
    place_camera(cam, -90.0, 8.0, 0.40, (0.0, -0.002, 0.060), 85.0, None)

    bpy.ops.wm.save_as_mainfile(filepath=OUT_BLEND)
    log("saved", OUT_BLEND)

    # 导出：仅 8 个原模型对象 + 6 个 Refined 子对象
    export_objs = list(originals.values()) + new_objs
    bpy.ops.object.select_all(action="DESELECT")
    for ob in export_objs:
        ob.hide_set(False)
        ob.select_set(True)
    bpy.context.view_layer.objects.active = originals["Maitreya"]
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
        scene.view_settings.exposure = -0.38
        views = [
            ("front", -90.0, 8.0, 0.40, (0.0, -0.002, 0.060), 85.0, None, None),
            ("3q", -55.0, 15.0, 0.39, (0.0, -0.002, 0.060), 75.0, None, None),
            ("detail", -90.0, 5.0, 0.27, (0.0, -0.010, 0.080), 90.0, 22.0, 0.235),
        ]
        for tag, az, el, dist, tgt, lens, fstop, fd in views:
            place_camera(cam, az, el, dist, tgt, lens, fstop, fd)
            if do_preview:
                out = os.path.join(os.environ.get("TEMP", BASE), f"bmr_refined_prev_{tag}.png")
            else:
                out = os.path.join(BASE, f"bamboo_maitreya_refined_{tag}.png")
            scene.render.filepath = out
            log("render", tag, out)
            bpy.ops.render.render(write_still=True)
        log("renders done")


if __name__ == "__main__":
    main()