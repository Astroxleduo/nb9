"""多展厅目录（/halls）与 AI 展厅语义上下文测试（不访问真实网络）。"""

from __future__ import annotations

import json

import httpx
import pytest

from app import ai, halls


def test_halls_catalog_covers_all_exhibits_exactly_once(client):
    resp = client.get("/halls")
    assert resp.status_code == 200, resp.text
    data = resp.json()
    assert data["hall_count"] == len(data["halls"]) == 6
    assert data["default_hall"] == "hall_hemudu_folk"
    seen: dict[str, str] = {}
    for hall in data["halls"]:
        assert hall["id"].startswith("hall_")
        for key in ("name", "theme", "storyline", "color", "ambient", "fog", "floor_color", "entry", "bounds"):
            assert hall[key], f"{hall['id']} 缺少 {key}"
        assert hall["exhibit_count"] == len(hall["exhibit_ids"]) == len(hall["exhibits"])
        assert hall["exhibit_count"] >= 2
        assert hall["storyline"]
        # 入口点必须落在自己的边界内（切换展厅自动定位使用）
        b, e = hall["bounds"], hall["entry"]
        assert b["min_x"] <= e["x"] <= b["max_x"]
        assert b["min_z"] <= e["z"] <= b["max_z"]
        for eid in hall["exhibit_ids"]:
            assert eid not in seen, f"{eid} 重复归属 {seen.get(eid)} 与 {hall['id']}"
            seen[eid] = hall["id"]

    exhibits = client.get("/exhibits").json()["exhibits"]
    assert set(seen) == {item["id"] for item in exhibits}
    assert len(seen) == 38


def test_halls_narrative_fields_and_partition_config(client):
    data = client.get("/halls").json()
    by_id = {h["id"]: h for h in data["halls"]}
    expected_questions = {
        "hall_hemudu_folk": "宁波人从哪里开始生活？",
        "hall_celadon": "一捧土怎样变成一件青瓷？",
        "hall_bronze_silver": "礼器与信仰怎样被铸造？",
        "hall_bamboo": "文人怎样在一截竹子上写心？",
        "hall_zodiac": "国宝为什么流失，又怎样回归？",
        "hall_bronze_ritual": "一块铜矿石，怎样被铸成礼器与重器？",
    }
    for hid, question in expected_questions.items():
        assert by_id[hid]["question"] == question
        detail = client.get(f"/halls/{hid}").json()["hall"]
        assert detail["question"] == question
        if hid == "hall_bronze_ritual":
            assert detail["next_hint"] == ""
            assert detail["era_rank"] == 2
            assert len(detail["exhibit_ids"]) == 6
            assert detail["entry"]["y"] > 12.0 and detail["bounds"]["min_z"] < -2.0
        elif hid == "hall_zodiac":
            assert "吉金礼器厅" in detail["next_hint"]
        else:
            assert "十二兽首" in detail["next_hint"] or "圆明园兽首" in detail["next_hint"]

    partitions = json.loads((halls.HALLS_FILE.parent / "museum_partitions.json").read_text(encoding="utf-8"))
    assert partitions["south_halls"] == [
        "hall_celadon", "hall_hemudu_folk", "hall_bronze_silver", "hall_bamboo",
    ]
    assert partitions["north_hall"] == "hall_zodiac"
    b = partitions["outer_bounds"]
    assert b["min_x"] <= -22 and b["max_x"] >= 22
    assert b["min_z"] <= -59 and b["max_z"] >= -1.5
    assert 2.0 <= partitions["south_portal_width"] <= 3.2
    assert 2.0 <= partitions["north_portal_width"] <= 3.2
    assert abs(partitions["north_wall_z"] - (-8.0)) < 1e-6
    corridor = partitions["corridor"]
    assert abs(corridor["min_z"] - partitions["north_wall_z"]) < 1e-6
    assert corridor["max_z"] > corridor["min_z"]
    assert b["min_x"] + corridor["exit_width"] / 2 <= corridor["exit_x"] <= b["max_x"] - corridor["exit_width"] / 2
    upper = partitions["upper_hall"]
    zodiac = by_id["hall_zodiac"]
    assert upper["hall_id"] == "hall_zodiac" and upper["floor_y"] > 6.0
    assert upper["min_x"] == zodiac["bounds"]["min_x"] and upper["max_x"] == zodiac["bounds"]["max_x"]
    assert upper["min_z"] == zodiac["bounds"]["min_z"] and upper["max_z"] == zodiac["bounds"]["max_z"]
    assert zodiac["entry"]["y"] > 6.0 and by_id["hall_celadon"]["entry"]["y"] < 0.0
    # 每个南侧展厅的入口/出口门洞都要落在本厅边界内，且左右不越过相邻厅边界
    for hid in partitions["south_halls"]:
        hb = by_id[hid]["bounds"]
        ex = by_id[hid]["entry"]["x"]
        assert abs(hb["max_z"] - partitions["north_wall_z"]) < 1e-6
        for width in (partitions["south_portal_width"], partitions["north_portal_width"]):
            assert hb["min_x"] + width / 2 <= ex <= hb["max_x"] - width / 2
    assert partitions["portal_height"] < partitions["wall_height"]
    # 展品位置必须落在所属展厅边界内（二层兽首厅地面高度也随之上移）
    ex_by_id = {e["id"]: e for e in client.get("/exhibits").json()["exhibits"]}
    for hall in data["halls"]:
        hb, floor = hall["bounds"], hall["entry"]["y"] - 0.05
        for eid in hall["exhibit_ids"]:
            px, py, pz = ex_by_id[eid]["position"]
            assert hb["min_x"] < px < hb["max_x"] and hb["min_z"] < pz < hb["max_z"]
            assert abs(py - floor) < 0.25, f"{eid} 高度 {py} 与展厅地面不一致"


