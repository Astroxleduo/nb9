"""动态展厅（/dynamic-halls）数据校验与后台管理接口测试。"""

from __future__ import annotations

import copy
import json

import pytest

from app import dynamic_halls


def _sample() -> dict:
    return json.loads(dynamic_halls.DYNAMIC_HALLS_FILE.read_text(encoding="utf-8"))


def _isolate(monkeypatch, tmp_path) -> dict:
    data = _sample()
    path = tmp_path / "dynamic_halls.json"
    path.write_text(json.dumps(data, ensure_ascii=False, indent=2), encoding="utf-8")
    monkeypatch.setattr(dynamic_halls, "DYNAMIC_HALLS_FILE", path)
    dynamic_halls._cache["key"] = None
    dynamic_halls._cache["data"] = None
    return data


def test_dynamic_halls_catalog_and_detail(client):
    resp = client.get("/dynamic-halls")
    assert resp.status_code == 200, resp.text
    data = resp.json()
    assert data["hall_count"] == len(data["halls"]) >= 1
    assert data["max_halls"] == 8
    assert data["max_exhibits_per_hall"] == 12
    hall = data["halls"][0]
    assert hall["id"] == "dyn_celadon_silver"
    assert hall["exhibit_count"] == len(hall["layout"]) == 4
    assert hall["storyline"] and hall["intro"] and hall["question"] and hall["story_title"]
    assert hall["music"] == "celadon_breeze"
    assert hall["default_pedestal_mode"] == "static"
    assert hall["entry"]["z"] >= hall["bounds"]["min_z"]
    modes = {item["exhibit_id"]: item["pedestal_mode"] for item in hall["layout"]}
    assert modes["celadon_chicken_ewer"] == "dynamic"
    assert modes["silver_pagoda"] == "static"
    featured = [item for item in hall["layout"] if item["featured"]]
    assert {item["exhibit_id"] for item in featured} == {"celadon_chicken_ewer", "silver_pagoda"}
    for item in hall["layout"]:
        assert item["exhibit_name"]
        assert item["pedestal_mode"] in ("static", "dynamic")
        assert item["pedestal_style"] in dynamic_halls.PEDESTAL_STYLES
        assert item["story"] and item["story_title"]

    detail = client.get("/dynamic-halls/dyn_celadon_silver")
    assert detail.status_code == 200
    assert detail.json()["version"] == data["version"]
    assert detail.json()["hall"]["name"] == hall["name"]

    missing = client.get("/dynamic-halls/dyn_missing")
    assert missing.status_code == 404
    assert missing.json()["code"] == "DYNAMIC_HALL_NOT_FOUND"

    # 默认六厅不受动态厅影响
    static_data = client.get("/halls").json()
    assert static_data["hall_count"] == 6


def test_dynamic_halls_missing_and_invalid_config(client, monkeypatch, tmp_path):
    bad = _sample()
    monkeypatch.setattr(dynamic_halls, "DYNAMIC_HALLS_FILE", tmp_path / "missing.json")
    dynamic_halls._cache["key"] = None
    dynamic_halls._cache["data"] = None
    resp = client.get("/dynamic-halls")
    assert resp.status_code == 503
    assert resp.json()["code"] == "DYNAMIC_HALLS_MISSING"

    bad["halls"][0]["layout"][0]["exhibit_id"] = "not_a_real_exhibit"
    bad_path = tmp_path / "bad.json"
    bad_path.write_text(json.dumps(bad, ensure_ascii=False), encoding="utf-8")
    monkeypatch.setattr(dynamic_halls, "DYNAMIC_HALLS_FILE", bad_path)
    dynamic_halls._cache["key"] = None
    dynamic_halls._cache["data"] = None
    resp = client.get("/dynamic-halls")
    assert resp.status_code == 500
    assert resp.json()["code"] == "DYNAMIC_HALLS_INVALID"


