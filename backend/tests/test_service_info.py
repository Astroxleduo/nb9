"""服务/临展信息只读清单测试（GET /service/info）。"""

from __future__ import annotations

import json


def test_service_info_placeholder_catalog(client):
    resp = client.get("/service/info")
    assert resp.status_code == 200, resp.text
    data = resp.json()
    assert data["api_version"] == "service-info-1"
    assert data["verified"] is True
    assert data["count"] == len(data["items"]) >= 5
    ids = [item["id"] for item in data["items"]]
    assert len(ids) == len(set(ids))
    assert {"hours", "tickets", "temporary"} <= set(ids)
    assert all(item["verified"] is True for item in data["items"])
    hours = next(item for item in data["items"] if item["id"] == "hours")
    assert "9:00" in hours["answer"] and "82815588" in hours["answer"]
    temp = next(item for item in data["items"] if item["id"] == "temporary")
    assert "黄金史诗" in temp["answer"] and "2027-04-11" in temp["answer"]
    assert all(item["question"] and item["answer"] for item in data["items"])
    assert "现场服务台" in data["notice"] or "官方" in data["notice"]
    assert "sk-" not in resp.text
    visit = client.get("/service/info", params={"category": "临展"})
    assert visit.status_code == 200
    vdata = visit.json()
    assert vdata["category"] == "临展" and vdata["count"] == 1
    assert vdata["items"][0]["id"] == "temporary"
    unknown_cat = client.get("/service/info", params={"category": "不存在分类"})
    assert unknown_cat.status_code == 200 and unknown_cat.json()["count"] == 0
    blank_cat = client.get("/service/info", params={"category": ""})
    assert blank_cat.status_code == 422
    locker = client.get("/service/info", params={"q": "寄存"})
    assert locker.status_code == 200
    ldata = locker.json()
    assert ldata["q"] == "寄存" and ldata["count"] == 1 and ldata["items"][0]["id"] == "locker"
    assert data["q"] is None
    combo = client.get("/service/info", params={"q": "临展", "category": "临展"})
    assert combo.status_code == 200 and combo.json()["count"] == 1
    assert combo.json()["items"][0]["id"] == "temporary"
    assert client.get("/service/info", params={"q": "临展", "category": "参观"}).json()["count"] == 0
    assert client.get("/service/info", params={"q": "不存在词xyz"}).json()["count"] == 0
    assert client.get("/service/info", params={"q": ""}).status_code == 422
    assert client.get("/service/info", params={"q": "   "}).status_code == 422


def test_service_info_missing_and_invalid(client, tmp_path, monkeypatch):
    missing_path = tmp_path / "missing.json"
    monkeypatch.setenv("NB9_SERVICE_INFO_FILE", str(missing_path))
    missing = client.get("/service/info")
    assert missing.status_code == 503 and missing.json()["code"] == "SERVICE_INFO_MISSING"

    bad_path = tmp_path / "bad.json"
    bad_path.write_text("{bad", encoding="utf-8")
    monkeypatch.setenv("NB9_SERVICE_INFO_FILE", str(bad_path))
    invalid = client.get("/service/info")
    assert invalid.status_code == 500 and invalid.json()["code"] == "SERVICE_INFO_INVALID"

    dup_path = tmp_path / "dup.json"
    item = {"id": "hours", "question": "开放时间", "answer": "以现场为准"}
    dup_path.write_text(json.dumps({"items": [item, item]}, ensure_ascii=False), encoding="utf-8")
    monkeypatch.setenv("NB9_SERVICE_INFO_FILE", str(dup_path))
    duplicate = client.get("/service/info")
    assert duplicate.status_code == 500 and duplicate.json()["code"] == "SERVICE_INFO_INVALID"


def test_service_info_detail_and_not_found(client):
    resp = client.get("/service/info/hours")
    assert resp.status_code == 200, resp.text
    data = resp.json()
    assert data["api_version"] == "service-info-1"
    assert data["verified"] is True
    assert data["item"]["id"] == "hours"
    assert data["item"]["verified"] is True
    missing = client.get("/service/info/no_such_item")
    assert missing.status_code == 404
    assert missing.json()["code"] == "SERVICE_INFO_NOT_FOUND"
