#!/usr/bin/env python
# -*- coding: utf-8 -*-
"""只读校验 E-2 语音导览音频索引与文件（113 件：38 主展 + 69 活跃扩展/特别展 + 6 归档早期资产保留语音）。

校验 docs/audio/voice_index.json：
- 113 条 id 与 docs/audio-scripts.json 一一对应且顺序一致；
- 每条 file 位于 docs/audio/ 且存在、非空、≤1 MB；
- duration_sec > 0，size 与磁盘一致；
- text_sha256 与 audio-scripts.json 中 text 的 UTF-8 SHA-256 一致；
- inferred 与脚本一致，推测复原 5 件标记正确；
- 扩展/特别展条目均标记 group（open_license/stage_g/task15_open_license）；
- R49 起课程早期 6 件移入 archived（group=early_assets），其语音保留，单独校验；
- R80 由扩展迁入主展的 6 件吉金礼器按主展计数，但保留原组别字段 legacy group（与脚本一致）。
"""
from __future__ import annotations

import hashlib
import json
import os
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SCRIPTS = os.path.join(ROOT, "docs", "audio-scripts.json")
INDEX = os.path.join(ROOT, "docs", "audio", "voice_index.json")
AUDIO_DIR = os.path.join(ROOT, "docs", "audio")
EXTENDED = os.path.join(ROOT, "assets", "models", "extended_index.json")
MAX_BYTES = 1048576
INFERRED = {"zodiac_dragon", "zodiac_snake", "zodiac_goat", "zodiac_rooster", "zodiac_dog"}
SHORT_MAIN = {
    "si_gong_F1961.33",
    "si_fangyi_F1930.54",
    "lianhe_fanghu",
    "bronze_jianfou",
    "si_incense_burner_F1947.15",
    "si_kneeling_winged_monster_F1916.345",
}


def main() -> int:
    errors: list[str] = []
    scripts = json.load(open(SCRIPTS, encoding="utf-8")).get("items", [])
    idx = json.load(open(INDEX, encoding="utf-8"))
    items = idx.get("items", [])
    s_ids = [x["id"] for x in scripts]
    i_ids = [x.get("id") for x in items]
    if len(scripts) != 113:
        errors.append(f"口播稿应为 113 条，实际 {len(scripts)}")
    if len(items) != 113:
        errors.append(f"索引应为 113 条，实际 {len(items)}")
    if i_ids != s_ids:
        errors.append("索引 id 顺序或集合与 audio-scripts.json 不一致")
    if len(set(i_ids)) != len(i_ids):
        errors.append("索引存在重复 id")
    if set(i_ids) - set(s_ids):
        errors.append(f"混入未知 id：{sorted(set(i_ids) - set(s_ids))}")
    if set(s_ids) - set(i_ids):
        errors.append(f"缺少 id：{sorted(set(s_ids) - set(i_ids))}")
    ext_ids: set[str] = set()
    archived_ids: set[str] = set()
    if os.path.exists(EXTENDED):
        ext = json.load(open(EXTENDED, encoding="utf-8"))
        for g in ext.get("groups", []):
            if isinstance(g, dict):
                for x in g.get("items", []):
                    if isinstance(x, dict) and x.get("id"):
                        ext_ids.add(str(x["id"]))
        for a in ext.get("archived", []):
            if isinstance(a, dict) and a.get("id") and a.get("glb"):
                archived_ids.add(str(a["id"]))
    if len(ext_ids) != 69:
        errors.append(f"extended_index.json 活跃扩展应为 69 条，实际 {len(ext_ids)}")
    if len(archived_ids) != 6:
        errors.append(f"extended_index.json 归档早期资产应为 6 条，实际 {len(archived_ids)}")
    tracked_ext_ids = ext_ids | archived_ids

    smap = {x["id"]: x for x in scripts}
    rows = []
    for it in items:
        eid = it.get("id", "")
        s = smap.get(eid, {})
        row_errors: list[str] = []
        fn = it.get("file", "")
        p = os.path.join(AUDIO_DIR, fn) if fn else ""
        if not fn or os.path.basename(fn) != fn or not fn.endswith((".mp3", ".ogg", ".wav")):
            row_errors.append("文件名字段非法")
        if not p or not os.path.isfile(p):
            row_errors.append("音频文件不存在")
            size = 0
        else:
            size = os.path.getsize(p)
            if size <= 0:
                row_errors.append("音频文件为空")
            if size > MAX_BYTES:
                row_errors.append(f"音频超过 1 MB（{size} bytes）")
            if it.get("bytes") != size:
                row_errors.append("bytes 与磁盘大小不一致")
        if not (isinstance(it.get("duration_sec"), (int, float)) and it.get("duration_sec", 0) > 0):
            row_errors.append("duration_sec 非法或为 0")
        if it.get("name") != s.get("name"):
            row_errors.append("name 与脚本不一致")
        expected_sha = hashlib.sha256(s.get("text", "").encode("utf-8")).hexdigest()
        if it.get("text_sha256") != expected_sha:
            row_errors.append("text_sha256 与脚本正文不一致")
        if bool(it.get("inferred")) != bool(s.get("inferred")) or bool(it.get("inferred")) != (eid in INFERRED):
            row_errors.append("inferred 标记与脚本不一致")
        if eid in INFERRED and "推测复原，非文物实测" not in s.get("text", ""):
            row_errors.append("推测复原脚本缺少强制短语")
        if eid in tracked_ext_ids or eid in SHORT_MAIN:
            if it.get("group") != s.get("group"):
                row_errors.append("扩展/归档条目的 group 与脚本不一致")
        elif it.get("group"):
            row_errors.append("主展条目不应标记扩展 group")
        if row_errors:
            errors.extend([f"{eid}: {e}" for e in row_errors])
        rows.append({
            "id": eid,
            "name": it.get("name", ""),
            "file": fn,
            "group": it.get("group", ""),
            "bytes": size,
            "duration_sec": it.get("duration_sec"),
            "inferred": bool(it.get("inferred")),
            "ok": not row_errors,
            "errors": row_errors,
        })

    report = {
        "ok": not errors,
        "index": os.path.relpath(INDEX, ROOT),
        "scripts": os.path.relpath(SCRIPTS, ROOT),
        "count": len(items),
        "main_count": sum(1 for r in rows if r["id"] not in tracked_ext_ids),
        "extended_count": sum(1 for r in rows if r["id"] in tracked_ext_ids),
        "active_extended_count": sum(1 for r in rows if r["id"] in ext_ids),
        "archived_count": sum(1 for r in rows if r["id"] in archived_ids),
        "total_bytes": sum(r["bytes"] for r in rows),
        "max_bytes_allowed": MAX_BYTES,
        "bytes_range": [min((r["bytes"] for r in rows), default=0), max((r["bytes"] for r in rows), default=0)],
        "duration_range": [
            min((r["duration_sec"] for r in rows if isinstance(r["duration_sec"], (int, float))), default=0),
            max((r["duration_sec"] for r in rows if isinstance(r["duration_sec"], (int, float))), default=0),
        ],
        "inferred_checked": sorted(INFERRED),
        "errors": errors,
        "items": rows,
    }
    print(json.dumps(report, ensure_ascii=False, indent=2))
    return 0 if not errors else 1


if __name__ == "__main__":
    sys.exit(main())