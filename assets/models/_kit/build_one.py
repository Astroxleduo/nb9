"""单件构建入口，由 run_night.py 以 blender -b -P 调用。

用法：
    blender --background --python build_one.py -- --item celadon_mise_bowl
"""

import os
import sys
import json
import time
import argparse

HERE = os.path.dirname(os.path.abspath(__file__))
MODELS = os.path.dirname(HERE)
REPO = os.path.dirname(os.path.dirname(MODELS))
sys.path.insert(0, HERE)

import bpy  # noqa: E402
import specs  # noqa: E402
import build_kit as kit  # noqa: E402
import builders  # noqa: E402

README_TMPL = """# {key} {name}

对应提示词：[模型提示词/宁波博物馆_展品建模提示词.md](../模型提示词/宁波博物馆_展品建模提示词.md) 第 {no} 条

| 项目 | 数值 |
| --- | --- |
| 分类 | {family} |
| 材质 | {material} |
| 尺寸 | 最大径 {d_mm} 毫米，高 {h_mm} 毫米 |
| 三角面 | {tris}（预算 {budget}） |
| 贴图 | 四张 {size}² PBR，已 packed 进 .blend |
| 交付 | `.blend`、`.glb`、三张预览图 |

## 结构

{structure}

## 生成方式

本件由脚本生成，不是手工建模：

```bash
python _kit/texgen.py --type {material} --prefix {key} --out assets/models/{key}/textures
blender --background --python _kit/build_one.py -- --item {key}
```

## 已知不足

- 造型为参数化还原，纹饰按同类器型合理补充，未按实物逐点对位。
- 无铸造/烧造瑕疵、无使用痕迹，表面细节靠贴图承担。
- 展柜旋转时背面与正面同精度（回转类天然满足，体块拼装类需复核）。
"""


def parse_args():
    argv = sys.argv
    argv = argv[argv.index("--") + 1:] if "--" in argv else []
    ap = argparse.ArgumentParser()
    ap.add_argument("--item", required=True)
    ap.add_argument("--samples", type=int, default=96)
    ap.add_argument("--res", type=int, default=1000)
    ap.add_argument("--texsize", type=int, default=2048)
    return ap.parse_args(argv)


def prefix_for(key, spec):
    return builders.spec_name(key, spec)


def main():
    args = parse_args()
    key = args.item
    if key not in specs.ITEMS:
        print("RESULT_FAIL unknown item", key)
        return
    spec = specs.ITEMS[key]
    if spec.get("family") == "done":
        print("RESULT_SKIP already done", key)
        return

    root = os.path.join(MODELS, key)
    tex = os.path.join(root, "textures")
    os.makedirs(tex, exist_ok=True)
    prefix = prefix_for(key, spec)
    tex_prefix = key

    t0 = time.time()
    kit.reset_scene()

    material = kit.textured_material(
        "M_" + spec.get("material", "celadon").title() + "_" + key.split("_")[-1].title(),
        tex, tex_prefix,
        base_mult=0.86 if spec.get("material") in ("celadon", "silver", "bamboo") else 0.80,
        rough=(0.10, 0.80), metal=(0.0, 1.0), normal_strength=1.1)

    family = spec.get("family")
    if family == "vessel":
        ob = builders.build_vessel(key, spec, material)
    elif family == "plate":
        ob = builders.build_plate(key, spec, material)
    else:
        ob = builders.build_composite(key, spec, material)

    ob.name = prefix
    ob.location = (0, 0, 0)

    h = spec.get("h", 0.1)
    d = spec.get("d", 0.1)
    kit.studio_lights(scale=max(h, d) * 1.2, ground_z=-0.0002)
    kit.setup_render(samples=args.samples, res=args.res, exposure=-0.3)

    center = (0.0, 0.0, h * 0.5)
    dist = max(h, d) * 2.6
    kit.render_from("front", center, (0.0, -dist, h * 0.06),
                    os.path.join(root, key + "_front.png"), res=args.res)
    kit.render_from("3q", center, (-dist * 0.55, -dist * 0.80, dist * 0.32),
                    os.path.join(root, key + "_3q.png"), res=args.res)
    kit.render_from("detail", center, (-d * 0.35, -d * 1.15, h * 0.12),
                    os.path.join(root, key + "_detail.png"), res=args.res)

    glb = os.path.join(root, key + ".glb")
    blend = os.path.join(root, key + ".blend")
    size = kit.pack_and_export([ob], blend, glb)

    tris = kit.stats([ob])
    structure = "\n".join("- `%s` 顶层对象，%d 三角面" % (ob.name, tris) for _ in [0])
    readme = README_TMPL.format(
        key=key, name=spec.get("name", key), no=spec.get("no", 0),
        family=family, material=spec.get("material", "-"),
        d_mm=int(round(d * 1000)), h_mm=int(round(h * 1000)),
        tris=tris, budget=spec.get("tris", 0), size=args.texsize,
        structure=structure)
    with open(os.path.join(root, "README.md"), "w", encoding="utf-8") as f:
        f.write(readme)

    print("RESULT_OK %s tris=%d glb_mb=%.2f sec=%.0f" %
          (key, tris, size / 1048576, time.time() - t0))


main()