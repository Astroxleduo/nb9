"""批次/分区接口测试（GET /exhibits/batches 与换展联动，T20）。"""

from __future__ import annotations

import json

from app import exhibits

BASE_VERSION = 11
TOTAL_EXHIBITS = 38
BATCH_IDS = ["batch-1", "batch-2", "batch-3", "batch-4", "batch-5", "batch-6"]
BATCH_COUNTS = [7, 7, 6, 7, 5, 6]


def _switch(client, payload):
    return client.post("/exhibitions/switch", json=payload)


def test_batches_all_preset(client):
    resp = client.get("/exhibits/batches")
    assert resp.status_code == 200, resp.text
    data = resp.json()
    assert data["version"] == BASE_VERSION
    assert data["preset"] == "all"
    assert data["revision"] == 0
    assert data["batch_size"] == 7
    assert data["zone"] is None
    assert data["batch_count"] == 6
    assert data["configured_batch_count"] == 6
    assert data["active_exhibit_count"] == TOTAL_EXHIBITS
    assert data["exhibit_count"] == TOTAL_EXHIBITS
    assert data["total_exhibit_count"] == TOTAL_EXHIBITS
    batches = data["batches"]
    assert [b["id"] for b in batches] == BATCH_IDS
    assert [b["count"] for b in batches] == BATCH_COUNTS
    assert [b["total_count"] for b in batches] == BATCH_COUNTS
    for index, batch in enumerate(batches, 1):
        assert batch["zone"] == index
        assert batch["load_group"] == index
        assert batch["name"]
        assert len(batch["exhibit_ids"]) == batch["count"]
        assert batch["count"] <= data["batch_size"]
    ids = [i for batch in batches for i in batch["exhibit_ids"]]
    assert len(ids) == TOTAL_EXHIBITS and len(set(ids)) == TOTAL_EXHIBITS
    listed = [item["id"] for item in client.get("/exhibits").json()["exhibits"]]
    assert sorted(ids) == sorted(listed)
    # 首批是离入口最近的 7 件（含正对入口的木屐与第一排两侧展品），末批含万工轿
    assert batches[0]["exhibit_ids"][0] == "wood_clog"
    assert "wood_clog" in batches[0]["exhibit_ids"]
    assert "sedan_chair" in batches[2]["exhibit_ids"]
    # 旧 /exhibits 契约不变：摘要字段集合保持原样
    first = client.get("/exhibits").json()["exhibits"][0]
    assert "zone" not in first and "load_group" not in first


def test_batches_zone_filter_and_errors(client):
    one = client.get("/exhibits/batches", params={"zone": 1})
    assert one.status_code == 200
    data = one.json()
    assert data["zone"] == 1
    assert data["batch_count"] == 1
    assert data["exhibit_count"] == BATCH_COUNTS[0]
    assert data["active_exhibit_count"] == TOTAL_EXHIBITS
    assert data["configured_batch_count"] == 6
    assert data["batches"][0]["id"] == "batch-1"
    assert data["batches"][0]["zone"] == 1

    unknown = client.get("/exhibits/batches", params={"zone": 99})
    assert unknown.status_code == 422
    assert unknown.json()["code"] == "VALIDATION_ERROR"
    assert "99" in unknown.json()["message"]

    not_int = client.get("/exhibits/batches", params={"zone": "abc"})
    assert not_int.status_code == 422
    assert not_int.json()["code"] == "VALIDATION_ERROR"