def test_hall_detail_and_not_found(client):
    one = client.get("/halls/hall_celadon")
    assert one.status_code == 200
    hall = one.json()["hall"]
    assert hall["name"] == "越窑青瓷厅"
    assert "celadon_mise_bowl" in hall["exhibit_ids"]
    assert len(hall["exhibit_ids"]) == 8
    assert hall["intents"]

    missing = client.get("/halls/hall_not_exist")
    assert missing.status_code == 404
    assert missing.json()["code"] == "HALL_NOT_FOUND"


def test_halls_missing_and_invalid_config(client, monkeypatch, tmp_path):
    good = json.loads(halls.HALLS_FILE.read_text(encoding="utf-8"))

    # 缺失文件 → 503 HALLS_MISSING
    monkeypatch.setattr(halls, "HALLS_FILE", tmp_path / "missing.json")
    halls._cache["mtime"] = None
    resp = client.get("/halls")
    assert resp.status_code == 503
    assert resp.json()["code"] == "HALLS_MISSING"

    # 引用不存在的展品 → 500 HALLS_INVALID
    bad = json.loads(json.dumps(good))
    bad["halls"][0]["exhibit_ids"].append("not_a_real_exhibit")
    bad_path = tmp_path / "bad.json"
    bad_path.write_text(json.dumps(bad, ensure_ascii=False), encoding="utf-8")
    monkeypatch.setattr(halls, "HALLS_FILE", bad_path)
    halls._cache["mtime"] = None
    resp = client.get("/halls")
    assert resp.status_code == 500
    assert resp.json()["code"] == "HALLS_INVALID"
    halls._cache["mtime"] = None


_TEST_KEY = "unit-test-key-not-real"


def _install_mock(monkeypatch, handler):
    transport = httpx.MockTransport(handler)

    def factory(_settings):
        return httpx.AsyncClient(transport=transport, timeout=5.0)

    monkeypatch.setattr(ai, "_make_client", factory)


