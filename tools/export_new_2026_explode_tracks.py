# -*- coding: utf-8 -*-
"""Blender 5.3 headless export: bake the 12 s explode choreography of the 2026-12-31
new artifacts into a Unity-friendly track table (`<id>_explode_meta.json`).

The assembled GLB already contains every rigid part as a root node whose node names
match the Blender mesh object names.  For Unity we sample each part's local TRS at
15 Hz (every 2 frames + last frame) in glTF coordinates and convert to the Unity
runtime track format:
  pos_g = (x_b, z_b, -y_b)
  rot_g = quat(C * R_b * C^-1)  (xyzw)
The Unity `ExhibitDisassemblyController` converts glTF TRS to Unity handedness when
applying the tracks (same conversion as glTFast).
"""
import bpy, json, os, shutil, struct, sys
from mathutils import Matrix, Vector

C = Matrix(((1, 0, 0, 0), (0, 0, 1, 0), (0, -1, 0, 0), (0, 0, 0, 1)))
CONFIGS = {
    "lianhe_fanghu": {
        "source_folder": "莲鹤方壶建模",
        "glb": "莲鹤方壶_组装模型.glb",
        "title": "春秋·莲鹤方壶 · 实时爆炸拆解动画",
        "description": "河南博物院藏春秋莲鹤方壶（1923 年新郑李家楼郑公大墓出土）教学复原模型：93 个独立构件，12 s / 360 帧分层拆解。",
        "fact_note": "教学复原示意，非馆藏扫描或原件实测；形制约 117 cm 高，莲瓣盖顶立鹤、双龙耳、四角飞龙与圈足伏兽分层呈现。",
        "variant": "new_2026_tracks",
        "variant_label": "新作实时拆解动画（12 s / 360 帧）",
        "label_show_ef": 0.82,
        "labels": [
            ("仙鹤振翅 · 莲瓣再绽", "鹤身"),
            ("双龙耳与腹龙分层外展", "龙耳前爪_右"),
            ("六道纹饰带 · 圈足伏兽逐层拆开", "纹饰带_腹上"),
        ],
        "phases": [
            (1, 20, "组装定格"),
            (20, 58, "仙鹤与莲瓣初绽"),
            (58, 210, "自顶而下分层炸开"),
            (210, 260, "爆炸全景绕览"),
            (258, 300, "高潮 · 莲鹤齐鸣"),
            (300, 360, "金辉定格"),
        ],
    },
    "grape_silver_sachet": {
        "source_folder": "香囊建模",
        "glb": "香囊_组装模型.glb",
        "title": "唐·葡萄花鸟纹银香囊 · 实时爆炸拆解动画",
        "description": "陕西历史博物馆藏唐葡萄花鸟纹银香囊（1963 年西安沙坡村出土）教学复原模型：44 个独立构件，12 s / 360 帧逐层解构。",
        "fact_note": "教学复原示意，非馆藏扫描；直径约 4.6 cm，银胎镂空葡萄花鸟纹，上下半球以铰链/钩扣开合，内外机环与金盂保持平衡。",
        "variant": "new_2026_tracks",
        "variant_label": "新作实时拆解动画（12 s / 360 帧）",
        "label_show_ef": 0.82,
        "labels": [
            ("十一节链饰升腾成香柱", "链条_06"),
            ("内外机环正交套叠 · 金盂居中", "金香盂"),
            ("上下十二瓣如花冠盛放", "上半球瓣_01"),
        ],
        "phases": [
            (1, 18, "组装定格"),
            (18, 80, "链饰与顶钮启封"),
            (80, 205, "十二瓣壳逐层绽放 · 机环金盂显露"),
            (206, 252, "爆炸全景绕览"),
            (252, 296, "高潮 · 香满长安"),
            (296, 360, "银辉定格"),
        ],
    },
    "bronze_jianfou": {
        "source_folder": "铜鉴缶建模",
        "glb": "铜鉴缶_组装模型.glb",
        "title": "战国·曾侯乙铜鉴缶（铜冰鉴）· 实时爆炸拆解动画",
        "description": "湖北省博物馆藏战国曾侯乙铜鉴缶（1978 年随州擂鼓墩曾侯乙墓出土）教学复原模型：43 个独立构件，12 s / 360 帧拆解鉴缶套合结构。",
        "fact_note": "教学复原示意，非馆藏扫描；鉴缶相套，鉴内可盛冰/水、缶内盛酒，八攀龙、接檐铜饰、四环钮、兽足与铜勺分层展开。",
        "variant": "new_2026_tracks",
        "variant_label": "新作实时拆解动画（12 s / 360 帧）",
        "label_show_ef": 0.82,
        "labels": [
            ("方盖悬顶 · 四环钮与八攀龙外翻", "缶_盖"),
            ("缶身自鉴内升起 · 八接檐四角飞散", "缶_腹体"),
            ("铜勺斜掠 · 鉴内三钩与插销留底", "勺_斗"),
        ],
        "phases": [
            (1, 20, "组装定格"),
            (20, 112, "口沿分离 · 缶身升起"),
            (112, 205, "攀龙接檐与铜勺飞散"),
            (206, 252, "爆炸全景绕览"),
            (252, 300, "高潮 · 冰鉴寒光"),
            (300, 360, "青铜定格"),
        ],
    },
}


