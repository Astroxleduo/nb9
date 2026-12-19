"""本地观展便签与会话复盘测试（/ai/notes*）。"""

from __future__ import annotations

import pytest

from app import notes


@pytest.fixture()
def notes_file(tmp_path, monkeypatch):
    path = tmp_path / "ai_notes.json"
    monkeypatch.setenv("NB9_AI_NOTES_FILE", str(path))
    monkeypatch.setenv("NB9_AI_NOTES_ENABLED", "1")
    monkeypatch.setenv("NB9_AI_STAMPS_FILE", str(tmp_path / "ai_stamps.json"))
    monkeypatch.setenv("NB9_AI_STAMPS_ENABLED", "1")
    return path


def test_notes_crud_sanitize_and_review(client, notes_file):
    payload = {
        "session_id": "visit-01",
        "exhibit_id": "bronze_yue_rowing",
        "tag": "favorite",
        "text": "很好看 sk-" + "secret12345 联系 a@b.com 13800138000\n第二行",
    }
    created = client.post("/ai/notes", json=payload)
    assert created.status_code == 200, created.text
    note = created.json()["note"]
    assert note["id"].startswith("note_")
    assert note["exhibit_id"] == "bronze_yue_rowing" and note["tag"] == "favorite"
    assert note["anchor_type"] == "exhibit" and note["anchor_id"] == "bronze_yue_rowing"
    assert "sk-" + "secret12345" not in note["text"]
    assert "a@b.com" not in note["text"] and "13800138000" not in note["text"]
    assert "[redacted-key]" in note["text"] and "[redacted-email]" in note["text"] and "[redacted-phone]" in note["text"]
    assert "\n" not in note["text"]

    second = client.post("/ai/notes", json={"session_id": "visit-01", "exhibit_id": "celadon_pillow", "text": "青瓷枕的纹样", "tag": "question"})
    assert second.status_code == 200, second.text

    listed = client.get("/ai/notes", params={"session_id": "visit-01"})
    assert listed.status_code == 200, listed.text
    data = listed.json()
    assert data["count"] == 2 and data["total"] == 2
    assert data["tags"] == ["favorite", "question"]
    filtered = client.get("/ai/notes", params={"exhibit_id": "celadon_pillow"})
    assert filtered.status_code == 200 and filtered.json()["count"] == 1
    assert filtered.json()["items"][0]["exhibit_id"] == "celadon_pillow"

    spatial = client.post("/ai/notes", json={"session_id": "visit-02", "text": "这里光线很好", "anchor_type": "position", "anchor_id": "x=1,y=2,z=3"})
    assert spatial.status_code == 200, spatial.text
    spatial_note = spatial.json()["note"]
    assert spatial_note["anchor_type"] == "position" and spatial_note["anchor_id"] == "x=1,y=2,z=3"
    assert spatial_note["exhibit_id"] is None
    only_position = client.get("/ai/notes", params={"session_id": "visit-02", "anchor_type": "position"})
    assert only_position.status_code == 200 and only_position.json()["count"] == 1
    only_exhibit = client.get("/ai/notes", params={"session_id": "visit-02", "anchor_type": "exhibit"})
    assert only_exhibit.status_code == 200 and only_exhibit.json()["count"] == 0
    assert only_exhibit.json()["total"] == 0
    spatial_review = client.get("/ai/notes/review", params={"session_id": "visit-02"})
    assert spatial_review.status_code == 200
    assert spatial_review.json()["anchors"] == {"session": 0, "exhibit": 0, "position": 1}
    assert spatial_review.json()["by_anchor_id"] == {"x=1,y=2,z=3": 1}
    spatial_q = client.get("/ai/notes/review", params={"session_id": "visit-02", "q": "x=1"})
    assert spatial_q.status_code == 200 and spatial_q.json()["note_count"] == 1
    assert spatial_q.json()["by_anchor_id"] == {"x=1,y=2,z=3": 1}
    assert spatial_review.json()["by_zone"] == {}
    assert "其中空间便签 1 条" in spatial_review.json()["summary"]

    keyword = client.get("/ai/notes", params={"session_id": "visit-01", "q": "青瓷"})
    assert keyword.status_code == 200 and keyword.json()["count"] == 1 and keyword.json()["total"] == 1
    assert keyword.json()["items"][0]["exhibit_id"] == "celadon_pillow"
    keyword_tag = client.get("/ai/notes", params={"q": "QUESTION"})
    assert keyword_tag.status_code == 200 and keyword_tag.json()["count"] == 1
    assert keyword_tag.json()["items"][0]["session_id"] == "visit-01"
    assert client.get("/ai/notes", params={"session_id": "visit-01", "q": "不存在的词"}).json()["total"] == 0
    by_tag = client.get("/ai/notes", params={"session_id": "visit-01", "tag": "question"})
    assert by_tag.status_code == 200 and by_tag.json()["count"] == 1 and by_tag.json()["total"] == 1
    assert by_tag.json()["items"][0]["exhibit_id"] == "celadon_pillow"
    all_fav = client.get("/ai/notes", params={"tag": "favorite"})
    assert all_fav.status_code == 200 and all_fav.json()["count"] == 1
    assert all_fav.json()["items"][0]["session_id"] == "visit-01"
    assert client.get("/ai/notes", params={"tag": "Bad!"}).status_code == 422

    collected = client.post("/ai/stamps/collect", json={"session_id": "visit-01", "exhibit_id": "bronze_yue_rowing"})
    assert collected.status_code == 200, collected.text
    review = client.get("/ai/notes/review", params={"session_id": "visit-01"})
    assert review.status_code == 200, review.text
    rev = review.json()
    assert rev["note_count"] == 2
    assert rev["anchors"] == {"session": 0, "exhibit": 2, "position": 0}
    assert rev["by_anchor_id"] == {"bronze_yue_rowing": 1, "celadon_pillow": 1}
    assert len(rev["exhibits"]) == 2
    by_q_tag = client.get("/ai/notes/review", params={"session_id": "visit-01", "q": "question"})
    assert by_q_tag.status_code == 200 and by_q_tag.json()["note_count"] == 1
    assert by_q_tag.json()["by_anchor_id"] == {"celadon_pillow": 1}
    assert rev["summary"].startswith("本次观展共保存 2 条便签")
    assert "已收集 1/31 枚数字印章" in rev["summary"]
    assert len(rev["latest"]) == 2
    assert rev["stamps"]["available"] is True
    assert rev["stamps"]["collected_count"] == 1 and rev["stamps"]["total"] == 31
    assert rev["stamps"]["completed"] is False
    assert rev["stamps"]["items"][0]["exhibit_id"] == "bronze_yue_rowing"

    deleted = client.delete(f"/ai/notes/{note['id']}")
    assert deleted.status_code == 200 and deleted.json()["deleted"] is True
    assert client.get("/ai/notes", params={"session_id": "visit-01"}).json()["count"] == 1
    assert client.delete(f"/ai/notes/{note['id']}").status_code == 404

    empty_review = client.get("/ai/notes/review", params={"session_id": "nobody"})
    assert empty_review.status_code == 200
    assert empty_review.json()["note_count"] == 0
    assert empty_review.json()["by_anchor_id"] == {}
    assert "还没有便签" in empty_review.json()["summary"]
    assert empty_review.json()["stamps"]["collected_count"] == 0