def test_dynamic_hall_validation_rules(client, monkeypatch, tmp_path):
    _isolate(monkeypatch, tmp_path)
    base = _sample()["halls"][0]

    # 默认厅 id 不允许被占用
    clash = copy.deepcopy(base)
    clash["id"] = "hall_celadon"
    clash["name"] = "冲突测试"
    resp = client.post("/dynamic-halls", json=clash)
    assert resp.status_code == 422
    assert resp.json()["code"] == "DYNAMIC_HALLS_INVALID"

    # 未知展品
    bad_exhibit = copy.deepcopy(base)
    bad_exhibit["id"] = "dyn_bad_exhibit"
    bad_exhibit["layout"][1]["exhibit_id"] = "not_a_real_exhibit"
    resp = client.post("/dynamic-halls", json=bad_exhibit)
    assert resp.status_code == 422
    assert resp.json()["code"] == "DYNAMIC_HALLS_INVALID"

    # 同厅展品重复
    dup = copy.deepcopy(base)
    dup["id"] = "dyn_dup"
    dup["layout"][1]["exhibit_id"] = dup["layout"][0]["exhibit_id"]
    resp = client.post("/dynamic-halls", json=dup)
    assert resp.status_code == 422
    assert resp.json()["code"] == "VALIDATION_ERROR"

    # 展台重叠
    overlap = copy.deepcopy(base)
    overlap["id"] = "dyn_overlap"
    overlap["layout"][1]["position"] = dict(overlap["layout"][0]["position"])
    resp = client.post("/dynamic-halls", json=overlap)
    assert resp.status_code == 422
    assert resp.json()["code"] == "VALIDATION_ERROR"

    # 超出边界 / 贴墙过近
    outside = copy.deepcopy(base)
    outside["id"] = "dyn_outside"
    outside["layout"][0]["position"] = {"x": 4.4, "z": 0.0}
    resp = client.post("/dynamic-halls", json=outside)
    assert resp.status_code == 422
    assert resp.json()["code"] == "VALIDATION_ERROR"

    # 入口点必须在 bounds 内
    entry = copy.deepcopy(base)
    entry["id"] = "dyn_entry_out"
    entry["entry"]["z"] = -99.0
    resp = client.post("/dynamic-halls", json=entry)
    assert resp.status_code == 422
    assert resp.json()["code"] == "VALIDATION_ERROR"


def test_dynamic_hall_crud_and_persistence(client, monkeypatch, tmp_path):
    data = _isolate(monkeypatch, tmp_path)
    base_version = data["version"]
    base = data["halls"][0]
    created_payload = copy.deepcopy(base)
    created_payload["id"] = "dyn_silk_road"
    created_payload["name"] = "海丝专题厅"
    created_payload["theme"] = "海风、茶盏与远航"

    resp = client.post("/dynamic-halls", json=created_payload)
    assert resp.status_code == 201, resp.text
    body = resp.json()
    assert body["version"] == base_version + 1
    assert body["hall"]["id"] == "dyn_silk_road"
    assert body["hall"]["name"] == "海丝专题厅"

    listing = client.get("/dynamic-halls").json()
    assert listing["version"] == base_version + 1
    assert listing["hall_count"] == len(data["halls"]) + 1

    # 重复 id
    resp = client.post("/dynamic-halls", json=created_payload)
    assert resp.status_code == 409
    assert resp.json()["code"] == "DYNAMIC_HALL_EXISTS"

    # 更新故事文字与展台模式
    updated = copy.deepcopy(created_payload)
    updated["storyline"] = "改版后的主题故事文字。"
    updated["layout"][0]["pedestal_mode"] = "static"
    updated["layout"][0]["story"] = "改版后的展品故事。"
    resp = client.put("/dynamic-halls/dyn_silk_road", json=updated)
    assert resp.status_code == 200, resp.text
    assert resp.json()["version"] == base_version + 2
    assert resp.json()["hall"]["storyline"] == "改版后的主题故事文字。"
    assert resp.json()["hall"]["layout"][0]["pedestal_mode"] == "static"

    # 路径 id 与请求体不一致
    resp = client.put("/dynamic-halls/dyn_other", json=updated)
    assert resp.status_code == 422

    # 更新不存在的厅
    missing = copy.deepcopy(updated)
    missing["id"] = "dyn_missing"
    resp = client.put("/dynamic-halls/dyn_missing", json=missing)
    assert resp.status_code == 404

    # 文件已原子写回并保持 version
    saved = json.loads((tmp_path / "dynamic_halls.json").read_text(encoding="utf-8"))
    assert saved["version"] == base_version + 2
    assert [h["id"] for h in saved["halls"]] == [h["id"] for h in data["halls"]] + ["dyn_silk_road"]

    # 删除
    resp = client.delete("/dynamic-halls/dyn_silk_road")
    assert resp.status_code == 200
    assert resp.json()["deleted"] == "dyn_silk_road"
    assert resp.json()["version"] == base_version + 3
    assert client.get("/dynamic-halls").json()["hall_count"] == len(data["halls"])

    resp = client.delete("/dynamic-halls/dyn_silk_road")
    assert resp.status_code == 404


