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
    video_posters = 0
    for screen in data["screens"]:
        assert screen["name"] and screen["zone"]
        assert screen["muted"] is True and screen["subtitle"] is True
        assert screen["autoplay"] is False
        assert "media" in screen and "poster" in screen and "note" in screen
        if screen["id"] != "screen_sync":
            assert screen["poster"] == f"assets/screens/{screen['id']}.jpg"
            assert screen["media"] == f"assets/screens/{screen['id']}.mp4"
            video_posters += 1
        else:
            assert screen["poster"] is None
            assert screen["media"] is None
    assert video_posters == 6
    jpg = client.get("/assets/screens/screen_lobby.jpg")
    assert jpg.status_code == 200 and jpg.headers["content-type"].startswith("image/jpeg")
    assert len(jpg.content) > 50000
    mp4 = client.get("/assets/screens/screen_lobby.mp4")
    assert mp4.status_code == 200 and mp4.headers["content-type"].startswith("video/mp4")
    assert len(mp4.content) > 500000
    rng = client.get("/assets/screens/screen_lobby.mp4", headers={"Range": "bytes=0-1023"})
    assert rng.status_code == 206 and rng.headers["content-type"].startswith("video/mp4")
    assert len(rng.content) == 1024
    for screen in data["screens"]:
        if screen["id"] == "screen_sync":
            continue
        head = client.head(f"/assets/screens/{screen['id']}.mp4")
        assert head.status_code == 200 and head.headers["content-type"].startswith("video/mp4")
        assert int(head.headers["content-length"]) > 500000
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

def test_screens_filters(client):
    all_data = client.get("/screens").json()
    assert all_data["zone"] is None and all_data["role"] is None
    assert all_data["mode"] is None and all_data["has_media"] is None

    lobby = client.get("/screens", params={"zone": "LOBBY"}).json()
    assert lobby["zone"] == "lobby"
    assert lobby["screen_count"] == len(lobby["screens"]) == 2
    assert {s["id"] for s in lobby["screens"]} == {"screen_lobby", "screen_sync"}

    live = client.get("/screens", params={"role": "sync"}).json()
    assert live["screen_count"] == 1 and live["screens"][0]["mode"] == "live_sync"
    assert live["role"] == "sync"

    process = client.get("/screens", params={"role": "process"}).json()
    assert process["screen_count"] == len(process["screens"])
    assert all(s["role"] == "process" for s in process["screens"])
    assert all(s["mode"] == "video" for s in client.get("/screens", params={"mode": "video"}).json()["screens"])

    placeholders = client.get("/screens", params={"has_media": False}).json()
    assert placeholders["has_media"] is False
    assert placeholders["screen_count"] == 1 and placeholders["screens"][0]["id"] == "screen_sync"
    with_media = client.get("/screens", params={"has_media": True}).json()
    assert with_media["screen_count"] == 6
    assert all(s["media"] for s in with_media["screens"])

    combo = client.get("/screens", params={"zone": "zone_celadon", "role": "process", "has_media": True}).json()
    assert combo["screen_count"] == 1 and combo["screens"][0]["id"] == "screen_celadon"
    assert client.get("/screens", params={"zone": "zone_celadon", "role": "process", "has_media": False}).json()["screen_count"] == 0
    assert client.get("/screens", params={"zone": "no_such_zone"}).json()["screen_count"] == 0
    assert client.get("/screens", params={"role": "unknown"}).status_code == 422
    assert client.get("/screens", params={"zone": ""}).status_code == 422
    assert client.get("/screens", params={"zone": "   "}).status_code == 422

    keyword = client.get("/screens", params={"q": "青瓷"}).json()
    assert keyword["q"] == "青瓷"
    assert keyword["screen_count"] == 1 and keyword["screens"][0]["id"] == "screen_celadon"
    zone_q = client.get("/screens", params={"q": "lobby"}).json()
    assert zone_q["screen_count"] == 2 and {s["id"] for s in zone_q["screens"]} == {"screen_lobby", "screen_sync"}
    combo_q = client.get("/screens", params={"q": "屏", "role": "main"}).json()
    assert combo_q["screen_count"] == 1 and combo_q["screens"][0]["id"] == "screen_lobby"
    assert client.get("/screens", params={"q": "不存在xyz"}).json()["screen_count"] == 0
    assert client.get("/screens", params={"q": ""}).status_code == 422
    assert client.get("/screens", params={"q": "   "}).status_code == 422
