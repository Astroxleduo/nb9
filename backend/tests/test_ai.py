"""F-3 AI 代理测试：全部使用 httpx.MockTransport，不访问真实网络、不消耗真实 token。"""

from __future__ import annotations

import base64
import json
import time

import httpx
import pytest

from app import ai

_TEST_KEY = "unit-test-key-not-real"


@pytest.fixture()
def ai_on(monkeypatch, tmp_path):
    monkeypatch.setenv("NB9_DEEPSEEK_API_KEY", _TEST_KEY)
    monkeypatch.setenv("NB9_DEEPSEEK_MODEL", "deepseek-flash")
    monkeypatch.setenv("NB9_AI_USAGE_FILE", str(tmp_path / "ai_usage.json"))
    monkeypatch.setenv("NB9_AI_MONTHLY_BUDGET_USD", "1.0")
    monkeypatch.setenv("NB9_AI_ALLOW_AUDIO_UPLOAD", "1")
    monkeypatch.setenv("NB9_AI_ALLOW_VIRTUAL_CAMERA_UPLOAD", "1")
    monkeypatch.setenv("NB9_AI_MAX_REQUESTS_PER_SESSION", "30")
    ai._rate_events.clear()
    return tmp_path


def install_mock(monkeypatch, handler):
    transport = httpx.MockTransport(handler)

    def factory(_settings):
        return httpx.AsyncClient(transport=transport, timeout=5.0)

    monkeypatch.setattr(ai, "_make_client", factory)


def test_disabled_by_default_and_no_secret(client, monkeypatch):
    monkeypatch.delenv("NB9_DEEPSEEK_API_KEY", raising=False)
    status = client.get("/ai/status")
    assert status.status_code == 200
    data = status.json()
    assert data["enabled"] is False
    assert data["features"] == {"llm": False, "asr": False, "tts": False, "vlm": False}
    assert _TEST_KEY not in status.text
    assert "api.deepseek.com" not in status.text

    resp = client.post("/ai/chat", json={"session_id": "s1", "text": "你好"})
    assert resp.status_code == 503
    assert resp.json()["code"] == "AI_DISABLED"


def test_chat_tools_usage_budget_and_no_secret(client, monkeypatch, ai_on):
    seen = {}

    async def handler(request: httpx.Request) -> httpx.Response:
        await request.aread()
        seen["path"] = request.url.path
        seen["auth"] = request.headers.get("authorization")
        seen["body"] = json.loads(request.content.decode("utf-8"))
        return httpx.Response(
            200,
            json={
                "choices": [{
                    "finish_reason": "tool_calls",
                    "message": {
                        "content": "正在为你导航。",
                        "tool_calls": [
                            {"id": "call_ok", "type": "function", "function": {"name": "move_to", "arguments": "{\"target_id\":\"hotspot_lobby\"}"}},
                            {"id": "call_bad", "type": "function", "function": {"name": "shell_exec", "arguments": "{}"}},
                        ],
                    },
                }],
                "usage": {
                    "prompt_tokens": 120,
                    "completion_tokens": 20,
                    "total_tokens": 140,
                    "prompt_cache_hit_tokens": 0,
                    "prompt_cache_miss_tokens": 120,
                },
            },
        )

    install_mock(monkeypatch, handler)
    resp = client.post("/ai/chat", json={
        "session_id": "s-chat",
        "text": "去大厅",
        "state_snapshot": {"area": "大厅"},
        "trace_id": "trace-1",
        "max_tokens": 64,
    })
    assert resp.status_code == 200, resp.text
    data = resp.json()
    assert seen["path"] == "/chat/completions"
    assert seen["auth"] == "Bearer " + _TEST_KEY
    assert seen["body"]["model"] == "deepseek-flash"
    assert seen["body"]["thinking"] == {"type": "disabled"}
    assert seen["body"]["max_tokens"] == 64
    assert data["provider"] == "deepseek"
    assert data["is_mock"] is False
    assert data["text"] == "正在为你导航。"
    assert data["tool_calls"] == [{"id": "call_ok", "name": "move_to", "arguments": {"target_id": "hotspot_lobby"}}]
    assert data["dropped_tool_calls"] == 1
    assert data["usage"]["total_tokens"] == 140
    assert _TEST_KEY not in resp.text
    assert "api.deepseek.com" not in resp.text

    status = client.get("/ai/status").json()
    assert status["enabled"] is True
    assert status["features"] == {"llm": True, "asr": True, "tts": True, "vlm": True}
    assert status["limits"]["budget_spent_usd"] > 0
    assert status["limits"]["budget_remaining_usd"] < 1.0
    assert status["consent"]["cloud_log_upload_allowed"] is False


def test_chat_stream_and_payload_limit(client, monkeypatch, ai_on):
    async def handler(request: httpx.Request) -> httpx.Response:
        await request.aread()
        return httpx.Response(200, json={
            "choices": [{"finish_reason": "stop", "message": {"content": "好"}}],
            "usage": {"prompt_tokens": 10, "completion_tokens": 1, "total_tokens": 11},
        })

    install_mock(monkeypatch, handler)
    resp = client.post("/ai/chat", json={"session_id": "s-sse", "text": "你好", "stream": True, "use_tools": False})
    assert resp.status_code == 200
    assert "text/event-stream" in resp.headers["content-type"]
    assert "\"type\": \"text_delta\"" in resp.text
    assert "data: [DONE]" in resp.text

    too_big = {"session_id": "s-big", "text": "你好", "state_snapshot": {"blob": "x" * 17000}}
    resp2 = client.post("/ai/chat", json=too_big)
    assert resp2.status_code == 413
    assert resp2.json()["code"] == "AI_PAYLOAD_TOO_LARGE"


def test_budget_exceeded(client, monkeypatch, ai_on):
    monkeypatch.setenv("NB9_AI_MONTHLY_BUDGET_USD", "0")
    resp = client.post("/ai/chat", json={"session_id": "s-budget", "text": "你好", "use_tools": False})
    assert resp.status_code == 402
    assert resp.json()["code"] == "AI_BUDGET_EXCEEDED"


