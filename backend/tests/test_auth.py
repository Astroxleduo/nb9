"""健康检查与认证接口测试（docs/API.md 第 1 节）。"""

from __future__ import annotations

import pytest

from app.security import create_access_token


# ---------------------------------------------------------------- 健康检查 / 页面
def test_ping(client):
    resp = client.get("/ping")
    assert resp.status_code == 200
    assert resp.json() == {"message": "pong", "status": "ok"}


def test_root_redirects_to_login(client):
    resp = client.get("/", follow_redirects=False)
    assert resp.status_code == 307
    assert resp.headers["location"] == "/login"


def test_login_page(client):
    resp = client.get("/login")
    assert resp.status_code == 200
    assert resp.headers["content-type"].startswith("text/html")


# ---------------------------------------------------------------- 注册
def test_register_normalizes_username(client):
    resp = client.post("/auth/register", json={"username": "Alice_01", "password": "secret123"})
    assert resp.status_code == 201
    body = resp.json()
    assert body["username"] == "alice_01"
    assert isinstance(body["id"], int)
    assert body["created_at"]
    assert "password" not in body and "password_hash" not in body


def test_register_duplicate_username(client):
    first = client.post("/auth/register", json={"username": "alice", "password": "secret123"})
    assert first.status_code == 201
    second = client.post("/auth/register", json={"username": "ALICE", "password": "other456"})
    assert second.status_code == 409
    assert second.json()["code"] == "USERNAME_EXISTS"


@pytest.mark.parametrize(
    ("payload", "keyword"),
    [
        ({"username": "ab", "password": "secret123"}, "用户名长度"),
        ({"username": "bad name", "password": "secret123"}, "字母、数字和下划线"),
        ({"username": "alice", "password": "12"}, "密码长度"),
        ({"username": "alice", "password": "ALICE"}, "密码不能与用户名相同"),
        ({"username": "alice", "password": "密" * 30}, "密码过长"),
        ({"username": "alice"}, "缺少必填字段：password"),
        ({}, "缺少必填字段"),
    ],
)
def test_register_validation_errors(client, payload, keyword):
    resp = client.post("/auth/register", json=payload)
    assert resp.status_code == 422
    body = resp.json()
    assert body["code"] == "VALIDATION_ERROR"
    assert keyword in body["message"]


def test_register_rejects_broken_json(client):
    resp = client.post(
        "/auth/register",
        content=b"{not-json",
        headers={"Content-Type": "application/json"},
    )
    assert resp.status_code == 422
    assert resp.json()["code"] == "VALIDATION_ERROR"
    assert "不是合法的 JSON" in resp.json()["message"]


# ---------------------------------------------------------------- 登录 / 当前用户 / 退出
def test_login_me_logout_flow(client):
    client.post("/auth/register", json={"username": "alice", "password": "secret123"})

    login = client.post("/auth/login", json={"username": "alice", "password": "secret123"})
    assert login.status_code == 200
    data = login.json()
    assert data["token_type"] == "bearer"
    assert data["expires_in"] == 7200
    assert data["user"]["username"] == "alice"
    token = data["token"]

    me = client.get("/auth/me", headers={"Authorization": f"Bearer {token}"})
    assert me.status_code == 200
    assert me.json()["username"] == "alice"
    assert me.json()["id"] == data["user"]["id"]

    logout = client.post("/auth/logout", headers={"Authorization": f"Bearer {token}"})
    assert logout.status_code == 204
    assert logout.content == b""


def test_login_wrong_password(client):
    client.post("/auth/register", json={"username": "alice", "password": "secret123"})
    resp = client.post("/auth/login", json={"username": "alice", "password": "wrong-password"})
    assert resp.status_code == 401
    assert resp.json()["code"] == "INVALID_CREDENTIALS"
    assert resp.headers["www-authenticate"] == "Bearer"


def test_login_unknown_user(client):
    resp = client.post("/auth/login", json={"username": "nobody", "password": "secret123"})
    assert resp.status_code == 401
    assert resp.json()["code"] == "INVALID_CREDENTIALS"


def test_login_rate_limited_after_five_failures(client):
    client.post("/auth/register", json={"username": "alice", "password": "secret123"})
    for _ in range(5):
        resp = client.post("/auth/login", json={"username": "alice", "password": "bad-pass"})
        assert resp.status_code == 401
        assert resp.json()["code"] == "INVALID_CREDENTIALS"

    # 第 6 次即使密码正确也被限流
    blocked = client.post("/auth/login", json={"username": "alice", "password": "secret123"})
    assert blocked.status_code == 429
    body = blocked.json()
    assert body["code"] == "TOO_MANY_ATTEMPTS"
    assert "秒" in body["message"]


def test_me_requires_token(client):
    resp = client.get("/auth/me")
    assert resp.status_code == 401
    assert resp.json()["code"] == "TOKEN_MISSING"
    assert resp.headers["www-authenticate"] == "Bearer"


def test_me_rejects_bad_token(client):
    resp = client.get("/auth/me", headers={"Authorization": "Bearer not-a-jwt"})
    assert resp.status_code == 401
    assert resp.json()["code"] == "TOKEN_INVALID"


def test_me_rejects_token_of_missing_user(client):
    token, _ = create_access_token(99999)
    resp = client.get("/auth/me", headers={"Authorization": f"Bearer {token}"})
    assert resp.status_code == 401
    assert resp.json()["code"] == "TOKEN_INVALID"


def test_me_rejects_non_bearer_scheme(client):
    token, _ = create_access_token(1)
    resp = client.get("/auth/me", headers={"Authorization": f"Basic {token}"})
    assert resp.status_code == 401
    assert resp.json()["code"] == "TOKEN_MISSING"


def test_logout_requires_token(client):
    resp = client.post("/auth/logout")
    assert resp.status_code == 401
    assert resp.json()["code"] == "TOKEN_MISSING"


def test_logout_with_token(client, make_token):
    token = make_token("bob", "secret123")
    resp = client.post("/auth/logout", headers={"Authorization": f"Bearer {token}"})
    assert resp.status_code == 204