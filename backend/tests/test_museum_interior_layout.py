"""博物馆内部场景布局 spec 校验测试（阶段 0）。"""
from __future__ import annotations

import copy
import importlib.util
import json
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
VALIDATOR = ROOT / "docs" / "validate_museum_interior.py"
LAYOUT = ROOT / "backend" / "content" / "museum_interior_layout.json"


def _load_validator():
    spec = importlib.util.spec_from_file_location("validate_museum_interior", VALIDATOR)
    mod = importlib.util.module_from_spec(spec)
    assert spec.loader is not None
    spec.loader.exec_module(mod)
    return mod


def test_museum_interior_layout_valid():
    mod = _load_validator()
    data = json.loads(LAYOUT.read_text(encoding="utf-8"))
    assert mod.validate(data) == []
    assert [z["id"] for z in data["zones"]] == mod.EXPECTED_ZONE_IDS
    assert len(data["zones"]) == 7
    assert len(data["prefab_library"]) == 13
    placements = sum(len(z["placements"]) for z in data["zones"])
    assert placements == 47
    assert data["editorial_rules"]["allow_ai_generate_new_models"] is False
    assert data["editorial_rules"]["forbid_fill_all_space"] is True


def test_museum_interior_rejects_budget_and_zone_errors():
    mod = _load_validator()
    data = json.loads(LAYOUT.read_text(encoding="utf-8"))

    bad = copy.deepcopy(data)
    reddowry = next(z for z in bad["zones"] if z["id"] == "zone_reddowry")
    reddowry["placements"].extend([
        {"id": "extra_ped_1", "prefab_id": "pedestal_standard",
         "position": [-10.0, 0.0, -20.0], "yaw": 0.0, "scale": 1.0},
        {"id": "extra_ped_2", "prefab_id": "pedestal_standard",
         "position": [-4.0, 0.0, -20.0], "yaw": 0.0, "scale": 1.0},
    ])
    errs = mod.validate(bad)
    assert any("exceed maxVisiblePedestals" in e for e in errs)

    bad2 = copy.deepcopy(data)
    bad2["zones"][0]["center"] = [-22.0, 0.0, -52.0]
    errs2 = mod.validate(bad2)
    assert any("zones overlap in XZ" in e for e in errs2)

    bad3 = copy.deepcopy(data)
    bad3["prefab_library"][0]["shared_material"] = "M_NotShared"
    bad3["performance_budget"]["max_realtime_lights"] = 4
    errs3 = mod.validate(bad3)
    assert any("shared_material must start with M_Int_" in e for e in errs3)
    assert any("max_realtime_lights must be <= 2" in e for e in errs3)