def test_dynamic_halls_optional_admin_token(client, monkeypatch, tmp_path):
    _isolate(monkeypatch, tmp_path)
    monkeypatch.setenv("NB9_DYNAMIC_HALLS_TOKEN", "unit-test-admin-token")
    payload = copy.deepcopy(_sample()["halls"][0])
    payload["id"] = "dyn_token_test"
    payload["name"] = "令牌测试厅"

    resp = client.post("/dynamic-halls", json=payload)
    assert resp.status_code == 401
    assert resp.json()["code"] == "DYNAMIC_HALLS_UNAUTHORIZED"

    resp = client.post(
        "/dynamic-halls",
        json=payload,
        headers={"X-NB9-Admin-Token": "unit-test-admin-token"},
    )
    assert resp.status_code == 201

    # GET 仍为只读公开，不需要令牌
    assert client.get("/dynamic-halls/dyn_token_test").status_code == 200


def test_booth_patch_model_voiceover_and_mode(client, monkeypatch, tmp_path):
    data = _isolate(monkeypatch, tmp_path)
    base_version = data["version"]
    listing = client.get("/dynamic-halls").json()
    first = listing["halls"][0]
    assert all(item["voiceover_id"] == "" and item["voiceover_name"] for item in first["layout"])

    # 单个展位：只改配音与展台模式
    resp = client.patch(
        "/dynamic-halls/dyn_celadon_silver/layout/celadon_chicken_ewer",
        json={"voiceover_id": "wood_clog", "pedestal_mode": "static", "story": "改写的单件展品故事"},
    )
    assert resp.status_code == 200, resp.text
    body = resp.json()
    assert body["version"] == base_version + 1
    booth = next(b for b in body["hall"]["layout"] if b["exhibit_id"] == "celadon_chicken_ewer")
    assert booth["voiceover_id"] == "wood_clog"
    assert booth["voiceover_name"] == "河姆渡文化木屐（二件）"
    assert booth["pedestal_mode"] == "static"
    assert booth["story"] == "改写的单件展品故事"

    # 未知配音与未知展位
    resp = client.patch(
        "/dynamic-halls/dyn_celadon_silver/layout/celadon_chicken_ewer",
        json={"voiceover_id": "not_a_real_guide"},
    )
    assert resp.status_code == 422
    assert resp.json()["code"] == "DYNAMIC_HALLS_INVALID"
    resp = client.patch("/dynamic-halls/dyn_celadon_silver/layout/not_here", json={"story": "x"})
    assert resp.status_code == 404
    assert resp.json()["code"] == "DYNAMIC_BOOTH_NOT_FOUND"

    # 更换模型：未显式提交的故事/配音回到新展品默认，代表展品高亮同步替换
    resp = client.patch(
        "/dynamic-halls/dyn_celadon_silver/layout/silver_pagoda",
        json={"exhibit_id": "wood_clog"},
    )
    assert resp.status_code == 200, resp.text
    hall = resp.json()["hall"]
    swapped = next(b for b in hall["layout"] if b["exhibit_id"] == "wood_clog")
    assert swapped["exhibit_name"] == "河姆渡文化木屐（二件）"
    assert swapped["story"] == "" and swapped["voiceover_id"] == ""
    assert "wood_clog" in hall["highlights"] and "silver_pagoda" not in hall["highlights"]
    assert all(b["exhibit_id"] != "silver_pagoda" for b in hall["layout"])

    # 换成展厅内已存在的模型应被拒绝
    resp = client.patch(
        "/dynamic-halls/dyn_celadon_silver/layout/wood_clog",
        json={"exhibit_id": "celadon_chicken_ewer"},
    )
    assert resp.status_code == 422
    assert resp.json()["code"] == "DYNAMIC_HALLS_INVALID"