def test_chat_upstream_error_no_secret(client, monkeypatch, ai_on):
    async def handler(request: httpx.Request) -> httpx.Response:
        await request.aread()
        return httpx.Response(401, json={"error": {"message": "bad key " + _TEST_KEY}})

    install_mock(monkeypatch, handler)
    resp = client.post("/ai/chat", json={"session_id": "s-auth", "text": "你好"})
    assert resp.status_code == 502
    assert resp.json()["code"] == "AI_UPSTREAM_ERROR"
    assert _TEST_KEY not in resp.text


def test_asr_success_and_limits(client, monkeypatch, ai_on):
    seen = {}

    async def handler(request: httpx.Request) -> httpx.Response:
        await request.aread()
        seen["path"] = request.url.path
        seen["content_type"] = request.headers.get("content-type", "")
        seen["body"] = request.content
        return httpx.Response(200, json={"text": "带我去大厅", "duration_ms": 1500, "request_id": "asr-1"})

    install_mock(monkeypatch, handler)
    audio = base64.b64encode(b"RIFF\x24\x00\x00\x00WAVEfmt " + b"\x00" * 16).decode("ascii")
    resp = client.post("/ai/asr", json={"session_id": "s-asr", "audio_base64": audio, "format": "wav", "duration_sec": 1.5})
    assert resp.status_code == 200, resp.text
    data = resp.json()
    assert seen["path"] == "/v1/tools/asr"
    assert seen["content_type"].startswith("multipart/form-data; boundary=")
    assert b"RIFF" in seen["body"]
    assert data["text"] == "带我去大厅"
    assert data["duration_ms"] == 1500
    assert _TEST_KEY not in resp.text

    too_long = client.post("/ai/asr", json={"session_id": "s-asr", "audio_base64": audio, "duration_sec": 121})
    assert too_long.status_code == 400
    assert too_long.json()["code"] == "AI_AUDIO_TOO_LONG"

    bad = client.post("/ai/asr", json={"session_id": "s-asr", "audio_base64": "not-base64!!"})
    assert bad.status_code == 422


def test_asr_disallowed(client, monkeypatch, ai_on):
    monkeypatch.setenv("NB9_AI_ALLOW_AUDIO_UPLOAD", "0")
    audio = base64.b64encode(b"RIFF0000WAVEfmt ").decode("ascii")
    resp = client.post("/ai/asr", json={"session_id": "s-asr", "audio_base64": audio})
    assert resp.status_code == 403
    assert resp.json()["code"] == "AI_NOT_CONFIRMED"


def test_tts_success_and_extra_field_rejected(client, monkeypatch, ai_on):
    seen = {}

    async def handler(request: httpx.Request) -> httpx.Response:
        await request.aread()
        seen["path"] = request.url.path
        seen["body"] = json.loads(request.content.decode("utf-8"))
        return httpx.Response(200, content=b"RIFFFAKE-WAV", headers={"content-type": "audio/wav"})

    install_mock(monkeypatch, handler)
    resp = client.post("/ai/tts", json={"session_id": "s-tts", "text": "欢迎参观", "voice_id": "stella", "format": "wav"})
    assert resp.status_code == 200
    assert resp.content == b"RIFFFAKE-WAV"
    assert resp.headers["content-type"].startswith("audio/wav")
    assert seen["path"] == "/v1/tools/tts"
    assert seen["body"] == {"text": "欢迎参观", "voice_id": "stella", "format": "wav", "filter_markdown": True}
    assert resp.headers["x-request-id"].startswith("req_")

    resp2 = client.post("/ai/tts", json={"session_id": "s-tts", "text": "欢迎", "speed": 1.5})
    assert resp2.status_code == 422


def test_vision_requires_confirm_and_limits(client, monkeypatch, ai_on):
    calls = []

    async def handler(request: httpx.Request) -> httpx.Response:
        await request.aread()
        calls.append(json.loads(request.content.decode("utf-8")))
        return httpx.Response(200, json={
            "choices": [{"finish_reason": "stop", "message": {"content": "这是羽人竞渡纹铜钺。"}}],
            "usage": {"prompt_tokens": 200, "completion_tokens": 12, "total_tokens": 212},
        })

    install_mock(monkeypatch, handler)
    png = base64.b64encode(b"\x89PNG\r\n\x1a\n" + b"\x00" * 16).decode("ascii")
    payload = {"session_id": "s-vis", "question": "这是什么展品？", "images": [{"image_base64": png, "width": 512, "height": 512}], "confirmed": True}
    resp = client.post("/ai/vision", json=payload)
    assert resp.status_code == 200, resp.text
    assert resp.json()["text"] == "这是羽人竞渡纹铜钺。"
    sent = calls[0]
    blocks = sent["messages"][1]["content"]
    assert blocks[0] == {"type": "text", "text": "这是什么展品？"}
    assert blocks[1]["type"] == "image_url"
    assert blocks[1]["image_url"]["url"].startswith("data:image/png;base64,")
    assert blocks[1]["image_url"]["detail"] == "low"

    no_confirm = dict(payload, confirmed=False)
    resp2 = client.post("/ai/vision", json=no_confirm)
    assert resp2.status_code == 403
    assert resp2.json()["code"] == "AI_NOT_CONFIRMED"

    too_large = dict(payload, images=[{"image_base64": png, "width": 513, "height": 512}])
    resp3 = client.post("/ai/vision", json=too_large)
    assert resp3.status_code == 403
    assert resp3.json()["code"] == "AI_VISION_NOT_ALLOWED"

    too_many = dict(payload, images=[{"image_base64": png, "width": 256, "height": 256}] * 3)
    resp4 = client.post("/ai/vision", json=too_many)
    assert resp4.status_code == 422

