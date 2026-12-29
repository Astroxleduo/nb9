"""两展厅目录（/halls）、第二展厅分组切换（/halls/{id}/group）与 AI 展厅语义上下文测试（不访问真实网络）。"""

from __future__ import annotations

import json

import httpx

from app import ai, halls


def test_halls_catalog_two_halls_with_groups(client):
    resp = client.get("/halls")
    assert resp.status_code == 200, resp.text
    data = resp.json()
    assert data["hall_count"] == len(data["halls"]) == 2
    assert data["default_hall"] == "hall_treasure"
    by_id = {h["id"]: h for h in data["halls"]}
    assert set(by_id) == {"hall_treasure", "hall_thematic"}

    seen: dict[str, str] = {}
    for hall in data["halls"]:
        assert hall["id"].startswith("hall_")
        for key in ("name", "short_name", "theme", "storyline", "color", "ambient", "fog", "floor_color", "entry", "bounds"):
            assert hall[key], f"{hall['id']} 缺少 {key}"
        assert hall["exhibit_count"] == len(hall["exhibit_ids"]) == len(hall["exhibits"])
        assert hall["storyline"]
        # 绑定原有数字热点（1-9），且入口点必须落在自己的边界内
        assert 1 <= hall["scene_number"] <= 9
        assert hall["scene_name"]
        b, e = hall["bounds"], hall["entry"]
        assert b["min_x"] <= e["x"] <= b["max_x"]
        assert b["min_z"] <= e["z"] <= b["max_z"]
        for eid in hall["exhibit_ids"]:
            assert eid not in seen, f"{eid} 重复归属 {seen.get(eid)} 与 {hall['id']}"
            seen[eid] = hall["id"]

    # 两个展厅绑定不同的数字热点
    assert by_id["hall_treasure"]["scene_number"] == 2
    assert by_id["hall_thematic"]["scene_number"] == 8

    # 第一展厅：恰好 5 件，可语音 + 可动画拆解，没有分组
    h1 = by_id["hall_treasure"]
    assert h1["exhibit_count"] == 5
    assert h1["supports_disassembly"] is True and h1["supports_voice"] is True
    assert h1["group_count"] == 0 and h1["groups"] == []
    assert h1["active_group"] == ""
    assert set(h1["exhibit_ids"]) == {
        "silver_palace", "silver_pagoda", "sedan_chair", "bamboo_deer_cup", "celadon_chicken_ewer",
    }

    # 第二展厅：3 组、每组 5 件、各有主题与场景风格；不提供动画拆解
    h2 = by_id["hall_thematic"]
    assert h2["supports_disassembly"] is False and h2["supports_voice"] is True
    assert h2["group_count"] == len(h2["groups"]) == 3
    assert h2["exhibit_count"] == 15
    assert h2["active_group"] == h2["default_group"] == "group_celadon"
    styles = set()
    for g in h2["groups"]:
        for key in ("id", "name", "theme", "scene_style", "storyline", "color", "ambient", "fog", "floor_color"):
            assert g[key], f"分组 {g.get('id')} 缺少 {key}"
        assert g["exhibit_count"] == len(g["exhibit_ids"]) == len(g["exhibits"]) == 5
        assert g["intents"]
        styles.add(g["scene_style"])
    assert len(styles) == 3, "三组应有各自不同的场景风格"
    assert [g["id"] for g in h2["groups"]] == ["group_celadon", "group_zodiac", "group_craft"]
    group_ids = [eid for g in h2["groups"] for eid in g["exhibit_ids"]]
    assert h2["exhibit_ids"] == group_ids

    # 主清单 31 件：20 件进入两厅（5 + 3×5），其余 11 件保留但不在两厅展出
    exhibits = client.get("/exhibits").json()["exhibits"]
    all_ids = {item["id"] for item in exhibits}
    assert len(all_ids) == 31
    unassigned = set(data["unassigned_exhibit_ids"])
    assert len(unassigned) == 11
    assert set(seen) == all_ids - unassigned
    assert len(seen) == 20