def test_notes_disabled_and_validation(client, notes_file, monkeypatch):
    assert client.post("/ai/notes", json={"session_id": "s1", "text": "正常内容"}).status_code == 200
    monkeypatch.setenv("NB9_AI_NOTES_ENABLED", "0")
    disabled = client.get("/ai/notes")
    assert disabled.status_code == 403 and disabled.json()["code"] == "AI_NOTES_DISABLED"
    assert client.post("/ai/notes", json={"text": "x"}).status_code == 403
    monkeypatch.setenv("NB9_AI_NOTES_ENABLED", "1")

    bad = client.post("/ai/notes", json={"session_id": "bad id!", "text": "x"})
    assert bad.status_code == 422 and bad.json()["code"] == "VALIDATION_ERROR"
    too_long = client.post("/ai/notes", json={"text": "x" * 501})
    assert too_long.status_code == 422
    blank = client.post("/ai/notes", json={"text": "   "})
    assert blank.status_code == 422 and blank.json()["code"] == "VALIDATION_ERROR"


def test_notes_limits_and_prune(client, notes_file, monkeypatch):
    monkeypatch.setattr(notes, "MAX_NOTES_PER_SESSION", 2)
    assert client.post("/ai/notes", json={"session_id": "s1", "text": "一"}).status_code == 200
    assert client.post("/ai/notes", json={"session_id": "s1", "text": "二"}).status_code == 200
    over = client.post("/ai/notes", json={"session_id": "s1", "text": "三"})
    assert over.status_code == 409 and over.json()["code"] == "AI_NOTES_LIMIT"

    monkeypatch.setattr(notes, "MAX_SESSIONS", 2)
    assert client.post("/ai/notes", json={"session_id": "s2", "text": "a"}).status_code == 200
    assert client.post("/ai/notes", json={"session_id": "s3", "text": "b"}).status_code == 200
    listed = client.get("/ai/notes").json()
    assert listed["session_count"] == 2
    sids = {item["session_id"] for item in listed["items"]}
    assert "s1" not in sids and {"s2", "s3"} <= sids

