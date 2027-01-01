"""展品清单、版本号与展板接口测试（docs/API.md 2.1 / 2.4）。"""

from __future__ import annotations

EXPECTED_VERSION = 11
EXPECTED_EXHIBITS = 38
EXPECTED_PANELS = 12

SUMMARY_FIELDS = {
    "id",
    "name",
    "description",
    "model_url",
    "cover_url",
    "position",
    "rotation",
    "scale",
    "era",
    "category",
}


def test_list_exhibits(client):
    resp = client.get("/exhibits")
    assert resp.status_code == 200
    assert resp.headers["etag"] == f'"{EXPECTED_VERSION}"'
    assert resp.headers["cache-control"] == "no-cache"

    data = resp.json()
    assert data["version"] == EXPECTED_VERSION
    exhibits = data["exhibits"]
    assert len(exhibits) == EXPECTED_EXHIBITS
    ids = [item["id"] for item in exhibits]
    assert len(set(ids)) == EXPECTED_EXHIBITS
    assert "bronze_yue_rowing" in ids and "sedan_chair" in ids and "bamboo_brushpot" in ids

    for item in exhibits:
        assert SUMMARY_FIELDS <= set(item), item["id"]
        assert item["model_url"].startswith("/assets/") and item["model_url"].endswith(".glb")
        assert item["cover_url"].startswith("/assets/")
        assert (item["model_url"].endswith(f"/{item['id']}.glb")
                or item["model_url"].endswith(f"/{item['id']}_optimized_v2.glb")
                or item["model_url"].endswith(f"/lod1/{item['id']}_lod1.glb")
                or item["id"] in {"si_gong_F1961.33", "si_fangyi_F1930.54", "si_incense_burner_F1947.15", "si_kneeling_winged_monster_F1916.345"})
        assert 0 < len(item["description"]) <= 100
        assert len(item["position"]) == 3 and len(item["rotation"]) == 3
        assert isinstance(item["scale"], (int, float)) and item["scale"] > 0
        assert isinstance(item["era"], str) and isinstance(item["category"], str)


def test_list_exhibits_not_modified(client):
    first = client.get("/exhibits")
    etag = first.headers["etag"]

    hit = client.get("/exhibits", headers={"If-None-Match": etag})
    assert hit.status_code == 304
    assert hit.content == b""

    weak = client.get("/exhibits", headers={"If-None-Match": f"W/{etag}"})
    assert weak.status_code == 304

    miss = client.get("/exhibits", headers={"If-None-Match": '"999"'})
    assert miss.status_code == 200
    assert len(miss.json()["exhibits"]) == EXPECTED_EXHIBITS


def test_exhibits_version_endpoint(client):
    resp = client.get("/exhibits/version")
    assert resp.status_code == 200
    data = resp.json()
    assert data["version"] == EXPECTED_VERSION
    assert data["exhibit_count"] == EXPECTED_EXHIBITS
    assert data["panel_count"] == EXPECTED_PANELS
    assert data["updated_at"]


def test_exhibit_detail(client):
    resp = client.get("/exhibits/sedan_chair")
    assert resp.status_code == 200
    data = resp.json()
    assert data["id"] == "sedan_chair"
    assert data["name"] == "万工轿"
    assert data["detail"]
    assert data["triangles"] == 105500
    assert data["model_bytes"] > 0
    assert len(data["model_sha256"]) == 64
    assert isinstance(data["tags"], list)


def test_exhibit_detail_not_found(client):
    resp = client.get("/exhibits/no-such-exhibit")
    assert resp.status_code == 404
    assert resp.json()["code"] == "EXHIBIT_NOT_FOUND"


def test_panels_have_no_dangling_refs(client):
    resp = client.get("/panels")
    assert resp.status_code == 200
    data = resp.json()
    assert data["version"] == EXPECTED_VERSION
    panels = data["panels"]
    assert len(panels) == EXPECTED_PANELS

    exhibit_ids = {item["id"] for item in client.get("/exhibits").json()["exhibits"]}
    for panel in panels:
        assert {"id", "title", "body", "position", "rotation", "width", "height", "exhibit_id"} <= set(panel)
        assert panel["exhibit_id"] is None or panel["exhibit_id"] in exhibit_ids
    assert len({p["id"] for p in panels}) == EXPECTED_PANELS

