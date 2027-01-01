"""扩展 / 特别展资产接口测试（GET /exhibits/extended，C-1）。"""

from __future__ import annotations

import json
import shutil
from urllib.parse import unquote

import pytest

from app import exhibits

EXPECTED_GROUPS = {"open_license": 12, "stage_g": 47, "task15_open_license": 8, "new_models_2026": 2}
EXPECTED_TOTAL = 69
EXPECTED_TRIS = 1399939 + 5691507 + 159999 + 255028
ARCHIVED_EARLY_IDS = {
    "early_e61_espresso", "early_e61_espresso2", "early_longcase_clock",
    "early_planetary_gearbox", "early_planetary_gearbox_cutaway", "early_yue_lotus_cup",
}
TASK15_IDS = [
    "t15_c01_longquan_bowl", "t15_c05_thai_jar", "t15_c07_stone_axe",
    "t15_c09_chinese_junk_ship", "t15_c11_bronze_seal_hao", "t15_c13_wedding_basket",
    "t15_c15_official_seal", "t15_c18_round_eave_tile",
]
STAGE_G_SMOKE_IDS = [
    "si_beaker_vase_F1980.193", "si_figure_of_a_dancer", "si_morse_vail_telegraph_key",
 "zenodo_adria_21517", "zenodo_adria_21482", "zenodo_adria_9016",
    "zenodo_adria_9004", "zenodo_adria_9028", "zenodo_adria_9120", "zenodo_adria_9003",
    "zenodo_adria_9145", "zenodo_adria_9009", "zenodo_adria_9001",
    "zenodo_adria_9082", "zenodo_adria_9090", "si_stereoscope_2017.111.16",
    "si_buddha_realms_desire", "si_john_deere_plow",
    "si_tin_madame_cj_walker",
    "si_side_chair_1750_60", "si_stoneware_jug_commeraw", "si_cabinet_door_panel",
    "zenodo_adria_9093", "zenodo_adria_9094", "zenodo_adria_9011", "zenodo_adria_9080",
    "zenodo_adria_9083", "zenodo_adria_9017", "zenodo_adria_9027", "zenodo_adria_9095",
    "zenodo_adria_9096", "zenodo_adria_9159", "si_cast_iron_cauldron",
    "si_table_knocker_elks", "si_letter_opener_black_star_line", "si_poor_cupid_SAAM1983.95.182",
    "si_andrew_jackson_medal", "si_cowbell_nmah_2018.0174.01", "si_dress_1piece",
    "si_fire_hat_mechanic_engine",
    "zenodo_adria_9107", "zenodo_adria_9130", "si_refrigerator_patent_2012.113.2",
    "si_french_adrian_helmet_2017.111.9", "si_old_arrow_maker", "si_greek_slave_plaster_cast",
    "si_colonoware_pot_2017.108.1.1",
]


def _raw_index() -> dict:
    return json.loads(exhibits.EXTENDED_INDEX_FILE.read_text(encoding="utf-8"))


def _write_index(tmp_path, payload) -> "object":
    path = tmp_path / "extended_index.json"
    if isinstance(payload, str):
        path.write_text(payload, encoding="utf-8")
    else:
        path.write_text(json.dumps(payload, ensure_ascii=False), encoding="utf-8")
    return path


