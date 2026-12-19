"""本地只读统计接口测试（GET /ai/stats）。"""

from __future__ import annotations

import json
from datetime import datetime, timezone


def _isolate(monkeypatch, tmp_path):
    notes_file = tmp_path / "ai_notes.json"
    feedback_file = tmp_path / "ai_feedback.jsonl"
    usage_file = tmp_path / "ai_usage.json"
    stamps_file = tmp_path / "ai_stamps.json"
    monkeypatch.setenv("NB9_AI_NOTES_FILE", str(notes_file))
    monkeypatch.setenv("NB9_AI_FEEDBACK_FILE", str(feedback_file))
    monkeypatch.setenv("NB9_AI_USAGE_FILE", str(usage_file))
    monkeypatch.setenv("NB9_AI_STAMPS_FILE", str(stamps_file))
    monkeypatch.setenv("NB9_AI_NOTES_ENABLED", "1")
    monkeypatch.setenv("NB9_AI_STAMPS_ENABLED", "1")
    monkeypatch.setenv("NB9_AI_FEEDBACK_ENABLED", "0")
    return notes_file, feedback_file, usage_file, stamps_file


def test_stats_missing_files(client, monkeypatch, tmp_path):
    notes_file, feedback_file, usage_file, stamps_file = _isolate(monkeypatch, tmp_path)
    resp = client.get("/ai/stats")
    assert resp.status_code == 200, resp.text
    data = resp.json()
    assert data["api_version"] == "ai-stats-1"
    assert data["features"]["notes_enabled"] is True
    assert data["features"]["feedback_enabled"] is False
    assert data["features"]["stamps_enabled"] is True
    assert data["notes"]["present"] is False and data["notes"]["total"] == 0 and data["notes"]["valid"] is True
    assert data["notes"]["by_anchor"] == {"session": 0, "exhibit": 0, "position": 0}
    assert data["notes"]["by_anchor_id"] == {}
    assert data["notes"]["by_zone"] == {} and data["notes"]["by_category"] == {} and data["notes"]["by_era"] == {}
    assert data["stamps"]["present"] is False and data["stamps"]["collected"] == 0 and data["stamps"]["valid"] is True
    assert data["stamps"]["by_zone"] == {} and data["stamps"]["by_category"] == {} and data["stamps"]["by_era"] == {}
    assert data["feedback"]["present"] is False and data["feedback"]["count"] == 0
    assert data["usage"]["requests"] == 0 and data["usage"]["spent_usd"] == 0.0
    assert not notes_file.exists() and not feedback_file.exists() and not usage_file.exists() and not stamps_file.exists()


