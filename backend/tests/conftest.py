"""pytest 公共配置：隔离换展状态文件，重置模块级全局状态。

注意：`app.config` 在导入时就会读取环境变量，因此 os.environ 设置必须放在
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

# 换展状态文件放进临时目录，避免测试污染 backend/data/active_exhibition.json
_TMP_DIR = Path(tempfile.mkdtemp(prefix="nb9-test-"))
os.environ["NB9_ACTIVE_STATE_FILE"] = str(_TMP_DIR / "active_exhibition.json")
# 两展厅分组状态文件也放进临时目录，避免测试污染 backend/data/hall_state.json
os.environ["NB9_HALL_STATE_FILE"] = str(_TMP_DIR / "hall_state.json")
# 测试隔离：不要读取本机 backend/.env 的真实 AI 密钥，预算计数也放临时目录
os.environ["NB9_AI_DISABLE_DOTENV"] = "1"
os.environ["NB9_AI_USAGE_FILE"] = str(_TMP_DIR / "ai_usage.json")

import pytest  # noqa: E402
from fastapi.testclient import TestClient  # noqa: E402

from app import exhibits  # noqa: E402
from app.main import app  # noqa: E402


@pytest.fixture()
def client():
    """每个用例一套干净的全局状态（含换展状态文件）。"""
    exhibits._manifest_cache = None
    exhibits._extended_cache = None
    for stale in (exhibits.ACTIVE_STATE_FILE, exhibits.ACTIVE_STATE_FILE.with_suffix(".tmp")):
        if stale.exists():
            stale.unlink()
    with TestClient(app) as test_client:
        yield test_client
    exhibits._manifest_cache = None
    exhibits._extended_cache = None
    if exhibits.ACTIVE_STATE_FILE.exists():
        exhibits.ACTIVE_STATE_FILE.unlink()
