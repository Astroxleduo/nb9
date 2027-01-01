#!/usr/bin/env python3
"""生成重展品 LOD1（带贴图减面）并接回主清单。

流程（R85 选定方案）：
1. 用 gltf-transform 把 Draco 压缩源模型解压为普通 GLB（仅 2 件青铜器需要）。
2. 用 gltfpack 按目标比例做网格减面，并合并同材质子网格、去重量化；
   它不压缩贴图，因此不会引入 Unity 不支持的 KTX2/WebP。
3. 用 Pillow 把资产内嵌的 >1024px 贴图离线缩到 1024px 以内（JPEG/PNG），
   避免 PICO 上先解码 4K 再运行时降采样的瞬时内存/耗时峰值。
4. 输出到 assets/models/lod1/<id>_lod1.glb，把 exhibits.json 的 model 指向 LOD1，
   并在 backend/content/exhibit_lods.json 记录原始面数、LOD 面数、比例和校验值。

用法（仓库根目录）：
    npm install --prefix RSI/tmp/r85 gltfpack @gltf-transform/cli
    python tools/build_exhibit_lods.py
    python tools/build_exhibit_lods.py --only sedan_chair qiangong_bed
"""
from __future__ import annotations

import argparse
import hashlib
import io
import json
import shutil
import struct
import subprocess
import sys
import tempfile
from pathlib import Path

from PIL import Image

ROOT = Path(__file__).resolve().parent.parent
EXHIBITS_FILE = ROOT / "backend" / "content" / "exhibits.json"
MANIFEST_FILE = ROOT / "backend" / "content" / "exhibit_lods.json"
ASSET_ROOT = ROOT / "assets" / "models"
LOD_DIR_NAME = "lod1"
LOD_DIR = ASSET_ROOT / LOD_DIR_NAME
MAX_TEXTURE_SIZE = 1024
JPEG_QUALITY = 90
UPDATED_AT = "2027-01-01"

# 覆盖全部 38 件主展品：R85 第一版只处理 6 万面级重展品，实测 12 万面/厅仍只有
# 18-45fps（PICO Neo 3 需 ≤5-6 万面/厅才稳定 ≥60），因此 R85 最终把 1-7 万面展品也纳入，
# 每厅压到 ~3-5 万面、贴图限 1024px；低面数厅略放宽比例保留近看细节。
DEFAULT_SPECS: list[tuple[str, float]] = [
    # 河姆渡 / 红妆院 / 动态宁波一生
    ("qiangong_bed", 0.08),
    ("sedan_chair", 0.08),
    ("pottery_eagle_dou", 0.15),
    ("wood_clog", 0.20),
    # 吉金礼器 / 北馆 C（单件 13-15 万面，实测 15% 仍只有 29fps，压到 5% 后 63fps）
    ("si_gong_F1961.33", 0.05),
    ("si_fangyi_F1930.54", 0.05),
    ("lianhe_fanghu", 0.05),
    ("bronze_jianfou", 0.05),
    ("si_incense_burner_F1947.15", 0.05),
    ("si_kneeling_winged_monster_F1916.345", 0.05),
    # 十二兽首：兽首厅 61.9fps、动态十二兽首 53.9fps，压到 10% 拉高余量
    ("zodiac_rat", 0.10),
    ("zodiac_ox", 0.10),
    ("zodiac_tiger", 0.10),
    ("zodiac_rabbit", 0.10),
    ("zodiac_dragon", 0.10),
    ("zodiac_snake", 0.10),
    ("zodiac_horse", 0.10),
    ("zodiac_goat", 0.10),
    ("zodiac_monkey", 0.10),
    ("zodiac_rooster", 0.10),
    ("zodiac_dog", 0.10),
    ("zodiac_pig", 0.10),
    # 越窑青瓷厅
    ("celadon_lotus_cup_saucer", 0.20),
    ("celadon_pillow", 0.20),
    ("celadon_chicken_ewer", 0.20),
    ("changsha_ewer", 0.20),
    ("celadon_crane_ewer", 0.20),
    ("celadon_stack_jar", 0.20),
    ("celadon_begonia_cup", 0.20),
    ("celadon_mise_bowl", 0.20),
    # 青铜银器厅（银塔 319 primitive，减面同时靠 gltfpack 合并子网格）
    ("bronze_yue_rowing", 0.15),
    ("bronze_mirror_chariot", 0.08),
    ("silver_palace", 0.10),
    ("silver_pagoda", 0.20),
    # 明清竹刻厅
    ("bamboo_brushpot", 0.15),
    ("bamboo_maitreya", 0.15),
    ("bamboo_deer_cup", 0.15),
    ("bamboo_pine_cup", 0.20),
]
# 入口「自由换展台」默认展品 + 大楼梯视角常驻的特别展 10 万面托盘
EXTENDED_SPECS: list[tuple[str, float, str]] = [
    (
        "si_beaker_vase_F1980.193",
        0.08,
        "stage_g/si_beaker_vase_F1980.193/f1980_193-smooth-textured-150k-4096-high.glb",
    ),
    (
        "zenodo_adria_22039",
        0.10,
        "open_license_relics/zenodo_xrculture_adria/22039_optimized.glb",
    ),
]
EXTENDED_INDEX_FILE = ASSET_ROOT / "extended_index.json"


