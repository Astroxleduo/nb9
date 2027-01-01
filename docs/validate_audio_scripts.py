#!/usr/bin/env python
# -*- coding: utf-8 -*-
"""只读校验语音导览稿（E-1 / T27，同步当前 38 主展 + 75 扩展/归档 = 113 条）。

校验 docs/audio-scripts.json 与 docs/design/audio-scripts.md：
- 38 个主展 id + 75 个扩展/归档 id（活跃 69 + 归档 6）与清单一一对应且顺序一致（共 113 条）；
- 主展每条 180–300 字、45–75 秒；扩展/归档每条 80–220 字、20–55 秒（4 字/秒估算）；
  R80 由扩展迁入主展的 6 件吉金礼器沿用原简版口播（80–220 字/20–55 秒）；
- 全部含「教学示意」与「非文物实测」边界说明；
- 主展 5 件推测复原兽首含精确短语「推测复原，非文物实测」；
- 主展 7 件已回归兽首含「原件已回归」与「教学示意转换版」；
- 主展鸡头壶说明盘口无盖与结构分区示意；双鹤壶说明贴图线描；
- 扩展泽诺多条目注明 CC BY-NC-ND 原样展示/不修改模型；史密森尼条目注明 CC0；课程自建注明教学资产；任务 15 条目注明相应 CC 许可与教学示意/同类器物边界；
- Markdown 中包含全部 113 个 id 与全部口播稿正文。
"""
from __future__ import annotations

import json
import os
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
EXHIBITS = os.path.join(ROOT, "backend", "content", "exhibits.json")
EXTENDED = os.path.join(ROOT, "assets", "models", "extended_index.json")
SCRIPTS_JSON = os.path.join(ROOT, "docs", "audio-scripts.json")
SCRIPTS_MD = os.path.join(ROOT, "docs", "design", "audio-scripts.md")

INFERRED = {"zodiac_dragon", "zodiac_snake", "zodiac_goat", "zodiac_rooster", "zodiac_dog"}
REGRESSED = {"zodiac_rat", "zodiac_ox", "zodiac_tiger", "zodiac_rabbit", "zodiac_horse", "zodiac_monkey", "zodiac_pig"}
# R80 由扩展/特别展迁入主展的 6 件吉金礼器，保留原简版口播（80–220 字 / 20–55 秒）
SHORT_MAIN = {
    "si_gong_F1961.33",
    "si_fangyi_F1930.54",
    "lianhe_fanghu",
    "bronze_jianfou",
    "si_incense_burner_F1947.15",
    "si_kneeling_winged_monster_F1916.345",
}
FORBIDDEN = ("国宝级", "一级文物", "馆藏编号", "国家一级文物")


def load_extended() -> list[dict]:
    if not os.path.exists(EXTENDED):
        return []
    ext_data = json.load(open(EXTENDED, encoding="utf-8"))
    # 当前 113 条离线语音 = 38 主展 + 75 扩展/归档（活跃 69 + 归档课程早期 6），扩充/迁入项见 R80/R85 说明
    items: list[dict] = [
        x for x in ext_data.get("archived", [])
        if isinstance(x, dict) and str(x.get("id", "")).startswith("early_") and x.get("glb")
    ]
    for group in ext_data.get("groups", []):
        if isinstance(group, dict):
            items.extend(x for x in group.get("items", []) if isinstance(x, dict) and x.get("id"))
    return items


def main() -> int:
    errors: list[str] = []
    exhibits = json.load(open(EXHIBITS, encoding="utf-8"))
    ext_items = load_extended()
    ext_ids = [str(x["id"]) for x in ext_items]
    ex = exhibits.get("exhibits", [])
    ex_ids = [e["id"] for e in ex]
    ex_names = {e["id"]: e.get("name", "") for e in ex}
    if len(ex_ids) != 38:
        errors.append(f"exhibits.json 主清单应为 38 件，实际 {len(ex_ids)}")
    if len(ext_ids) != 75:
        errors.append(f"extended_index.json 扩展/归档应为 75 件，实际 {len(ext_ids)}")

    data = json.load(open(SCRIPTS_JSON, encoding="utf-8"))
    items = data.get("items", [])
    ids = [it.get("id") for it in items]
    expected_ids = ex_ids + ext_ids
    if ids != expected_ids:
        errors.append(f"id 顺序或集合不一致：scripts={len(ids)} expected={len(expected_ids)}")
    if len(set(ids)) != len(ids):
        errors.append("存在重复 id")
    extra = sorted(set(ids) - set(expected_ids))
    missing = sorted(set(expected_ids) - set(ids))
    if extra:
        errors.append(f"混入未知 id：{extra}")
    if missing:
        errors.append(f"缺少 id：{missing}")

    md = open(SCRIPTS_MD, encoding="utf-8").read() if os.path.exists(SCRIPTS_MD) else ""
    if not md:
        errors.append("docs/design/audio-scripts.md 不存在或为空")
    norm_md = "".join(md.split())

    ext_set = set(ext_ids)
    rows = []
    for it in items:
        eid = it.get("id", "")
        text = it.get("text", "")
        is_ext = eid in ext_set
        short_main = eid in SHORT_MAIN
        ext_like = is_ext or short_main
        chars = len(text)
        dur = round(chars / 4.0, 1)
        row_errors: list[str] = []
        if not text.strip():
            row_errors.append("口播稿为空")
        char_range = (80, 220) if ext_like else (180, 300)
        dur_range = (20.0, 55.0) if ext_like else (45.0, 75.0)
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
        elif it.get("inferred") is True:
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
        if ext_like:
            if eid.startswith("zenodo_"):
                if "CC BY-NC-ND" not in text:
                    row_errors.append("扩展泽诺多条目缺少 CC BY-NC-ND 许可说明")
                if "不修改模型" not in text:
                    row_errors.append("扩展泽诺多条目缺少「不修改模型」")
            elif eid.startswith("si_"):
                if "CC0" not in text:
                    row_errors.append("扩展史密森尼条目缺少 CC0 许可说明")
            elif eid.startswith("early_"):
                if "教学资产" not in text:
                    row_errors.append("课程早期资产缺少「教学资产」说明")
            elif eid.startswith("t15_"):
                if "教学示意" not in text or "非文物实测" not in text:
                    row_errors.append("任务 15 条目缺少教学示意/非文物实测边界说明")
                if "CC BY" not in text and "CC0" not in text:
                    row_errors.append("任务 15 条目缺少 CC 许可说明")
                if eid == "t15_c07_stone_axe" and "同方式共享" not in text:
                    row_errors.append("C07（CC BY-SA 4.0）缺少同方式共享说明")
            if eid not in SHORT_MAIN and "原件已回归" in text:
                row_errors.append("扩展条目不应出现「原件已回归」")
        for bad in FORBIDDEN:
            if bad in text:
                row_errors.append(f"出现未证实/禁用表述「{bad}」")
        if eid and f"`{eid}`" not in md:
            row_errors.append("Markdown 未列出该 id")
        if text and "".join(text.split()) not in norm_md:
            row_errors.append("Markdown 未包含完整口播稿")
        if not it.get("fact_sources"):
            row_errors.append("缺少 fact_sources")
        if row_errors:
            errors.extend([f"{eid}: {x}" for x in row_errors])
        rows.append({
            "id": eid,
            "name": it.get("name") or ex_names.get(eid, ""),
            "scope": "extended" if is_ext else "main",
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
        "extended_exhibits": len(ext_ids),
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