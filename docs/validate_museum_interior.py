#!/usr/bin/env python
"""Validate the stage-0 museum interior layout spec.

Checks:
- schema/version/disclaimer/editorial rules;
- 7 expected zones, unique ids, non-overlapping XZ rectangles;
- prefab library ids/categories/LOD tiers/shared materials;
- per-zone budgets vs global performance budget and placement counts;
- placements reference known prefabs, fit inside their zone and obey budgets.

Usage:
    python docs/validate_museum_interior.py [path-to-json]
"""
from __future__ import annotations

import json
import math
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
DEFAULT_LAYOUT = ROOT / "backend" / "content" / "museum_interior_layout.json"

EXPECTED_ZONE_IDS = [
    "zone_architecture",
    "zone_hemudu",
    "zone_celadon",
    "zone_port",
    "zone_tianyi",
    "zone_reddowry",
    "zone_rooftop",
]
ALLOWED_CATEGORIES = {"展台", "展柜", "建筑构件", "装饰", "电子屏"}
ALLOWED_LOD_TIERS = {"Hero", "Standard", "Background"}
ALLOWED_COLLIDERS = {"none", "box", "box_slim"}
REQUIRED_PREFAB_FIELDS = (
    "id",
    "category",
    "name",
    "description",
    "lod_tier",
    "triangle_budget",
    "shared_material",
    "collider",
)


def _num(value) -> bool:
    return isinstance(value, (int, float)) and not isinstance(value, bool) and math.isfinite(value)


def _vec3(value) -> bool:
    return isinstance(value, list) and len(value) == 3 and all(_num(v) for v in value)


def _nonempty_str(value) -> bool:
    return isinstance(value, str) and bool(value.strip())


