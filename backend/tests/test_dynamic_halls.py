"""动态展厅（/dynamic-halls）数据校验与后台管理接口测试。"""

from __future__ import annotations

import copy
import json

import pytest

from app import dynamic_halls


def _sample() -> dict:
    return json.loads(dynamic_halls.DYNAMIC_HALLS_FILE.read_text(encoding="utf-8"))


def _isolate(monkeypatch, tmp_path) -> dict:
    data = _sample()
    path = tmp_path / "dynamic_halls.json"
    path.write_text(json.dumps(data, ensure_ascii=False, indent=2), encoding="utf-8")
    monkeypatch.setattr(dynamic_halls, "DYNAMIC_HALLS_FILE", path)
    dynamic_halls._cache["key"] = None
    dynamic_halls._cache["data"] = None
    return data


def test_dynamic_halls_catalog_and_detail(client):
    resp = client.get("/dynamic-halls")
    assert resp.status_code == 200, resp.text
    data = resp.json()
    assert data["hall_count"] == len(data["halls"]) == 1
    assert data["max_halls"] == 8
    assert data["max_exhibits_per_hall"] == 12
    hall = data["halls"][0]
    assert hall["id"] == "dyn_celadon_silver"
    assert hall["exhibit_count"] == len(hall["layout"]) == 4
    assert hall["storyline"] and hall["intro"] and hall["question"] and hall["story_title"]
    assert hall["music"] == "celadon_breeze"
    assert hall["default_pedestal_mode"] == "static"
    assert hall["entry"]["z"] >= hall["bounds"]["min_z"]
    modes = {item["exhibit_id"]: item["pedestal_mode"] for item in hall["layout"]}
    assert modes["celadon_chicken_ewer"] == "dynamic"
    assert modes["silver_pagoda"] == "static"
    featured = [item for item in hall["layout"] if item["featured"]]
    assert {item["exhibit_id"] for item in featured} == {"celadon_chicken_ewer", "silver_pagoda"}
    for item in hall["layout"]:
        assert item["exhibit_name"]
        assert item["pedestal_mode"] in ("static", "dynamic")
        assert item["pedestal_style"] in dynamic_halls.PEDESTAL_STYLES
        assert item["story"] and item["story_title"]

    detail = client.get("/dynamic-halls/dyn_celadon_silver")
    assert detail.status_code == 200
    assert detail.json()["version"] == data["version"]
    assert detail.json()["hall"]["name"] == hall["name"]

    missing = client.get("/dynamic-halls/dyn_missing")
    assert missing.status_code == 404
    assert missing.json()["code"] == "DYNAMIC_HALL_NOT_FOUND"

    # 默认五厅不受动态厅影响
    static_data = client.get("/halls").json()
    assert static_data["hall_count"] == 5


def test_dynamic_halls_missing_and_invalid_config(client, monkeypatch, tmp_path):
    bad = _sample()
    monkeypatch.setattr(dynamic_halls, "DYNAMIC_HALLS_FILE", tmp_path / "missing.json")
    dynamic_halls._cache["key"] = None
    dynamic_halls._cache["data"] = None
    resp = client.get("/dynamic-halls")
    assert resp.status_code == 503
    assert resp.json()["code"] == "DYNAMIC_HALLS_MISSING"

    bad["halls"][0]["layout"][0]["exhibit_id"] = "not_a_real_exhibit"
    bad_path = tmp_path / "bad.json"
    bad_path.write_text(json.dumps(bad, ensure_ascii=False), encoding="utf-8")
    monkeypatch.setattr(dynamic_halls, "DYNAMIC_HALLS_FILE", bad_path)
    dynamic_halls._cache["key"] = None
    dynamic_halls._cache["data"] = None
    resp = client.get("/dynamic-halls")
    assert resp.status_code == 500
    assert resp.json()["code"] == "DYNAMIC_HALLS_INVALID"


