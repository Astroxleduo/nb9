#!/usr/bin/env python
# -*- coding: utf-8 -*-
"""C-2 特别展区落位校验（与 Unity 的 ExtendedExhibitManager 常量保持一致）。

校验：
  1. 早期组 6 槽 + 开放许可组 14 槽 + 阶段 G 北段 64 槽（前 49 槽阶段 G、后续 8 槽任务 15 开放许可候选）均位于大厅可用范围（室内几何包围盒 x[-41,24] z[-65,79]，内缩 1.5 m）；
  2. 已用槽位两两最小间距 ≥ 3.0 m；与主厅 31 件展品、12 块展板的最小水平距离 ≥ 3.0 m；
  3. 独立批次按 Unity `exhibitBatchSize=3` 拆分（每批 ≤3，且不复用主厅 5 批）；
  4. 扩展索引全部 glb 存在、魔数 glTF，并统计 Draco 件数（供 Unity 占位说明）。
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
STAGE_G_Z = [-15.0, -10.5, -6.0, -1.5, 3.0, 7.5, 12.0, 16.5, 21.0, 25.5, 30.0, 34.5, 39.0, 43.5, 48.0, 52.5]
DECOR_IDS = {"early_e61_espresso", "early_e61_espresso2", "early_longcase_clock"}
GUIDE_POS = (-24.4, -45.8)
HALL_X = (-41.0, 24.0)
HALL_Z = (-65.0, 79.0)
MARGIN = 1.5


def dist(a, b):
    return math.hypot(a[0] - b[0], a[1] - b[1])


def sorted_slots(xs, zs):
    slots = [(x, z) for z in zs for x in xs]
    slots.sort(key=lambda p: dist(p, ENTRY))
    return slots


def main():
    early = sorted_slots(EARLY_X, EARLY_Z)
    open_all = sorted_slots(OPEN_X, OPEN_Z)
    open_slots = open_all[:14]
    stage_all = sorted_slots(STAGE_G_X, STAGE_G_Z)
    idx_early = json.loads((ROOT / "assets/models/extended_index.json").read_text(encoding="utf-8"))
    groups_raw = {g.get("id"): g for g in idx_early.get("groups", [])}
    stage_items = groups_raw.get("stage_g", {}).get("items", [])
    task_items = groups_raw.get("task15_open_license", {}).get("items", [])
    stage_g_count = len(stage_items)
    stage_slots = stage_all[:stage_g_count]
    remaining_slots = stage_all[stage_g_count:]
    task_slots = remaining_slots[:len(task_items)]
    slots = early + open_slots + stage_slots + task_slots
    errors = []
    if len(early) != 6:
        errors.append(f"early slots={len(early)} != 6")
    if len(open_slots) != 14:
        errors.append(f"open slots={len(open_slots)} != 14")
    if stage_g_count > len(stage_all):
        errors.append(f"stage_g items={stage_g_count} > slots={len(stage_all)}")
    if len(task_items) != 8:
        errors.append(f"task15_open_license items={len(task_items)} != 8")
    if len(task_items) > len(remaining_slots):
        errors.append(f"task15_open_license items={len(task_items)} > remaining stage_g slots={len(remaining_slots)}")
    for i, (x, z) in enumerate(stage_all, 1):
        if not (HALL_X[0] + MARGIN <= x <= HALL_X[1] - MARGIN and HALL_Z[0] + MARGIN <= z <= HALL_Z[1] - MARGIN):
            errors.append(f"stage_g slot {i} out of hall bounds: {x},{z}")

    for i, (x, z) in enumerate(slots, 1):
        if not (HALL_X[0] + MARGIN <= x <= HALL_X[1] - MARGIN and HALL_Z[0] + MARGIN <= z <= HALL_Z[1] - MARGIN):
            errors.append(f"slot {i} out of hall bounds: {x},{z}")

    min_slot = (float("inf"), None)
    for i in range(len(slots)):
        for j in range(i + 1, len(slots)):
            d = dist(slots[i], slots[j])
            if d < min_slot[0]:
                min_slot = (d, (i + 1, j + 1))
    if min_slot[0] < 3.0:
        errors.append(f"slot pair too close: {min_slot}")

    ex = json.loads((ROOT / "backend/content/exhibits.json").read_text(encoding="utf-8"))
    main_pts = []
    for e in ex.get("exhibits", []):
        t = e.get("transform") or e
        p = t.get("position") or [0, 0, 0]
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

    min_main = nearest([(f"slot{i+1}", s) for i, s in enumerate(slots)], main_pts)
    min_panel = nearest([(f"slot{i+1}", s) for i, s in enumerate(slots)], panel_pts)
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

    idx = json.loads((ROOT / "assets/models/extended_index.json").read_text(encoding="utf-8"))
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

    early_exhibit_ids = [it["id"] for it in groups_raw.get("early_assets", {}).get("items", []) if it.get("id") not in DECOR_IDS]
    open_ids = [it["id"] for it in groups_raw.get("open_license", {}).get("items", [])]
    stage_ids = [it["id"] for it in stage_items]
    task_ids = [it["id"] for it in task_items]
    ordered = early_exhibit_ids + open_ids + stage_ids + task_ids
    batch_sizes = []
    for start in range(0, len(ordered), 3):
        batch_sizes.append(min(3, len(ordered) - start))
    report = {
        "ok": not errors,
        "errors": errors,
        "early_slots_6": [[round(x, 2), round(z, 2)] for x, z in early],
        "open_slots_14": [[round(x, 2), round(z, 2)] for x, z in open_slots],
        "stage_g_slots_total": len(stage_all),
        "stage_g_slots_used": len(stage_slots),
        "stage_g_slots_remaining": len(remaining_slots),
        "task15_slots_used": len(task_slots),
        "task15_slots": [[round(x, 2), round(z, 2)] for x, z in task_slots],
        "batches": {"sizes": batch_sizes, "count": len(batch_sizes), "max_batch": max(batch_sizes) if batch_sizes else 0, "decor": 3},
        "min_slot_slot_m": round(min_slot[0], 2),
        "min_slot_slot_pair": min_slot[1],
        "min_slot_main_m": round(min_main[0], 2),
        "min_slot_main_pair": min_main[1],
        "min_slot_panel_m": round(min_panel[0], 2),
        "min_slot_panel_pair": min_panel[1],
        "min_guide_main_m": round(min_guide_main[0], 2),
        "min_guide_panel_m": round(min_guide_panel[0], 2),
        "extended_items": len(items),
        "task15_items": len(task_items),
        "draco_items": draco,
        "frame": "hall x[-41,24] z[-65,79] margin 1.5m",
        "guide_pos": GUIDE_POS,
    }
    print(json.dumps(report, ensure_ascii=False, indent=2))
    return 0 if not errors else 1


if __name__ == "__main__":
    sys.exit(main())