def test_vision_with_state_snapshot_injects_active_exhibit_knowledge(client, monkeypatch, ai_on):
    """首问识物：state_snapshot 带当前注视展品时，vision prompt 必须直接包含展品名与本地知识。"""
    calls = []

    async def handler(request: httpx.Request) -> httpx.Response:
        await request.aread()
        calls.append(json.loads(request.content.decode("utf-8")))
        return httpx.Response(200, json={
            "choices": [{"finish_reason": "stop", "message": {"content": "这是万工轿（教学示意复刻）。"}}],
            "usage": {"prompt_tokens": 260, "completion_tokens": 14, "total_tokens": 274},
        })

    install_mock(monkeypatch, handler)
    png = base64.b64encode(b"\x89PNG\r\n\x1a\n" + b"\x00" * 16).decode("ascii")
    payload = {
        "session_id": "s-vis-snap",
        "question": "画面里是什么？",
        "images": [{"image_base64": png, "width": 512, "height": 512}],
        "confirmed": True,
        "state_snapshot": {
            "ui": {"active_exhibit_id": "sedan_chair", "gaze": {"exhibit_id": "sedan_chair", "name": "万工轿"}},
            "exhibits": [{"id": "sedan_chair", "name": "万工轿"}],
        },
    }
    resp = client.post("/ai/vision", json=payload)
    assert resp.status_code == 200, resp.text
    assert resp.json()["text"].startswith("这是万工轿")

    sent = calls[0]
    assert "结合图片" in sent["messages"][0]["content"] or "画面" in sent["messages"][0]["content"]
    assert "当前注视" in sent["messages"][0]["content"] or "当前查看" in sent["messages"][0]["content"]
    text_block = sent["messages"][1]["content"][0]["text"]
    assert "画面里是什么" in text_block
    assert "万工轿" in text_block
    assert "sedan_chair" in text_block
    assert "本地知识库" in text_block
    assert "【当前查看】" in text_block
    assert "附近已加载展品" in text_block


