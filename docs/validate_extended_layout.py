#!/usr/bin/env python
# -*- coding: utf-8 -*-
"""C-2 / R35 特别展区落位校验（与 Unity 的 ExtendedExhibitManager 常量保持一致）。

第 35 轮起：早期课程机械/旧器物组 6 件默认撤出展线（仍保留在扩展索引资产中）；
R80 后特别展活跃 69 件按 4 个主题厅分组建批；R81 起卵石中轴带 z 7.5..18 净空不放展品，
阶段 G 槽位由 4×16=64 缩为 4×13=52，展位从西侧 74 槽（早期 6 + 开放许可 16 + 阶段 G 52）
按入口距离排序后取前 69 槽。

校验：
  1. 已用 71 槽均位于大厅可用范围（室内几何包围盒 x[-41,24] z[-65,79]，内缩 1.5 m）；
  2. 已用槽位两两最小间距 ≥ 3.0 m；与主厅 32 件展品、12 块展板的最小水平距离 ≥ 3.0 m；
  3. 4 个主题厅 32 / 6 / 15 / 16 = 69，独立批次按 exhibitBatchSize=3 拆分（每批 ≤3，共 24 批，无入口陈设）；
  4. 已用槽位不得落在卵石中轴带（x < -24 且 7.5 ≤ z ≤ 18.0，R81 中轴净空）；
  5. 扩展索引全部 69 件活跃 glb 存在、魔数 glTF，并统计 Draco 件数（供 Unity 占位说明）。
"""
from __future__ import annotations

import json
import math
import struct
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
ENTRY = (-0.65, -55.0)
EARLY_X = [-33.5, -30.0, -26.5]
EARLY_Z = [-43.0, -38.5]
OPEN_X = [-38.0, -34.5, -31.0, -27.5]
OPEN_Z = [-33.0, -28.5, -24.0, -19.5]
STAGE_G_X = [-38.0, -34.5, -31.0, -27.5]
STAGE_G_Z = [-15.0, -10.5, -6.0, -1.5, 3.0, 21.0, 25.5, 30.0, 34.5, 39.0, 43.5, 48.0, 52.5]
GUIDE_POS = (-24.4, -45.8)
HALL_X = (-41.0, 24.0)
HALL_Z = (-65.0, 79.0)
MARGIN = 1.5
BATCH_SIZE = 3

CHINESE_CERAMIC_BRONZE = {
    "si_baluster_vase_F1980.191", "si_beaker_vase_F1980.194", "si_beaker_vase_F1980.193",
    "si_incense_burner_F1947.15", "si_kneeling_winged_monster_F1916.345",
    "si_gong_F1961.33", "si_fangyi_F1930.54",
    "si_stoneware_jug_commeraw", "si_colonoware_pot_2017.108.1.1",
}
NEW_ARTIFACTS_2026 = {"lianhe_fanghu", "grape_silver_sachet", "bronze_jianfou"}
WORLD_CRAFT_LIFE = {
    "si_morse_vail_telegraph_key", "si_stereoscope_2017.111.16", "si_john_deere_plow",
    "si_tin_madame_cj_walker", "si_side_chair_1750_60", "si_cabinet_door_panel",
    "si_cast_iron_cauldron", "si_table_knocker_elks", "si_letter_opener_black_star_line",
    "si_cowbell_nmah_2018.0174.01", "si_dress_1piece", "si_fire_hat_mechanic_engine",
    "si_refrigerator_patent_2012.113.2", "si_french_adrian_helmet_2017.111.9",
    "si_andrew_jackson_medal",
}


def dist(a, b):
    return math.hypot(a[0] - b[0], a[1] - b[1])


def sorted_slots(xs, zs):
    slots = [(x, z) for z in zs for x in xs]
    slots.sort(key=lambda p: dist(p, ENTRY))
    return slots


def classify_theme(item):
    iid = item.get("id", "")
    if iid.startswith("zenodo_adria_"):
        return 0
    if iid in CHINESE_CERAMIC_BRONZE or iid in NEW_ARTIFACTS_2026:
        return 1
    if iid == "hemudu_bone_si":
        return 3
    if iid in WORLD_CRAFT_LIFE:
        return 2
    return 3


