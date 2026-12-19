#!/usr/bin/env python
# -*- coding: utf-8 -*-
"""只读校验语音导览稿（E-1 / T27）。

校验 docs/audio-scripts.json 与 docs/design/audio-scripts.md：
- 31 个 id 与 backend/content/exhibits.json（v8）一一对应且顺序一致；
- 无扩展 20 件 / 旧归档 id 混入；
- 每条有口播稿，180–300 字，估算时长 45–75 秒（4 字/秒）；
- 全部含「教学示意」与「非文物实测」边界说明；
- 5 件推测复原兽首含精确短语「推测复原，非文物实测」；
- 7 件已回归兽首含「原件已回归」与「教学示意转换版」；
- 鸡头壶说明盘口无盖与结构分区示意；双鹤壶说明贴图线描；
- Markdown 中包含全部 id 与全部口播稿正文。
"""
from __future__ import annotations

import json
import os
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
EXHIBITS = os.path.join(ROOT, "backend", "content", "exhibits.json")
EXTENDED = os.path.join(ROOT, "assets", "models", "extended_index.json")
SCRIPTS_JSON = os.path.join(ROOT, "docs", "audio-scripts.json")
SCRIPTS_MD = os.path.join(ROOT, "docs", "audio-scripts.md")

INFERRED = {"zodiac_dragon", "zodiac_snake", "zodiac_goat", "zodiac_rooster", "zodiac_dog"}
REGRESSED = {"zodiac_rat", "zodiac_ox", "zodiac_tiger", "zodiac_rabbit", "zodiac_horse", "zodiac_monkey", "zodiac_pig"}
FORBIDDEN = ("国宝级", "一级文物", "馆藏编号", "国家一级文物")


def main() -> int:
    errors: list[str] = []
    exhibits = json.load(open(EXHIBITS, encoding="utf-8"))
    ext_ids: set[str] = set()
    if os.path.exists(EXTENDED):
        ext_data = json.load(open(EXTENDED, encoding="utf-8"))
        for item in ext_data.get("items", []):
            if isinstance(item, dict) and item.get("id"):
                ext_ids.add(str(item["id"]))
    ex = exhibits.get("exhibits", [])
    ex_ids = [e["id"] for e in ex]
    ex_names = {e["id"]: e.get("name", "") for e in ex}
    if len(ex_ids) != 31:
        errors.append(f"exhibits.json 主清单应为 31 件，实际 {len(ex_ids)}")

    data = json.load(open(SCRIPTS_JSON, encoding="utf-8"))
    items = data.get("items", [])
    ids = [it.get("id") for it in items]
    if ids != ex_ids:
        errors.append(f"id 顺序或集合不一致：scripts={len(ids)} exhibits={len(ex_ids)}")
    if len(set(ids)) != len(ids):
        errors.append("存在重复 id")
    bad_extra = sorted(set(ids) - set(ex_ids))
    missing = sorted(set(ex_ids) - set(ids))
    if bad_extra:
        errors.append(f"混入非主清单 id：{bad_extra}")
    if missing:
        errors.append(f"缺少主清单 id：{missing}")
    extra_ext = sorted(ext_ids & set(ids))
    if extra_ext:
        errors.append(f"混入扩展 20 件 id：{extra_ext}")

    md = open(SCRIPTS_MD, encoding="utf-8").read() if os.path.exists(SCRIPTS_MD) else ""
    if not md:
        errors.append("docs/design/audio-scripts.md 不存在或为空")

    char_range = (180, 300)
    dur_range = (45.0, 75.0)
    rows = []
    for it in items:
        eid = it.get("id", "")
        text = it.get("text", "")
        chars = len(text)
        dur = round(chars / 4.0, 1)
        row_errors: list[str] = []
        if not text.strip():
            row_errors.append("口播稿为空")
        if not (char_range[0] <= chars <= char_range[1]):
            row_errors.append(f"字数 {chars} 不在 {char_range[0]}–{char_range[1]}")
        if not (dur_range[0] <= dur <= dur_range[1]):
            row_errors.append(f"估算时长 {dur}s 不在 {dur_range[0]}–{dur_range[1]}s")
        if it.get("estimated_chars") != chars:
            row_errors.append("estimated_chars 与正文不一致")
        if abs(float(it.get("duration_sec", -1)) - dur) > 0.05:
            row_errors.append("duration_sec 与字数/4 不一致")
        if "教学示意" not in text:
            row_errors.append("缺少「教学示意」")
        if "非文物实测" not in text:
            row_errors.append("缺少「非文物实测」")
        if eid in INFERRED:
            if it.get("inferred") is not True:
                row_errors.append("inferred 应为 true")
            if "推测复原，非文物实测" not in text:
                row_errors.append("缺少精确短语「推测复原，非文物实测」")
        else:
            if it.get("inferred") is True:
                row_errors.append("非推测复原件被标为 inferred")
        if eid in REGRESSED:
            if "原件已回归" not in text:
                row_errors.append("已回归兽首缺少「原件已回归」")
            if "教学示意转换版" not in text:
                row_errors.append("已回归兽首缺少「教学示意转换版」")
        if eid == "celadon_chicken_ewer":
            if "盘口没有盖" not in text:
                row_errors.append("鸡头壶缺少「盘口没有盖」")
            if "结构分区示意" not in text:
                row_errors.append("鸡头壶缺少「结构分区示意」")
        if eid == "celadon_crane_ewer" and "贴图线描" not in text:
            row_errors.append("双鹤壶缺少「贴图线描」说明")
        for bad in FORBIDDEN:
            if bad in text:
                row_errors.append(f"出现未证实/禁用表述「{bad}」")
        if eid and f"`{eid}`" not in md:
            row_errors.append("Markdown 未列出该 id")
        # Markdown 验证正文存在（忽略换行和空白）
        norm_md = "".join(md.split())
        if text and "".join(text.split()) not in norm_md:
            row_errors.append("Markdown 未包含完整口播稿")
        if not it.get("fact_sources"):
            row_errors.append("缺少 fact_sources")
        if row_errors:
            errors.extend([f"{eid}: {x}" for x in row_errors])
        rows.append({
            "id": eid,
            "name": it.get("name") or ex_names.get(eid, ""),
            "chars": chars,
            "duration_sec": dur,
            "inferred": bool(it.get("inferred")),
            "ok": not row_errors,
            "errors": row_errors,
        })

    report = {
        "ok": not errors,
        "files": {
            "scripts_json": os.path.relpath(SCRIPTS_JSON, ROOT),
            "scripts_md": os.path.relpath(SCRIPTS_MD, ROOT),
            "exhibits": os.path.relpath(EXHIBITS, ROOT),
        },
        "count": len(items),
        "main_exhibits": len(ex_ids),
        "extended_ids_excluded": len(ext_ids),
        "range": {
            "chars_min": min((r["chars"] for r in rows), default=0),
            "chars_max": max((r["chars"] for r in rows), default=0),
            "duration_min": min((r["duration_sec"] for r in rows), default=0),
            "duration_max": max((r["duration_sec"] for r in rows), default=0),
        },
        "inferred_checked": sorted(INFERRED),
        "regressed_checked": sorted(REGRESSED),
        "errors": errors,
        "items": rows,
    }
    print(json.dumps(report, ensure_ascii=False, indent=2))
    return 0 if not errors else 1


if __name__ == "__main__":
    sys.exit(main())