def test_stats_aggregates_without_text_or_session_ids(client, monkeypatch, tmp_path):
    notes_file, feedback_file, usage_file, stamps_file = _isolate(monkeypatch, tmp_path)
    assert client.post("/ai/notes", json={"session_id": "secret-session-1", "exhibit_id": "celadon_pillow", "text": "私密便签原文", "tag": "favorite"}).status_code == 200
    assert client.post("/ai/notes", json={"session_id": "secret-session-1", "exhibit_id": "celadon_pillow", "text": "第二条", "tag": "question"}).status_code == 200
    assert client.post("/ai/notes", json={"session_id": "secret-session-2", "exhibit_id": "wood_clog", "text": "第三条", "tag": "favorite"}).status_code == 200

    monkeypatch.setenv("NB9_AI_FEEDBACK_ENABLED", "1")
    assert client.post("/ai/feedback", json={"session_id": "secret-session-1", "rating": 1, "note": "很好"}).status_code == 200
    assert client.post("/ai/feedback", json={"session_id": "secret-session-1", "rating": -1, "note": "不好"}).status_code == 200
    assert client.post("/ai/feedback", json={"session_id": "secret-session-2", "rating": 0}).status_code == 200
    with feedback_file.open("a", encoding="utf-8") as fh:
        fh.write("not-json\n")

    assert client.post("/ai/stamps/collect", json={"session_id": "secret-session-1", "exhibit_id": "bronze_yue_rowing"}).status_code == 200
    assert client.post("/ai/stamps/collect", json={"session_id": "secret-session-1", "exhibit_id": "bronze_yue_rowing"}).status_code == 200
    assert client.post("/ai/stamps/collect", json={"session_id": "secret-session-2", "exhibit_id": "zodiac_rat"}).status_code == 200

    month = datetime.now(timezone.utc).strftime("%Y-%m")
    usage_file.write_text(json.dumps({"month": month, "spent_usd": 0.25, "requests": 3}), encoding="utf-8")

    resp = client.get("/ai/stats")
    assert resp.status_code == 200, resp.text
    data = resp.json()
    assert data["features"]["feedback_enabled"] is True
    notes = data["notes"]
    assert notes["present"] is True and notes["valid"] is True
    assert notes["sessions"] == 2 and notes["total"] == 3
    assert notes["by_tag"] == {"favorite": 2, "question": 1}
    assert notes["by_exhibit"] == {"celadon_pillow": 2, "wood_clog": 1}
    assert notes["by_anchor"] == {"session": 0, "exhibit": 3, "position": 0}
    assert notes["by_anchor_id"] == {"celadon_pillow": 2, "wood_clog": 1}
    assert notes["by_zone"] == {"1": 3}
    assert notes["by_category"] == {"越窑青瓷": 2, "木器": 1}
    assert notes["by_era"] == {"唐": 2, "新石器时代·河姆渡文化": 1}
    assert notes["latest_at"]
    st = data["stamps"]
    assert st["present"] is True and st["valid"] is True
    assert st["sessions"] == 2 and st["collected"] == 2 and st["completed_sessions"] == 0
    assert st["unique_exhibits"] == 2 and st["latest_at"]
    assert st["by_zone"] == {"1": 1, "4": 1}
    assert st["by_category"] == {"圆明园兽首": 1, "青铜器": 1}
    assert st["by_era"] == {"战国": 1, "清·乾隆（主题）": 1}
    fb = data["feedback"]
    assert fb["count"] == 3 and fb["positive"] == 1 and fb["negative"] == 1 and fb["neutral"] == 1
    assert fb["average_rating"] == 0.0 and fb["invalid_lines"] == 1
    usage = data["usage"]
    assert usage["present"] is True and usage["requests"] == 3 and usage["spent_usd"] == 0.25
    assert usage["remaining_usd"] == round(usage["budget_usd"] - 0.25, 8)
    raw = json.dumps(data, ensure_ascii=False)
    for secret in ("secret-session-1", "secret-session-2", "私密便签原文", "很好"):
        assert secret not in raw

    assert client.post("/ai/notes", json={"session_id": "secret-session-2", "text": "空间记录", "anchor_type": "position", "anchor_id": "x=1"}).status_code == 200
    spatial = client.get("/ai/stats").json()
    assert spatial["notes"]["total"] == 4 and spatial["notes"]["by_anchor"] == {"session": 0, "exhibit": 3, "position": 1}
    assert spatial["notes"]["by_anchor_id"] == {"celadon_pillow": 2, "wood_clog": 1, "x=1": 1}
    assert spatial["notes"]["by_exhibit"] == {"celadon_pillow": 2, "wood_clog": 1}

    notes_file.write_text("{broken", encoding="utf-8")
    broken = client.get("/ai/stats").json()
    assert broken["notes"]["present"] is True and broken["notes"]["valid"] is False and broken["notes"]["total"] == 0

    stamps_file.write_text("{broken", encoding="utf-8")
    broken_stamps = client.get("/ai/stats").json()
    assert broken_stamps["stamps"]["present"] is True and broken_stamps["stamps"]["valid"] is False and broken_stamps["stamps"]["collected"] == 0