def test_knowledge_search_endpoint(client):
    resp = client.get("/ai/knowledge", params={"q": "羽人竞渡纹铜钺", "limit": 3})
    assert resp.status_code == 200, resp.text
    data = resp.json()
    assert data["count"] >= 1
    first = data["results"][0]
    assert first["id"] == "bronze_yue_rowing"
    assert first["name"] == "羽人竞渡纹铜钺"
    assert first["snippet"]
    assert "主展品" in first["sources"]
    assert _TEST_KEY not in resp.text

    ext = client.get("/ai/knowledge", params={"q": "罗马玻璃杯"})
    assert ext.status_code == 200
    ids = [r["id"] for r in ext.json()["results"]]
    assert any(i.startswith("zenodo_adria_") for i in ids)

    bad = client.get("/ai/knowledge", params={"q": ""})
    assert bad.status_code == 422

    alias = client.get("/ai/knowledge", params={"q": "万工轿", "limit": 3})
    assert alias.status_code == 200
    assert alias.json()["results"][0]["id"] == "sedan_chair"
    assert alias.json()["results"][0]["zone"] == 3

    zone_one = client.get("/ai/knowledge", params={"q": "青瓷", "limit": 5, "zone": 1})
    assert zone_one.status_code == 200
    z1 = zone_one.json()["results"]
    assert z1 and all(r["zone"] == 1 for r in z1)

    extension_zone = client.get("/ai/knowledge", params={"q": "咖啡机", "zone": 1})
    assert extension_zone.status_code == 200
    assert extension_zone.json()["count"] == 0

    multi = client.get("/ai/knowledge", params={"q": "羽人 竞渡", "limit": 3})
    assert multi.status_code == 200
    assert multi.json()["results"][0]["id"] == "bronze_yue_rowing"

    pillow = client.get("/ai/knowledge", params={"q": "青瓷枕", "limit": 3})
    assert pillow.status_code == 200
    assert pillow.json()["results"][0]["id"] == "celadon_pillow"

    typo = client.get("/ai/knowledge", params={"q": "万工桥", "limit": 3})
    assert typo.status_code == 200
    assert typo.json()["results"][0]["id"] == "sedan_chair"
    mirror = client.get("/ai/knowledge", params={"q": "车马镜", "limit": 3})
    assert mirror.status_code == 200
    assert mirror.json()["results"][0]["id"] == "bronze_mirror_chariot"

    exact = client.get("/ai/knowledge/sedan_chair")
    assert exact.status_code == 200 and exact.json()["result"]["id"] == "sedan_chair"
    wrong_zone = client.get("/ai/knowledge/sedan_chair", params={"zone": 5})
    assert wrong_zone.status_code == 404 and wrong_zone.json()["code"] == "KNOWLEDGE_NOT_FOUND"
    unknown = client.get("/ai/knowledge/no_such_exhibit")
    assert unknown.status_code == 404 and unknown.json()["code"] == "KNOWLEDGE_NOT_FOUND"
    tang = client.get("/ai/knowledge", params={"q": "唐代有哪些", "limit": 3})
    assert tang.status_code == 200 and tang.json()["count"] > 0
    assert all("唐" in r["era"] for r in tang.json()["results"])
    bronze = client.get("/ai/knowledge", params={"q": "青铜器有哪些", "limit": 2})
    assert bronze.status_code == 200 and bronze.json()["count"] == 2
    assert all(r["category"] == "青铜器" for r in bronze.json()["results"])
    song = client.get("/ai/knowledge", params={"q": "宋代有哪些", "limit": 3})
    assert song.status_code == 200 and song.json()["count"] > 0
    assert any(r["era"] == "南宋" for r in song.json()["results"])
    qing = client.get("/ai/knowledge", params={"q": "清朝有哪些", "limit": 5})
    assert qing.status_code == 200 and qing.json()["count"] > 0
    assert any(r["era"].startswith("清") for r in qing.json()["results"])
    porcelain = client.get("/ai/knowledge", params={"q": "瓷器有哪些", "limit": 3})
    assert porcelain.status_code == 200 and porcelain.json()["count"] > 0
    assert any("青瓷" in r["category"] for r in porcelain.json()["results"])
    porcelain_cat = client.get("/ai/knowledge", params={"q": "青瓷", "category": "瓷器", "limit": 5})
    assert porcelain_cat.status_code == 200 and porcelain_cat.json()["count"] > 0
    assert all("青瓷" in r["category"] for r in porcelain_cat.json()["results"])
    exact_porcelain = client.get("/ai/knowledge/celadon_pillow", params={"category": "瓷器"})
    assert exact_porcelain.status_code == 200
    ext_only = client.get("/ai/knowledge", params={"q": "罗马玻璃杯", "source": "扩展展品"})
    assert ext_only.status_code == 200 and ext_only.json()["count"] > 0
    assert any(r["id"].startswith("zenodo_adria_") for r in ext_only.json()["results"])
    main_only = client.get("/ai/knowledge", params={"q": "咖啡机", "source": "主展品"})
    assert main_only.status_code == 200 and main_only.json()["count"] == 0
    guide_only = client.get("/ai/knowledge", params={"q": "青瓷枕", "source": "语音导览"})
    assert guide_only.status_code == 200 and guide_only.json()["results"][0]["id"] == "celadon_pillow"
    noise = client.get("/ai/knowledge", params={"q": "它是什么年代的", "limit": 3})
    assert noise.status_code == 200
    assert noise.json()["count"] == 0

    zodiac = client.get("/ai/knowledge", params={"q": "十二生肖", "limit": 3})
    assert zodiac.status_code == 200 and zodiac.json()["count"] == 3
    assert all(r["id"].startswith("zodiac_") for r in zodiac.json()["results"])
    zodiac_zone = client.get("/ai/knowledge", params={"q": "生肖铜像", "limit": 5, "zone": 5})
    assert zodiac_zone.status_code == 200
    assert zodiac_zone.json()["count"] > 0
    assert all(r["zone"] == 5 for r in zodiac_zone.json()["results"])
    zodiac_tiger = client.get("/ai/knowledge", params={"q": "生肖虎", "limit": 3})
    assert zodiac_tiger.status_code == 200
    assert zodiac_tiger.json()["results"][0]["id"] == "zodiac_tiger"
    zodiac_horse = client.get("/ai/knowledge", params={"q": "马首铜像", "limit": 3})
    assert zodiac_horse.status_code == 200
    assert zodiac_horse.json()["results"][0]["id"] == "zodiac_horse"
    zodiac_pig = client.get("/ai/knowledge", params={"q": "生肖猪", "limit": 3, "zone": 5})
    assert zodiac_pig.status_code == 200
    assert zodiac_pig.json()["results"][0]["id"] == "zodiac_pig"

    celadon = client.get("/ai/knowledge", params={"q": "青瓷", "limit": 5, "category": "越窑青瓷"})
    assert celadon.status_code == 200 and celadon.json()["count"] >= 3
    assert all(r["category"] == "越窑青瓷" for r in celadon.json()["results"])
    mismatch = client.get("/ai/knowledge", params={"q": "青瓷", "category": "银器"})
    assert mismatch.status_code == 200 and mismatch.json()["count"] == 0
    tang_porcelain = client.get("/ai/knowledge", params={"q": "青瓷", "era": "唐代", "limit": 5})
    assert tang_porcelain.status_code == 200 and tang_porcelain.json()["count"] > 0
    assert all("唐" in r["era"] for r in tang_porcelain.json()["results"])
    assert any("青瓷" in r["category"] for r in tang_porcelain.json()["results"])
    song_silver = client.get("/ai/knowledge", params={"q": "银器", "era": "宋代", "limit": 5})
    assert song_silver.status_code == 200 and song_silver.json()["count"] > 0
    assert all("宋" in r["era"] for r in song_silver.json()["results"])
    wrong_era = client.get("/ai/knowledge", params={"q": "青瓷", "era": "清代"})
    assert wrong_era.status_code == 200 and wrong_era.json()["count"] == 0
    exact_era = client.get("/ai/knowledge/sedan_chair", params={"era": "清代"})
    assert exact_era.status_code == 200 and exact_era.json()["result"]["id"] == "sedan_chair"
    exact_wrong_era = client.get("/ai/knowledge/sedan_chair", params={"era": "唐代"})
    assert exact_wrong_era.status_code == 404 and exact_wrong_era.json()["code"] == "KNOWLEDGE_NOT_FOUND"
    assert client.get("/ai/knowledge", params={"q": "青瓷", "era": ""}).status_code == 422
    tag_match = client.get("/ai/knowledge", params={"q": "青瓷", "tag": "秘色瓷", "limit": 5})
    assert tag_match.status_code == 200 and tag_match.json()["count"] > 0
    assert {r["id"] for r in tag_match.json()["results"]} <= {"celadon_lotus_cup_saucer", "celadon_mise_bowl"}
    assert any(r["id"] == "celadon_mise_bowl" for r in tag_match.json()["results"])
    combo_tag = client.get("/ai/knowledge", params={"q": "青瓷", "tag": "秘色瓷", "zone": 1})
    assert combo_tag.status_code == 200 and combo_tag.json()["count"] == 1
    assert combo_tag.json()["results"][0]["id"] == "celadon_mise_bowl"
    assert client.get("/ai/knowledge", params={"q": "青瓷", "tag": "不存在标签"}).json()["count"] == 0
    exact_tag = client.get("/ai/knowledge/celadon_mise_bowl", params={"tag": "秘色瓷"})
    assert exact_tag.status_code == 200 and exact_tag.json()["result"]["id"] == "celadon_mise_bowl"
    exact_bad_tag = client.get("/ai/knowledge/celadon_mise_bowl", params={"tag": "青铜"})
    assert exact_bad_tag.status_code == 404 and exact_bad_tag.json()["code"] == "KNOWLEDGE_NOT_FOUND"
    assert client.get("/ai/knowledge", params={"q": "青瓷", "tag": ""}).status_code == 422
    exact_source = client.get("/ai/knowledge/celadon_pillow", params={"source": "语音导览"})
    assert exact_source.status_code == 200 and exact_source.json()["result"]["id"] == "celadon_pillow"
    exact_bad_source = client.get("/ai/knowledge/celadon_pillow", params={"source": "扩展展品"})
    assert exact_bad_source.status_code == 404 and exact_bad_source.json()["code"] == "KNOWLEDGE_NOT_FOUND"
    assert client.get("/ai/knowledge/celadon_pillow", params={"source": ""}).status_code == 422
    alias_chicken = client.get("/ai/knowledge", params={"q": "鸡首壶"})
    assert alias_chicken.status_code == 200 and alias_chicken.json()["results"][0]["id"] == "celadon_chicken_ewer"
    alias_crane = client.get("/ai/knowledge", params={"q": "双鹤纹执壶"})
    assert alias_crane.status_code == 200 and alias_crane.json()["results"][0]["id"] == "celadon_crane_ewer"
    assert alias_crane.json()["results"][0]["score"] >= 14.0
    alias_mirror = client.get("/ai/knowledge", params={"q": "神人马车画像镜"})
    assert alias_mirror.status_code == 200 and alias_mirror.json()["results"][0]["id"] == "bronze_mirror_chariot"
    zone_hint = client.get("/ai/knowledge", params={"q": "第一展区 铜钺"})
    assert zone_hint.status_code == 200
    zh = zone_hint.json()["results"]
    assert zh and zh[0]["id"] == "bronze_yue_rowing" and all(r["zone"] == 1 for r in zh)
    zone_hint_hao = client.get("/ai/knowledge", params={"q": "1号展区 铜钺"})
    assert zone_hint_hao.status_code == 200
    assert zone_hint_hao.json()["results"] and zone_hint_hao.json()["results"][0]["id"] == "bronze_yue_rowing"
    zone_hint_suffix = client.get("/ai/knowledge", params={"q": "展厅一 铜钺"})
    assert zone_hint_suffix.status_code == 200
    assert zone_hint_suffix.json()["results"] and zone_hint_suffix.json()["results"][0]["id"] == "bronze_yue_rowing"
    zone_hint_hall = client.get("/ai/knowledge", params={"q": "1号厅 铜钺"})
    assert zone_hint_hall.status_code == 200
    assert zone_hint_hall.json()["results"] and zone_hint_hall.json()["results"][0]["id"] == "bronze_yue_rowing"
    direct_yue = client.get("/ai/knowledge", params={"q": "铜钺"})
    assert direct_yue.status_code == 200 and direct_yue.json()["results"][0]["id"] == "bronze_yue_rowing"
    assert zh[0]["score"] == direct_yue.json()["results"][0]["score"]
    zone_miss = client.get("/ai/knowledge", params={"q": "第三展区 铜钺"})
    assert zone_miss.status_code == 200
    assert all(r["id"] != "bronze_yue_rowing" for r in zone_miss.json()["results"])
    zone_explicit = client.get("/ai/knowledge", params={"q": "第一展区 铜钺", "zone": 3})
    assert zone_explicit.status_code == 200
    assert all(r["id"] != "bronze_yue_rowing" for r in zone_explicit.json()["results"])
    for blank_key in ("category", "source", "era", "tag"):
        assert client.get("/ai/knowledge", params={"q": "青瓷", blank_key: "   "}).status_code == 422
        assert client.get(f"/ai/knowledge/celadon_pillow", params={blank_key: "   "}).status_code == 422