def tool_paths() -> tuple[Path, Path]:
    base = ROOT / "RSI" / "tmp" / "r85" / "node_modules"
    gltfpack = base / "gltfpack" / "cli.js"
    gltf_transform = base / "@gltf-transform" / "cli" / "bin" / "cli.js"
    missing = [str(p) for p in (gltfpack, gltf_transform) if not p.exists()]
    if missing:
        raise SystemExit(
            "缺少离线 LOD 工具，请先运行：\n"
            "  npm install --prefix RSI/tmp/r85 gltfpack @gltf-transform/cli\n"
            "缺少：" + ", ".join(missing)
        )
    return gltfpack, gltf_transform


def read_glb(path: Path) -> tuple[dict, bytes]:
    raw = path.read_bytes()
    magic, version, total = struct.unpack_from("<4sII", raw, 0)
    if magic != b"glTF" or version != 2 or total != len(raw):
        raise ValueError(f"非标准 GLB: {path}")
    offset = 12
    gltf = None
    bin_data = b""
    while offset < len(raw):
        length, chunk_type = struct.unpack_from("<II", raw, offset)
        chunk = raw[offset + 8 : offset + 8 + length]
        if chunk_type == 0x4E4F534A:
            gltf = json.loads(chunk.decode("utf-8").rstrip("\x00 "))
        elif chunk_type == 0x004E4942:
            bin_data = chunk
        offset += 8 + length
    if gltf is None:
        raise ValueError(f"GLB 缺少 JSON 块: {path}")
    return gltf, bin_data


def write_glb(path: Path, gltf: dict, bin_data: bytes) -> None:
    json_bytes = json.dumps(gltf, ensure_ascii=False, separators=(",", ":")).encode("utf-8")
    json_bytes += b" " * ((-len(json_bytes)) % 4)
    bin_padded = bin_data + b"\x00" * ((-len(bin_data)) % 4)
    total = 12 + 8 + len(json_bytes) + 8 + len(bin_padded)
    out = bytearray(struct.pack("<4sII", b"glTF", 2, total))
    out += struct.pack("<II", len(json_bytes), 0x4E4F534A) + json_bytes
    out += struct.pack("<II", len(bin_padded), 0x004E4942) + bin_padded
    path.write_bytes(out)


def triangle_count(gltf: dict) -> int:
    accessors = gltf.get("accessors", [])
    total = 0
    for mesh in gltf.get("meshes", []):
        for prim in mesh.get("primitives", []):
            if "indices" in prim:
                total += accessors[prim["indices"]]["count"] // 3
            else:
                attr = prim.get("attributes", {})
                if "POSITION" in attr:
                    total += accessors[attr["POSITION"]]["count"] // 3
    return total


def primitive_count(gltf: dict) -> int:
    return sum(len(m.get("primitives", [])) for m in gltf.get("meshes", []))


