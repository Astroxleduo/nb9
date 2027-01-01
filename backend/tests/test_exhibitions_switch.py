"""换展（后台切换展览的模型）接口测试：GET /exhibitions/presets、POST /exhibitions/switch。"""

from __future__ import annotations

from app import exhibits

BASE_VERSION = 11         # backend/content/exhibits.json 的 manifest version
TOTAL_EXHIBITS = 38


def _switch(client, payload):
    return client.post("/exhibitions/switch", json=payload)


def test_presets_default(client):
    resp = client.get("/exhibitions/presets")
    assert resp.status_code == 200
    data = resp.json()
    assert data["version"] == BASE_VERSION
    assert data["current"]["preset"] == "all"
    assert data["current"]["revision"] == 0
    assert data["current"]["count"] == TOTAL_EXHIBITS
    assert len(data["current"]["exhibit_ids"]) == TOTAL_EXHIBITS

    presets = {item["id"]: item for item in data["presets"]}
    assert {"all", "focus", "bronze", "celadon", "silver", "folk", "zodiac", "tea_celadon", "timeline", "craft",
            "special_glass", "special_ceramic_bronze", "special_world_craft", "special_sculpture_faith"} <= set(presets)
    assert presets["all"]["exhibit_ids"] is None
    assert presets["all"]["count"] == TOTAL_EXHIBITS
    assert presets["all"]["extended_filter_active"] is False and presets["all"]["extended_count"] == 69
    assert presets["focus"]["count"] == 6
    assert presets["tea_celadon"]["count"] == 6
    assert presets["timeline"]["count"] == 12
    assert presets["craft"]["count"] == 10
    assert presets["special_glass"]["keep_main"] is True and presets["special_glass"]["extended_count"] == 32
    assert presets["special_ceramic_bronze"]["extended_count"] == 5
    assert presets["special_world_craft"]["extended_count"] == 15
    assert presets["special_sculpture_faith"]["extended_count"] == 15
    assert presets["special_glass"]["extended_filter_active"] is True
    assert presets["special_glass"]["extended_ids"]
    assert presets["special_glass"]["count"] == TOTAL_EXHIBITS
    # 五个按类别分组的预设互不重叠，合计正好 32 件（含圆明园十二兽首）
    assert sum(presets[key]["count"] for key in ("bronze", "celadon", "silver", "folk", "zodiac")) == 32
    assert presets["all"]["count"] == TOTAL_EXHIBITS

    assert data["q"] is None and data["era"] is None and data["preset_count"] == len(data["presets"]) == 14
    bronze = client.get("/exhibitions/presets", params={"q": "青铜"}).json()
    assert bronze["q"] == "青铜" and {p["id"] for p in bronze["presets"]} == {"bronze", "special_ceramic_bronze"}
    assert bronze["current"]["count"] == TOTAL_EXHIBITS
    upper = client.get("/exhibitions/presets", params={"q": "ZODIAC"}).json()
    assert upper["q"] == "zodiac" and upper["preset_count"] == 1 and upper["presets"][0]["id"] == "zodiac"
    assert client.get("/exhibitions/presets", params={"q": "不存在xyz"}).json()["preset_count"] == 0
    alias_q = client.get("/exhibitions/presets", params={"q": "鸡首壶"}).json()
    assert alias_q["preset_count"] == 4 and {p["id"] for p in alias_q["presets"]} == {"focus", "celadon", "timeline", "craft"}
    hint_zone = client.get("/exhibitions/presets", params={"q": "展厅一 青瓷枕"}).json()
    assert hint_zone["zone"] == 1 and hint_zone["preset_count"] == 2
    assert {p["id"] for p in hint_zone["presets"]} == {"celadon", "tea_celadon"}
    override_zone = client.get("/exhibitions/presets", params={"q": "第1展区 青瓷枕", "zone": 4}).json()
    assert override_zone["zone"] == 4 and override_zone["preset_count"] == 0
    assert client.get("/exhibitions/presets", params={"zone": 99}).json()["preset_count"] == 0
    assert client.get("/exhibitions/presets", params={"q": ""}).status_code == 422
    assert client.get("/exhibitions/presets", params={"q": "   "}).status_code == 422
    tang = client.get("/exhibitions/presets", params={"era": "唐代"})
    assert tang.status_code == 200
    tdata = tang.json()
    tids = {item["id"] for item in tdata["presets"]}
    assert tdata["era"] == "唐代" and "celadon" in tids and "all" not in tids
    assert tdata["preset_count"] == len(tdata["presets"])
    assert tdata["current"]["count"] == TOTAL_EXHIBITS
    tang_combo = client.get("/exhibitions/presets", params={"era": "唐代", "q": "青瓷"})
    assert tang_combo.status_code == 200 and tang_combo.json()["preset_count"] == 4
    assert {p["id"] for p in tang_combo.json()["presets"]} == {"celadon", "tea_celadon", "timeline", "craft"}
    assert client.get("/exhibitions/presets", params={"era": "秦代"}).json()["preset_count"] == 0
    assert client.get("/exhibitions/presets", params={"era": ""}).status_code == 422
    assert client.get("/exhibitions/presets", params={"era": "   "}).status_code == 422