def test_extended_list_and_fields(client):
    resp = client.get("/exhibits/extended")
    assert resp.status_code == 200, resp.text
    assert resp.headers["cache-control"] == "no-cache"
    etag = resp.headers["etag"]
    assert etag.startswith('"ext-') and etag.endswith('"')

    data = resp.json()
    assert data["version"] == 1
    assert data["group_count"] == 4
    assert data["total_items"] == EXPECTED_TOTAL
    assert data["total_tris"] == EXPECTED_TRIS
    assert data["total_bytes"] > 0
    assert data["generated"]

    groups = {g["id"]: g for g in data["groups"]}
    assert set(groups) == set(EXPECTED_GROUPS)
    for gid, count in EXPECTED_GROUPS.items():
        assert groups[gid]["count"] == count
        assert len(groups[gid]["items"]) == count
        assert groups[gid]["title"]

    ids = []
    for gid, group in groups.items():
        for item in group["items"]:
            ids.append(item["id"])
            assert item["group"] == gid
            assert item["name"]
            assert item["glb"].startswith("assets/models/")
            assert item["model"] and not item["model"].startswith("assets/")
            assert item["model_url"].startswith("/assets/") and item["model_url"].endswith(".glb")
            assert unquote(item["model_url"]).endswith("/" + item["model"])
            assert isinstance(item["tris"], int) and item["tris"] > 0
            assert isinstance(item["bytes"], int) and item["bytes"] > 0
            assert item["license"]
            assert item["suggested_use"]
            if item["cover"]:
                assert item["cover_url"] and item["cover_url"].startswith("/assets/")
            else:
                assert item["cover_url"] is None
    assert len(ids) == len(set(ids)) == EXPECTED_TOTAL

    # 主清单 31 件与扩展 69 件（含阶段 G 前七批）互不混入
    main = client.get("/exhibits").json()
    assert len(main["exhibits"]) == 38
    main_ids = {e["id"] for e in main["exhibits"]}
    assert not (main_ids & set(ids))
    # 2027-01-01：六件外馆青铜重器/教学复原升格为二层第六常设厅，已移出扩展索引
    promoted = {"lianhe_fanghu", "bronze_jianfou", "si_gong_F1961.33", "si_fangyi_F1930.54", "si_incense_burner_F1947.15", "si_kneeling_winged_monster_F1916.345"}
    assert promoted <= main_ids and not (promoted & set(ids))

    # 开放许可许可与署名信息
    open_items = {i["id"]: i for i in groups["open_license"]["items"]}
    assert len(open_items) == 12
    assert sum(1 for i in open_items.values() if i["license"].startswith("CC BY-NC-ND")) == 8
    assert sum(1 for i in open_items.values() if i["license"].startswith("CC0")) == 4
    for item in open_items.values():
        assert item["source"]
        assert ("assets/models/open_license_relics/" in item["glb"]
                or item["glb"] == f"assets/models/lod1/{item['id']}_lod1.glb")
    assert any("禁止改编" in (i.get("notes") or "") or "NoDerivatives" in (i.get("notes") or "") for i in open_items.values())

    # 阶段 G 前七批（49 件）：独立特别展分组、路径位于 stage_g、保留许可与署名
    stage_items = {i["id"]: i for i in groups["stage_g"]["items"]}
    assert sorted(stage_items) == sorted(STAGE_G_SMOKE_IDS)
    assert len(stage_items) == 47
    assert sum(1 for i in stage_items.values() if i["license"].startswith("CC0")) == 23
    assert sum(1 for i in stage_items.values() if i["license"].startswith("CC BY-NC-ND")) == 24
    for item in stage_items.values():
        assert item["source"] and item["attribution"]
        assert (item["glb"].startswith("assets/models/stage_g/")
                or item["glb"] == f"assets/models/lod1/{item['id']}_lod1.glb")
        assert (item["model"].startswith("stage_g/")
                or item["model"] == f"lod1/{item['id']}_lod1.glb")

    # 任务池第 15 项开放许可候选（8 件，教学示意/同类器物）：独立第 4 组、路径位于 task15、保留许可与教学边界
    task15_items = {i["id"]: i for i in groups["task15_open_license"]["items"]}
    assert sorted(task15_items) == sorted(TASK15_IDS)
    assert len(task15_items) == 8
    assert sum(1 for i in task15_items.values() if i["license"].startswith("CC BY 4.0")) == 6
    assert sum(1 for i in task15_items.values() if i["license"].startswith("CC BY-SA 4.0")) == 1
    assert sum(1 for i in task15_items.values() if i["license"].startswith("CC0")) == 1
    for item in task15_items.values():
        assert item["source"] and item["attribution"]
        assert item["glb"].startswith("assets/models/task15/")
        assert item["model"].startswith("task15/")
        assert "教学示意" in (item.get("notes") or "")
        assert "非文物实测" in (item.get("notes") or "")
        assert "馆藏真品" in (item.get("notes") or "")
        assert item["tris"] <= 20000 and item["bytes"] <= 10 * 1024 * 1024
    assert "CC BY-SA 4.0" in task15_items["t15_c07_stone_axe"]["license"]
    assert "同方式共享" in task15_items["t15_c07_stone_axe"]["attribution"]

    # 归档项（zizha 无 glb、课程早期机械/器物 6 件）只作说明/归档区展示，不在 groups 里、不进入 Unity
    archived_ids = {a.get("id") for a in data["archived"] if isinstance(a, dict)}
    assert "zizha_niaozun" in archived_ids
    assert ARCHIVED_EARLY_IDS <= archived_ids
    assert "zizha_niaozun" not in ids
    assert not (ARCHIVED_EARLY_IDS & set(ids))


def test_extended_not_modified(client):
    first = client.get("/exhibits/extended")
    etag = first.headers["etag"]
    hits = client.get("/exhibits/extended", headers={"If-None-Match": etag})
    assert hits.status_code == 304
    assert hits.content == b""
    weak = client.get("/exhibits/extended", headers={"If-None-Match": f"W/{etag}"})
    assert weak.status_code == 304
    multi = client.get("/exhibits/extended", headers={"If-None-Match": f'"nope", {etag}'})
    assert multi.status_code == 304
    miss = client.get("/exhibits/extended", headers={"If-None-Match": '"ext-0000000000000000"'})
    assert miss.status_code == 200
    assert len(miss.json()["groups"]) == 4


