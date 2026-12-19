"""语音导览只读清单接口测试（GET /audio/guides）。"""

from __future__ import annotations

import json

from app import exhibits


def test_audio_guides_default(client):
    resp = client.get("/audio/guides")
    assert resp.status_code == 200, resp.text
    data = resp.json()
    assert data["count"] == 108
    assert data["available_count"] == 108
    assert data["missing_ids"] == []
    assert data["format"] == "mp3"
    assert data["voice"]
    assert data["script_url"] == "/assets/audio-scripts.json"
    assert data["voice_index_url"] == "/assets/docs/audio/voice_index.json"
    assert data["total_audio_bytes"] > 0 and data["total_duration_sec"] > 0
    first = data["items"][0]
    assert first["id"] == "bronze_yue_rowing"
    assert first["has_audio"] is True
    assert first["audio_url"] == "/assets/docs/audio/bronze_yue_rowing.mp3"
    assert first["audio_duration_sec"] and first["script_duration_sec"]
    assert first["script_chars"] > 0 and first["text_preview"]
    for item in data["items"]:
        assert item["has_audio"] is True and item["audio_url"].endswith(".mp3")
        assert item["audio_bytes"] > 0 and item["duration_sec"] > 0
    ext = next(i for i in data["items"] if i["id"] == "si_beaker_vase_F1980.193")
    assert ext["has_audio"] is True
    assert ext["audio_url"] == "/assets/docs/audio/si_beaker_vase_F1980.193.mp3"
    assert ext["zone"] is None and ext["era"] == ""
    assert any(i["id"] == "early_e61_espresso" for i in data["items"])
    task15 = next(i for i in data["items"] if i["id"] == "t15_c01_longquan_bowl")
    assert task15["has_audio"] is True
    assert task15["audio_url"] == "/assets/docs/audio/t15_c01_longquan_bowl.mp3"
    assert task15["zone"] is None and task15["era"] == ""
    assert sum(1 for i in data["items"] if i["id"].startswith("t15_")) == 8
    roman = client.get("/audio/guides", params={"q": "罗马玻璃"})
    assert roman.status_code == 200 and roman.json()["count"] >= 30
    assert any(i["id"] == "zenodo_adria_13079" for i in roman.json()["items"])
    # 旧接口仍可用
    assert client.get("/assets/audio-scripts.json").status_code == 200
    zone_one = client.get("/audio/guides", params={"zone": 1})
    assert zone_one.status_code == 200
    zdata = zone_one.json()
    assert zdata["count"] == 7 and zdata["available_count"] == 7 and zdata["zone"] == 1
    assert all(item["zone"] == 1 for item in zdata["items"])
    bad_zone = client.get("/audio/guides", params={"zone": 0})
    assert bad_zone.status_code == 422
    all_avail = client.get("/audio/guides", params={"available": True})
    assert all_avail.status_code == 200 and all_avail.json()["count"] == 108
    assert all_avail.json()["available"] is True and all_avail.json()["available_count"] == 108
    none_avail = client.get("/audio/guides", params={"available": False})
    assert none_avail.status_code == 200 and none_avail.json()["count"] == 0
    assert none_avail.json()["available"] is False and none_avail.json()["missing_ids"] == []
    keyword = client.get("/audio/guides", params={"q": "万工轿"})
    assert keyword.status_code == 200
    kdata = keyword.json()
    assert kdata["q"] == "万工轿" and kdata["count"] >= 1 and kdata["count"] < 31
    assert any(i["id"] == "sedan_chair" for i in kdata["items"])
    combo = client.get("/audio/guides", params={"q": "青瓷", "zone": 1})
    assert combo.status_code == 200
    assert combo.json()["count"] > 0 and all(i["zone"] == 1 for i in combo.json()["items"])
    assert client.get("/audio/guides", params={"q": "青瓷", "zone": 5}).json()["count"] == 0
    assert client.get("/audio/guides", params={"q": "不存在词xyz"}).json()["count"] == 0
    alias = client.get("/audio/guides", params={"q": "鸡首壶"})
    assert alias.status_code == 200 and any(item["id"] == "celadon_chicken_ewer" for item in alias.json()["items"])
    hint = client.get("/audio/guides", params={"q": "展厅一 铜钺"})
    assert hint.status_code == 200
    assert hint.json()["q"] == "展厅一 铜钺" and hint.json()["zone"] == 1 and hint.json()["count"] == 1
    assert hint.json()["items"][0]["id"] == "bronze_yue_rowing"
    override = client.get("/audio/guides", params={"q": "第1展区 鸡首壶", "zone": 2})
    assert override.status_code == 200 and override.json()["zone"] == 2 and override.json()["count"] == 1
    assert override.json()["items"][0]["id"] == "celadon_chicken_ewer"
    assert client.get("/audio/guides", params={"q": ""}).status_code == 422
    assert client.get("/audio/guides", params={"q": "   "}).status_code == 422
    tang = client.get("/audio/guides", params={"era": "唐代"})
    assert tang.status_code == 200
    tdata = tang.json()
    assert tdata["era"] == "唐代" and tdata["count"] > 0 and tdata["count"] < 31
    assert all("唐" in item["era"] for item in tdata["items"])
    tang_zone = client.get("/audio/guides", params={"era": "唐代", "zone": 1})
    assert tang_zone.status_code == 200 and tang_zone.json()["count"] > 0
    assert all(item["zone"] == 1 and "唐" in item["era"] for item in tang_zone.json()["items"])
    assert client.get("/audio/guides", params={"era": "秦代"}).json()["count"] == 0
    assert client.get("/audio/guides", params={"era": ""}).status_code == 422
    assert client.get("/audio/guides", params={"era": "   "}).status_code == 422


