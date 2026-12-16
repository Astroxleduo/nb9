#!/usr/bin/env python
# -*- coding: utf-8 -*-
"""T18-6 · bronze_mirror_chariot 静态模型精修（T18 静态模型试点）

将原 `bronze_mirror_chariot.blend` 中单个合并网格 `Bronze_Mirror`（66,220 三角面）
按连通分量 + 语义区域拆为 17 个可独立编辑的 `BM_*` 对象（不删面、不减面）：
  BM_Mirror_Body, BM_Knob, BM_Scene_Shenren/Chariot/Beast/Dance,
  BM_Nipple_01..04, BM_NippleRing_01..04, BM_ShortRays, BM_Sawtooth, BM_RopeBeads
所有对象保留原网格顶点/面/UV/材质槽（M_Bronze_Mirror_V2 / M_Mirror_Face.001）。
另存 bronze_mirror_chariot_refined.blend / .glb（同目录，不覆盖原 .blend/.glb/三张原图）。
可选 `-- --render-stills` 渲染 3 张 1400×1400 / 160 spp / AgX 精修验证帧。

用法（本目录下）：
  blender -b bronze_mirror_chariot.blend --python build_refined.py
  blender -b bronze_mirror_chariot.blend --python build_refined.py -- --render-stills
"""
from __future__ import annotations
import bpy, bmesh, math, os, sys
from mathutils import Vector, Matrix
from collections import defaultdict

BASE = os.path.dirname(os.path.abspath(__file__))
SRC_OBJ = "Bronze_Mirror"
OUT_BLEND = os.path.join(BASE, "bronze_mirror_chariot_refined.blend")
OUT_GLB = os.path.join(BASE, "bronze_mirror_chariot_refined.glb")


def log(*a):
    print("[BM-REFINED]", *a, flush=True)


def segment(mesh):
    n = len(mesh.vertices)
    parent = list(range(n))

    def find(a):
        while parent[a] != a:
            parent[a] = parent[parent[a]]
            a = parent[a]
        return a

    def union(a, b):
        ra, rb = find(a), find(b)
        if ra != rb:
            parent[rb] = ra

    for e in mesh.edges:
        union(e.vertices[0], e.vertices[1])
    comp_faces = defaultdict(list)
    comp_verts = defaultdict(list)
    for i in range(n):
        comp_verts[find(i)].append(i)
    for p in mesh.polygons:
        comp_faces[find(p.vertices[0])].append(p.index)
    comps = []
    for root, vs in comp_verts.items():
        co = [mesh.vertices[i].co for i in vs]
        ctr = sum(co, Vector()) / max(1, len(co))
        mn = Vector((min(c.x for c in co), min(c.y for c in co), min(c.z for c in co)))
        mx = Vector((max(c.x for c in co), max(c.y for c in co), max(c.z for c in co)))
        rxy = math.hypot(ctr.x, ctr.y)
        ang = (math.degrees(math.atan2(ctr.y, ctr.x)) + 360.0) % 360.0
        comps.append({"verts": len(vs), "faces": comp_faces.get(root, []),
                      "ctr": ctr, "mn": mn, "mx": mx, "r": rxy, "ang": ang})
    return comps