def quat_xyzw(q):
    return [q.x, q.y, q.z, q.w]


def main():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    if len(argv) < 2:
        raise SystemExit("usage: blender -b <blend> --python export_new_2026_explode_tracks.py -- <id> <repo_root>")
    exhibit_id, repo = argv[0], argv[1]
    cfg = CONFIGS[exhibit_id]
    src_dir = os.path.join(repo, "assets", cfg["source_folder"], "模型与动画")
    glb_src = os.path.join(src_dir, cfg["glb"])
    out_dir = os.path.join(repo, "assets", "models", exhibit_id)
    os.makedirs(out_dir, exist_ok=True)
    out_glb = os.path.join(out_dir, exhibit_id + "_explode.glb")
    out_display = os.path.join(out_dir, exhibit_id + ".glb")
    out_meta = os.path.join(out_dir, exhibit_id + "_explode_meta.json")
    shutil.copyfile(glb_src, out_glb)
    shutil.copyfile(glb_src, out_display)

    b = open(glb_src, "rb").read()
    jl = struct.unpack("<I", b[12:16])[0]
    j = json.loads(b[20:20 + jl])
    node_names = [n.get("name") for n in j.get("nodes", []) if n.get("name")]
    node_by_name = {n.get("name"): n for n in j.get("nodes", []) if n.get("name")}
    missing = [n for n in node_names if bpy.data.objects.get(n) is None]
    if missing:
        raise RuntimeError("GLB nodes missing in blend: " + ", ".join(missing[:10]))

    scene = bpy.context.scene
    fps = scene.render.fps / scene.render.fps_base
    frame_start, frame_end = 1, 360
    frames = sorted(set(list(range(frame_start, frame_end, 2)) + [frame_end]))
    if fps < 29 or fps > 31:
        raise RuntimeError("unexpected fps %.2f" % fps)

    # per node records: pos[n][f][3], rot[n][f][4], scale[n][f][3]
    rec = {n: {"p": [], "r": [], "s": []} for n in node_names}
    extents = []
    for fr in frames:
        scene.frame_set(fr)
        bpy.context.view_layer.update()
        for name in node_names:
            o = bpy.data.objects[name]
            loc, rot, scl = (C @ o.matrix_local @ C.inverted()).decompose()
            rot = rot.copy()
            q = [rot.x, rot.y, rot.z, rot.w]
            prev = rec[name]["r"]
            if prev and sum(q[k] * prev[-1][k] for k in range(4)) < 0:
                q = [-x for x in q]
            rec[name]["p"].append([round(loc.x, 4), round(loc.y, 4), round(loc.z, 4)])
            rec[name]["r"].append([round(x, 5) for x in q])
            rec[name]["s"].append([round(scl.x, 4), round(scl.y, 4), round(scl.z, 4)])
        mn = [1e9, 1e9, 1e9]
        mx = [-1e9, -1e9, -1e9]
        for name in node_names:
            o = bpy.data.objects[name]
            for c in o.bound_box:
                w = o.matrix_world @ Vector(c)
                for k in range(3):
                    mn[k] = min(mn[k], w[k]); mx[k] = max(mx[k], w[k])
        extents.append(max(mx[0] - mn[0], mx[1] - mn[1], mx[2] - mn[2]))

    def max_delta(vals, dim):
        base = vals[0]
        m = 0.0
        for v in vals:
            for k in range(dim):
                m = max(m, abs(v[k] - base[k]))
        return m

    def max_angle(vals):
        base = vals[0]
        mn = 1.0
        for v in vals:
            d = abs(sum(v[k] * base[k] for k in range(4)))
            mn = min(mn, d)
        return 2.0 * __import__("math").acos(min(1.0, mn))

    tracks = []
    for name in node_names:
        r = rec[name]
        dp = max_delta(r["p"], 3)
        da = max_angle(r["r"])
        ds = max_delta(r["s"], 3)
        if dp <= 1e-4 and da <= 1e-3 and ds <= 1e-4:
            continue
        t = {"name": name}
        if dp > 1e-4:
            t["position"] = [x for v in r["p"] for x in v]
        if da > 1e-3:
            t["rotation"] = [x for v in r["r"] for x in v]
        if ds > 1e-4:
            t["scale"] = [x for v in r["s"] for x in v]
        tracks.append(t)

    # Part metadata (base transforms from frame 1) for compatibility / debugging.
    parts = []
    for name in node_names:
        n = node_by_name[name]
        parts.append({
            "name": name,
            "type": "part",
            "base_location": [round(x, 4) for x in rec[name]["p"][0]],
            "stage": -1,
            "distance_vector": [0.0, 0.0, 0.0],
            "window_start": 0.0,
            "window_width": 1.0,
            "easing": "linear",
        })

    # Labels: anchor at the final-frame bbox center of a representative part (glTF root coords).
    scene.frame_set(frame_end)
    bpy.context.view_layer.update()
    labels = []
    for idx, (text, obj_name) in enumerate(cfg["labels"]):
        o = bpy.data.objects.get(obj_name)
        if o is None:
            raise RuntimeError("label object missing: " + obj_name)
        pts = [o.matrix_world @ Vector(c) for c in o.bound_box]
        center = sum(pts, Vector()) / 8.0
        anchor_g = [round(center.x, 4), round(center.z, 4), round(-center.y, 4)]
        labels.append({
            "name": "LBL_%d" % (idx + 1),
            "text": text,
            "anchor": anchor_g,
            "visible_when": "ef >= %.2f" % cfg["label_show_ef"],
        })

    phases = [{"frame_from": a, "frame_to": b, "text": t} for a, b, t in cfg["phases"]]
    e0 = max(extents[0], 1e-4)
    fit_factor = round(max(extents) / e0, 3)
    fit_scales = [round(min(1.0, 2.6 * e0 / max(e0, e)), 4) for e in extents]
    meta = {
        "exhibit": exhibit_id,
        "title": cfg["title"],
        "description": cfg["description"],
        "fact_note": cfg["fact_note"],
        "variant": cfg["variant"],
        "variant_label": cfg["variant_label"],
        "label_show_ef": cfg["label_show_ef"],
        "coordinate_system": {
            "units": "m", "up": "+Y (glTF)", "origin": "assembled model base",
            "front": "glTF -Z (Unity +Z)", "source_blender": os.path.basename(bpy.data.filepath),
        },
        "animation": {
            "fps": 30, "frame_start": frame_start, "frame_end": frame_end, "duration_sec": 12.0,
            "keyframes": [{"frame": frame_start, "value": 0.0, "interpolation": "LINEAR"},
                          {"frame": frame_end, "value": 1.0, "interpolation": "LINEAR"}],
        },
        "parts": parts,
        "labels": labels,
        "phases": phases,
        "fit": {
            "max_extent_factor": fit_factor,
            "assembled_extent_m": round(e0, 4),
            "note": "Unity 拆解时按此曲线缩放 explodeRoot，爆炸最大包络不超过装配体最大边长的 2.6 倍",
            "scale_at_sample": fit_scales,
        },
        "tracks": {
            "fps": 30, "frame_start": frame_start, "frame_end": frame_end,
            "sample_frames": frames, "coordinate_system": "glTF local TRS (Y-up, xyzw)",
            "parts": tracks,
        },
        "export_info": {
            "source_blend": os.path.basename(bpy.data.filepath),
            "source_glb": cfg["glb"],
            "parts_total": len(parts),
            "parts_animated": len(tracks),
            "samples": len(frames),
            "explode_extent_factor": round(max(extents) / e0, 3),
        },
    }
    with open(out_meta, "w", encoding="utf-8") as f:
        json.dump(meta, f, ensure_ascii=False, separators=(",", ":"))
    print("EXPORTED", exhibit_id, "parts", len(parts), "animated", len(tracks),
          "samples", len(frames), "meta_bytes", os.path.getsize(out_meta),
          "glb_bytes", os.path.getsize(out_glb))


main()