def test_chat_injects_knowledge_context(client, monkeypatch, ai_on):
    seen = {}

    async def handler(request: httpx.Request) -> httpx.Response:
        await request.aread()
        body = json.loads(request.content.decode("utf-8"))
        seen["messages"] = body["messages"]
        return httpx.Response(200, json={
            "choices": [{"finish_reason": "stop", "message": {"content": "这是羽人竞渡纹铜钺。"}}],
            "usage": {"prompt_tokens": 50, "completion_tokens": 5, "total_tokens": 55},
        })

    install_mock(monkeypatch, handler)
    resp = client.post("/ai/chat", json={"session_id": "s-kb", "text": "请介绍羽人竞渡纹铜钺", "use_tools": False})
    assert resp.status_code == 200, resp.text
    msgs = seen["messages"]
    assert msgs[0]["role"] == "system"
    assert msgs[1]["role"] == "system"
    assert "本地知识库" in msgs[1]["content"]
    assert "羽人竞渡纹铜钺" in msgs[1]["content"]
    assert "bronze_yue_rowing" in msgs[1]["content"]
    assert msgs[-1] == {"role": "user", "content": "请介绍羽人竞渡纹铜钺"}

    resp2 = client.post("/ai/chat", json={"session_id": "s-kb", "text": "完全不存在xyz", "use_tools": False})
    assert resp2.status_code == 200
    assert "未命中相关展品" in seen["messages"][1]["content"]

    resp3 = client.post("/ai/chat", json={"session_id": "s-kb", "text": "咖啡机", "use_tools": False, "zone": 1})
    assert resp3.status_code == 200
    assert "未命中相关展品" in seen["messages"][1]["content"]
    assert resp3.json()["knowledge_refs"] == []

    bad_zone = client.post("/ai/chat", json={"session_id": "s-kb", "text": "万工轿", "use_tools": False, "zone": 0})
    assert bad_zone.status_code == 422

    focus = {"ui": {"info_panel_open": True, "active_exhibit_id": "celadon_pillow"}}
    resp4 = client.post("/ai/chat", json={"session_id": "s-kb", "text": "它是什么年代的", "use_tools": False, "state_snapshot": focus})
    assert resp4.status_code == 200
    assert "【当前查看】越窑绞胎灵芝纹伏兽脉枕" in seen["messages"][1]["content"]
    assert resp4.json()["knowledge_refs"][0]["id"] == "celadon_pillow"

    inspect = {"ui": {"info_panel_open": False, "active_exhibit_id": None, "inspect": {"active": True, "exhibit_id": "bronze_mirror_chariot"}}}
    resp5 = client.post("/ai/chat", json={"session_id": "s-kb", "text": "这个呢", "use_tools": False, "state_snapshot": inspect})
    assert resp5.status_code == 200
    assert resp5.json()["knowledge_refs"][0]["id"] == "bronze_mirror_chariot"

    resp6 = client.post("/ai/chat", json={"session_id": "s-kb", "text": "完全不存在xyz", "use_tools": False, "state_snapshot": {"ui": {"active_exhibit_id": "missing_id"}}})
    assert resp6.status_code == 200
    assert "未命中相关展品" in seen["messages"][1]["content"]
    assert resp6.json()["knowledge_refs"] == []

    celadon_ids = {"celadon_stack_jar", "celadon_chicken_ewer", "celadon_begonia_cup", "celadon_crane_ewer", "celadon_lotus_cup_saucer", "celadon_pillow", "celadon_mise_bowl"}
    resp7 = client.post("/ai/chat", json={"session_id": "s-kb", "text": "青瓷", "use_tools": False, "category": "越窑青瓷"})
    assert resp7.status_code == 200
    refs7 = [r["id"] for r in resp7.json()["knowledge_refs"]]
    assert refs7 and all(i in celadon_ids for i in refs7)
    resp8 = client.post("/ai/chat", json={"session_id": "s-kb", "text": "青瓷", "use_tools": False, "category": "银器"})
    assert resp8.status_code == 200 and resp8.json()["knowledge_refs"] == []
    assert "未命中相关展品" in seen["messages"][1]["content"]
    resp9 = client.post("/ai/chat", json={"session_id": "s-kb", "text": "这个呢", "use_tools": False, "category": "银器", "state_snapshot": focus})
    assert resp9.status_code == 200 and resp9.json()["knowledge_refs"] == []
    assert client.post("/ai/chat", json={"session_id": "s-kb", "text": "青瓷", "use_tools": False, "category": ""}).status_code == 422
    resp10 = client.post("/ai/chat", json={"session_id": "s-kb", "text": "青瓷", "use_tools": False, "era": "唐代"})
    assert resp10.status_code == 200
    refs10 = [r["id"] for r in resp10.json()["knowledge_refs"]]
    assert refs10 and set(refs10) <= {"celadon_pillow", "celadon_begonia_cup", "celadon_lotus_cup_saucer", "changsha_ewer"}
    resp11 = client.post("/ai/chat", json={"session_id": "s-kb", "text": "青瓷", "use_tools": False, "era": "清代"})
    assert resp11.status_code == 200 and resp11.json()["knowledge_refs"] == []
    resp12 = client.post("/ai/chat", json={"session_id": "s-kb", "text": "这个呢", "use_tools": False, "era": "清代", "state_snapshot": focus})
    assert resp12.status_code == 200 and resp12.json()["knowledge_refs"] == []
    resp13 = client.post("/ai/chat", json={"session_id": "s-kb", "text": "这个呢", "use_tools": False, "era": "唐代", "state_snapshot": focus})
    assert resp13.status_code == 200 and resp13.json()["knowledge_refs"][0]["id"] == "celadon_pillow"
    assert client.post("/ai/chat", json={"session_id": "s-kb", "text": "青瓷", "use_tools": False, "era": ""}).status_code == 422
    resp14 = client.post("/ai/chat", json={"session_id": "s-kb", "text": "青瓷", "use_tools": False, "tag": "秘色瓷"})
    assert resp14.status_code == 200
    refs14 = [r["id"] for r in resp14.json()["knowledge_refs"]]
    assert refs14 and set(refs14) <= {"celadon_lotus_cup_saucer", "celadon_mise_bowl"}
    resp15 = client.post("/ai/chat", json={"session_id": "s-kb", "text": "青瓷", "use_tools": False, "tag": "青铜"})
    assert resp15.status_code == 200 and resp15.json()["knowledge_refs"] == []
    resp16 = client.post("/ai/chat", json={"session_id": "s-kb", "text": "这个呢", "use_tools": False, "tag": "青铜", "state_snapshot": focus})
    assert resp16.status_code == 200 and resp16.json()["knowledge_refs"] == []
    resp17 = client.post("/ai/chat", json={"session_id": "s-kb", "text": "这个呢", "use_tools": False, "tag": "脉枕", "state_snapshot": focus})
    assert resp17.status_code == 200 and resp17.json()["knowledge_refs"][0]["id"] == "celadon_pillow"
    assert client.post("/ai/chat", json={"session_id": "s-kb", "text": "青瓷", "use_tools": False, "tag": ""}).status_code == 422
    resp18 = client.post("/ai/chat", json={"session_id": "s-kb", "text": "罗马玻璃杯", "use_tools": False, "source": "扩展展品"})
    assert resp18.status_code == 200
    refs18 = [r["id"] for r in resp18.json()["knowledge_refs"]]
    assert refs18 and all(rid.startswith("zenodo_adria_") for rid in refs18)
    resp19 = client.post("/ai/chat", json={"session_id": "s-kb", "text": "咖啡机", "use_tools": False, "source": "主展品"})
    assert resp19.status_code == 200 and resp19.json()["knowledge_refs"] == []
    resp20 = client.post("/ai/chat", json={"session_id": "s-kb", "text": "这个呢", "use_tools": False, "source": "扩展展品", "state_snapshot": focus})
    assert resp20.status_code == 200 and resp20.json()["knowledge_refs"] == []
    assert client.post("/ai/chat", json={"session_id": "s-kb", "text": "青瓷", "use_tools": False, "source": ""}).status_code == 422
    for blank_key in ("category", "source", "era", "tag"):
        assert client.post("/ai/chat", json={"session_id": "s-kb", "text": "青瓷", "use_tools": False, blank_key: "   "}).status_code == 422