def test_switch_preset_filters_exhibits_and_bumps_version(client):
    first = client.get("/exhibits")
    old_etag = first.headers["etag"]
    assert old_etag == f'"{BASE_VERSION}"'

    switched = _switch(client, {"preset": "bronze"})
    assert switched.status_code == 200, switched.text
    body = switched.json()
    assert body["preset"] == "bronze"
    assert body["revision"] == 1
    assert body["version"] == BASE_VERSION + 1
    assert body["exhibit_ids"] == ["bronze_yue_rowing", "bronze_mirror_chariot"]
    assert body["count"] == 2

    # /exhibits 只返回当前展出的展品，版本与 ETag 同步变化
    resp = client.get("/exhibits")
    assert resp.status_code == 200
    assert resp.headers["etag"] == f'"{BASE_VERSION + 1}"'
    data = resp.json()
    assert data["version"] == BASE_VERSION + 1
    assert [item["id"] for item in data["exhibits"]] == ["bronze_yue_rowing", "bronze_mirror_chariot"]

    # 用旧 ETag 再拉会拿到 200（版本已变）
    stale = client.get("/exhibits", headers={"If-None-Match": old_etag})
    assert stale.status_code == 200
    assert stale.json()["version"] == BASE_VERSION + 1

    # /exhibits/version 反映当前展出件数与修订号
    version = client.get("/exhibits/version").json()
    assert version["version"] == BASE_VERSION + 1
    assert version["manifest_version"] == BASE_VERSION
    assert version["revision"] == 1
    assert version["exhibit_count"] == 2
    assert version["total_exhibit_count"] == TOTAL_EXHIBITS
    assert version["panel_count"] == 12
    assert version["preset"] == "bronze"
    assert version["updated_at"]

    # 展品详情：展出的能拿到，未展出的按不存在处理
    assert client.get("/exhibits/bronze_yue_rowing").status_code == 200
    hidden = client.get("/exhibits/celadon_stack_jar")
    assert hidden.status_code == 404
    assert hidden.json()["code"] == "EXHIBIT_NOT_FOUND"

    # /panels 版本号与展品一致
    assert client.get("/panels").json()["version"] == BASE_VERSION + 1

    # 当前状态可读回
    current = client.get("/exhibitions/presets").json()["current"]
    assert current["preset"] == "bronze"
    assert current["revision"] == 1
    assert current["exhibit_ids"] == ["bronze_yue_rowing", "bronze_mirror_chariot"]


def test_switch_custom_exhibit_ids(client):
    resp = _switch(client, {"exhibit_ids": ["sedan_chair", "bronze_yue_rowing", "sedan_chair"]})
    assert resp.status_code == 200, resp.text
    body = resp.json()
    assert body["preset"] == "custom"
    assert "自定义" in body["title"]
    # 去重并按清单顺序排列
    assert body["exhibit_ids"] == ["bronze_yue_rowing", "sedan_chair"]
    assert body["count"] == 2
    assert body["version"] == BASE_VERSION + 1

    listed = [item["id"] for item in client.get("/exhibits").json()["exhibits"]]
    assert listed == ["bronze_yue_rowing", "sedan_chair"]