def main():
    errors = []
    all_slots = sorted_slots(EARLY_X, EARLY_Z) + sorted_slots(OPEN_X, OPEN_Z) + sorted_slots(STAGE_G_X, STAGE_G_Z)
    all_slots.sort(key=lambda p: dist(p, ENTRY))

    idx = json.loads((ROOT / "assets/models/extended_index.json").read_text(encoding="utf-8"))
    groups_raw = {g.get("id"): g for g in idx.get("groups", [])}
    early_items = [a for a in idx.get("archived", []) if isinstance(a, dict) and str(a.get("id", "")).startswith("early_") and a.get("glb")]
    themed = [[], [], [], []]
    for gid, g in groups_raw.items():
        if gid == "early_assets":
            continue
        for it in g.get("items", []):
            themed[classify_theme(it)].append(it)
    counts = [len(x) for x in themed]
    displayed = sum(counts)
    used_slots = all_slots[:displayed]
    hidden_remaining = all_slots[displayed:]

    if len(early_items) != 6:
        errors.append(f"early_assets items={len(early_items)} != 6")
    if counts != [32, 6, 15, 16]:
        errors.append(f"theme counts={counts} != [32, 6, 15, 16]")
    if displayed != 69:
        errors.append(f"displayed items={displayed} != 69")
    if len(all_slots) < displayed:
        errors.append(f"all slots={len(all_slots)} < {displayed}")

    for i, (x, z) in enumerate(used_slots, 1):
        if not (HALL_X[0] + MARGIN <= x <= HALL_X[1] - MARGIN and HALL_Z[0] + MARGIN <= z <= HALL_Z[1] - MARGIN):
            errors.append(f"slot {i} out of hall bounds: {x},{z}")
        if x < -24.0 and 7.5 <= z <= 18.0:
            errors.append(f"slot {i} on central stone axis: {x},{z}")

    min_slot = (float("inf"), None)
    for i in range(len(used_slots)):
        for j in range(i + 1, len(used_slots)):
            d = dist(used_slots[i], used_slots[j])
            if d < min_slot[0]:
                min_slot = (d, (i + 1, j + 1))
    if min_slot[0] < 3.0:
        errors.append(f"slot pair too close: {min_slot}")

    ex = json.loads((ROOT / "backend/content/exhibits.json").read_text(encoding="utf-8"))
    main_pts = []
    for e in ex.get("exhibits", []):
        t = e.get("transform") or e
        p = t.get("position") or [0, 0, 0]
        # R81：二层主展（兽首厅/吉金礼器厅 y≈13.26）与一层特别展槽位不在同一楼层，不参与水平净距比较。
        if p[1] <= 4.0:
            main_pts.append((e["id"], (p[0], p[2])))
    panels = ex.get("panels") or []
    panel_pts = []
    for p in panels:
        pos = p.get("position") or (p.get("transform") or {}).get("position") or [0, 0, 0]
        panel_pts.append((p.get("id", "?"), (pos[0], pos[2])))

    def nearest(points, targets):
        best = (float("inf"), None)
        for sid, s in points:
            for tid, t in targets:
                d = dist(s, t)
                if d < best[0]:
                    best = (d, (sid, tid))
        return best

    min_main = nearest([(f"slot{i+1}", s) for i, s in enumerate(used_slots)], main_pts)
    min_panel = nearest([(f"slot{i+1}", s) for i, s in enumerate(used_slots)], panel_pts)
    min_guide_main = nearest([("guide", GUIDE_POS)], main_pts)
    min_guide_panel = nearest([("guide", GUIDE_POS)], panel_pts)
    if min_main[0] < 3.0:
        errors.append(f"slot-to-main too close: {min_main}")
    if min_panel[0] < 3.0:
        errors.append(f"slot-to-panel too close: {min_panel}")
    if min_guide_main[0] < 3.0:
        errors.append(f"guide-to-main too close: {min_guide_main}")
    if min_guide_panel[0] < 3.0:
        errors.append(f"guide-to-panel too close: {min_guide_panel}")

    items = [it for g in idx["groups"] for it in g["items"]]
    draco = 0
    missing = []
    bad_magic = []
    for it in items:
        p = ROOT / it["glb"]
        if not p.exists():
            missing.append(it["id"])
            continue
        data = p.read_bytes()
        if data[:4] != b"glTF":
            bad_magic.append(it["id"])
            continue
        jl = struct.unpack("<I", data[12:16])[0]
        j = json.loads(data[20:20 + jl].decode("utf-8", "replace"))
        if any("KHR_draco_mesh_compression" in (pr.get("extensions") or {})
               for m in j.get("meshes", []) for pr in m.get("primitives", [])):
            draco += 1
    if missing:
        errors.append(f"missing glb: {missing}")
    if bad_magic:
        errors.append(f"bad magic: {bad_magic}")

    batch_sizes = []
    for lst in themed:
        for start in range(0, len(lst), BATCH_SIZE):
            batch_sizes.append(min(BATCH_SIZE, len(lst) - start))
    report = {
        "ok": not errors,
        "errors": errors,
        "displayed_items": displayed,
        "extended_items": len(items),
        "hidden_early_items": len(early_items),
        "theme_counts": {
            "A_roman_glass": counts[0],
            "B_chinese_ceramic_bronze": counts[1],
            "C_world_craft_life": counts[2],
            "D_sculpture_faith_teaching": counts[3],
        },
        "slots_total": len(all_slots),
        "slots_used": len(used_slots),
        "slots_unused_north": len(hidden_remaining),
        "unused_slot_max_z": max((z for _, z in hidden_remaining), default=None),
        "batches": {"sizes": batch_sizes, "count": len(batch_sizes), "max_batch": max(batch_sizes) if batch_sizes else 0, "decor": 0},
        "min_slot_slot_m": round(min_slot[0], 2),
        "min_slot_slot_pair": min_slot[1],
        "min_slot_main_m": round(min_main[0], 2),
        "min_slot_main_pair": min_main[1],
        "min_slot_panel_m": round(min_panel[0], 2),
        "min_slot_panel_pair": min_panel[1],
        "min_guide_main_m": round(min_guide_main[0], 2),
        "min_guide_panel_m": round(min_guide_panel[0], 2),
        "draco_items": draco,
        "frame": "hall x[-41,24] z[-65,79] margin 1.5m",
        "guide_pos": GUIDE_POS,
    }
    print(json.dumps(report, ensure_ascii=False, indent=2))
    return 0 if not errors else 1


if __name__ == "__main__":
    sys.exit(main())
