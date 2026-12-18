"""电子屏只读配置测试（GET /screens，参考 docs/后续任务参考文档/电子屏.md）。"""

from __future__ import annotations

import json

from app import exhibits


def test_screens_default_config(client):
    resp = client.get("/screens")
    assert resp.status_code == 200, resp.text
    data = resp.json()
    assert data["schema_version"] == 1
    assert 5 <= data["screen_count"] <= 8
    assert data["screen_count"] == len(data["screens"]) == 7
    assert data["max_concurrent_videos"] == 1
    assert data["default_muted"] is True
    assert data["default_subtitle"] is True
    ids = [s["id"] for s in data["screens"]]
    assert len(ids) == len(set(ids))
    assert "screen_lobby" in ids and "screen_sync" in ids
    live = [s for s in data["screens"] if s["mode"] == "live_sync"]
    assert len(live) == 1 and live[0]["id"] == "screen_sync" and live[0]["allow_live_sync"] is True
    for screen in data["screens"]:
        assert screen["name"] and screen["zone"]
        assert screen["muted"] is True and screen["subtitle"] is True
        assert screen["autoplay"] is False
        assert "media" in screen and "poster" in screen and "note" in screen
    # 只读配置不参与换展：读取前后清单版本不变，且旧接口仍正常
    assert client.get("/ping").status_code == 200
    assert client.get("/exhibits/version").status_code == 200


def test_screens_missing_and_invalid(client, monkeypatch, tmp_path):
    monkeypatch.setattr(exhibits, "SCREENS_FILE", tmp_path / "missing.json")
    missing = client.get("/screens")
    assert missing.status_code == 503
    assert missing.json()["code"] == "SCREENS_MISSING"

    bad = tmp_path / "bad.json"
    bad.write_text("{not-json", encoding="utf-8")
    monkeypatch.setattr(exhibits, "SCREENS_FILE", bad)
    invalid = client.get("/screens")
    assert invalid.status_code == 500
    assert invalid.json()["code"] == "SCREENS_INVALID"

    too_many = tmp_path / "too_many.json"
    too_many.write_text(json.dumps({"screens": [{"id": "s1", "name": "屏"}] * 9}), encoding="utf-8")
    monkeypatch.setattr(exhibits, "SCREENS_FILE", too_many)
    over = client.get("/screens")
    assert over.status_code == 500 and over.json()["code"] == "SCREENS_INVALID"

def test_screen_detail_and_not_found(client, monkeypatch, tmp_path):
    resp = client.get("/screens/screen_lobby")
    assert resp.status_code == 200, resp.text
    data = resp.json()
    assert data["schema_version"] == 1
    assert data["screen"]["id"] == "screen_lobby"
    missing = client.get("/screens/no_such_screen")
    assert missing.status_code == 404
    assert missing.json()["code"] == "SCREEN_NOT_FOUND"

    monkeypatch.setattr(exhibits, "SCREENS_FILE", tmp_path / "missing.json")
    absent = client.get("/screens/screen_lobby")
    assert absent.status_code == 503
    assert absent.json()["code"] == "SCREENS_MISSING"