def test_admin_dynamic_halls_page(client):
    resp = client.get("/admin/dynamic-halls")
    assert resp.status_code == 200
    assert "动态展厅后台" in resp.text
    assert "一键生成主题展厅" in resp.text
    assert "前端实时预览" in resp.text
    # 阶段 30：AI 重写当前厅先弹预览，再应用到编辑表单；故事线带打字机预览（可跳过）
    assert "aiRewriteModal" in resp.text
    assert "aiRewriteApplyBtn" in resp.text
    assert "runAiTyping" in resp.text
    assert "ai-type-line" in resp.text
    assert client.get("/admin").status_code == 200

def test_dynamic_hall_templates_endpoint(client):
    resp = client.get("/dynamic-halls/templates")
    assert resp.status_code == 200, resp.text
    data = resp.json()
    assert data["schema_version"] == 1
    assert data["template_count"] == len(data["templates"]) >= 5
    exhibits = {e["id"] for e in client.get("/exhibits").json()["exhibits"]}
    ids = [t["id"] for t in data["templates"]]
    assert len(ids) == len(set(ids))
    for t in data["templates"]:
        assert t["name"] and t["theme"] and t["storyline"] and t["intro"] and t["question"]
        assert 1 <= len(t["exhibit_ids"]) <= 12
        assert all(eid in exhibits for eid in t["exhibit_ids"])
        assert len(t["exhibit_names"]) == len(t["exhibit_ids"])
        assert t["featured_id"] in t["exhibit_ids"]
        assert t["palette"] in ("auto", "celadon", "gold", "silver", "bamboo", "crimson")
    names = {t["id"]: t["name"] for t in data["templates"]}
    assert names.get("prehistoric") == "史前文明"
    assert names.get("ningbo_life") == "宁波人的一生"


def test_dynamic_hall_templates_missing_and_invalid(client, monkeypatch, tmp_path):
    monkeypatch.setattr(dynamic_halls, "DYNAMIC_HALL_TEMPLATES_FILE", tmp_path / "missing.json")
    resp = client.get("/dynamic-halls/templates")
    assert resp.status_code == 503
    assert resp.json()["code"] == "DYNAMIC_HALL_TEMPLATES_MISSING"

    bad = {"schema_version": 1, "templates": [{"id": "bad", "name": "坏模板", "theme": "x", "exhibit_ids": ["not_exist"]}]}
    p = tmp_path / "bad.json"
    p.write_text(json.dumps(bad, ensure_ascii=False), encoding="utf-8")
    monkeypatch.setattr(dynamic_halls, "DYNAMIC_HALL_TEMPLATES_FILE", p)
    resp = client.get("/dynamic-halls/templates")
    assert resp.status_code == 500
    assert resp.json()["code"] == "DYNAMIC_HALL_TEMPLATES_INVALID"