def test_note_detail_and_not_found(client, notes_file):
    created = client.post("/ai/notes", json={"session_id": "detail_s", "text": "单条便签详情", "tag": "note"}).json()
    note_id = created["note"]["id"]
    detail = client.get(f"/ai/notes/{note_id}")
    assert detail.status_code == 200, detail.text
    data = detail.json()
    assert data["session_id"] == "detail_s"
    assert data["item"]["id"] == note_id and data["item"]["text"] == "单条便签详情"
    missing = client.get("/ai/notes/note_missing")
    assert missing.status_code == 404
    assert missing.json()["code"] == "AI_NOTE_NOT_FOUND"


def test_notes_zone_filter(client, notes_file):
    assert client.post("/ai/notes", json={"session_id": "zone_s", "exhibit_id": "celadon_pillow", "text": "青瓷枕便签"}).status_code == 200
    assert client.post("/ai/notes", json={"session_id": "zone_s", "exhibit_id": "sedan_chair", "text": "万工轿便签"}).status_code == 200
    assert client.post("/ai/notes", json={"session_id": "zone_s", "anchor_type": "session", "text": "会话便签"}).status_code == 200
    scoped = client.get("/ai/notes", params={"session_id": "zone_s", "zone": 1})
    assert scoped.status_code == 200 and scoped.json()["total"] == 1
    assert scoped.json()["items"][0]["exhibit_id"] == "celadon_pillow"
    by_cat = client.get("/ai/notes", params={"session_id": "zone_s", "category": "瓷器"})
    assert by_cat.status_code == 200 and by_cat.json()["total"] == 1
    assert by_cat.json()["items"][0]["exhibit_id"] == "celadon_pillow"
    by_cat_folk = client.get("/ai/notes", params={"session_id": "zone_s", "category": "民俗器物"})
    assert by_cat_folk.status_code == 200 and by_cat_folk.json()["total"] == 1
    assert by_cat_folk.json()["items"][0]["exhibit_id"] == "sedan_chair"
    q_and_cat = client.get("/ai/notes", params={"session_id": "zone_s", "q": "青瓷", "category": "瓷器"})
    assert q_and_cat.status_code == 200 and q_and_cat.json()["total"] == 1
    assert q_and_cat.json()["items"][0]["exhibit_id"] == "celadon_pillow"
    q_cat_miss = client.get("/ai/notes", params={"session_id": "zone_s", "q": "万工轿", "category": "瓷器"})
    assert q_cat_miss.status_code == 200 and q_cat_miss.json()["total"] == 0
    q_and_cat_folk = client.get("/ai/notes", params={"session_id": "zone_s", "q": "万工轿", "category": "民俗器物"})
    assert q_and_cat_folk.status_code == 200 and q_and_cat_folk.json()["total"] == 1
    q_meta_cat = client.get("/ai/notes", params={"session_id": "zone_s", "q": "民俗器物"})
    assert q_meta_cat.status_code == 200 and q_meta_cat.json()["total"] == 1
    assert q_meta_cat.json()["items"][0]["exhibit_id"] == "sedan_chair"
    q_meta_global = client.get("/ai/notes", params={"q": "民俗器物"})
    assert q_meta_global.status_code == 200 and q_meta_global.json()["total"] == 1
    assert q_meta_global.json()["items"][0]["exhibit_id"] == "sedan_chair"
    no_cat = client.get("/ai/notes", params={"session_id": "zone_s", "category": "不存在"})
    assert no_cat.status_code == 200 and no_cat.json()["total"] == 0
    assert client.get("/ai/notes", params={"session_id": "zone_s", "category": ""}).status_code == 422
    assert client.get("/ai/notes", params={"session_id": "zone_s", "category": "   "}).status_code == 422
    assert client.get("/ai/notes", params={"session_id": "zone_s", "q": "   "}).status_code == 422
    by_era = client.get("/ai/notes", params={"session_id": "zone_s", "era": "唐代"})
    assert by_era.status_code == 200 and by_era.json()["total"] == 1
    assert by_era.json()["items"][0]["exhibit_id"] == "celadon_pillow"
    era_cat = client.get("/ai/notes", params={"session_id": "zone_s", "era": "唐代", "category": "瓷器"})
    assert era_cat.status_code == 200 and era_cat.json()["total"] == 1
    era_cat_miss = client.get("/ai/notes", params={"session_id": "zone_s", "era": "清代", "category": "瓷器"})
    assert era_cat_miss.status_code == 200 and era_cat_miss.json()["total"] == 0
    assert client.get("/ai/notes", params={"session_id": "zone_s", "era": ""}).status_code == 422
    assert client.get("/ai/notes", params={"session_id": "zone_s", "era": "   "}).status_code == 422
    list_q_hint = client.get("/ai/notes", params={"session_id": "zone_s", "q": "展厅一 青瓷"})
    assert list_q_hint.status_code == 200 and list_q_hint.json()["total"] == 1
    assert list_q_hint.json()["items"][0]["exhibit_id"] == "celadon_pillow"
    list_q_override = client.get("/ai/notes", params={"session_id": "zone_s", "q": "第1展区 万工轿", "zone": 3})
    assert list_q_override.status_code == 200 and list_q_override.json()["total"] == 1
    assert list_q_override.json()["items"][0]["exhibit_id"] == "sedan_chair"
    all_q_hint = client.get("/ai/notes", params={"q": "第1展区 青瓷"})
    assert all_q_hint.status_code == 200 and all_q_hint.json()["total"] == 1
    assert all_q_hint.json()["items"][0]["exhibit_id"] == "celadon_pillow"
    all_zone = client.get("/ai/notes", params={"zone": 3})
    assert all_zone.status_code == 200
    assert all_zone.json()["total"] >= 1
    assert all(item["exhibit_id"] == "sedan_chair" for item in all_zone.json()["items"])
    assert client.get("/ai/notes", params={"zone": 0}).status_code == 422
    review = client.get("/ai/notes/review", params={"session_id": "zone_s"})
    assert review.status_code == 200
    assert review.json()["zone"] is None
    assert review.json()["by_zone"] == {"1": 1, "3": 1}
    assert review.json()["by_category"] == {"越窑青瓷": 1, "民俗器物": 1}
    assert review.json()["by_tag"] == {"note": 3}
    review_z1 = client.get("/ai/notes/review", params={"session_id": "zone_s", "zone": 1})
    assert review_z1.status_code == 200
    rz1 = review_z1.json()
    assert rz1["zone"] == 1 and rz1["note_count"] == 1 and rz1["by_zone"] == {"1": 1}
    assert rz1["by_category"] == {"越窑青瓷": 1} and rz1["by_tag"] == {"note": 1}
    assert [e["exhibit_id"] for e in rz1["exhibits"]] == ["celadon_pillow"]
    assert "仅统计展区 1" in rz1["summary"]
    review_z3 = client.get("/ai/notes/review", params={"session_id": "zone_s", "zone": 3})
    assert review_z3.status_code == 200 and review_z3.json()["by_zone"] == {"3": 1}
    review_z99 = client.get("/ai/notes/review", params={"session_id": "zone_s", "zone": 99})
    assert review_z99.status_code == 200 and review_z99.json()["note_count"] == 0
    assert "展区 99" in review_z99.json()["summary"]
    assert client.get("/ai/notes/review", params={"session_id": "zone_s", "zone": 0}).status_code == 422
    review_cat = client.get("/ai/notes/review", params={"session_id": "zone_s", "category": "瓷器"})
    assert review_cat.status_code == 200
    rc = review_cat.json()
    assert rc["category"] == "瓷器" and rc["note_count"] == 1 and rc["by_category"] == {"越窑青瓷": 1}
    assert rc["by_zone"] == {"1": 1} and "类别 瓷器" in rc["summary"]
    assert rc["zone"] is None and "展区" not in rc["summary"]
    review_q = client.get("/ai/notes/review", params={"session_id": "zone_s", "q": "万工轿"})
    assert review_q.status_code == 200
    rq = review_q.json()
    assert rq["q"] == "万工轿" and rq["note_count"] == 1 and rq["zone"] is None
    assert [e["exhibit_id"] for e in rq["exhibits"]] == ["sedan_chair"]
    assert rq["exhibits"][0]["name"] == "万工轿"
    assert rq["exhibits"][0]["category"] == "民俗器物" and rq["exhibits"][0]["era"] == "清末民初" and rq["exhibits"][0]["zone"] == 3
    assert rq["by_zone"] == {"3": 1} and rq["by_category"] == {"民俗器物": 1}
    assert "关键词 万工轿" in rq["summary"]
    review_q_meta = client.get("/ai/notes/review", params={"session_id": "zone_s", "q": "民俗器物"})
    assert review_q_meta.status_code == 200
    rqm = review_q_meta.json()
    assert rqm["note_count"] == 1 and [e["exhibit_id"] for e in rqm["exhibits"]] == ["sedan_chair"]
    assert rqm["by_era"] == {"清末民初": 1}
    assert rqm["by_tag"] == {"note": 1}
    review_q_era = client.get("/ai/notes/review", params={"session_id": "zone_s", "q": "清末民初"})
    assert review_q_era.status_code == 200 and review_q_era.json()["note_count"] == 1
    review_q_combo = client.get("/ai/notes/review", params={"session_id": "zone_s", "q": "万工轿", "category": "瓷器"})
    assert review_q_combo.status_code == 200 and review_q_combo.json()["note_count"] == 0
    review_q_zone = client.get("/ai/notes/review", params={"session_id": "zone_s", "q": "青瓷", "zone": 1})
    assert review_q_zone.status_code == 200 and review_q_zone.json()["note_count"] == 1
    assert review_q_zone.json()["zone"] == 1
    review_exhibit = client.get("/ai/notes/review", params={"session_id": "zone_s", "exhibit_id": "sedan_chair"})
    assert review_exhibit.status_code == 200
    rex = review_exhibit.json()
    assert rex["exhibit_id"] == "sedan_chair" and rex["note_count"] == 1 and rex["by_zone"] == {"3": 1}
    assert [e["exhibit_id"] for e in rex["exhibits"]] == ["sedan_chair"] and "展品 sedan_chair" in rex["summary"]
    assert client.get("/ai/notes/review", params={"session_id": "zone_s", "exhibit_id": "   "}).status_code == 422
    review_q_hint = client.get("/ai/notes/review", params={"session_id": "zone_s", "q": "展厅一 青瓷"})
    assert review_q_hint.status_code == 200
    rqh = review_q_hint.json()
    assert rqh["q"] == "展厅一 青瓷" and rqh["zone"] == 1 and rqh["note_count"] == 1
    assert rqh["exhibits"][0]["exhibit_id"] == "celadon_pillow"
    review_q_override = client.get("/ai/notes/review", params={"session_id": "zone_s", "q": "第1展区 万工轿", "zone": 3})
    assert review_q_override.status_code == 200
    rqo = review_q_override.json()
    assert rqo["zone"] == 3 and rqo["note_count"] == 1 and rqo["exhibits"][0]["exhibit_id"] == "sedan_chair"
    assert client.get("/ai/notes/review", params={"session_id": "zone_s", "q": ""}).status_code == 422
    assert client.get("/ai/notes/review", params={"session_id": "zone_s", "q": "   "}).status_code == 422
    review_tag = client.get("/ai/notes/review", params={"session_id": "zone_s", "tag": "note"})
    assert review_tag.status_code == 200
    rt = review_tag.json()
    assert rt["tag"] == "note" and rt["note_count"] == 3 and rt["tags"] == ["note"]
    assert "标签 note" in rt["summary"]
    review_tag_none = client.get("/ai/notes/review", params={"session_id": "zone_s", "tag": "favorite"})
    assert review_tag_none.status_code == 200 and review_tag_none.json()["note_count"] == 0
    assert review_tag_none.json()["tags"] == []
    assert client.get("/ai/notes/review", params={"session_id": "zone_s", "tag": "Bad"}).status_code == 422
    review_anchor = client.get("/ai/notes/review", params={"session_id": "zone_s", "anchor_type": "session"})
    assert review_anchor.status_code == 200
    ra = review_anchor.json()
    assert ra["anchor_type"] == "session" and ra["note_count"] == 1
    assert ra["anchors"] == {"session": 1, "exhibit": 0, "position": 0}
    assert ra["by_zone"] == {} and len(ra["exhibits"]) == 1 and ra["exhibits"][0]["exhibit_id"] is None
    assert "锚点 session" in ra["summary"]
    review_exhibit = client.get("/ai/notes/review", params={"session_id": "zone_s", "anchor_type": "exhibit"})
    assert review_exhibit.status_code == 200 and review_exhibit.json()["note_count"] == 2
    assert client.get("/ai/notes/review", params={"session_id": "zone_s", "anchor_type": "bad"}).status_code == 422
    review_era = client.get("/ai/notes/review", params={"session_id": "zone_s", "era": "清代"})
    assert review_era.status_code == 200
    re_j = review_era.json()
    assert re_j["era"] == "清代" and re_j["note_count"] == 1 and "年代 清代" in re_j["summary"]
    assert re_j["by_era"] == {"清末民初": 1}
    assert [e["exhibit_id"] for e in re_j["exhibits"]] == ["sedan_chair"]
    review_era_combo = client.get("/ai/notes/review", params={"session_id": "zone_s", "era": "唐代", "tag": "note"})
    assert review_era_combo.status_code == 200 and review_era_combo.json()["note_count"] == 1
    assert client.get("/ai/notes/review", params={"session_id": "zone_s", "era": ""}).status_code == 422
    assert client.get("/ai/notes/review", params={"session_id": "zone_s", "era": "   "}).status_code == 422
    assert client.get("/ai/notes/review", params={"session_id": "zone_s", "category": "   "}).status_code == 422
    review_combo = client.get("/ai/notes/review", params={"session_id": "zone_s", "zone": 3, "category": "瓷器"})
    assert review_combo.status_code == 200 and review_combo.json()["note_count"] == 0
    assert client.get("/ai/notes/review", params={"session_id": "zone_s", "category": ""}).status_code == 422
    assert client.post("/ai/notes", json={"session_id": "anchor_s", "text": "点位A", "anchor_type": "position", "anchor_id": "x=1"}).status_code == 200
    assert client.post("/ai/notes", json={"session_id": "anchor_s", "text": "点位B", "anchor_type": "position", "anchor_id": "x=2"}).status_code == 200
    review_anchor_id = client.get("/ai/notes/review", params={"session_id": "anchor_s", "anchor_id": "x=1"})
    assert review_anchor_id.status_code == 200
    rai = review_anchor_id.json()
    assert rai["anchor_id"] == "x=1" and rai["note_count"] == 1 and rai["latest"][0]["text"] == "点位A"
    assert "锚点ID x=1" in rai["summary"]
    assert client.get("/ai/notes/review", params={"session_id": "anchor_s", "anchor_id": "x=1", "anchor_type": "session"}).json()["note_count"] == 0
    assert client.get("/ai/notes/review", params={"session_id": "anchor_s", "anchor_id": "   "}).status_code == 422
    list_anchor_id = client.get("/ai/notes", params={"session_id": "anchor_s", "anchor_id": "x=1"})
    assert list_anchor_id.status_code == 200 and list_anchor_id.json()["total"] == 1
    assert list_anchor_id.json()["items"][0]["text"] == "点位A"
    assert client.get("/ai/notes", params={"anchor_id": "x=2"}).json()["total"] == 1
    assert client.get("/ai/notes", params={"session_id": "anchor_s", "anchor_id": "   "}).status_code == 422


def test_notes_keyword_matches_exhibit_alias(client, notes_file):
    created = client.post("/ai/notes", json={
        "session_id": "alias_s",
        "exhibit_id": "celadon_chicken_ewer",
        "text": "造型独特",
    })
    assert created.status_code == 200, created.text
    listed = client.get("/ai/notes", params={"session_id": "alias_s", "q": "鸡首壶"})
    assert listed.status_code == 200 and listed.json()["total"] == 1
    assert listed.json()["items"][0]["exhibit_id"] == "celadon_chicken_ewer"
    listed_global = client.get("/ai/notes", params={"q": "鸡首壶"})
    assert listed_global.status_code == 200 and listed_global.json()["total"] == 1
    assert listed_global.json()["items"][0]["exhibit_id"] == "celadon_chicken_ewer"
    review = client.get("/ai/notes/review", params={"session_id": "alias_s", "q": "鸡首壶"})
    assert review.status_code == 200 and review.json()["note_count"] == 1
    assert review.json()["exhibits"][0]["exhibit_id"] == "celadon_chicken_ewer"

