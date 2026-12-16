"""展品清单校验与容错测试（backend/app/exhibits.py · load_manifest）。"""

from __future__ import annotations

import json

import pytest

from app import exhibits

REAL_MANIFEST = exhibits.CONTENT_FILE


def _use_manifest(client, monkeypatch, path):
    """让 exhibits 模块读取临时清单文件并返回 /exhibits 的响应。"""
    monkeypatch.setattr(exhibits, "CONTENT_FILE", path)
    exhibits._manifest_cache = None
    return client.get("/exhibits")


def _write_json(path, data):
    path.write_text(json.dumps(data, ensure_ascii=False), encoding="utf-8")
    return path


@pytest.fixture()
def manifest_data():
    return json.loads(REAL_MANIFEST.read_text(encoding="utf-8"))


def test_missing_manifest_file(client, monkeypatch, tmp_path):
    resp = _use_manifest(client, monkeypatch, tmp_path / "missing.json")
    assert resp.status_code == 503
    assert resp.json()["code"] == "MANIFEST_MISSING"


def test_invalid_json(client, monkeypatch, tmp_path):
    bad = tmp_path / "bad.json"
    bad.write_text("{ not valid json", encoding="utf-8")
    resp = _use_manifest(client, monkeypatch, bad)
    assert resp.status_code == 500
    body = resp.json()
    assert body["code"] == "MANIFEST_INVALID"
    assert "合法 JSON" in body["message"]


def test_summary_too_long(client, monkeypatch, tmp_path, manifest_data):
    manifest_data["exhibits"][0]["summary"] = "长" * 101
    path = _write_json(tmp_path / "bad.json", manifest_data)
    resp = _use_manifest(client, monkeypatch, path)
    assert resp.status_code == 500
    body = resp.json()
    assert body["code"] == "MANIFEST_INVALID"
    assert "summary" in body["message"]


def test_duplicate_exhibit_id(client, monkeypatch, tmp_path, manifest_data):
    manifest_data["exhibits"][1]["id"] = manifest_data["exhibits"][0]["id"]
    path = _write_json(tmp_path / "bad.json", manifest_data)
    resp = _use_manifest(client, monkeypatch, path)
    assert resp.status_code == 500
    body = resp.json()
    assert body["code"] == "MANIFEST_INVALID"
    assert "重复" in body["message"]


def test_missing_asset_referenced_by_manifest(client, monkeypatch, tmp_path, manifest_data):
    manifest_data["exhibits"][0]["model"] = "no_such_dir/no_such.glb"
    path = _write_json(tmp_path / "bad.json", manifest_data)
    resp = _use_manifest(client, monkeypatch, path)
    assert resp.status_code == 500
    body = resp.json()
    assert body["code"] == "MANIFEST_INVALID"
    assert "no_such" in body["message"]


def test_valid_copy_loads_from_new_path(client, monkeypatch, tmp_path, manifest_data):
    path = _write_json(tmp_path / "copy.json", manifest_data)
    resp = _use_manifest(client, monkeypatch, path)
    assert resp.status_code == 200
    data = resp.json()
    assert data["version"] == manifest_data["version"]
    assert len(data["exhibits"]) == len(manifest_data["exhibits"])