def test_hall_detail_and_not_found(client):
    one = client.get("/halls/hall_thematic")
    assert one.status_code == 200
    hall = one.json()["hall"]
    assert hall["name"] == "第二展厅 · 主题轮展"
    assert hall["scene_number"] == 8
    assert len(hall["groups"]) == 3
    assert hall["active_group"] == "group_celadon"

    missing = client.get("/halls/hall_not_exist")
    assert missing.status_code == 404
    assert missing.json()["code"] == "HALL_NOT_FOUND"


def test_group_switch_roundtrip(client, monkeypatch, tmp_path):
    monkeypatch.setattr(halls, "STATE_FILE", tmp_path / "hall_state.json")

    first = client.get("/halls/hall_thematic/group")
    assert first.status_code == 200
    body = first.json()
    assert body["active_group"] == "group_celadon"
    assert body["group"]["exhibit_count"] == 5
    assert len(body["groups"]) == 3 and body["revision"] == 0

    # 指定分组切换（后端控制展品组）
    r1 = client.post("/halls/hall_thematic/group", json={"group_id": "group_zodiac"})
    assert r1.status_code == 200, r1.text
    d1 = r1.json()
    assert d1["active_group"] == "group_zodiac" and d1["previous_group"] == "group_celadon"
    assert d1["changed"] is True and d1["revision"] == 1
    assert d1["group"]["name"] == "海晏堂 · 圆明园兽首"
    assert d1["group"]["scene_style"] == "palace"

    # /halls 目录同步反映当前展出组
    cat = client.get("/halls").json()
    h2 = next(h for h in cat["halls"] if h["id"] == "hall_thematic")
    assert h2["active_group"] == "group_zodiac"
    assert cat["hall_group_revision"] == 1

    # 重复切换同一组：changed=false，revision 不变
    r2 = client.post("/halls/hall_thematic/group", json={"group_id": "group_zodiac"})
    assert r2.status_code == 200 and r2.json()["changed"] is False and r2.json()["revision"] == 1

    # 按顺序切换 next / prev
    r3 = client.post("/halls/hall_thematic/group", json={"action": "next"})
    assert r3.json()["active_group"] == "group_craft" and r3.json()["revision"] == 2
    r4 = client.post("/halls/hall_thematic/group", json={"action": "prev"})
    assert r4.json()["active_group"] == "group_zodiac"
    r5 = client.post("/halls/hall_thematic/group", json={"action": "prev"})
    assert r5.json()["active_group"] == "group_celadon" and r5.json()["changed"] is True

    # 状态已持久化到状态文件
    saved = json.loads((tmp_path / "hall_state.json").read_text(encoding="utf-8"))
    assert saved["active_groups"]["hall_thematic"] == "group_celadon"
    assert saved["revision"] == 4

    # 错误分支
    bad_group = client.post("/halls/hall_thematic/group", json={"group_id": "group_nope"})
    assert bad_group.status_code == 404 and bad_group.json()["code"] == "GROUP_NOT_FOUND"
    no_groups = client.post("/halls/hall_treasure/group", json={"group_id": "group_zodiac"})
    assert no_groups.status_code == 400 and no_groups.json()["code"] == "HALL_NO_GROUPS"
    assert client.get("/halls/hall_treasure/group").json()["code"] == "HALL_NO_GROUPS"
    assert client.post("/halls/hall_x/group", json={"group_id": "a"}).json()["code"] == "HALL_NOT_FOUND"
    assert client.post("/halls/hall_thematic/group", json={}).status_code == 422
    assert client.post("/halls/hall_thematic/group", json={"group_id": "group_craft", "action": "next"}).status_code == 422
    assert client.post("/halls/hall_thematic/group", json={"action": "jump"}).status_code == 422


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

    # 展品在两个展厅/分组间重复 → 500
    dup = json.loads(json.dumps(good))
    dup["halls"][1]["groups"][0]["exhibit_ids"][0] = dup["halls"][0]["exhibit_ids"][0]
    dup["halls"][1]["exhibit_ids"] = [eid for g in dup["halls"][1]["groups"] for eid in g["exhibit_ids"]]
    bad_path.write_text(json.dumps(dup, ensure_ascii=False), encoding="utf-8")
    halls._cache["mtime"] = None
    resp = client.get("/halls")
    assert resp.status_code == 500 and resp.json()["code"] == "HALLS_INVALID"

    # 两个展厅绑定同一个数字热点 → 500
    same_scene = json.loads(json.dumps(good))
    same_scene["halls"][1]["scene_number"] = same_scene["halls"][0]["scene_number"]
    bad_path.write_text(json.dumps(same_scene, ensure_ascii=False), encoding="utf-8")
    halls._cache["mtime"] = None
    resp = client.get("/halls")
    assert resp.status_code == 500 and resp.json()["code"] == "HALLS_INVALID"

    # 含 groups 的展厅 exhibit_ids 必须等于各组顺序合并 → 否则 500
    mismatch = json.loads(json.dumps(good))
    mismatch["halls"][1]["exhibit_ids"] = mismatch["halls"][1]["exhibit_ids"][:-1]
    bad_path.write_text(json.dumps(mismatch, ensure_ascii=False), encoding="utf-8")
    halls._cache["mtime"] = None
    resp = client.get("/halls")
    assert resp.status_code == 500 and resp.json()["code"] == "HALLS_INVALID"

    halls._cache["mtime"] = None