def test_dynamic_hall_narration_json_and_text(client):
    resp = client.get("/dynamic-halls/dyn_prehistoric/narration")
    assert resp.status_code == 200, resp.text
    data = resp.json()
    assert data["schema_version"] == 1
    assert data["hall_id"] == "dyn_prehistoric"
    assert data["hall_name"] == "史前文明"
    assert data["theme"]
    assert data["voice"]
    assert data["welcome"].startswith("欢迎来到「史前文明」")
    assert data["closing"]
    assert len(data["sections"]) == 5
    total = 0
    for i, sec in enumerate(data["sections"], start=1):
        assert sec["index"] == i
        assert sec["exhibit_id"] and sec["exhibit_name"] and sec["text"]
        assert sec["text"].startswith(f"第{i}件，")
        assert sec["chars"] == len("".join(sec["text"].split()))
        assert sec["duration_sec"] == round(sec["chars"] / 4, 1)
        assert sec["voiceover_id"] == sec["exhibit_id"]
        assert sec["voiceover_source"] == "default"
        assert sec["voiceover_name"]
        total += sec["chars"]
    assert data["total_chars"] >= total
    assert data["estimated_duration_sec"] == round(data["total_chars"] / 4, 1)
    assert "《史前文明》语音导览口播稿" in data["full_text"]
    assert "【开场】" in data["full_text"] and "【结语】" in data["full_text"]
    assert data["sections"][0]["text"] in data["full_text"]

    plain = client.get("/dynamic-halls/dyn_prehistoric/narration?format=text")
    assert plain.status_code == 200
    assert plain.headers["content-type"].startswith("text/plain")
    assert "narration_dyn_prehistoric.txt" in plain.headers.get("content-disposition", "")
    assert plain.text == data["full_text"]

    missing = client.get("/dynamic-halls/dyn_missing/narration")
    assert missing.status_code == 404
    assert missing.json()["code"] == "DYNAMIC_HALL_NOT_FOUND"


def test_dynamic_hall_narration_uses_custom_voiceover(client, monkeypatch, tmp_path):
    _isolate(monkeypatch, tmp_path)
    patch = client.patch("/dynamic-halls/dyn_prehistoric/layout/wood_clog", json={"voiceover_id": "bronze_yue_rowing"})
    assert patch.status_code == 200, patch.text
    resp = client.get("/dynamic-halls/dyn_prehistoric/narration")
    assert resp.status_code == 200
    first = resp.json()["sections"][0]
    assert first["exhibit_id"] == "wood_clog"
    assert first["voiceover_source"] == "custom"
    assert first["voiceover_id"] == "bronze_yue_rowing"
    assert first["voiceover_name"] == "羽人竞渡纹铜钺"

def test_dynamic_hall_batch_generate_from_templates(client, monkeypatch, tmp_path):
    data = _isolate(monkeypatch, tmp_path)
    path = dynamic_halls.DYNAMIC_HALLS_FILE
    # 当前基线已预置 5 套模板厅；先移除 3 套以覆盖批量新建路径。
    raw = json.loads(path.read_text(encoding="utf-8"))
    remove_ids = {"dyn_ningbo_life", "dyn_bamboo_ink", "dyn_zodiac"}
    raw["halls"] = [h for h in raw["halls"] if h["id"] not in remove_ids]
    path.write_text(json.dumps(raw, ensure_ascii=False, indent=2), encoding="utf-8")
    dynamic_halls._cache["key"] = None
    dynamic_halls._cache["data"] = None
    before_version = raw["version"]
    resp = client.post("/dynamic-halls/batch", json={})
    assert resp.status_code == 200, resp.text
    out = resp.json()
    assert out["version"] == before_version + 1
    assert out["hall_count"] == len(raw["halls"]) + 3
    assert {item["id"] for item in out["created"]} == {"dyn_ningbo_life", "dyn_bamboo_ink", "dyn_zodiac"}
    assert out["updated"] == []
    assert {item["template_id"] for item in out["skipped"]} == {"prehistoric", "celadon_silver"}
    assert all(item["reason"] == "exists" for item in out["skipped"])
    zodiac = client.get("/dynamic-halls/dyn_zodiac").json()["hall"]
    assert zodiac["name"] == "圆明园十二兽首"
    assert len(zodiac["layout"]) == 12
    assert [x["exhibit_id"] for x in zodiac["layout"] if x["featured"]] == ["zodiac_horse"]
    assert "十二时辰" in zodiac["storyline"]
    assert zodiac["music"] == "zodiac_echo"
    assert all(item["pedestal_mode"] == "static" for item in zodiac["layout"])

    again = client.post("/dynamic-halls/batch", json={})
    assert again.status_code == 200
    rerun = again.json()
    assert rerun["created"] == [] and rerun["updated"] == []
    assert rerun["version"] == out["version"]
    assert len(rerun["skipped"]) == 5