def test_dynamic_hall_validation_rules(client, monkeypatch, tmp_path):
    _isolate(monkeypatch, tmp_path)
    base = _sample()["halls"][0]

    # 默认厅 id 不允许被占用
    clash = copy.deepcopy(base)
    clash["id"] = "hall_celadon"
    clash["name"] = "冲突测试"
    resp = client.post("/dynamic-halls", json=clash)
    assert resp.status_code == 422
    assert resp.json()["code"] == "DYNAMIC_HALLS_INVALID"

    # 未知展品
    bad_exhibit = copy.deepcopy(base)
    bad_exhibit["id"] = "dyn_bad_exhibit"
    bad_exhibit["layout"][1]["exhibit_id"] = "not_a_real_exhibit"
    resp = client.post("/dynamic-halls", json=bad_exhibit)
    assert resp.status_code == 422
    assert resp.json()["code"] == "DYNAMIC_HALLS_INVALID"

    # 同厅展品重复
    dup = copy.deepcopy(base)
    dup["id"] = "dyn_dup"
    dup["layout"][1]["exhibit_id"] = dup["layout"][0]["exhibit_id"]
    resp = client.post("/dynamic-halls", json=dup)
    assert resp.status_code == 422
    assert resp.json()["code"] == "VALIDATION_ERROR"

    # 展台重叠
    overlap = copy.deepcopy(base)
    overlap["id"] = "dyn_overlap"
    overlap["layout"][1]["position"] = dict(overlap["layout"][0]["position"])
    resp = client.post("/dynamic-halls", json=overlap)
    assert resp.status_code == 422
    assert resp.json()["code"] == "VALIDATION_ERROR"

    # 超出边界 / 贴墙过近
    outside = copy.deepcopy(base)
    outside["id"] = "dyn_outside"
    outside["layout"][0]["position"] = {"x": 4.4, "z": 0.0}
    resp = client.post("/dynamic-halls", json=outside)
    assert resp.status_code == 422
    assert resp.json()["code"] == "VALIDATION_ERROR"

    # 入口点必须在 bounds 内
    entry = copy.deepcopy(base)
    entry["id"] = "dyn_entry_out"
    entry["entry"]["z"] = -99.0
    resp = client.post("/dynamic-halls", json=entry)
    assert resp.status_code == 422
    assert resp.json()["code"] == "VALIDATION_ERROR"


def test_dynamic_hall_crud_and_persistence(client, monkeypatch, tmp_path):
    _isolate(monkeypatch, tmp_path)
    base = _sample()["halls"][0]
    created_payload = copy.deepcopy(base)
    created_payload["id"] = "dyn_silk_road"
    created_payload["name"] = "海丝专题厅"
    created_payload["theme"] = "海风、茶盏与远航"

    resp = client.post("/dynamic-halls", json=created_payload)
    assert resp.status_code == 201, resp.text
    body = resp.json()
    assert body["version"] == 2
    assert body["hall"]["id"] == "dyn_silk_road"
    assert body["hall"]["name"] == "海丝专题厅"

    listing = client.get("/dynamic-halls").json()
    assert listing["version"] == 2
    assert listing["hall_count"] == 2

    # 重复 id
    resp = client.post("/dynamic-halls", json=created_payload)
    assert resp.status_code == 409
    assert resp.json()["code"] == "DYNAMIC_HALL_EXISTS"

    # 更新故事文字与展台模式
    updated = copy.deepcopy(created_payload)
    updated["storyline"] = "改版后的主题故事文字。"
    updated["layout"][0]["pedestal_mode"] = "static"
    updated["layout"][0]["story"] = "改版后的展品故事。"
    resp = client.put("/dynamic-halls/dyn_silk_road", json=updated)
    assert resp.status_code == 200, resp.text
    assert resp.json()["version"] == 3
    assert resp.json()["hall"]["storyline"] == "改版后的主题故事文字。"
    assert resp.json()["hall"]["layout"][0]["pedestal_mode"] == "static"

    # 路径 id 与请求体不一致
    resp = client.put("/dynamic-halls/dyn_other", json=updated)
    assert resp.status_code == 422

    # 更新不存在的厅
    missing = copy.deepcopy(updated)
    missing["id"] = "dyn_missing"
    resp = client.put("/dynamic-halls/dyn_missing", json=missing)
    assert resp.status_code == 404

    # 文件已原子写回并保持 version
    saved = json.loads((tmp_path / "dynamic_halls.json").read_text(encoding="utf-8"))
    assert saved["version"] == 3
    assert [h["id"] for h in saved["halls"]] == ["dyn_celadon_silver", "dyn_silk_road"]

    # 删除
    resp = client.delete("/dynamic-halls/dyn_silk_road")
    assert resp.status_code == 200
    assert resp.json()["deleted"] == "dyn_silk_road"
    assert resp.json()["version"] == 4
    assert client.get("/dynamic-halls").json()["hall_count"] == 1

    resp = client.delete("/dynamic-halls/dyn_silk_road")
    assert resp.status_code == 404


def test_dynamic_halls_optional_admin_token(client, monkeypatch, tmp_path):
    _isolate(monkeypatch, tmp_path)
    monkeypatch.setenv("NB9_DYNAMIC_HALLS_TOKEN", "unit-test-admin-token")
    payload = copy.deepcopy(_sample()["halls"][0])
    payload["id"] = "dyn_token_test"
    payload["name"] = "令牌测试厅"

    resp = client.post("/dynamic-halls", json=payload)
    assert resp.status_code == 401
    assert resp.json()["code"] == "DYNAMIC_HALLS_UNAUTHORIZED"

    resp = client.post(
        "/dynamic-halls",
        json=payload,
        headers={"X-NB9-Admin-Token": "unit-test-admin-token"},
    )
    assert resp.status_code == 201

    # GET 仍为只读公开，不需要令牌
    assert client.get("/dynamic-halls/dyn_token_test").status_code == 200