def test_chat_injects_service_placeholder_context(client, monkeypatch, ai_on):
    seen = {}

    async def handler(request: httpx.Request) -> httpx.Response:
        await request.aread()
        body = json.loads(request.content.decode("utf-8"))
        seen["messages"] = body["messages"]
        return httpx.Response(200, json={
            "choices": [{"finish_reason": "stop", "message": {"content": "请以官方公告或现场服务台为准。"}}],
            "usage": {"prompt_tokens": 40, "completion_tokens": 6, "total_tokens": 46},
        })

    install_mock(monkeypatch, handler)
    resp = client.post("/ai/chat", json={"session_id": "s-svc", "text": "博物馆开放时间是几点", "use_tools": False})
    assert resp.status_code == 200, resp.text
    msgs = seen["messages"]
    service_msgs = [m["content"] for m in msgs if "本地服务/临展信息" in m.get("content", "")]
    assert len(service_msgs) == 1
    assert "verified=true" in service_msgs[0]
    assert "禁止编造" in service_msgs[0]
    assert "已确认" in service_msgs[0]
    assert "开放时间" in service_msgs[0] and "现场服务台" in service_msgs[0]
    assert msgs[-1] == {"role": "user", "content": "博物馆开放时间是几点"}

    resp2 = client.post("/ai/chat", json={"session_id": "s-svc", "text": "介绍羽人竞渡纹铜钺", "use_tools": False})
    assert resp2.status_code == 200
    assert not any("本地服务/临展信息" in m.get("content", "") for m in seen["messages"])


