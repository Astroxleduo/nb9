"""妙色瓷碗 celadon_mise_bowl —— 单件构建脚本（Blender 后台执行）。

blender --background --factory-startup --python parts/celadon_mise_bowl.py -- --item celadon_mise_bowl
"""
import argparse
import math
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
KIT = os.path.dirname(HERE)
sys.path.insert(0, KIT)

import bpy  # noqa: E402
import build_kit as kit  # noqa: E402

MODELS = os.path.dirname(KIT)
ITEM = "celadon_mise_bowl"
OUT_DIR = os.path.join(MODELS, "celadon_mise_bowl")

ap = argparse.ArgumentParser()
ap.add_argument("--item", default=ITEM)
args, _ = ap.parse_known_args()
ITEM = args.item
OUT_DIR = os.path.join(MODELS, ITEM)
TEX_DIR = os.path.join(OUT_DIR, "textures")
os.makedirs(TEX_DIR, exist_ok=True)

# ---------- 贴图（已存在则跳过，便于重跑） ----------
tex_prefix = "mise_bowl"
if not os.path.exists(os.path.join(TEX_DIR, tex_prefix + "_albedo.png")):
    import subprocess
    PY = os.environ.get("PY_SYS", r"D:\Program\Python\Python313\python.exe")
    subprocess.run([PY, os.path.join(KIT, "tex_ceramic.py"),
                    "--out", TEX_DIR, "--prefix", tex_prefix,
                    "--color", "86A794", "--color2", "A8C4B2",
                    "--crack", "0.75", "--seed", "21"], check=True)

# ---------- 场景 ----------
kit.reset_scene()

# 妙色瓷碗：口径 0.152，高 0.052，玉璧底 0.062，壁厚 3 毫米
profile = [
    (0.0008, 0.0000),
    (0.0310, 0.0000),
    (0.0330, 0.0035),
    (0.0360, 0.0090),
    (0.0480, 0.0165),
    (0.0620, 0.0260),
    (0.0730, 0.0390),
    (0.0760, 0.0520),
]
bowl = kit.revolve_profile("YW_Celadon_MiseBowl", profile, segments=96, thick=0.0030)

mat = kit.textured_material("M_Celadon_MiseBowl", TEX_DIR, tex_prefix,
                            base_mult=0.9, rough=(0.08, 0.34), metal=(0.0, 0.0),
                            normal_strength=1.0)
bowl.data.materials.clear()
bowl.data.materials.append(mat)

kit.uv_cylindrical(bowl, height=0.052, radius=0.076)

# ---------- 灯光与渲染 ----------
kit.studio_lights(scale=0.30, ground_z=-0.0004)
kit.setup_render(samples=160, res=1200, exposure=-0.15)

center = (0.0, 0.0, 0.026)
kit.render_from("front", center, (0.0, -0.30, 0.035),
                os.path.join(OUT_DIR, "preview_front.png"), fstop=11)
kit.render_from("3q", center, (-0.12, -0.26, 0.085),
                os.path.join(OUT_DIR, "preview_3q.png"), fstop=11)
kit.render_from("detail", (0.030, -0.020, 0.042), (0.015, -0.105, 0.020),
                os.path.join(OUT_DIR, "preview_detail.png"), fstop=6, res=1200)

# ---------- 导出 ----------
size = kit.pack_and_export([bowl],
                           os.path.join(OUT_DIR, ITEM + ".blend"),
                           os.path.join(OUT_DIR, ITEM + ".glb"))
tris = kit.stats([bowl])

readme = """# %s 妙色瓷碗

由 `_kit/run_batch.py` 自动生成。

| 项目 | 数值 |
| --- | --- |
| 口径 | 152 毫米 |
| 高 | 52 毫米 |
| 足径 | 62 毫米 |
| 壁厚 | 3 毫米 |
| 三角面 | %d |
| 贴图 | 四张 2048²，前缀 `%s` |
| 交付 | `.blend`、`.glb`（%.1f MB）、三张预览图 |

## 造型

敞口、斜壁微弧、玉璧底，口沿外撇。轮廓由 8 个控制点回转生成，壁厚 3 毫米均匀内偏移。

## 材质

青釉基色 #86A794，积釉处加深，开片线只改颜色与粗糙度不改几何；粗糙度 0.08–0.34，非金属。

## 局限

开片是程序化纹理，分布与真实器物不一致；口沿没有做手工修坯的细微起伏。
""" % (ITEM, tris, tex_prefix, size / 1048576)

with open(os.path.join(OUT_DIR, "README.md"), "w", encoding="utf-8") as f:
    f.write(readme)

print("ITEM_DONE", ITEM, "tris", tris, "glb_bytes", size)

# 成功标记，供调度器校验（Blender 异常退出码可能仍是 0）
with open(os.path.join(OUT_DIR, ".done"), "w", encoding="utf-8") as f:
    f.write("ok %s tris=%d\n" % (ITEM, tris))