def test_dynamic_hall_batch_overwrite_unknown_and_limit(client, monkeypatch, tmp_path):
    data = _isolate(monkeypatch, tmp_path)
    resp = client.post("/dynamic-halls/batch", json={"template_ids": ["prehistoric"], "overwrite": True})
    assert resp.status_code == 200, resp.text
    out = resp.json()
    assert out["hall_count"] == len(data["halls"])
    assert out["updated"] == [{"template_id": "prehistoric", "id": "dyn_prehistoric", "name": "史前文明"}]
    assert out["created"] == []
    hall = client.get("/dynamic-halls/dyn_prehistoric").json()["hall"]
    assert len(hall["layout"]) == 5
    assert all(item["pedestal_mode"] == "static" for item in hall["layout"])
    assert hall["storyline"].startswith("七千年前")
    assert hall["layout"][0]["exhibit_id"] == "wood_clog"

    bad = client.post("/dynamic-halls/batch", json={"template_ids": ["no_such_template"]})
    assert bad.status_code == 422
    assert bad.json()["code"] == "DYNAMIC_HALL_BATCH_INVALID"

    path = dynamic_halls.DYNAMIC_HALLS_FILE
    raw = json.loads(path.read_text(encoding="utf-8"))
    # 保留 2 个已有模板厅，在 max_halls=3 下验证“创建 1 + 上限跳过 2”。
    raw["halls"] = [h for h in raw["halls"] if h["id"] in ("dyn_celadon_silver", "dyn_prehistoric")]
    raw["max_halls"] = 3
    path.write_text(json.dumps(raw, ensure_ascii=False, indent=2), encoding="utf-8")
    dynamic_halls._cache["key"] = None
    dynamic_halls._cache["data"] = None
    limited = client.post("/dynamic-halls/batch", json={})
    assert limited.status_code == 200, limited.text
    lim = limited.json()
    assert lim["hall_count"] == 3
    assert len(lim["created"]) == 1
    assert len([s for s in lim["skipped"] if s["reason"] == "max_halls"]) == 2

def test_dynamic_halls_version_probe(client):
    resp = client.get("/dynamic-halls/version")
    assert resp.status_code == 200, resp.text
    data = resp.json()
    full = client.get("/dynamic-halls").json()
    assert data["version"] == full["version"]
    assert data["hall_count"] == full["hall_count"]
    assert data["max_halls"] == full["max_halls"]
    assert "halls" not in data