def test_chat_returns_knowledge_refs(client, monkeypatch, ai_on):
    async def handler(request: httpx.Request) -> httpx.Response:
        await request.aread()
        return httpx.Response(200, json={
            "choices": [{"finish_reason": "stop", "message": {"content": "介绍"}}],
            "usage": {"prompt_tokens": 30, "completion_tokens": 2, "total_tokens": 32},
        })

    install_mock(monkeypatch, handler)
    resp = client.post("/ai/chat", json={"session_id": "s-refs", "text": "介绍羽人竞渡纹铜钺", "use_tools": False})
    assert resp.status_code == 200
    refs = resp.json()["knowledge_refs"]
    assert refs and refs[0]["id"] == "bronze_yue_rowing"
    assert refs[0]["name"] == "羽人竞渡纹铜钺"
    assert "主展品" in refs[0]["sources"]
    assert "score" in refs[0]


def test_feedback_disabled_and_enabled_sanitized(client, monkeypatch, tmp_path):
    monkeypatch.delenv("NB9_AI_FEEDBACK_ENABLED", raising=False)
    disabled = client.post("/ai/feedback", json={"session_id": "s-fb", "rating": 1})
    assert disabled.status_code == 403
    assert disabled.json()["code"] == "AI_FEEDBACK_DISABLED"

    fb_file = tmp_path / "feedback.jsonl"
    monkeypatch.setenv("NB9_AI_FEEDBACK_ENABLED", "1")
    monkeypatch.setenv("NB9_AI_FEEDBACK_FILE", str(fb_file))
    resp = client.post("/ai/feedback", json={
        "session_id": "s-fb",
        "trace_id": "t-1",
        "rating": -1,
        "note": "回答有误 sk-" + "secret123abc 联系 a@b.com 13800138000",
    })
    assert resp.status_code == 200, resp.text
    assert resp.json()["stored"] is True
    lines = fb_file.read_text(encoding="utf-8").splitlines()
    assert len(lines) == 1
    rec = json.loads(lines[0])
    assert rec["rating"] == -1
    assert rec["trace_id"] == "t-1"
    assert "[redacted-key]" in rec["note"]
    assert "[redacted-email]" in rec["note"]
    assert "[redacted-phone]" in rec["note"]
    assert "sk-" + "secret123abc" not in fb_file.read_text(encoding="utf-8")
    assert "a@b.com" not in rec["note"]

    bad = client.post("/ai/feedback", json={"session_id": "s-fb", "rating": 2})
    assert bad.status_code == 422


def test_chat_position_note_keeps_anchor(client, monkeypatch, ai_on):
    notes_file = ai_on / "ai_notes.json"
    monkeypatch.setenv("NB9_AI_NOTES_FILE", str(notes_file))
    monkeypatch.setenv("NB9_AI_NOTES_ENABLED", "1")

    async def handler(request: httpx.Request) -> httpx.Response:
        await request.aread()
        return httpx.Response(200, json={
            "choices": [{
                "finish_reason": "tool_calls",
                "message": {
                    "content": "已记录空间便签。",
                    "tool_calls": [{
                        "id": "call_pos",
                        "type": "function",
                        "function": {"name": "save_note", "arguments": json.dumps({"text": "这里光线很好", "anchor_type": "position", "anchor_id": "x=1,y=2,z=3"}, ensure_ascii=False)},
                    }],
                },
            }],
            "usage": {"prompt_tokens": 10, "completion_tokens": 5, "total_tokens": 15},
        })

    install_mock(monkeypatch, handler)
    resp = client.post("/ai/chat", json={"session_id": "chat-pos", "text": "在这里记一下"})
    assert resp.status_code == 200, resp.text
    data = resp.json()
    assert data["tool_calls"] == [] and data["tool_results"][0]["ok"] is True
    note = data["tool_results"][0]["result"]["note"]
    assert note["anchor_type"] == "position"
    assert note["anchor_id"] == "x=1,y=2,z=3"
    assert note["exhibit_id"] is None