def test_audio_guides_missing_audio_and_errors(client, monkeypatch, tmp_path):
    scripts = tmp_path / "scripts.json"
    scripts.write_text(
        json.dumps({"version": 1, "items": [{"id": "x1", "name": "示例展品", "text": "一段示例口播稿"}]}),
        encoding="utf-8",
    )
    empty_audio = tmp_path / "audio"
    empty_audio.mkdir()
    monkeypatch.setattr(exhibits, "AUDIO_SCRIPTS_FILE", scripts)
    monkeypatch.setattr(exhibits, "AUDIO_DIR", empty_audio)
    resp = client.get("/audio/guides")
    assert resp.status_code == 200, resp.text
    data = resp.json()
    assert data["count"] == 1 and data["available_count"] == 0
    assert data["missing_ids"] == ["x1"]
    assert data["items"][0]["has_audio"] is False and data["items"][0]["audio_url"] is None
    missing_only = client.get("/audio/guides", params={"available": False})
    assert missing_only.status_code == 200
    assert missing_only.json()["count"] == 1 and missing_only.json()["available_count"] == 0
    assert missing_only.json()["missing_ids"] == ["x1"]
    assert client.get("/audio/guides", params={"available": True}).json()["count"] == 0

    monkeypatch.setattr(exhibits, "AUDIO_SCRIPTS_FILE", tmp_path / "missing.json")
    missing = client.get("/audio/guides")
    assert missing.status_code == 503 and missing.json()["code"] == "AUDIO_SCRIPTS_MISSING"

    bad = tmp_path / "bad.json"
    bad.write_text("{oops", encoding="utf-8")
    monkeypatch.setattr(exhibits, "AUDIO_SCRIPTS_FILE", bad)
    invalid = client.get("/audio/guides")
    assert invalid.status_code == 500 and invalid.json()["code"] == "AUDIO_SCRIPTS_INVALID"

    bad_index = empty_audio / "voice_index.json"
    bad_index.write_text("{oops", encoding="utf-8")
    monkeypatch.setattr(exhibits, "AUDIO_SCRIPTS_FILE", scripts)
    bad_voice = client.get("/audio/guides")
    assert bad_voice.status_code == 500 and bad_voice.json()["code"] == "AUDIO_GUIDES_INVALID"

def test_audio_guide_detail_and_not_found(client):
    resp = client.get("/audio/guides/bronze_yue_rowing")
    assert resp.status_code == 200, resp.text
    data = resp.json()
    assert data["version"] == 1
    assert data["guide"]["id"] == "bronze_yue_rowing"
    assert data["guide"]["zone"] == 1
    assert data["guide"]["era"]
    assert data["guide"]["has_audio"] is True
    missing = client.get("/audio/guides/no_such_guide")
    assert missing.status_code == 404
    assert missing.json()["code"] == "AUDIO_GUIDE_NOT_FOUND"
    ext = client.get("/audio/guides/si_beaker_vase_F1980.193")
    assert ext.status_code == 200, ext.text
    assert ext.json()["guide"]["id"] == "si_beaker_vase_F1980.193"
    assert ext.json()["guide"]["has_audio"] is True
    assert ext.json()["guide"]["zone"] is None
