"""pytest 公共配置：隔离测试数据库与固定测试密钥，重置模块级全局状态。

注意：`app.config` 在导入时就会读取环境变量，因此所有 os.environ 设置都必须放在
`import app.*` 之前。
"""

from __future__ import annotations

import os
import sys
import tempfile
from pathlib import Path

BACKEND_DIR = Path(__file__).resolve().parent.parent
if str(BACKEND_DIR) not in sys.path:
    sys.path.insert(0, str(BACKEND_DIR))

# 临时目录里的 SQLite，绝不碰 backend/data/nb9.db；.env 不会覆盖已存在的环境变量
_TMP_DIR = Path(tempfile.mkdtemp(prefix="nb9-test-"))
os.environ["DATABASE_URL"] = f"sqlite:///{(_TMP_DIR / 'test.db').as_posix()}"
os.environ.setdefault("JWT_SECRET", "pytest-only-secret-key-0123456789abcdef0123456789")
os.environ.setdefault("ACCESS_TOKEN_EXPIRE_MINUTES", "120")
# 换展状态文件也放进临时目录，避免测试污染 backend/data/active_exhibition.json
os.environ["NB9_ACTIVE_STATE_FILE"] = str(_TMP_DIR / "active_exhibition.json")

import pytest  # noqa: E402
from fastapi.testclient import TestClient  # noqa: E402

from app import auth, exhibits  # noqa: E402
from app.db import Base, engine  # noqa: E402
from app.main import app  # noqa: E402


@pytest.fixture()
def client():
    """每个用例一套干净的空库与干净的全局状态（含换展状态文件）。"""
    Base.metadata.drop_all(bind=engine)
    Base.metadata.create_all(bind=engine)
    auth._failures.clear()
    exhibits._manifest_cache = None
    for stale in (exhibits.ACTIVE_STATE_FILE, exhibits.ACTIVE_STATE_FILE.with_suffix(".tmp")):
        if stale.exists():
            stale.unlink()
    with TestClient(app) as test_client:
        yield test_client
    auth._failures.clear()
    exhibits._manifest_cache = None
    if exhibits.ACTIVE_STATE_FILE.exists():
        exhibits.ACTIVE_STATE_FILE.unlink()


@pytest.fixture()
def make_token(client):
    """注册并登录一个用户，返回访问令牌。"""

    def _make(username: str = "alice", password: str = "secret123") -> str:
        reg = client.post("/auth/register", json={"username": username, "password": password})
        assert reg.status_code == 201, reg.text
        login = client.post("/auth/login", json={"username": username, "password": password})
        assert login.status_code == 200, login.text
        return login.json()["token"]

    return _make