def classify(c):
    nv = c["verts"]
    r = c["r"]
    ang = c["ang"]
    zmin, zmax = c["mn"].z, c["mx"].z
    if nv > 8000:
        return "BM_Mirror_Body"
    if r < 0.018 and zmax > 0.012:
        return "BM_Knob"
    # 四场景浮雕：扁平板状 z 0.0049–0.0066，位于主纹带 r 0.02–0.066，按角度象限归属
    if zmin >= 0.0045 and zmax <= 0.0075 and 0.018 < r < 0.066 and nv > 200:
        if ang >= 315.0 or ang < 45.0:
            return "BM_Scene_Shenren"   # θ=0° 神人
        if ang < 135.0:
            return "BM_Scene_Chariot"    # θ=90° 车马
        if ang < 225.0:
            return "BM_Scene_Beast"      # θ=180° 奔兽
        return "BM_Scene_Dance"          # θ=270° 歌舞
    # 四乳钉：中心 (45°+90k, r=46.5mm)，按最近 45° 对角编号，避免 44.999/45 浮点边界误分
    if 0.035 < r < 0.056 and nv > 500:
        k = int(round(((ang - 45.0) % 360.0) / 90.0)) % 4
        return "BM_Nipple_%02d" % (k + 1)
    if 0.035 < r < 0.056 and 100 <= nv <= 400 and zmin < 0.0045:
        k = int(round(((ang - 45.0) % 360.0) / 90.0)) % 4
        return "BM_NippleRing_%02d" % (k + 1)
    if r < 0.025:
        return "BM_ShortRays"            # 钮外 40 根短斜线纹
    if 0.062 < r < 0.078:
        return "BM_Sawtooth"             # 72 个锯齿纹
    if 0.078 <= r < 0.088:
        return "BM_RopeBeads"            # 84 颗绳纹珠
    return "BM_Other"


def extract_group(src_obj, src_mesh, keep_faces, name, coll):
    dup = src_obj.copy()
    dup.data = src_mesh.copy()
    dup.name = name
    dup.data.name = name + "_mesh"
    coll.objects.link(dup)
    for c in list(dup.users_collection):
        if c is not coll:
            c.objects.unlink(dup)
    bm = bmesh.new()
    bm.from_mesh(dup.data)
    bm.faces.ensure_lookup_table()
    keep = set(keep_faces)
    dead = [f for f in bm.faces if f.index not in keep]
    if dead:
        bmesh.ops.delete(bm, geom=dead, context="FACES")
    loose = [v for v in bm.verts if not v.link_faces]
    if loose:
        bmesh.ops.delete(bm, geom=loose, context="VERTS")
    bm.to_mesh(dup.data)
    bm.free()
    dup.data.update()
    dup["BM_REFINED"] = 1
    dup["BM_FACES"] = len(keep_faces)
    dup["BM_TRIS"] = sum(len(p.vertices) - 2 for p in dup.data.polygons)
    return dup


def make_camera(scene):
    cam_data = bpy.data.cameras.new("BM_CAM")
    cam_data.sensor_width = 36.0
    cam_data.clip_start = 0.01
    cam_data.clip_end = 10.0
    cam = bpy.data.objects.new("BM_CAM", cam_data)
    scene.collection.objects.link(cam)
    scene.camera = cam
    return cam