def shrink_textures(gltf: dict, bin_data: bytes) -> tuple[bytes, list[dict]]:
    """把内嵌贴图限制到 MAX_TEXTURE_SIZE 内，并压实 BIN 块。"""
    replacements: dict[int, bytes] = {}
    report: list[dict] = []
    for img_idx, image in enumerate(gltf.get("images", [])):
        bv_index = image.get("bufferView")
        if bv_index is None:
            continue
        bv = gltf["bufferViews"][bv_index]
        start = bv.get("byteOffset", 0)
        raw = bin_data[start : start + bv["byteLength"]]
        try:
            pil = Image.open(io.BytesIO(raw))
        except Exception:
            continue
        w, h = pil.size
        info = {"index": img_idx, "from": [w, h], "to": [w, h], "mime": image.get("mimeType", "")}
        if max(w, h) > MAX_TEXTURE_SIZE:
            scale = MAX_TEXTURE_SIZE / float(max(w, h))
            nw, nh = max(1, int(round(w * scale))), max(1, int(round(h * scale)))
            resized = pil.resize((nw, nh), Image.Resampling.LANCZOS)
            has_alpha = resized.mode in ("RGBA", "LA") and resized.getchannel("A").getextrema()[0] < 255
            buf = io.BytesIO()
            if has_alpha:
                resized.save(buf, format="PNG", optimize=True)
                mime = "image/png"
            else:
                resized.convert("RGB").save(buf, format="JPEG", quality=JPEG_QUALITY, optimize=True)
                mime = "image/jpeg"
            new_bytes = buf.getvalue()
            if len(new_bytes) > len(raw):
                new_bytes = raw
                info["kept_original"] = True
            else:
                replacements[bv_index] = new_bytes
                image["mimeType"] = mime
                image.pop("uri", None)
                info["to"] = [nw, nh]
                info["bytes"] = [len(raw), len(new_bytes)]
        report.append(info)

    if not replacements:
        return bin_data, report

    new_bin = bytearray()
    for bv_index, bv in enumerate(gltf["bufferViews"]):
        length = bv["byteLength"]
        start = bv.get("byteOffset", 0)
        chunk = replacements.get(bv_index, bin_data[start : start + length])
        new_bin += b"\x00" * ((-len(new_bin)) % 4)
        bv["byteOffset"] = len(new_bin)
        bv["byteLength"] = len(chunk)
        new_bin += chunk
    gltf["buffers"][0]["byteLength"] = len(new_bin)
    return bytes(new_bin), report


def run(cmd: list[str]) -> None:
    proc = subprocess.run(cmd, cwd=ROOT, capture_output=True, text=True)
    if proc.returncode != 0:
        sys.stderr.write(proc.stdout + "\n" + proc.stderr + "\n")
        raise SystemExit(f"命令失败 ({proc.returncode}): {' '.join(cmd)}")


def sha256_file(path: Path) -> str:
    h = hashlib.sha256()
    with path.open("rb") as f:
        for chunk in iter(lambda: f.read(1 << 20), b""):
            h.update(chunk)
    return h.hexdigest()


def ensure_manifest(manifest: dict, exhibits: dict) -> None:
    by_id = {it["id"]: it for it in exhibits["exhibits"]}
    items = {it["id"]: it for it in manifest.get("items", [])}
    ordered = []
    for item_id, ratio in DEFAULT_SPECS:
        existing = items.get(item_id)
        if existing:
            existing.setdefault("kind", "main")
            existing["ratio"] = ratio
            ordered.append(existing)
            continue
        ex = by_id[item_id]
        model = ex["model"]
        if model.startswith(f"{LOD_DIR_NAME}/"):
            raise SystemExit(f"清单缺少 {item_id} 的 source 记录，但 exhibits.json 已指向 LOD")
        ordered.append(
            {
                "id": item_id,
                "name": ex.get("name", item_id),
                "kind": "main",
                "source": model,
                "source_triangles": ex.get("triangles"),
                "ratio": ratio,
            }
        )
    for item_id, ratio, source in EXTENDED_SPECS:
        existing = items.get(item_id)
        if existing:
            existing.setdefault("kind", "extended")
            existing.setdefault("source", source)
            existing["ratio"] = ratio
            ordered.append(existing)
            continue
        ordered.append(
            {
                "id": item_id,
                "name": item_id,
                "kind": "extended",
                "source": source,
                "source_triangles": None,
                "ratio": ratio,
            }
        )
    manifest["items"] = ordered


