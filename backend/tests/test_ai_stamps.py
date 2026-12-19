"""本地数字印章测试（/ai/stamps*）。"""

from __future__ import annotations

import json

import pytest

from app import stamps


@pytest.fixture()
def stamps_file(tmp_path, monkeypatch):
    path = tmp_path / "ai_stamps.json"
    monkeypatch.setenv("NB9_AI_STAMPS_FILE", str(path))
    monkeypatch.setenv("NB9_AI_STAMPS_ENABLED", "1")
    return path


def test_stamps_list_collect_and_dedupe(client, stamps_file):
    listed = client.get("/ai/stamps", params={"session_id": "visit-01"})
    assert listed.status_code == 200, listed.text
    data = listed.json()
    assert data["api_version"] == "ai-stamps-1"
    assert data["total"] == 31 and data["collected_count"] == 0 and data["completed"] is False
    assert all(item["collected"] is False for item in data["items"])
    assert any(item["exhibit_id"] == "bronze_yue_rowing" for item in data["items"])
    assert not stamps_file.exists()

    first = client.post("/ai/stamps/collect", json={"session_id": "visit-01", "exhibit_id": "bronze_yue_rowing"})
    assert first.status_code == 200, first.text
    first_data = first.json()
    assert first_data["first_time"] is True and first_data["collected_count"] == 1
    assert first_data["stamp"]["name"] == "羽人竞渡纹铜钺"
    assert stamps_file.is_file()

    again = client.post("/ai/stamps/collect", json={"session_id": "visit-01", "exhibit_id": "bronze_yue_rowing"})
    assert again.status_code == 200
    assert again.json()["first_time"] is False and again.json()["collected_count"] == 1

    other = client.post("/ai/stamps/collect", json={"session_id": "visit-02", "exhibit_id": "zodiac_rat"})
    assert other.status_code == 200 and other.json()["collected_count"] == 1

    reflected = client.get("/ai/stamps", params={"session_id": "visit-01"}).json()
    assert reflected["collected_count"] == 1
    hit = [item for item in reflected["items"] if item["exhibit_id"] == "bronze_yue_rowing"][0]
    assert hit["collected"] is True and hit["collected_at"]

    bronze = client.get("/ai/stamps", params={"session_id": "visit-01", "category": "青铜器"})
    assert bronze.status_code == 200
    bronze_data = bronze.json()
    assert bronze_data["total"] == 2 and bronze_data["collected_count"] == 1 and bronze_data["completed"] is False
    assert all(item["category"] == "青铜器" for item in bronze_data["items"])
    porcelain = client.get("/ai/stamps", params={"session_id": "visit-01", "category": "瓷器"})
    assert porcelain.status_code == 200
    porcelain_data = porcelain.json()
    assert porcelain_data["total"] == 7 and porcelain_data["collected_count"] == 0
    assert all("青瓷" in item["category"] for item in porcelain_data["items"])
    miss = client.get("/ai/stamps", params={"session_id": "visit-01", "category": "不存在"})
    assert miss.status_code == 200 and miss.json()["total"] == 0 and miss.json()["items"] == []
    assert miss.json()["completed"] is False
    assert client.get("/ai/stamps", params={"session_id": "visit-01", "category": ""}).status_code == 422
    assert client.get("/ai/stamps", params={"session_id": "visit-01", "category": "   "}).status_code == 422

    zone_one = client.get("/ai/stamps", params={"session_id": "visit-01", "zone": 1})
    assert zone_one.status_code == 200
    assert zone_one.json()["total"] == 7 and zone_one.json()["collected_count"] == 1
    assert all(item["exhibit_id"] in {"wood_clog", "celadon_pillow", "bronze_yue_rowing", "celadon_stack_jar", "pottery_eagle_dou", "bamboo_maitreya", "celadon_mise_bowl"} for item in zone_one.json()["items"])
    zone_combo = client.get("/ai/stamps", params={"session_id": "visit-01", "zone": 1, "category": "青铜器"})
    assert zone_combo.status_code == 200 and zone_combo.json()["total"] == 1 and zone_combo.json()["collected_count"] == 1
    assert client.get("/ai/stamps", params={"session_id": "visit-01", "zone": 0}).status_code == 422
    only_collected = client.get("/ai/stamps", params={"session_id": "visit-01", "collected": True})
    assert only_collected.status_code == 200
    oc = only_collected.json()
    assert oc["collected"] is True and oc["total"] == 31 and oc["collected_count"] == 1
    assert len(oc["items"]) == 1 and oc["items"][0]["exhibit_id"] == "bronze_yue_rowing"
    only_uncollected = client.get("/ai/stamps", params={"session_id": "visit-01", "collected": False})
    assert only_uncollected.status_code == 200
    ou = only_uncollected.json()
    assert ou["collected"] is False and ou["total"] == 31 and len(ou["items"]) == 30
    assert all(item["collected"] is False for item in ou["items"])
    keyword = client.get("/ai/stamps", params={"session_id": "visit-01", "q": "铜钺"})
    assert keyword.status_code == 200
    kw = keyword.json()
    assert kw["q"] == "铜钺" and kw["total"] == 1 and kw["collected_count"] == 1
    assert kw["items"][0]["exhibit_id"] == "bronze_yue_rowing" and kw["items"][0]["collected"] is True
    kw_zone = client.get("/ai/stamps", params={"session_id": "visit-01", "q": "青瓷", "zone": 1})
    assert kw_zone.status_code == 200 and kw_zone.json()["total"] > 0
    assert all(item["category"] == "越窑青瓷" for item in kw_zone.json()["items"])
    assert client.get("/ai/stamps", params={"session_id": "visit-01", "q": "不存在词xyz"}).json()["total"] == 0
    kw_hint = client.get("/ai/stamps", params={"session_id": "visit-01", "q": "展厅一 铜钺"})
    assert kw_hint.status_code == 200
    assert kw_hint.json()["q"] == "展厅一 铜钺" and kw_hint.json()["total"] == 1
    assert kw_hint.json()["items"][0]["exhibit_id"] == "bronze_yue_rowing"
    kw_override = client.get("/ai/stamps", params={"session_id": "visit-01", "q": "第1展区 鸡首壶", "zone": 2})
    assert kw_override.status_code == 200 and kw_override.json()["total"] == 1
    assert kw_override.json()["items"][0]["exhibit_id"] == "celadon_chicken_ewer"
    kw_alias = client.get("/ai/stamps", params={"session_id": "visit-01", "q": "鸡首壶"})
    assert kw_alias.status_code == 200 and kw_alias.json()["total"] == 1
    assert kw_alias.json()["items"][0]["exhibit_id"] == "celadon_chicken_ewer"
    assert client.get("/ai/stamps", params={"session_id": "visit-01", "q": ""}).status_code == 422
    assert client.get("/ai/stamps", params={"session_id": "visit-01", "q": "   "}).status_code == 422
    tang = client.get("/ai/stamps", params={"session_id": "visit-01", "era": "唐代"})
    assert tang.status_code == 200
    tg = tang.json()
    assert tg["era"] == "唐代" and tg["total"] > 0
    assert all("唐" in item["era"] for item in tg["items"])
    tang_porcelain = client.get("/ai/stamps", params={"session_id": "visit-01", "era": "唐代", "category": "瓷器"})
    assert tang_porcelain.status_code == 200 and tang_porcelain.json()["total"] > 0
    assert all("唐" in item["era"] and "青瓷" in item["category"] for item in tang_porcelain.json()["items"])
    assert client.get("/ai/stamps", params={"session_id": "visit-01", "era": "秦代"}).json()["total"] == 0
    assert client.get("/ai/stamps", params={"session_id": "visit-01", "era": ""}).status_code == 422
    assert client.get("/ai/stamps", params={"session_id": "visit-01", "era": "   "}).status_code == 422

    missing = client.post("/ai/stamps/collect", json={"session_id": "visit-01", "exhibit_id": "not_exists"})
    assert missing.status_code == 404
    assert missing.json()["code"] == "AI_STAMP_NOT_FOUND"