def test_dynamic_hall_ai_draft_local_fallback(client, monkeypatch, tmp_path):
    data = _isolate(monkeypatch, tmp_path)
    path = dynamic_halls.DYNAMIC_HALLS_FILE
    before_text = path.read_text(encoding="utf-8")
    monkeypatch.setenv("NB9_AI_ENABLED", "0")
    resp = client.post(
        "/dynamic-halls/ai-draft",
        json={
            "exhibit_ids": ["wood_clog", "celadon_stack_jar"],
            "prompt": "想做一个关于宁波海洋文化的厅",
            "name": "",
            "palette": "auto",
            "use_ai": True,
        },
    )
    assert resp.status_code == 200, resp.text
    out = resp.json()
    assert out["provider"] == "local"
    assert out["fallback_reason"]
    assert out["generated_from_version"] == data["version"]
    draft = out["draft"]
    assert draft["name"] == "宁波海洋文化"
    assert draft["palette"] == "celadon"
    assert draft["featured_id"] in ("wood_clog", "celadon_stack_jar")
    assert draft["storyline"] and draft["intro"] and draft["question"] and draft["next_hint"]
    assert draft["exhibit_ids"] == ["wood_clog", "celadon_stack_jar"]
    assert [x["exhibit_id"] for x in draft["exhibits"]] == ["wood_clog", "celadon_stack_jar"]
    assert "河姆渡文化整木挖制左脚木屐" in draft["exhibits"][0]["story"]
    assert "西晋越窑青瓷堆塑罐" in draft["exhibits"][1]["story"]
    assert all(len(x["story"]) <= 600 for x in draft["exhibits"])
    # 草案只读，不写文件不改版本
    assert path.read_text(encoding="utf-8") == before_text
    assert client.get("/dynamic-halls").json()["version"] == data["version"]


def test_dynamic_hall_ai_draft_validation(client, monkeypatch, tmp_path):
    _isolate(monkeypatch, tmp_path)
    monkeypatch.setenv("NB9_AI_ENABLED", "0")
    unknown = client.post("/dynamic-halls/ai-draft", json={"exhibit_ids": ["not_real_exhibit"]})
    assert unknown.status_code == 422
    assert unknown.json()["code"] == "DYNAMIC_HALL_DRAFT_INVALID"
    duplicate = client.post("/dynamic-halls/ai-draft", json={"exhibit_ids": ["wood_clog", "wood_clog"]})
    assert duplicate.status_code == 422
    assert duplicate.json()["code"] == "DYNAMIC_HALL_DRAFT_INVALID"
    empty = client.post("/dynamic-halls/ai-draft", json={"exhibit_ids": []})
    assert empty.status_code == 422