def test_switch_back_to_all(client):
    assert _switch(client, {"preset": "bronze"}).status_code == 200
    back = _switch(client, {"preset": "all"})
    assert back.status_code == 200, back.text
    body = back.json()
    assert body["preset"] == "all"
    assert body["revision"] == 2
    assert body["version"] == BASE_VERSION + 2
    assert body["count"] == TOTAL_EXHIBITS
    assert len(client.get("/exhibits").json()["exhibits"]) == TOTAL_EXHIBITS


def test_switch_errors_leave_state_unchanged(client):
    unknown = _switch(client, {"preset": "no-such-preset"})
    assert unknown.status_code == 404
    assert unknown.json()["code"] == "PRESET_NOT_FOUND"

    missing = _switch(client, {"exhibit_ids": ["sedan_chair", "no_such_item"]})
    assert missing.status_code == 404
    assert missing.json()["code"] == "EXHIBIT_NOT_FOUND"
    assert "no_such_item" in missing.json()["message"]

    empty_list = _switch(client, {"exhibit_ids": []})
    assert empty_list.status_code == 422
    assert empty_list.json()["code"] == "VALIDATION_ERROR"

    empty_body = _switch(client, {})
    assert empty_body.status_code == 422
    assert empty_body.json()["code"] == "VALIDATION_ERROR"

    # 失败的切换不应改变 revision 与当前展出集合
    version = client.get("/exhibits/version").json()
    assert version["revision"] == 0
    assert version["version"] == BASE_VERSION
    assert version["exhibit_count"] == TOTAL_EXHIBITS


def test_switch_state_survives_manifest_reload(client):
    assert _switch(client, {"preset": "silver"}).status_code == 200
    exhibits._manifest_cache = None  # 模拟进程重启 / 清单缓存失效
    data = client.get("/exhibits").json()
    assert data["version"] == BASE_VERSION + 1
    assert [item["id"] for item in data["exhibits"]] == ["silver_palace", "silver_pagoda"]

def test_preset_detail_and_not_found(client):
    resp = client.get("/exhibitions/presets/all")
    assert resp.status_code == 200, resp.text
    data = resp.json()
    assert data["preset"]["id"] == "all"
    assert data["preset"]["exhibit_ids"] is None
    assert data["preset"]["extended_ids"] is None
    assert data["preset"]["extended_filter_active"] is False
    assert data["preset"]["count"] == TOTAL_EXHIBITS
    glass = client.get("/exhibitions/presets/special_glass").json()["preset"]
    assert glass["extended_filter_active"] is True and glass["extended_count"] == 32 and glass["keep_main"] is True
    missing = client.get("/exhibitions/presets/no_such_preset")
    assert missing.status_code == 404
    assert missing.json()["code"] == "PRESET_NOT_FOUND"


def test_switch_special_preset_keeps_main_and_filters_extended(client):
    assert _switch(client, {"preset": "bronze"}).status_code == 200
    resp = _switch(client, {"preset": "special_glass"})
    assert resp.status_code == 200, resp.text
    body = resp.json()
    assert body["preset"] == "special_glass"
    # 特别展主题预设保持当前主展厅集合不变
    assert body["exhibit_ids"] == ["bronze_yue_rowing", "bronze_mirror_chariot"]
    assert body["count"] == 2
    assert body["extended_filter_active"] is True
    assert len(body["extended_ids"]) == 32 and body["extended_count"] == 32
    assert body["extended_ids"][0].startswith("zenodo_adria_")
    current = client.get("/exhibitions/presets").json()["current"]
    assert current["preset"] == "special_glass" and current["extended_filter_active"] is True
    assert len(current["extended_ids"]) == 32 and current["count"] == 2
    # 切回 all 恢复全部主展与特别展过滤
    back = _switch(client, {"preset": "all"}).json()
    assert back["extended_filter_active"] is False and back["extended_ids"] is None and back["extended_count"] == 69
    assert back["count"] == TOTAL_EXHIBITS