def test_batches_follow_switch_preset(client):
    switched = _switch(client, {"preset": "bronze"})
    assert switched.status_code == 200, switched.text
    body = switched.json()
    assert body["version"] == BASE_VERSION + 1
    assert body["batch_count"] == 2
    assert [b["id"] for b in body["batches"]] == ["batch-1", "batch-2"]
    assert body["batches"][0]["exhibit_ids"] == ["bronze_yue_rowing"]
    assert body["batches"][1]["exhibit_ids"] == ["bronze_mirror_chariot"]

    resp = client.get("/exhibits/batches")
    assert resp.status_code == 200
    data = resp.json()
    assert data["version"] == BASE_VERSION + 1
    assert data["preset"] == "bronze"
    assert data["revision"] == 1
    assert data["active_exhibit_count"] == 2
    assert data["exhibit_count"] == 2
    assert data["batch_count"] == 2
    assert data["configured_batch_count"] == 6
    assert data["total_exhibit_count"] == TOTAL_EXHIBITS
    assert [b["id"] for b in data["batches"]] == ["batch-1", "batch-2"]
    assert data["batches"][0]["exhibit_ids"] == ["bronze_yue_rowing"]
    assert data["batches"][0]["count"] == 1
    assert data["batches"][0]["total_count"] == 7
    assert data["batches"][1]["exhibit_ids"] == ["bronze_mirror_chariot"]
    assert data["batches"][1]["count"] == 1

    # 合法但当前没有激活展品的分区：返回空批次列表
    empty = client.get("/exhibits/batches", params={"zone": 3})
    assert empty.status_code == 200
    empty_data = empty.json()
    assert empty_data["batch_count"] == 0
    assert empty_data["batches"] == []
    assert empty_data["exhibit_count"] == 0
    assert empty_data["active_exhibit_count"] == 2

    # 换回全部后恢复 3 批并继续使用递增后的 version
    back = _switch(client, {"preset": "all"})
    assert back.status_code == 200
    assert back.json()["version"] == BASE_VERSION + 2
    restored = client.get("/exhibits/batches").json()
    assert restored["version"] == BASE_VERSION + 2
    assert restored["batch_count"] == 6
    assert [b["count"] for b in restored["batches"]] == BATCH_COUNTS


def test_batches_follow_switch_custom_ids(client):
    resp = _switch(client, {"exhibit_ids": ["sedan_chair", "wood_clog"]})
    assert resp.status_code == 200, resp.text
    body = resp.json()
    assert body["preset"] == "custom"
    assert body["version"] == BASE_VERSION + 1
    assert body["batch_count"] == 2
    assert [b["exhibit_ids"] for b in body["batches"]] == [["wood_clog"], ["sedan_chair"]]
    data = client.get("/exhibits/batches").json()
    assert data["preset"] == "custom"
    assert data["active_exhibit_count"] == 2
    assert data["exhibit_count"] == 2
    assert [b["id"] for b in data["batches"]] == ["batch-1", "batch-3"]


def _write_config(tmp_path, payload):
    path = tmp_path / "exhibit_batches.json"
    path.write_text(json.dumps(payload, ensure_ascii=False), encoding="utf-8")
    return path


def test_batches_missing_config(client, monkeypatch, tmp_path):
    monkeypatch.setattr(exhibits, "BATCHES_FILE", tmp_path / "missing.json")
    resp = client.get("/exhibits/batches")
    assert resp.status_code == 503
    assert resp.json()["code"] == "BATCHES_MISSING"


def test_batches_invalid_config(client, monkeypatch, tmp_path):
    base = {
        "schema_version": 1,
        "batch_size": 7,
        "batches": [
            {"id": "b1", "zone": 1, "load_group": 1, "exhibit_ids": ["wood_clog"]},
        ],
    }
    # 未覆盖全部展品的配置非法
    monkeypatch.setattr(exhibits, "BATCHES_FILE", _write_config(tmp_path, base))
    resp = client.get("/exhibits/batches")
    assert resp.status_code == 500
    assert resp.json()["code"] == "BATCHES_INVALID"

    # 非法 JSON
    bad = tmp_path / "bad.json"
    bad.write_text("{not json", encoding="utf-8")
    monkeypatch.setattr(exhibits, "BATCHES_FILE", bad)
    resp = client.get("/exhibits/batches")
    assert resp.status_code == 500
    assert resp.json()["code"] == "BATCHES_INVALID"

    # 字段缺失（batches 为空）
    monkeypatch.setattr(exhibits, "BATCHES_FILE", _write_config(tmp_path, {"schema_version": 1, "batch_size": 7, "batches": []}))
    resp = client.get("/exhibits/batches")
    assert resp.status_code == 500
    assert resp.json()["code"] == "BATCHES_INVALID"


def test_batch_zone_path_detail(client):
    resp = client.get("/exhibits/batches/1")
    assert resp.status_code == 200, resp.text
    data = resp.json()
    assert data["zone"] == 1 and data["batch_count"] == 1
    assert data["batches"][0]["id"] == "batch-1"
    assert data["batches"][0]["exhibit_ids"][0] == "wood_clog"
    unknown = client.get("/exhibits/batches/99")
    assert unknown.status_code == 422
    assert unknown.json()["code"] == "VALIDATION_ERROR"