def test_stamps_disabled_and_corrupt_store(client, stamps_file, monkeypatch):
    monkeypatch.setenv("NB9_AI_STAMPS_ENABLED", "0")
    disabled = client.post("/ai/stamps/collect", json={"session_id": "visit-01", "exhibit_id": "bronze_yue_rowing"})
    assert disabled.status_code == 403 and disabled.json()["code"] == "AI_STAMPS_DISABLED"
    assert client.get("/ai/stamps", params={"session_id": "visit-01"}).status_code == 403

    monkeypatch.setenv("NB9_AI_STAMPS_ENABLED", "1")
    stamps_file.write_text("{bad json", encoding="utf-8")
    broken = client.get("/ai/stamps", params={"session_id": "visit-01"})
    assert broken.status_code == 500 and broken.json()["code"] == "AI_STAMPS_STORE_FAILED"

    monkeypatch.setenv("NB9_CONTENT_FILE", str(stamps_file.parent / "missing.json"))
    missing_catalog = client.get("/ai/stamps", params={"session_id": "visit-01"})
    assert missing_catalog.status_code == 503 and missing_catalog.json()["code"] == "AI_STAMPS_CATALOG_MISSING"


def test_stamp_detail_collected_and_not_found(client, stamps_file):
    initial = client.get("/ai/stamps/sedan_chair", params={"session_id": "stamp_detail"})
    assert initial.status_code == 200, initial.text
    assert initial.json()["collected"] is False and initial.json()["collected_at"] is None
    assert initial.json()["stamp"]["exhibit_id"] == "sedan_chair"
    assert client.post("/ai/stamps/collect", json={"session_id": "stamp_detail", "exhibit_id": "sedan_chair"}).status_code == 200
    after = client.get("/ai/stamps/sedan_chair", params={"session_id": "stamp_detail"})
    assert after.status_code == 200 and after.json()["collected"] is True
    assert after.json()["stamp"]["collected"] is True
    missing = client.get("/ai/stamps/no_such_exhibit")
    assert missing.status_code == 404 and missing.json()["code"] == "AI_STAMP_NOT_FOUND"