def test_ai_chat_injects_hall_catalog_current_hall_and_switch_tool(client, monkeypatch, tmp_path):
    monkeypatch.setenv("NB9_DEEPSEEK_API_KEY", _TEST_KEY)
    monkeypatch.setenv("NB9_DEEPSEEK_MODEL", "deepseek-flash")
    monkeypatch.setenv("NB9_AI_USAGE_FILE", str(tmp_path / "ai_usage.json"))
    monkeypatch.setenv("NB9_AI_MONTHLY_BUDGET_USD", "1.0")
    monkeypatch.setenv("NB9_AI_MAX_REQUESTS_PER_SESSION", "30")
    ai._rate_events.clear()

    seen = {}

    async def handler(request: httpx.Request) -> httpx.Response:
        await request.aread()
        body = json.loads(request.content.decode("utf-8"))
        seen["body"] = body
        return httpx.Response(
            200,
            json={
                "choices": [{
                    "finish_reason": "tool_calls",
                    "message": {
                        "content": "带你去更有故事的地方。",
                        "tool_calls": [{
                            "id": "call_hall",
                            "type": "function",
                            "function": {"name": "switch_hall", "arguments": "{\"hall_id\":\"hall_zodiac\"}"},
                        }],
                    },
                }],
                "usage": {"prompt_tokens": 80, "completion_tokens": 12, "total_tokens": 92},
            },
        )

    _install_mock(monkeypatch, handler)
    resp = client.post("/ai/chat", json={
        "session_id": "s-hall",
        "text": "带我去有故事的地方",
        "state_snapshot": {"hall": {"id": "hall_celadon", "name": "越窑青瓷厅"}},
    })
    assert resp.status_code == 200, resp.text
    data = resp.json()
    assert data["tool_calls"] == [{"id": "call_hall", "name": "switch_hall", "arguments": {"hall_id": "hall_zodiac"}}]

    messages = seen["body"]["messages"]
    system_text = "\n".join(m["content"] for m in messages if m["role"] == "system")
    assert "【展厅目录" in system_text
    assert "用户当前所在展厅：hall_celadon「越窑青瓷厅」" in system_text
    for hall_id in ("hall_hemudu_folk", "hall_celadon", "hall_bronze_silver", "hall_bamboo", "hall_zodiac", "hall_bronze_ritual"):
        assert hall_id in system_text
    assert "【动态展厅" in system_text and "dyn_prehistoric" in system_text
    assert "年代序位第 1 早/共 6 厅（1=最早）" in system_text
    assert "hall_celadon" in system_text and "年代序位第 4 早/共 6 厅" in system_text
    assert "hall_bronze_ritual「吉金礼器厅」" in system_text and "年代序位第 2 早/共 6 厅" in system_text
    assert "澄清" in system_text
    # 白名单工具里必须提供 switch_hall，并保留原有工具
    tool_names = {t["function"]["name"] for t in seen["body"]["tools"]}
    assert "switch_hall" in tool_names
    assert {"move_to", "teleport_to", "play_guide", "query_task_state"} <= tool_names
    switch_def = next(t for t in seen["body"]["tools"] if t["function"]["name"] == "switch_hall")
    assert "hall_id" in json.dumps(switch_def["function"]["parameters"], ensure_ascii=False)
    assert data["knowledge_refs"] is not None

def test_halls_chat_context_includes_dynamic_halls():
    ctx = halls.build_chat_context({"hall": {"id": "dyn_prehistoric", "name": "史前文明"}})
    assert "【动态展厅" in ctx
    assert "dyn_celadon_silver" in ctx and "青瓷与银作·对话厅" in ctx
    assert "dyn_prehistoric" in ctx and "史前文明" in ctx
    assert "河姆渡文化木屐" in ctx and "青瓷堆塑罐" in ctx
    assert "用户当前所在展厅：dyn_prehistoric「史前文明」" in ctx
    assert "动态展厅" in ctx