def test_panel_detail_and_not_found(client):
    listed = client.get("/panels").json()["panels"]
    panel_id = listed[0]["id"]
    detail = client.get(f"/panels/{panel_id}")
    assert detail.status_code == 200, detail.text
    data = detail.json()
    assert data["panel"]["id"] == panel_id
    assert data["version"] == EXPECTED_VERSION
    missing = client.get("/panels/no_such_panel")
    assert missing.status_code == 404
    assert missing.json()["code"] == "PANEL_NOT_FOUND"

def test_panels_keyword_and_exhibit_filters(client):
    full = client.get("/panels").json()
    assert full["q"] is None and full["exhibit_id"] is None and full["era"] is None
    assert full["panel_count"] == len(full["panels"]) == EXPECTED_PANELS

    silver = client.get("/panels", params={"exhibit_id": "silver_palace"}).json()
    assert silver["exhibit_id"] == "silver_palace"
    assert silver["panel_count"] == len(silver["panels"]) == 1
    assert silver["panels"][0]["id"] == "p07-silver"
    assert client.get("/panels", params={"exhibit_id": "no_such_exhibit"}).json()["panel_count"] == 0

    keyword = client.get("/panels", params={"q": "越窑"}).json()
    assert keyword["q"] == "越窑"
    assert keyword["panel_count"] == len(keyword["panels"]) >= 2
    assert all("越窑" in (p["title"] + p["body"]) for p in keyword["panels"])
    combined = client.get("/panels", params={"q": "越窑", "exhibit_id": "celadon_pillow"}).json()
    assert combined["panel_count"] == 1 and combined["panels"][0]["id"] == "p05-celadon-pillow"
    assert client.get("/panels", params={"q": "不存在词xyz"}).json()["panel_count"] == 0
    alias = client.get("/panels", params={"q": "青瓷枕"}).json()
    assert any(p["id"] == "p05-celadon-pillow" for p in alias["panels"])
    by_id = client.get("/panels", params={"q": "p05-celadon-pillow"}).json()
    assert by_id["panel_count"] == 1 and by_id["panels"][0]["id"] == "p05-celadon-pillow"
    hint = client.get("/panels", params={"q": "展厅一 青瓷枕"})
    assert hint.status_code == 200
    hd = hint.json()
    assert hd["q"] == "展厅一 青瓷枕" and hd["zone"] == 1 and hd["panel_count"] == 1
    assert hd["panels"][0]["id"] == "p05-celadon-pillow"
    override = client.get("/panels", params={"q": "第1展区 青瓷枕", "zone": 3})
    assert override.status_code == 200 and override.json()["zone"] == 3 and override.json()["panel_count"] == 0
    zone_only = client.get("/panels", params={"zone": 99})
    assert zone_only.status_code == 200 and zone_only.json()["panel_count"] == 0

    assert client.get("/panels", params={"q": ""}).status_code == 422
    assert client.get("/panels", params={"q": "   "}).status_code == 422
    assert client.get("/panels", params={"exhibit_id": ""}).status_code == 422
    tang = client.get("/panels", params={"era": "唐代"})
    assert tang.status_code == 200 and tang.json()["era"] == "唐代"
    assert tang.json()["panel_count"] >= 1
    assert any(p["id"] == "p05-celadon-pillow" for p in tang.json()["panels"])
    tang_combo = client.get("/panels", params={"era": "唐代", "exhibit_id": "celadon_pillow"})
    assert tang_combo.status_code == 200 and tang_combo.json()["panel_count"] == 1
    assert client.get("/panels", params={"era": "秦代"}).json()["panel_count"] == 0
    assert client.get("/panels", params={"era": ""}).status_code == 422
    assert client.get("/panels", params={"era": "   "}).status_code == 422
