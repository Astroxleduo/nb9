#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""R93 分层离线资源包生成器。

默认把主展品清单/模型（38 件）和语音导览（113 条）复制到
UnityVR/Assets/StreamingAssets/nb9/，供正式 APK 不连 PC 时离线使用；
扩展展品 69 件不再默认塞进每个 APK，可通过 --extended-pack 单独生成可选的
「离线扩展包」zip（解压后放到设备 persistentDataPath/offline_ext/nb9/）。

用法：
  python tools/prepare_offline_bundle.py --profile core --quiet
  python tools/prepare_offline_bundle.py --profile none --quiet
  python tools/prepare_offline_bundle.py --profile core --extended-pack UnityVR/Build/Android/NB9-OfflineExtended-v0.13.zip --quiet
  python tools/prepare_offline_bundle.py --profile full            # R91 全量兼容模式

profile:
  full  - 主展模型 + 语音 + 扩展展品索引/模型全部打进 APK（R91 行为）
  core  - 仅主展模型 + 语音打进 APK（默认正式包）
  none  - 不生成内置离线包（默认测试桥包，清掉 StreamingAssets/nb9 避免残留）

生成物不入 git（见 .gitignore），每次出 APK 前由 Nb9AndroidBuild 自动调用。
"""
from __future__ import annotations

import argparse
import json
import shutil
import sys
import time
import urllib.parse
import zipfile
from pathlib import Path

REPO = Path(__file__).resolve().parents[1]
DEST = REPO / "UnityVR" / "Assets" / "StreamingAssets" / "nb9"
EXT_PACK_TMP = REPO / "RSI" / "tmp" / "offline_ext_pack"


def copy_if_needed(src: Path, dst: Path, quiet=False):
    if not src.exists():
        raise FileNotFoundError(str(src))
    dst.parent.mkdir(parents=True, exist_ok=True)
    if dst.exists() and dst.stat().st_size == src.stat().st_size and int(dst.stat().st_mtime) >= int(src.stat().st_mtime):
        return 0
    shutil.copy2(src, dst)
    return src.stat().st_size


def build_main_manifest(dest_root: Path):
    src = REPO / "backend" / "content" / "exhibits.json"
    data = json.loads(src.read_text(encoding="utf-8"))
    exhibits = []
    models = []
    for e in data.get("exhibits", []):
        model = e.get("model") or ""
        tr = e.get("transform") or {}
        exhibits.append({
            "id": e["id"],
            "name": e.get("name", e["id"]),
            "description": e.get("summary", ""),
            "model_url": "/assets/" + urllib.parse.quote(model),
            "cover_url": "/assets/" + urllib.parse.quote(e.get("cover") or ""),
            "position": tr.get("position", e.get("position") or [0, 0, 0]),
            "rotation": tr.get("rotation", [0, 0, 0]),
            "scale": tr.get("scale", 1.0),
            "era": e.get("era", ""),
            "category": e.get("category", ""),
        })
        model_src = REPO / "assets" / "models" / model
        if not model_src.exists():
            raise FileNotFoundError(f"主展品模型缺失：{e['id']} -> {model_src}")
        models.append((model_src, dest_root / "models" / f"{e['id']}.glb"))
    manifest = {"version": int(data.get("version", 1)), "exhibits": exhibits}
    return manifest, models


def build_extended_manifest(dest_root: Path, with_stage_g=True):
    src = REPO / "assets" / "models" / "extended_index.json"
    data = json.loads(src.read_text(encoding="utf-8"))
    groups = []
    models = []
    seen = set()
    total_items = total_tris = total_bytes = 0
    for g in data.get("groups", []):
        items = []
        for it in g.get("items", []):
            glb = (it.get("glb") or "").replace("\\", "/")
            rel = glb[len("assets/models/"):] if glb.startswith("assets/models/") else glb.lstrip("/")
            if not with_stage_g and it.get("group") == "stage_g":
                continue
            rel_fs = urllib.parse.unquote(rel)
            model_src = REPO / "assets" / "models" / rel_fs
            if not model_src.exists():
                raise FileNotFoundError(f"扩展展品模型缺失：{it.get('id')} -> {model_src}")
            dto = dict(it)
            dto["glb"] = "assets/models/" + rel_fs
            dto["model_url"] = "/assets/" + urllib.parse.quote(rel)
            dto["model"] = rel_fs
            cover = (it.get("cover") or "").replace("\\", "/")
            if cover.startswith("assets/models/"):
                dto["cover_url"] = "/assets/" + urllib.parse.quote(cover[len("assets/models/"):])
                dto["cover_rel"] = cover[len("assets/models/"):]
            items.append(dto)
            total_items += 1
            total_tris += int(it.get("tris", 0) or 0)
            total_bytes += int(it.get("bytes", 0) or 0)
            if rel_fs not in seen:
                seen.add(rel_fs)
                models.append((model_src, dest_root / "extended" / rel_fs))
        if items:
            groups.append({
                "id": g.get("id", ""),
                "title": g.get("title", g.get("name", "")),
                "count": len(items),
                "items": items,
            })
    manifest = {
        "version": 1,
        "generated": time.strftime("%Y-%m-%d %H:%M:%S"),
        "note": "R91/R93 离线扩展展品索引（由 assets/models/extended_index.json 生成）",
        "group_count": len(groups),
        "total_items": total_items,
        "total_tris": total_tris,
        "total_bytes": total_bytes,
        "groups": groups,
    }
    return manifest, models


def build_extended_pack(zip_path: Path, with_stage_g=True, quiet=False):
    """生成可选的离线扩展包 zip：顶层目录 nb9/extended/...，可解压到 offline_ext/ 下使用。"""
    if EXT_PACK_TMP.exists():
        shutil.rmtree(EXT_PACK_TMP)
    pack_root = EXT_PACK_TMP / "nb9"
    ext_manifest, ext_models = build_extended_manifest(pack_root, with_stage_g=with_stage_g)
    (pack_root / "extended").mkdir(parents=True, exist_ok=True)
    (pack_root / "extended" / "exhibits_extended.json").write_text(
        json.dumps(ext_manifest, ensure_ascii=False, separators=(",", ":")), encoding="utf-8")
    total_bytes = 0
    for src, dst in ext_models:
        total_bytes += copy_if_needed(src, dst, quiet)
    info = {
        "pack": "extended",
        "generated": time.strftime("%Y-%m-%d %H:%M:%S"),
        "total_items": ext_manifest["total_items"],
        "model_files": len(ext_models),
        "total_mb": round(total_bytes / 1048576.0, 1),
        "install_target": "persistentDataPath/offline_ext/nb9/extended",
    }
    (pack_root / "offline_ext_info.json").write_text(json.dumps(info, ensure_ascii=False, indent=2), encoding="utf-8")
    zip_path = zip_path.resolve()
    zip_path.parent.mkdir(parents=True, exist_ok=True)
    if zip_path.exists():
        zip_path.unlink()
    # GLB 已是二进制/压缩贴图，低压缩级别即可减小体积并保持打包速度
    with zipfile.ZipFile(zip_path, "w", zipfile.ZIP_DEFLATED, compresslevel=1) as zf:
        files = [p for p in sorted(pack_root.rglob("*")) if p.is_file() and not p.name.endswith(".meta")]
        for p in files:
            arc = "nb9/" + p.relative_to(pack_root).as_posix()
            zf.write(p, arc)
    shutil.rmtree(EXT_PACK_TMP)
    if not quiet:
        print("[offline-ext-pack] " + json.dumps({**info, "zip": str(zip_path), "zip_bytes": zip_path.stat().st_size}, ensure_ascii=False))
    return zip_path


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--profile", choices=["full", "core", "none"], default=None,
                    help="内置离线包档位：full=全量，core=仅主展+语音（正式包默认），none=不内置（测试桥默认）")
    ap.add_argument("--skip-extended", action="store_true", help="兼容旧参数：等价于 --profile core（未显式指定 --profile 时）")
    ap.add_argument("--no-stage-g", action="store_true", help="扩展包里不包含 stage_g 分组")
    ap.add_argument("--extended-pack", metavar="ZIP", default=None,
                    help="另行生成可选离线扩展包 zip（顶层 nb9/extended/...，解压到 offline_ext/ 下使用）")
    ap.add_argument("--quiet", action="store_true")
    args = ap.parse_args()

    profile = args.profile or ("core" if args.skip_extended else "full")
    if not (REPO / "UnityVR" / "Assets").exists():
        print("找不到 UnityVR/Assets，请在 nb9 仓库内运行", file=sys.stderr)
        sys.exit(2)

    t0 = time.time()
    if DEST.exists():
        shutil.rmtree(DEST)

    info = {
        "profile": profile,
        "generated": time.strftime("%Y-%m-%d %H:%M:%S"),
        "main_exhibits": 0,
        "main_models": 0,
        "audio_files": 0,
        "extended_items": 0,
        "extended_model_files": 0,
        "total_mb": 0.0,
    }
    total_bytes = 0

    if profile != "none":
        DEST.mkdir(parents=True, exist_ok=True)
        # 1) 主展品清单与 38 件模型
        main_manifest, main_models = build_main_manifest(DEST)
        (DEST / "exhibits.json").write_text(json.dumps(main_manifest, ensure_ascii=False, separators=(",", ":")), encoding="utf-8")
        for src, dst in main_models:
            total_bytes += copy_if_needed(src, dst, args.quiet)
        info["main_exhibits"] = len(main_manifest["exhibits"])
        info["main_models"] = len(main_models)

        # 2) 语音导览：口播稿 + voice_index + 全部 MP3
        scripts = REPO / "docs" / "audio-scripts.json"
        index = REPO / "docs" / "audio" / "voice_index.json"
        if scripts.exists() and index.exists():
            total_bytes += copy_if_needed(scripts, DEST / "audio" / "audio-scripts.json", args.quiet)
            total_bytes += copy_if_needed(index, DEST / "audio" / "voice_index.json", args.quiet)
            mp3s = sorted((REPO / "docs" / "audio").glob("*.mp3"))
            for m in mp3s:
                total_bytes += copy_if_needed(m, DEST / "audio" / m.name, args.quiet)
            info["audio_files"] = len(list((DEST / "audio").glob("*.mp3")))
        else:
            raise FileNotFoundError("缺少 docs/audio-scripts.json 或 docs/audio/voice_index.json")

        # 3) 扩展展品索引与模型（仅 full 档位内置；core 档位不内置）
        if profile == "full":
            ext_manifest, ext_models = build_extended_manifest(DEST, with_stage_g=not args.no_stage_g)
            (DEST / "extended").mkdir(parents=True, exist_ok=True)
            (DEST / "extended" / "exhibits_extended.json").write_text(
                json.dumps(ext_manifest, ensure_ascii=False, separators=(",", ":")), encoding="utf-8")
            for src, dst in ext_models:
                total_bytes += copy_if_needed(src, dst, args.quiet)
            info["extended_items"] = ext_manifest["total_items"]
            info["extended_model_files"] = len(ext_models)

        info["total_mb"] = round(total_bytes / 1048576.0, 1)
        (DEST / "bundle_info.json").write_text(json.dumps(info, ensure_ascii=False, indent=2), encoding="utf-8")
    else:
        # 测试桥/无离线档位：确保 StreamingAssets/nb9 与可能残留的 meta 不留在工程内
        meta = DEST.with_name("nb9.meta")
        if meta.exists():
            try:
                meta.unlink()
            except OSError:
                pass

    if args.extended_pack:
        build_extended_pack(Path(args.extended_pack), with_stage_g=not args.no_stage_g, quiet=args.quiet)

    if not args.quiet:
        print("[offline-bundle] " + json.dumps(info, ensure_ascii=False) + f" elapsed={time.time()-t0:.1f}s")


if __name__ == "__main__":
    main()