def place_camera(cam, az_deg, el_deg, dist, target, lens, fstop=None):
    az = math.radians(az_deg)
    el = math.radians(el_deg)
    tgt = Vector(target)
    pos = tgt + Vector((math.sin(az) * math.cos(el), math.cos(az) * math.cos(el), math.sin(el))) * dist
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
    src_obj = bpy.data.objects.get(SRC_OBJ)
    if src_obj is None or src_obj.type != "MESH":
        raise RuntimeError("Bronze_Mirror mesh not found")
    src_mesh = src_obj.data
    orig_faces = len(src_mesh.polygons)
    orig_tris = sum(len(p.vertices) - 2 for p in src_mesh.polygons)
    log("source faces", orig_faces, "tris", orig_tris, "verts", len(src_mesh.vertices),
        "materials", [m.name if m else None for m in src_mesh.materials])

    coll = bpy.data.collections.get("BM_Refined")
    if coll is None:
        coll = bpy.data.collections.new("BM_Refined")
        scene.collection.children.link(coll)

    comps = segment(src_mesh)
    groups = defaultdict(list)
    for c in comps:
        groups[classify(c)].extend(c["faces"])
    if "BM_Other" in groups and groups["BM_Other"]:
        log("WARNING unclassified faces:", len(groups["BM_Other"]))
        raise RuntimeError("unclassified faces: %d" % len(groups["BM_Other"]))
    assigned = sum(len(v) for v in groups.values())
    if assigned != orig_faces or len(set(f for v in groups.values() for f in v)) != orig_faces:
        raise RuntimeError("face assignment mismatch assigned=%d orig=%d" % (assigned, orig_faces))

    order = ["BM_Mirror_Body", "BM_Knob", "BM_Scene_Shenren", "BM_Scene_Chariot",
             "BM_Scene_Beast", "BM_Scene_Dance",
             "BM_Nipple_01", "BM_Nipple_02", "BM_Nipple_03", "BM_Nipple_04",
             "BM_NippleRing_01", "BM_NippleRing_02", "BM_NippleRing_03", "BM_NippleRing_04",
             "BM_ShortRays", "BM_Sawtooth", "BM_RopeBeads"]
    parts = []
    for name in order:
        flist = groups.get(name, [])
        if not flist:
            raise RuntimeError("empty group " + name)
        ob = extract_group(src_obj, src_mesh, flist, name, coll)
        parts.append(ob)
        log("part", name, "faces", len(flist), "tris", ob["BM_TRIS"])

    # 移除源合并对象（精修场景中由 BM_* 完整承载全部 66,220 面；原 .blend 未改）
    bpy.data.objects.remove(src_obj, do_unlink=True)

    # ---------- 精修版相机（原灯光/世界/地面/相机位由渲染段临时设置）
    cam = make_camera(scene)
    place_camera(cam, 0.0, 89.0, 0.50, (0.0, 0.0, 0.004), 85.0, None)
    scene.frame_start = 1
    scene.frame_end = 1

    # ---------- 保存 blend（不覆盖原文件）
    bpy.ops.wm.save_as_mainfile(filepath=OUT_BLEND)
    log("saved", OUT_BLEND)

    # ---------- 导出 refined GLB（只选 BM_* 模型对象，不含相机/灯光/地面）
    bpy.ops.object.select_all(action="DESELECT")
    for ob in parts:
        ob.hide_set(False)
        ob.select_set(True)
    bpy.context.view_layer.objects.active = parts[0]
    bpy.ops.export_scene.gltf(filepath=OUT_GLB, export_format="GLB", use_selection=True,
                              export_apply=True, export_materials="EXPORT", export_yup=True,
                              export_animations=False, export_cameras=False, export_lights=False)
    log("exported", OUT_GLB, len(parts), "objects")

    # ---------- 面数 / 对象校验
    out_faces = sum(len(o.data.polygons) for o in parts)
    out_tris = sum(len(p.vertices) - 2 for o in parts for p in o.data.polygons)
    log("verify faces", out_faces, "orig", orig_faces, "tris", out_tris, "orig", orig_tris, "objects", len(parts))
    if out_faces != orig_faces or out_tris != orig_tris:
        raise RuntimeError("face count mismatch after split")

    # ---------- optional refined stills
    if "--render-stills" in sys.argv:
        scene.render.engine = "CYCLES"
        scene.cycles.device = "CPU"
        scene.cycles.samples = 160
        scene.cycles.use_denoising = True
        scene.render.resolution_x = 1400
        scene.render.resolution_y = 1400
        scene.render.resolution_percentage = 100
        scene.render.image_settings.media_type = "IMAGE"
        scene.render.image_settings.file_format = "PNG"
        scene.render.image_settings.color_mode = "RGB"
        scene.view_settings.view_transform = "AgX"
        try:
            scene.view_settings.look = "AgX - Medium High Contrast"
        except Exception:
            pass
        scene.view_settings.exposure = 0.0
        views = [
            ("front", 0.0, 89.0, 0.50, (0.0, 0.0, 0.004), 85.0, None),
            ("3q", 35.0, 42.0, 0.46, (0.0, 0.0, 0.004), 85.0, None),
            ("detail", 20.0, 55.0, 0.19, (0.001, 0.0485, 0.006), 100.0, 22.0),
        ]
        for tag, az, el, dist, tgt, lens, fstop in views:
            place_camera(cam, az, el, dist, tgt, lens, fstop)
            scene.render.filepath = os.path.join(BASE, f"bronze_mirror_chariot_refined_{tag}.png")
            log("render", tag, scene.render.filepath)
            bpy.ops.render.render(write_still=True)
        log("stills done")


if __name__ == "__main__":
    main()