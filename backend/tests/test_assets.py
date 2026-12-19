"""资源下载接口测试（docs/API.md 2.2）：GET / HEAD / ETag / Range / 拒绝路径。"""

from __future__ import annotations

import pytest

GLB = "/assets/celadon_mise_bowl/celadon_mise_bowl.glb"
PNG = "/assets/bronze_yue_rowing/bronze_yue_full.png"
LFS_POINTER_PREFIX = b"version https://git-lfs"


def test_get_glb(client):
    resp = client.get(GLB)
    assert resp.status_code == 200
    assert resp.headers["content-type"] == "model/gltf-binary"
    assert resp.headers["cache-control"] == "public, max-age=31536000, immutable"

    etag = resp.headers["etag"]
    assert etag.startswith('"') and etag.endswith('"')
    assert "-" in etag  # "<size>-<mtime>"

    assert int(resp.headers["content-length"]) == len(resp.content)
    assert len(resp.content) > 0
    # 未拉取 LFS 时本地是指针文件，跳过二进制魔数检查
    if not resp.content.startswith(LFS_POINTER_PREFIX):
        assert resp.content[:4] == b"glTF"


def test_head_matches_get_without_body(client):
    get_resp = client.get(GLB)
    head_resp = client.head(GLB)
    assert head_resp.status_code == 200
    assert head_resp.content == b""
    for header in ("etag", "content-length", "content-type", "cache-control"):
        assert head_resp.headers[header] == get_resp.headers[header]


def test_get_cover_png(client):
    resp = client.get(PNG)
    assert resp.status_code == 200
    assert resp.headers["content-type"] == "image/png"
    assert len(resp.content) > 0


def test_asset_not_modified(client):
    etag = client.get(GLB).headers["etag"]
    assert client.get(GLB, headers={"If-None-Match": etag}).status_code == 304
    head = client.head(GLB, headers={"If-None-Match": etag})
    assert head.status_code == 304
    assert head.content == b""


def test_asset_range_request(client):
    resp = client.get(GLB, headers={"Range": "bytes=0-15"})
    assert resp.status_code == 206
    assert len(resp.content) == 16
    assert resp.headers["content-range"].startswith("bytes 0-15/")


@pytest.mark.parametrize(
    "bad_path",
    [
        "/assets/not_exists.glb",
        "/assets/..%2F..%2FREADME.md",
        "/assets/..%2F..%2F.env",
        "/assets/..%2F..%2Fbackend%2F.env",
        "/assets/celadon_mise_bowl/celadon_mise_bowl.blend",
    ],
)
def test_bad_asset_paths_are_404(client, bad_path):
    resp = client.get(bad_path)
    assert resp.status_code == 404
    assert resp.json()["code"] == "ASSET_NOT_FOUND"


def test_head_of_missing_asset_is_404(client):
    assert client.head("/assets/not_exists.glb").status_code == 404


def test_audio_get_head_and_range(client):
    audio = "/assets/docs/audio/bronze_yue_rowing.mp3"
    resp = client.get(audio)
    assert resp.status_code == 200
    assert resp.headers["content-type"] == "audio/mpeg"
    assert resp.headers["cache-control"] == "public, max-age=31536000, immutable"
    assert len(resp.content) > 0
    etag = resp.headers["etag"]
    assert client.get(audio, headers={"If-None-Match": etag}).status_code == 304
    head = client.head(audio)
    assert head.status_code == 200 and head.content == b""
    assert head.headers["content-length"] == resp.headers["content-length"]
    part = client.get(audio, headers={"Range": "bytes=0-15"})
    assert part.status_code == 206
    assert len(part.content) == 16
    assert part.headers["content-range"].startswith("bytes 0-15/")


def test_audio_catalog_and_scripts(client):
    idx = client.get("/assets/docs/audio/voice_index.json")
    assert idx.status_code == 200
    assert idx.headers["content-type"].startswith("application/json")
    assert idx.headers["cache-control"] == "no-cache"
    assert "bronze_yue_rowing" in idx.json()["items"][0]["id"]
    scripts = client.get("/assets/audio-scripts.json")
    assert scripts.status_code == 200
    assert scripts.headers["content-type"].startswith("application/json")
    items = scripts.json()["items"]
    assert len(items) == 100
    assert "非文物实测" in items[0]["text"]


@pytest.mark.parametrize(
    "bad_path",
    [
        "/assets/docs/audio/not_exists.mp3",
        "/assets/docs/audio/voice_index.txt",
        "/assets/docs/audio/..%2F..%2FREADME.md",
        "/assets/audio-scripts-missing.json",
    ],
)
def test_bad_audio_paths_are_404(client, bad_path):
    resp = client.get(bad_path)
    assert resp.status_code == 404
    assert resp.json()["code"] == "ASSET_NOT_FOUND"
