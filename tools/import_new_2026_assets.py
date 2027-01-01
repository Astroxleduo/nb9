# -*- coding: utf-8 -*-
"""Import the 2026-12-31 new artifact models & explode animations into nb9's
extended exhibition index (data files only; Unity behavior is in C#).

Idempotent: re-running refreshes covers / bone copies / the `new_models_2026`
group in assets/models/extended_index.json without touching other groups.
"""
import json
import os
import shutil
import struct
import sys
from PIL import Image

REPO = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
ASSETS = os.path.join(REPO, "assets")
COVERS = os.path.join(ASSETS, "models", "covers")


def make_cover(src, dst):
    im = Image.open(src).convert("RGB")
    # cover 4:3 (800x600) with dark letterbox
    tw, th = 800, 600
    r = min(tw / im.width, th / im.height)
    nw, nh = max(1, round(im.width * r)), max(1, round(im.height * r))
    im = im.resize((nw, nh), Image.LANCZOS)
    canvas = Image.new("RGB", (tw, th), (18, 16, 14))
    canvas.paste(im, ((tw - nw) // 2, (th - nh) // 2))
    canvas.save(dst, "WEBP", quality=86, method=6)


def glb_stats(path):
    b = open(path, "rb").read()
    jl = struct.unpack("<I", b[12:16])[0]
    j = json.loads(b[20:20 + jl])
    return {
        "bytes": os.path.getsize(path),
        "nodes": len([n for n in j.get("nodes", []) if "mesh" in n]),
        "materials": len(j.get("materials", [])),
    }


def main():
    os.makedirs(COVERS, exist_ok=True)
    covers = {
        "lianhe_fanghu": os.path.join(ASSETS, "莲鹤方壶建模", "模型与动画", "审查截图", "R3", "01_整体_右前3-4.png"),
        "grape_silver_sachet": os.path.join(ASSETS, "香囊建模", "模型与动画", "审查截图", "R3", "01_整体_右前3-4.png"),
        "bronze_jianfou": os.path.join(ASSETS, "铜鉴缶建模", "模型与动画", "审查截图", "R3", "01_定稿_右前主视.png"),
        "hemudu_bone_si": os.path.join(ASSETS, "models", "hemudu_bone_si", "hemudu_bone_si_hafted_3q.png"),
    }
    for eid, src in covers.items():
        make_cover(src, os.path.join(COVERS, eid + ".webp"))

    # bone si: publish canonical *_explode.* names for the Unity controller (originals untouched)
    bone_dir = os.path.join(ASSETS, "models", "hemudu_bone_si")
    shutil.copyfile(os.path.join(bone_dir, "hemudu_bone_si_hafted_explode.glb"),
                    os.path.join(bone_dir, "hemudu_bone_si_explode.glb"))
    bmeta = json.load(open(os.path.join(bone_dir, "hemudu_bone_si_hafted_explode_meta.json"), encoding="utf-8"))
    bmeta["description"] = "河姆渡文化骨耜装柄复原示意：骨体、木柄残段与 16 圈藤条缠缚三件刚性拆解，展示浅槽、双孔与藤条固定关系。"
    bmeta["label_show_ef"] = 0.55
    bmeta["exhibit"] = "hemudu_bone_si"
    with open(os.path.join(bone_dir, "hemudu_bone_si_explode_meta.json"), "w", encoding="utf-8") as f:
        json.dump(bmeta, f, ensure_ascii=False, indent=1)

    readmes = {
        "lianhe_fanghu": "春秋·莲鹤方壶（教学复原示意）\n源文件：assets/莲鹤方壶建模/模型与动画/莲鹤方壶_爆炸拆解.blend 与 莲鹤方壶_组装模型.glb。\n93 个独立构件；Unity 实时拆解轨道由 tools/export_new_2026_explode_tracks.py 从 Blender 动画烘焙（12 s / 360 帧）。\n本模型为教学复原示意，非馆藏扫描或原件实测。\n",
        "grape_silver_sachet": "唐·葡萄花鸟纹银香囊（教学复原示意）\n源文件：assets/香囊建模/模型与动画/香囊_爆炸拆解.blend 与 香囊_组装模型.glb。\n44 个独立构件；Unity 实时拆解轨道由 tools/export_new_2026_explode_tracks.py 从 Blender 动画烘焙（12 s / 360 帧）。\n本模型为教学复原示意，非馆藏扫描或原件实测。\n",
        "bronze_jianfou": "战国·曾侯乙铜鉴缶 /“铜冰鉴”（教学复原示意）\n源文件：assets/铜鉴缶建模/模型与动画/铜鉴缶_爆炸拆解.blend 与 铜鉴缶_组装模型.glb。\n43 个独立构件；Unity 实时拆解轨道由 tools/export_new_2026_explode_tracks.py 从 Blender 动画烘焙（12 s / 360 帧）。\n本模型为教学复原示意，非馆藏扫描或原件实测。\n",
        "hemudu_bone_si": "河姆渡文化骨耜（装柄复原示意）\n源文件：assets/models/hemudu_bone_si/hemudu_bone_si_hafted.glb 与 hemudu_bone_si_hafted_explode.glb。\n3 个刚性构件（骨体 / 木柄残段 / 16 圈藤条缠缚）；装柄拆解 10 s。\n本模型为教学示意复刻，非馆藏扫描或原件实测。\n",
    }
    for eid, txt in readmes.items():
        d = os.path.join(ASSETS, "models", eid)
        os.makedirs(d, exist_ok=True)
        with open(os.path.join(d, "README.md"), "w", encoding="utf-8") as f:
            f.write(txt)

    gpths = {
        "lianhe_fanghu": "assets/models/lianhe_fanghu/lianhe_fanghu.glb",
        "grape_silver_sachet": "assets/models/grape_silver_sachet/grape_silver_sachet.glb",
        "bronze_jianfou": "assets/models/bronze_jianfou/bronze_jianfou.glb",
        "hemudu_bone_si": "assets/models/hemudu_bone_si/hemudu_bone_si_hafted.glb",
    }
    base = {
        "group": "new_models_2026",
        "category": "2026 新作特别展（教学复原示意 · 非馆藏扫描）",
        "license": "教学复原示意 · 原创建模",
        "source_url": "",
        "suggested_use": "特别展 B 区 / 自由换展 / 结构拆解",
        "recommendation": "支持实时结构拆解动画",
    }
    specs = [
        ("lianhe_fanghu", "春秋·莲鹤方壶（教学复原）",
         "本项目 Blender 5.3 程序化建模（参考河南博物院藏春秋莲鹤方壶公开图像资料）",
         "春秋", "nb9 项目组；参考河南博物院公开资料，非官方复原",
         "教学复原示意，非馆藏扫描或原件实测；93 个构件，支持 12 s 实时爆炸拆解动画（仙鹤振翅、莲瓣再绽、龙耳腹龙与纹带分层）。", 132220),
        ("grape_silver_sachet", "唐·葡萄花鸟纹银香囊（教学复原）",
         "本项目 Blender 5.3 程序化建模（参考陕西历史博物馆藏唐葡萄花鸟纹银香囊公开图像资料）",
         "唐", "nb9 项目组；参考陕西历史博物馆公开资料，非官方复原",
         "教学复原示意，非馆藏扫描或原件实测；44 个构件，支持 12 s 实时爆炸拆解动画（链饰升腾、十二瓣绽放、内外机环与金盂显露）。", 211372),
        ("bronze_jianfou", "战国·曾侯乙铜鉴缶 /“铜冰鉴”（教学复原）",
         "本项目 Blender 5.3 程序化建模（参考湖北省博物馆 / 中国国家博物馆藏曾侯乙铜鉴缶公开图像资料）",
         "战国", "nb9 项目组；参考湖北省博物馆、中国国家博物馆公开资料，非官方复原",
         "教学复原示意，非馆藏扫描或原件实测；43 个构件，支持 12 s 实时爆炸拆解动画（方盖悬顶、缶身升起、八攀龙与八接檐飞散、铜勺斜掠）。", 145638),
        ("hemudu_bone_si", "河姆渡文化骨耜（装柄复原示意）",
         "本项目 Blender 5.3 程序化建模（形制参考宁波博物院、中国国家博物馆、余姚河姆渡遗址博物馆公开资料）",
         "新石器时代·河姆渡文化", "nb9 项目组；形制参考上述馆藏与考古公开资料，属教学示意复刻",
         "教学示意复刻，非馆藏扫描或原件实测；装柄版本含骨体、木柄残段与 16 圈藤条缠缚，支持 10 s 三件刚性拆解。", 43656),
    ]
    items = []
    for eid, name, source, period, attribution, notes, tris in specs:
        glb = gpths[eid]
        st = glb_stats(os.path.join(REPO, glb))
        items.append(dict(base, **{
            "id": eid, "name": name, "glb": glb,
            "cover": "assets/models/covers/%s.webp" % eid,
            "readme": "assets/models/%s/README.md" % eid,
            "source": source, "period": period, "attribution": attribution,
            "notes": notes, "tris": tris, "bytes": st["bytes"],
            "nodes": st["nodes"], "materials": st["materials"],
        }))

    idx_path = os.path.join(ASSETS, "models", "extended_index.json")
    idx = json.load(open(idx_path, encoding="utf-8"))
    group = {"id": "new_models_2026", "title": "2026 新作特展（4 件，教学复原示意）", "items": items}
    groups = [g for g in idx["groups"] if g.get("id") != "new_models_2026"]
    # insert before archived-ish groups? keep active groups order; append at end (still before no archived group)
    groups.append(group)
    idx["groups"] = groups
    idx.setdefault("totals", {})
    idx["totals"]["new_models_2026_items"] = len(items)
    idx["totals"]["new_models_2026_tris"] = sum(i["tris"] for i in items)
    idx["totals"]["new_models_2026_bytes"] = sum(i["bytes"] for i in items)
    if "generated" in idx:
        idx["generated"] = "2027-01-01"
    with open(idx_path, "w", encoding="utf-8") as f:
        json.dump(idx, f, ensure_ascii=False, indent=1)
    print("updated extended_index groups=%d active_items=%d" % (
        len(idx["groups"]), sum(len(g["items"]) for g in idx["groups"])))


if __name__ == "__main__":
    main()