def test_extended_main_endpoints_unchanged(client):
    # 新增扩展接口不应改变主清单、版本与换展默认状态
    assert client.get("/exhibits/version").json()["exhibit_count"] == 38
    assert client.get("/exhibits/version").json()["version"] == 11
    assert len(client.get("/exhibitions/presets").json()["presets"]) == 14
    assert len(client.get("/exhibits/batches").json()["batches"]) == 6


def test_extended_missing_file(client, monkeypatch, tmp_path):
    monkeypatch.setattr(exhibits, "EXTENDED_INDEX_FILE", tmp_path / "missing.json")
    resp = client.get("/exhibits/extended")
    assert resp.status_code == 503
    assert resp.json()["code"] == "EXTENDED_MISSING"


def test_extended_invalid_json(client, monkeypatch, tmp_path):
    monkeypatch.setattr(exhibits, "EXTENDED_INDEX_FILE", _write_index(tmp_path, "{not json"))
    resp = client.get("/exhibits/extended")
    assert resp.status_code == 500
    assert resp.json()["code"] == "EXTENDED_INVALID"


def test_extended_duplicate_id(client, monkeypatch, tmp_path):
    raw = _raw_index()
    dup = json.loads(json.dumps(raw["groups"][0]["items"][0]))
    raw["groups"][1]["items"].append(dup)
    monkeypatch.setattr(exhibits, "EXTENDED_INDEX_FILE", _write_index(tmp_path, raw))
    resp = client.get("/exhibits/extended")
    assert resp.status_code == 500
    body = resp.json()
    assert body["code"] == "EXTENDED_INVALID"
    assert "重复" in body["message"]


def test_extended_missing_glb(client, monkeypatch, tmp_path):
    raw = _raw_index()
    raw["groups"][0]["items"][0]["glb"] = "assets/models/no_such_dir/no_such.glb"
    monkeypatch.setattr(exhibits, "EXTENDED_INDEX_FILE", _write_index(tmp_path, raw))
    resp = client.get("/exhibits/extended")
    assert resp.status_code == 500
    assert resp.json()["code"] == "EXTENDED_INVALID"


def test_extended_bad_glb_magic(client, monkeypatch, tmp_path):
    asset_root = tmp_path / "models"
    asset_root.mkdir()
    (asset_root / "fake.glb").write_bytes(b"not-a-glb-file")
    raw = {
        "schema_version": 1,
        "generated": "2026-12-18",
        "groups": [
            {
                "id": "test_group",
                "title": "测试分组",
                "items": [
                    {
                        "id": "fake_item",
                        "name": "假模型",
                        "glb": "assets/models/fake.glb",
                        "cover": None,
                        "license": "CC0",
                        "tris": 1,
                        "bytes": 14,
                    }
                ],
            }
        ],
        "archived": [],
    }
    monkeypatch.setattr(exhibits, "ASSET_ROOT", asset_root)
    monkeypatch.setattr(exhibits, "EXTENDED_INDEX_FILE", _write_index(tmp_path, raw))
    resp = client.get("/exhibits/extended")
    assert resp.status_code == 500
    body = resp.json()
    assert body["code"] == "EXTENDED_INVALID"
    assert "魔数" in body["message"]


def test_extended_real_glb_magic_pass(client, monkeypatch, tmp_path):
    """用真实资产目录的临时索引验证：合法 GLB 魔数 + 缺失 cover 报错。"""
    asset_root = tmp_path / "models"
    (asset_root / "demo").mkdir(parents=True)
    src = exhibits.ASSET_ROOT / "planetary_gearbox" / "gearbox_full.glb"
    shutil.copyfile(src, asset_root / "demo" / "demo.glb")
    raw = {
        "schema_version": 1,
        "generated": "2026-12-18",
        "groups": [
            {
                "id": "demo",
                "title": "演示",
                "items": [
                    {
                        "id": "demo_item",
                        "name": "演示件",
                        "glb": "assets/models/demo/demo.glb",
                        "cover": None,
                        "license": "CC0",
                        "tris": 6990,
                        "bytes": (asset_root / "demo" / "demo.glb").stat().st_size,
                    }
                ],
            }
        ],
        "archived": [],
    }
    monkeypatch.setattr(exhibits, "ASSET_ROOT", asset_root)
    monkeypatch.setattr(exhibits, "EXTENDED_INDEX_FILE", _write_index(tmp_path, raw))
    resp = client.get("/exhibits/extended")
    assert resp.status_code == 200, resp.text
    item = resp.json()["groups"][0]["items"][0]
    assert item["model"] == "demo/demo.glb"
    assert item["model_url"] == "/assets/demo/demo.glb"

    raw["groups"][0]["items"][0]["cover"] = "assets/models/demo/missing.png"
    monkeypatch.setattr(exhibits, "EXTENDED_INDEX_FILE", _write_index(tmp_path, raw))
    bad = client.get("/exhibits/extended")
    assert bad.status_code == 500
    assert bad.json()["code"] == "EXTENDED_INVALID"