def build_item(item: dict, gltfpack: Path, gltf_transform: Path, workdir: Path) -> None:
    item_id = item["id"]
    src = ASSET_ROOT / item["source"]
    if not src.exists():
        raise SystemExit(f"源模型不存在: {src}")
    gltf, _ = read_glb(src)
    needs_draco = "KHR_draco_mesh_compression" in (gltf.get("extensionsRequired") or [])
    source_tris = triangle_count(gltf)
    source_prims = primitive_count(gltf)
    input_path = src
    if needs_draco:
        raw_path = workdir / f"{item_id}_raw.glb"
        run(["node", str(gltf_transform), "copy", str(src), str(raw_path)])
        input_path = raw_path
    out_path = LOD_DIR / f"{item_id}_lod1.glb"
    ratio = float(item.get("ratio", 0.15))
    run(
        [
            "node",
            str(gltfpack),
            "-i",
            str(input_path),
            "-o",
            str(out_path),
            "-si",
            f"{ratio:g}",
        ]
    )
    lod_gltf, lod_bin = read_glb(out_path)
    lod_bin, texture_report = shrink_textures(lod_gltf, lod_bin)
    write_glb(out_path, lod_gltf, lod_bin)
    lod_tris = triangle_count(lod_gltf)
    item.update(
        {
            "lod": f"{LOD_DIR_NAME}/{out_path.name}",
            "ratio": ratio,
            "source_triangles": source_tris,
            "source_primitives": source_prims,
            "lod_triangles": lod_tris,
            "lod_primitives": primitive_count(lod_gltf),
            "actual_ratio": round(lod_tris / source_tris, 4) if source_tris else None,
            "lod_bytes": out_path.stat().st_size,
            "lod_sha256": sha256_file(out_path),
            "draco_source": needs_draco,
            "texture_resized": [
                r for r in texture_report if r["from"] != r["to"]
            ],
        }
    )
    print(
        f"{item_id:36s} {source_tris:8d} -> {lod_tris:7d} tris "
        f"({lod_tris / max(source_tris, 1) * 100:5.1f}%) | "
        f"prims {source_prims:4d} -> {item['lod_primitives']:3d} | "
        f"{out_path.stat().st_size / 1048576:5.2f} MB"
    )


def main() -> int:
    parser = argparse.ArgumentParser()
    parser.add_argument("--only", nargs="*", help="只重建指定展品 id")
    parser.add_argument("--no-manifest", action="store_true", help="不修改 exhibits.json")
    parser.add_argument("--bump-version", action="store_true", help="清单版本号 +1（默认只在内容有变化时 +1）")
    args = parser.parse_args()

    exhibits = json.loads(EXHIBITS_FILE.read_text(encoding="utf-8"))
    manifest = (
        json.loads(MANIFEST_FILE.read_text(encoding="utf-8"))
        if MANIFEST_FILE.exists()
        else {
            "schema_version": 1,
            "note": "重展品 LOD1 清单：gltfpack -si 减面 + 贴图离线限 1024px；由 tools/build_exhibit_lods.py 生成",
            "max_texture_size": MAX_TEXTURE_SIZE,
            "items": [],
        }
    )
    ensure_manifest(manifest, exhibits)
    gltfpack, gltf_transform = tool_paths()
    LOD_DIR.mkdir(parents=True, exist_ok=True)
    workdir = Path(tempfile.gettempdir()) / "nb9_r85_lod_work"
    if workdir.exists():
        shutil.rmtree(workdir)
    workdir.mkdir(parents=True)

    targets = set(args.only) if args.only else None
    for item in manifest["items"]:
        if targets and item["id"] not in targets:
            continue
        build_item(item, gltfpack, gltf_transform, workdir)

    manifest["updated_at"] = UPDATED_AT
    MANIFEST_FILE.write_text(json.dumps(manifest, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")

    if args.no_manifest:
        return 0
    changed = False
    by_id = {it["id"]: it for it in manifest["items"]}
    for ex in exhibits["exhibits"]:
        item = by_id.get(ex["id"])
        if not item:
            continue
        new_model = item["lod"]
        if ex["model"] != new_model:
            ex["model"] = new_model
            changed = True
    if changed or args.bump_version:
        exhibits["version"] = int(exhibits.get("version", 0)) + 1
        exhibits["updated_at"] = UPDATED_AT
        EXHIBITS_FILE.write_text(
            json.dumps(exhibits, ensure_ascii=False, indent=2) + "\n", encoding="utf-8"
        )
        print(f"exhibits.json -> version {exhibits['version']}, models updated")
    else:
        print("exhibits.json 无变化")

    if EXTENDED_INDEX_FILE.exists():
        ext = json.loads(EXTENDED_INDEX_FILE.read_text(encoding="utf-8"))
        ext_changed = False
        for group in ext.get("groups", []):
            for entry in group.get("items", []):
                item = by_id.get(entry.get("id"))
                if not item or item.get("kind") != "extended":
                    continue
                new_glb = "assets/models/" + item["lod"]
                if entry.get("glb") != new_glb:
                    entry["glb"] = new_glb
                    entry["bytes"] = item["lod_bytes"]
                    entry["sha256"] = item["lod_sha256"]
                    ext_changed = True
        if ext_changed:
            EXTENDED_INDEX_FILE.write_text(
                json.dumps(ext, ensure_ascii=False, indent=2) + "\n", encoding="utf-8"
            )
            print("extended_index.json -> default swap-booth model updated")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
