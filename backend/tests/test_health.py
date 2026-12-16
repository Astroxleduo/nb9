"""健康检查与已移除的登录入口回归测试。"""

from __future__ import annotations


def test_ping(client):
    resp = client.get("/ping")
    assert resp.status_code == 200
    assert resp.json() == {"message": "pong", "status": "ok"}


def test_root_redirects_to_docs(client):
    resp = client.get("/", follow_redirects=False)
    assert resp.status_code == 307
    assert resp.headers["location"] == "/docs"


def test_login_page_removed(client):
    assert client.get("/login").status_code == 404


def test_auth_routes_removed(client):
    assert client.post("/auth/register", json={"username": "alice", "password": "secret"}).status_code == 404
    assert client.post("/auth/login", json={"username": "alice", "password": "secret"}).status_code == 404
    assert client.get("/auth/me").status_code == 404
    assert client.post("/auth/logout").status_code == 404
