#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""R91 离线资源包生成器：把主展品清单/模型、扩展展品索引/模型、语音导览索引与 MP3
复制到 UnityVR/Assets/StreamingAssets/nb9/，供 APK 不连 PC 时离线使用。

用法：python tools/prepare_offline_bundle.py [--with-stage-g/--no-stage-g] [--skip-extended] [--quiet]
生成物不入 git（见 .gitignore），每次出 APK 前由 Nb9AndroidBuild 自动调用。
"""
from __future__ import annotations

import argparse
import json
import os
import shutil
import sys
import time
import urllib.parse
from pathlib import Path

REPO = Path(__file__).resolve().parents[1]
DEST = REPO / "UnityVR" / "Assets" / "StreamingAssets" / "nb9"


def copy_if_needed(src: Path, dst: Path, quiet=False):
    if not src.exists():
        raise FileNotFoundError(str(src))
    dst.parent.mkdir(parents=True, exist_ok=True)
    if dst.exists() and dst.stat().st_size == src.stat().st_size and int(dst.stat().st_mtime) >= int(src.stat().st_mtime):
        return 0
    shutil.copy2(src, dst)
    return src.stat().st_size


def build_main_manifest():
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
        models.append((model_src, DEST / "models" / f"{e['id']}.glb"))
    manifest = {"version": int(data.get("version", 1)), "exhibits": exhibits}
    return manifest, models


def build_extended_manifest(with_stage_g=True):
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
                models.append((model_src, DEST / "extended" / rel_fs))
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
        "note": "R91 离线扩展展品索引（由 assets/models/extended_index.json 生成）",
        "group_count": len(groups),
        "total_items": total_items,
        "total_tris": total_tris,
        "total_bytes": total_bytes,
        "groups": groups,
    }
    return manifest, models


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--no-stage-g", action="store_true", help="不打包 45 件 stage_g 扩展展品（减小 APK）")
    ap.add_argument("--skip-extended", action="store_true", help="不打包扩展展品")
    ap.add_argument("--quiet", action="store_true")
    args = ap.parse_args()

    if not (REPO / "UnityVR" / "Assets").exists():
        print("找不到 UnityVR/Assets，请在 nb9 仓库内运行", file=sys.stderr)
        sys.exit(2)

    if DEST.exists():
        shutil.rmtree(DEST)
    DEST.mkdir(parents=True, exist_ok=True)
    t0 = time.time()
    copied = 0
    total_bytes = 0

    # 1) 主展品清单与 38 件模型
    main_manifest, main_models = build_main_manifest()
    (DEST / "exhibits.json").write_text(json.dumps(main_manifest, ensure_ascii=False, separators=(",", ":")), encoding="utf-8")
    for src, dst in main_models:
        total_bytes += copy_if_needed(src, dst, args.quiet)
        copied += 1

    # 2) 语音导览：口播稿 + voice_index + 全部 MP3
    scripts = REPO / "docs" / "audio-scripts.json"
    index = REPO / "docs" / "audio" / "voice_index.json"
    if scripts.exists() and index.exists():
        total_bytes += copy_if_needed(scripts, DEST / "audio" / "audio-scripts.json", args.quiet)
        total_bytes += copy_if_needed(index, DEST / "audio" / "voice_index.json", args.quiet)
        mp3s = sorted((REPO / "docs" / "audio").glob("*.mp3"))
        for m in mp3s:
            total_bytes += copy_if_needed(m, DEST / "audio" / m.name, args.quiet)
            copied += 1
    else:
        raise FileNotFoundError("缺少 docs/audio-scripts.json 或 docs/audio/voice_index.json")

    # 3) 扩展展品索引与模型
    ext_count = ext_models_n = 0
    if not args.skip_extended:
        ext_manifest, ext_models = build_extended_manifest(with_stage_g=not args.no_stage_g)
        (DEST / "extended").mkdir(parents=True, exist_ok=True)
        (DEST / "extended" / "exhibits_extended.json").write_text(
            json.dumps(ext_manifest, ensure_ascii=False, separators=(",", ":")), encoding="utf-8")
        for src, dst in ext_models:
            total_bytes += copy_if_needed(src, dst, args.quiet)
            ext_models_n += 1
        ext_count = ext_manifest["total_items"]

    info = {
        "generated": time.strftime("%Y-%m-%d %H:%M:%S"),
        "main_exhibits": len(main_manifest["exhibits"]),
        "main_models": len(main_models),
        "audio_files": len(list((DEST / "audio").glob("*.mp3"))) if (DEST / "audio").exists() else 0,
        "extended_items": ext_count,
        "extended_model_files": ext_models_n,
        "total_mb": round(total_bytes / 1048576.0, 1),
    }
    (DEST / "bundle_info.json").write_text(json.dumps(info, ensure_ascii=False, indent=2), encoding="utf-8")
    if not args.quiet:
        print("[offline-bundle] " + json.dumps(info, ensure_ascii=False) + f" elapsed={time.time()-t0:.1f}s")


if __name__ == "__main__":
    main()