def test_chat_executes_save_note_locally(client, monkeypatch, ai_on):
    notes_file = ai_on / "ai_notes.json"
    monkeypatch.setenv("NB9_AI_NOTES_FILE", str(notes_file))
    monkeypatch.setenv("NB9_AI_NOTES_ENABLED", "1")
    async def handler(request: httpx.Request) -> httpx.Response:
        await request.aread()
        return httpx.Response(200, json={
            "choices": [{
                "finish_reason": "tool_calls",
                "message": {
                    "content": "已记录。",
                    "tool_calls": [
                        {"id": "call_note", "type": "function", "function": {"name": "save_note", "arguments": json.dumps({"text": "记住青瓷枕", "anchor_type": "exhibit", "anchor_id": "celadon_pillow"}, ensure_ascii=False)}},
                        {"id": "call_move", "type": "function", "function": {"name": "move_to", "arguments": "{\"target_id\":\"hotspot_lobby\"}"}},
                        {"id": "call_task", "type": "function", "function": {"name": "query_task_state", "arguments": "{\"include_recent_events\":true}"}},
                    ],
                },
            }],
            "usage": {"prompt_tokens": 10, "completion_tokens": 5, "total_tokens": 15},
        })
    install_mock(monkeypatch, handler)
    resp = client.post("/ai/chat", json={"session_id": "chat-notes", "text": "把青瓷枕记下来"})
    assert resp.status_code == 200, resp.text
    data = resp.json()
    assert data["tool_calls"] == [
        {"id": "call_move", "name": "move_to", "arguments": {"target_id": "hotspot_lobby"}},
        {"id": "call_task", "name": "query_task_state", "arguments": {"include_recent_events": True}},
    ]
    assert len(data["tool_results"]) == 1
    assert [r["name"] for r in data["tool_results"]] == ["save_note"]
    result = data["tool_results"][0]
    assert result["ok"] is True and result["name"] == "save_note"
    assert result["result"]["note"]["exhibit_id"] == "celadon_pillow"
    assert result["result"]["note"]["anchor_type"] == "exhibit"
    assert result["result"]["note"]["anchor_id"] == "celadon_pillow"
    assert result["result"]["note"]["text"] == "记住青瓷枕"
    assert notes_file.is_file()
    listed = client.get("/ai/notes", params={"session_id": "chat-notes"}).json()
    assert listed["count"] == 1 and listed["items"][0]["exhibit_id"] == "celadon_pillow"

    # 关闭本地便签时工具失败但不影响聊天返回，且不保留待执行工具
    monkeypatch.setenv("NB9_AI_NOTES_ENABLED", "0")
    resp2 = client.post("/ai/chat", json={"session_id": "chat-notes", "text": "再记一条"})
    assert resp2.status_code == 200, resp2.text
    data2 = resp2.json()
    assert data2["tool_calls"] == [
        {"id": "call_move", "name": "move_to", "arguments": {"target_id": "hotspot_lobby"}},
        {"id": "call_task", "name": "query_task_state", "arguments": {"include_recent_events": True}},
    ]
    assert data2["tool_results"][0]["ok"] is False and data2["tool_results"][0]["error"]["code"] == "AI_NOTES_DISABLED"

    # 显式关闭服务端本地工具时保持旧行为：save_note 留在 tool_calls 由客户端处理
    monkeypatch.setenv("NB9_AI_NOTES_ENABLED", "1")
    resp3 = client.post("/ai/chat", json={"session_id": "chat-notes", "text": "记一下", "execute_local_tools": False})
    assert resp3.status_code == 200
    names = [c["name"] for c in resp3.json()["tool_calls"]]
    assert names == ["save_note", "move_to", "query_task_state"] and resp3.json()["tool_results"] == []


def test_chat_never_executes_query_task_state_server_side(client, monkeypatch, ai_on):
    async def handler(request: httpx.Request) -> httpx.Response:
        await request.aread()
        return httpx.Response(200, json={
            "choices": [{
                "finish_reason": "tool_calls",
                "message": {
                    "content": "正在查询任务状态。",
                    "tool_calls": [{
                        "id": "call_task_only",
                        "type": "function",
                        "function": {"name": "query_task_state", "arguments": "{\"include_recent_events\":true}"},
                    }],
                },
            }],
            "usage": {"prompt_tokens": 10, "completion_tokens": 5, "total_tokens": 15},
        })

    install_mock(monkeypatch, handler)
    resp = client.post("/ai/chat", json={
        "session_id": "chat-task-state",
        "text": "看看当前任务",
        "execute_local_tools": True,
    })
    assert resp.status_code == 200, resp.text
    data = resp.json()
    assert data["tool_calls"] == [{"id": "call_task_only", "name": "query_task_state", "arguments": {"include_recent_events": True}}]
    assert data["tool_results"] == []


def test_session_rate_limit_is_per_session_and_recovers_after_window(client, monkeypatch, ai_on):
    monkeypatch.setenv("NB9_AI_MAX_REQUESTS_PER_SESSION", "2")
    ai._rate_events.clear()

    async def handler(request: httpx.Request) -> httpx.Response:
        await request.aread()
        return httpx.Response(200, json={
            "choices": [{"finish_reason": "stop", "message": {"content": "好"}}],
            "usage": {"prompt_tokens": 10, "completion_tokens": 1, "total_tokens": 11},
        })

    install_mock(monkeypatch, handler)

    def ask(session_id: str):
        return client.post("/ai/chat", json={"session_id": session_id, "text": "好", "use_tools": False})

    assert ask("s-rate").status_code == 200
    assert ask("s-rate").status_code == 200
    limited = ask("s-rate")
    assert limited.status_code == 429
    body = limited.json()
    assert body["code"] == "AI_RATE_LIMITED"
    assert "本小时云端请求已达上限" in body["message"]
    # 其他会话不受影响
    assert ask("s-other").status_code == 200
    # 窗口（1 小时）过期后自动恢复，而不是整局永久锁死
    ai._rate_events["s-rate"] = [ts - ai.RATE_WINDOW_SEC - 1 for ts in ai._rate_events["s-rate"]]
    assert ask("s-rate").status_code == 200