def test_chat_context_lists_two_halls_and_groups():
    ctx = halls.build_chat_context({"hall": {"id": "hall_thematic", "group": {"id": "group_zodiac"}}})
    assert "【展厅目录" in ctx
    assert "hall_treasure「第一展厅 · 镇馆之宝」" in ctx
    assert "hall_thematic「第二展厅 · 主题轮展」" in ctx
    assert "当前分组：group_zodiac「海晏堂 · 圆明园兽首」" in ctx
    assert "共 2 厅" in ctx
    for gid in ("group_celadon", "group_zodiac", "group_craft"):
        assert gid in ctx
    assert "switch_hall_group" in ctx
    assert "年代序位第 1 早/共 2 厅" in ctx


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
                        "content": "带你去第二展厅。",
                        "tool_calls": [{
                            "id": "call_hall",
                            "type": "function",
                            "function": {"name": "switch_hall", "arguments": "{\"hall_id\":\"hall_thematic\"}"},
                        }],
                    },
                }],
                "usage": {"prompt_tokens": 80, "completion_tokens": 12, "total_tokens": 92},
            },
        )

    _install_mock(monkeypatch, handler)
    resp = client.post("/ai/chat", json={
        "session_id": "s-hall",
        "text": "带我去第二展厅",
        "state_snapshot": {"hall": {"id": "hall_treasure", "name": "第一展厅 · 镇馆之宝"}},
    })
    assert resp.status_code == 200, resp.text
    data = resp.json()
    assert data["tool_calls"] == [{"id": "call_hall", "name": "switch_hall", "arguments": {"hall_id": "hall_thematic"}}]

    messages = seen["body"]["messages"]
    system_text = "\n".join(m["content"] for m in messages if m["role"] == "system")
    assert "【展厅目录" in system_text
    assert "用户当前所在展厅：hall_treasure「第一展厅 · 镇馆之宝」" in system_text
    for hall_id in ("hall_treasure", "hall_thematic"):
        assert hall_id in system_text
    assert "共 2 厅" in system_text and "年代序位第 1 早/共 2 厅" in system_text
    assert "group_celadon" in system_text and "group_zodiac" in system_text and "group_craft" in system_text
    assert "澄清" in system_text

    # 白名单工具里必须提供 switch_hall 与 switch_hall_group，并保留原有工具
    tool_names = {t["function"]["name"] for t in seen["body"]["tools"]}
    assert {"switch_hall", "switch_hall_group"} <= tool_names
    assert {"move_to", "teleport_to", "play_guide", "query_task_state"} <= tool_names
    switch_def = next(t for t in seen["body"]["tools"] if t["function"]["name"] == "switch_hall")
    assert "hall_id" in json.dumps(switch_def["function"]["parameters"], ensure_ascii=False)
    group_def = next(t for t in seen["body"]["tools"] if t["function"]["name"] == "switch_hall_group")
    group_params = json.dumps(group_def["function"]["parameters"], ensure_ascii=False)
    assert "group_id" in group_params and "action" in group_params
    assert "switch_hall_group" in ai._ALLOWED_TOOLS
    assert data["knowledge_refs"] is not None