def validate(data: dict) -> list[str]:
    errors: list[str] = []
    if not isinstance(data, dict):
        return ["root must be a JSON object"]

    if data.get("schema_version") != 1:
        errors.append("schema_version must be 1")
    if not _nonempty_str(data.get("id")):
        errors.append("id must be non-empty")
    if not _nonempty_str(data.get("title")):
        errors.append("title must be non-empty")
    disclaimer = data.get("disclaimer") or ""
    if "教学示意" not in disclaimer or ("非" not in disclaimer) or ("复原" not in disclaimer):
        errors.append("disclaimer must state 教学示意 and 非...复原")
    refs = data.get("reference_docs")
    if not isinstance(refs, list) or not refs or not all(_nonempty_str(x) for x in refs):
        errors.append("reference_docs must be a non-empty string list")

    rules = data.get("editorial_rules")
    if not isinstance(rules, dict):
        errors.append("editorial_rules missing")
    else:
        if rules.get("allow_ai_generate_new_models") is not False:
            errors.append("editorial_rules.allow_ai_generate_new_models must be false")
        if rules.get("allow_full_hall_always_active") is not False:
            errors.append("editorial_rules.allow_full_hall_always_active must be false")
        if rules.get("forbid_fill_all_space") is not True:
            errors.append("editorial_rules.forbid_fill_all_space must be true")
        for flag in ("require_aisle_clearance", "require_shared_materials",
                     "require_zone_culling", "require_model_tiers"):
            if rules.get(flag) is not True:
                errors.append(f"editorial_rules.{flag} must be true")

    budget = data.get("performance_budget")
    required_budget = (
        "target_fps", "max_visible_triangles", "max_draw_calls",
        "max_realtime_lights", "max_shadow_lights", "max_glass_cases",
        "max_simultaneous_videos", "max_active_zones", "zone_preload_meters",
        "zone_unload_meters", "keep_aisle_width_meters",
    )
    if not isinstance(budget, dict):
        errors.append("performance_budget missing")
        budget = {}
    else:
        for key in required_budget:
            if not _num(budget.get(key)):
                errors.append(f"performance_budget.{key} must be numeric")
        if _num(budget.get("target_fps")) and budget["target_fps"] < 72:
            errors.append("target_fps must be >= 72 for PICO Neo 3 budget")
        if _num(budget.get("max_realtime_lights")) and budget["max_realtime_lights"] > 2:
            errors.append("max_realtime_lights must be <= 2")
        if _num(budget.get("max_shadow_lights")) and budget["max_shadow_lights"] > 0:
            errors.append("max_shadow_lights must be 0 in default mobile budget")
        if _num(budget.get("max_glass_cases")) and budget["max_glass_cases"] > 2:
            errors.append("max_glass_cases must be <= 2")
        if _num(budget.get("max_simultaneous_videos")) and budget["max_simultaneous_videos"] > 1:
            errors.append("max_simultaneous_videos must be <= 1")
        if _num(budget.get("keep_aisle_width_meters")) and budget["keep_aisle_width_meters"] < 1.2:
            errors.append("keep_aisle_width_meters must be >= 1.2")

    loading = data.get("runtime_loading")
    if not isinstance(loading, dict) or loading.get("mode") != "zone_delayed":
        errors.append("runtime_loading.mode must be zone_delayed")
    elif loading.get("unload_release_assets") is not True:
        errors.append("runtime_loading.unload_release_assets must be true")

    # ---- prefab library
    prefabs = data.get("prefab_library")
    prefab_map: dict[str, dict] = {}
    if not isinstance(prefabs, list) or not prefabs:
        errors.append("prefab_library must be a non-empty list")
        prefabs = []
    for i, p in enumerate(prefabs):
        label = f"prefab_library[{i}]"
        if not isinstance(p, dict):
            errors.append(f"{label} must be an object")
            continue
        for key in REQUIRED_PREFAB_FIELDS:
            if key not in p:
                errors.append(f"{label} missing {key}")
        pid = p.get("id")
        if not _nonempty_str(pid):
            errors.append(f"{label}.id must be non-empty")
            continue
        if pid in prefab_map:
            errors.append(f"duplicate prefab id: {pid}")
        prefab_map[pid] = p
        if p.get("category") not in ALLOWED_CATEGORIES:
            errors.append(f"{pid}.category invalid: {p.get('category')!r}")
        if p.get("lod_tier") not in ALLOWED_LOD_TIERS:
            errors.append(f"{pid}.lod_tier invalid: {p.get('lod_tier')!r}")
        if not _num(p.get("triangle_budget")) or p.get("triangle_budget", 0) <= 0:
            errors.append(f"{pid}.triangle_budget must be > 0")
        if p.get("collider") not in ALLOWED_COLLIDERS:
            errors.append(f"{pid}.collider invalid: {p.get('collider')!r}")
        mat = p.get("shared_material")
        if not _nonempty_str(mat) or not mat.startswith("M_Int_"):
            errors.append(f"{pid}.shared_material must start with M_Int_")
        if not _nonempty_str(p.get("description")):
            errors.append(f"{pid}.description must be non-empty")

    # ---- zones
    zones = data.get("zones")
    if not isinstance(zones, list):
        return errors + ["zones must be a list"]
    zone_ids = [z.get("id") for z in zones if isinstance(z, dict)]
    if zone_ids != EXPECTED_ZONE_IDS:
        errors.append(f"zone ids must be exactly {EXPECTED_ZONE_IDS}, got {zone_ids}")
    if len(zone_ids) != len(set(zone_ids)):
        errors.append("duplicate zone id")

    placement_ids: set[str] = set()
    rects: list[tuple[str, float, float, float, float]] = []
    total_placements = 0
    for zi, zone in enumerate(zones):
        label = f"zones[{zi}]"
        if not isinstance(zone, dict):
            errors.append(f"{label} must be an object")
            continue
        zid = zone.get("id")
        if not _nonempty_str(zid):
            errors.append(f"{label}.id missing")
            continue
        for key in ("name", "theme"):
            if not _nonempty_str(zone.get(key)):
                errors.append(f"{zid}.{key} must be non-empty")
        center, size = zone.get("center"), zone.get("size")
        if not _vec3(center):
            errors.append(f"{zid}.center must be [x,y,z]")
            continue
        if not _vec3(size) or any(v <= 0 for v in size):
            errors.append(f"{zid}.size must be positive [x,y,z]")
            continue
        half_x, half_z = size[0] / 2.0, size[2] / 2.0
        rects.append((zid, center[0] - half_x, center[0] + half_x,
                      center[2] - half_z, center[2] + half_z))

        budget_keys = {
            "maxVisiblePedestals": (1, 8),
            "heroExhibits": (0, 8),
            "standardExhibits": (0, 8),
            "maxRealtimeLights": (0, 2),
            "glassCases": (0, 2),
            "screens": (0, 1),
        }
        for key, (lo, hi) in budget_keys.items():
            v = zone.get(key)
            if not isinstance(v, int) or isinstance(v, bool) or not (lo <= v <= hi):
                errors.append(f"{zid}.{key} must be int in [{lo},{hi}], got {v!r}")
        if isinstance(budget.get("max_realtime_lights"), (int, float)) and isinstance(zone.get("maxRealtimeLights"), int):
            if zone["maxRealtimeLights"] > budget["max_realtime_lights"]:
                errors.append(f"{zid}.maxRealtimeLights exceeds global budget")
        if isinstance(budget.get("max_glass_cases"), (int, float)) and isinstance(zone.get("glassCases"), int):
            if zone["glassCases"] > budget["max_glass_cases"]:
                errors.append(f"{zid}.glassCases exceeds global budget")
        if isinstance(budget.get("max_simultaneous_videos"), (int, float)) and isinstance(zone.get("screens"), int):
            if zone["screens"] > budget["max_simultaneous_videos"]:
                errors.append(f"{zid}.screens exceeds global budget")
        aisle = zone.get("keepAisleWidth")
        if not _num(aisle) or aisle < 1.2:
            errors.append(f"{zid}.keepAisleWidth must be >= 1.2")
        elif _num(budget.get("keep_aisle_width_meters")) and aisle < budget["keep_aisle_width_meters"]:
            errors.append(f"{zid}.keepAisleWidth below global keep_aisle_width_meters")

        placements = zone.get("placements")
        if not isinstance(placements, list):
            errors.append(f"{zid}.placements must be a list")
            continue
        counts = {"展台": 0, "展柜": 0, "电子屏": 0}
        for pi, item in enumerate(placements):
            plabel = f"{zid}.placements[{pi}]"
            if not isinstance(item, dict):
                errors.append(f"{plabel} must be an object")
                continue
            iid = item.get("id")
            if not _nonempty_str(iid):
                errors.append(f"{plabel}.id must be non-empty")
            elif iid in placement_ids:
                errors.append(f"duplicate placement id: {iid}")
            else:
                placement_ids.add(iid)
            prefab_id = item.get("prefab_id")
            if prefab_id not in prefab_map:
                errors.append(f"{plabel}.prefab_id unknown: {prefab_id!r}")
                continue
            category = prefab_map[prefab_id].get("category")
            if category in counts:
                counts[category] += 1
            pos = item.get("position")
            if not _vec3(pos):
                errors.append(f"{plabel}.position must be [x,y,z]")
            else:
                if abs(pos[0] - center[0]) > half_x + 1e-6 or abs(pos[2] - center[2]) > half_z + 1e-6:
                    errors.append(f"{plabel}.position outside zone bounds: {pos}")
                if pos[1] < 0:
                    errors.append(f"{plabel}.position.y must be >= 0")
            yaw = item.get("yaw")
            if not _num(yaw) or not (-360.0 <= yaw <= 360.0):
                errors.append(f"{plabel}.yaw must be in [-360, 360]")
            scale = item.get("scale", 1.0)
            if not _num(scale) or not (0.5 <= scale <= 2.0):
                errors.append(f"{plabel}.scale must be in [0.5, 2.0]")
            total_placements += 1

        if isinstance(zone.get("maxVisiblePedestals"), int) and counts["展台"] > zone["maxVisiblePedestals"]:
            errors.append(f"{zid}: pedestal placements {counts['展台']} exceed maxVisiblePedestals {zone['maxVisiblePedestals']}")
        if isinstance(zone.get("glassCases"), int) and counts["展柜"] > zone["glassCases"]:
            errors.append(f"{zid}: glass case placements {counts['展柜']} exceed glassCases {zone['glassCases']}")
        if isinstance(zone.get("screens"), int) and counts["电子屏"] > zone["screens"]:
            errors.append(f"{zid}: screen placements {counts['电子屏']} exceed screens {zone['screens']}")
        if isinstance(zone.get("heroExhibits"), int) and isinstance(zone.get("standardExhibits"), int):
            if zone["heroExhibits"] > zone["maxVisiblePedestals"]:
                errors.append(f"{zid}: heroExhibits exceeds maxVisiblePedestals")
            if zone["heroExhibits"] + zone["standardExhibits"] > 8:
                errors.append(f"{zid}: hero+standard exhibits exceed 8 per zone budget")

    # pairwise XZ overlap check (touching edges allowed)
    for i in range(len(rects)):
        zid_a, ax0, ax1, az0, az1 = rects[i]
        for j in range(i + 1, len(rects)):
            zid_b, bx0, bx1, bz0, bz1 = rects[j]
            overlap_x = min(ax1, bx1) - max(ax0, bx0)
            overlap_z = min(az1, bz1) - max(az0, bz0)
            if overlap_x > 1e-4 and overlap_z > 1e-4:
                errors.append(f"zones overlap in XZ: {zid_a} & {zid_b} ({overlap_x:.2f} x {overlap_z:.2f} m)")

    return errors


def load_layout(path: Path | str = DEFAULT_LAYOUT) -> dict:
    return json.loads(Path(path).read_text(encoding="utf-8"))


def main(argv: list[str] | None = None) -> int:
    args = list(sys.argv[1:] if argv is None else argv)
    path = Path(args[0]) if args else DEFAULT_LAYOUT
    try:
        data = load_layout(path)
    except Exception as exc:  # noqa: BLE001
        print(json.dumps({"ok": False, "path": str(path), "errors": [f"load failed: {exc}"]},
                         ensure_ascii=False))
        return 1
    errors = validate(data)
    zones = data.get("zones", []) if isinstance(data, dict) else []
    prefabs = data.get("prefab_library", []) if isinstance(data, dict) else []
    placements = sum(len(z.get("placements", [])) for z in zones if isinstance(z, dict))
    summary = {
        "ok": not errors,
        "path": str(path),
        "zones": len(zones),
        "prefabs": len(prefabs),
        "placements": placements,
        "errors": errors,
    }
    print(json.dumps(summary, ensure_ascii=False, indent=2))
    return 0 if not errors else 1


if __name__ == "__main__":
    raise SystemExit(main())