def test_dynamic_halls_export_import_roundtrip(client, monkeypatch, tmp_path):
    data = _isolate(monkeypatch, tmp_path)
    expected_ids = [hall["id"] for hall in data["halls"]]
    path = dynamic_halls.DYNAMIC_HALLS_FILE
    exported = client.get("/dynamic-halls/export")
    assert exported.status_code == 200, exported.text
    env = exported.json()
    assert env["app"] == "nb9-dynamic-halls"
    assert env["version"] == data["version"]
    content = env["content"]
    assert [hall["id"] for hall in content["halls"]] == expected_ids

    # 相同内容合并导入：无变化、不涨版本
    noop = client.post("/dynamic-halls/import", json={"content": content, "mode": "merge"})
    assert noop.status_code == 200, noop.text
    assert noop.json()["changed"] is False
    assert noop.json()["version"] == data["version"]
    assert len(noop.json()["skipped"]) == len(expected_ids)

    # 追加一个复制厅，合并导入后应新增并递增版本
    modified = copy.deepcopy(content)
    clone = copy.deepcopy(modified["halls"][1])
    clone["id"] = "dyn_import_copy"
    clone["name"] = "导入测试厅"
    clone["layout"] = clone["layout"][:3]
    for item in clone["layout"]:
        item["featured"] = False
    clone["layout"][0]["featured"] = True
    modified["halls"].append(clone)
    added = client.post("/dynamic-halls/import", json={"content": modified, "mode": "merge"})
    assert added.status_code == 200, added.text
    out = added.json()
    assert out["changed"] is True and out["version"] == data["version"] + 1
    assert out["created"] == [{"id": "dyn_import_copy", "name": "导入测试厅"}]
    assert out["hall_count"] == len(expected_ids) + 1
    probe = client.get("/dynamic-halls/version").json()
    assert probe["version"] == out["version"] and probe["hall_count"] == len(expected_ids) + 1
    detail = client.get("/dynamic-halls/dyn_import_copy")
    assert detail.status_code == 200
    assert len(detail.json()["hall"]["layout"]) == 3

    # 重复导入相同内容 -> 跳过且版本不变
    again = client.post("/dynamic-halls/import", json={"content": modified, "mode": "merge"})
    assert again.status_code == 200
    assert again.json()["changed"] is False
    assert again.json()["version"] == out["version"]

    # 非法展品引用必须拒绝，且不破坏现有文件
    bad_content = copy.deepcopy(modified)
    bad_content["halls"][0]["layout"][0]["exhibit_id"] = "no_such_exhibit"
    before_text = path.read_text(encoding="utf-8")
    bad = client.post("/dynamic-halls/import", json={"content": bad_content, "mode": "merge"})
    assert bad.status_code == 422
    assert bad.json()["code"] == "DYNAMIC_HALL_IMPORT_INVALID"
    assert path.read_text(encoding="utf-8") == before_text

    # replace 模式：用原始两厅配置替换，移除新增厅并再次递增版本
    replaced = client.post("/dynamic-halls/import", json={"content": content, "mode": "replace"})
    assert replaced.status_code == 200, replaced.text
    rep = replaced.json()
    assert rep["changed"] is True and rep["version"] == out["version"] + 1
    assert rep["removed"] == [{"id": "dyn_import_copy", "name": "导入测试厅"}]
    assert rep["hall_count"] == len(expected_ids)
    assert client.get("/dynamic-halls/dyn_import_copy").status_code == 404

    # 兼容直接导入原始 dynamic_halls.json 结构（无 content 信封）
    raw_import = client.post("/dynamic-halls/import", json={"halls": content["halls"], "mode": "replace"})
    assert raw_import.status_code == 200, raw_import.text
    assert raw_import.json()["changed"] is False
    assert raw_import.json()["version"] == rep["version"]


def test_dynamic_halls_import_requires_admin_token(client, monkeypatch, tmp_path):
    data = _isolate(monkeypatch, tmp_path)
    content = client.get("/dynamic-halls/export").json()["content"]
    monkeypatch.setenv("NB9_DYNAMIC_HALLS_TOKEN", "secret-token")
    denied = client.post("/dynamic-halls/import", json={"content": content, "mode": "merge"})
    assert denied.status_code == 401
    assert denied.json()["code"] == "DYNAMIC_HALLS_UNAUTHORIZED"
    allowed = client.post(
        "/dynamic-halls/import",
        json={"content": content, "mode": "merge"},
        headers={"X-NB9-Admin-Token": "secret-token"},
    )
    assert allowed.status_code == 200, allowed.text
    assert allowed.json()["version"] == data["version"]


def test_dynamic_halls_admin_status(client, monkeypatch):
    monkeypatch.delenv("NB9_DYNAMIC_HALLS_TOKEN", raising=False)
    open_status = client.get("/dynamic-halls/admin-status")
    assert open_status.status_code == 200
    assert open_status.json() == {"auth_required": False, "authorized": True, "token_present": False}

    monkeypatch.setenv("NB9_DYNAMIC_HALLS_TOKEN", "secret-token")
    missing = client.get("/dynamic-halls/admin-status").json()
    assert missing == {"auth_required": True, "authorized": False, "token_present": False}
    wrong = client.get("/dynamic-halls/admin-status", headers={"X-NB9-Admin-Token": "wrong"}).json()
    assert wrong == {"auth_required": True, "authorized": False, "token_present": True}
    right = client.get("/dynamic-halls/admin-status", headers={"X-NB9-Admin-Token": "secret-token"}).json()
    assert right == {"auth_required": True, "authorized": True, "token_present": True}
