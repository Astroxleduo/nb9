"""后端配置：从 backend/.env 读取密钥、令牌有效期与展品资源路径。"""

import os
from pathlib import Path

from dotenv import load_dotenv

BASE_DIR = Path(__file__).resolve().parent.parent
DATA_DIR = BASE_DIR / "data"
# 仓库根目录（nb9/），展品模型在 assets/models 下，与 Unity 前端共用同一份文件
REPO_DIR = BASE_DIR.parent

# 展品清单（布展方改这个文件即可换展，不需要重新打包客户端）
CONTENT_DIR = BASE_DIR / "content"
CONTENT_FILE = Path(os.getenv("NB9_CONTENT_FILE") or CONTENT_DIR / "exhibits.json")
# 换展预设（GET /exhibitions/presets、POST /exhibitions/switch 用）
PRESETS_FILE = Path(os.getenv("NB9_PRESETS_FILE") or CONTENT_DIR / "exhibition_presets.json")
# 当前启用的展览状态（后台切换展览的模型后持久化在这里，属于运行时数据，不进仓库）
ACTIVE_STATE_FILE = Path(os.getenv("NB9_ACTIVE_STATE_FILE") or DATA_DIR / "active_exhibition.json")
# 可下载的资源根目录；只能在它内部取文件
ASSET_ROOT = Path(os.getenv("NB9_ASSET_ROOT") or REPO_DIR / "assets" / "models")

# 显式指定 .env 路径，避免从不同目录启动时读不到配置
load_dotenv(BASE_DIR / ".env")

SECRET_KEY = os.getenv("JWT_SECRET", "")
if len(SECRET_KEY) < 32:
    raise RuntimeError(
        "JWT_SECRET 未配置或长度不足 32 个字符。请在 backend/.env 中设置，可参考 .env.example。"
    )

ALGORITHM = "HS256"
ACCESS_TOKEN_EXPIRE_MINUTES = int(os.getenv("ACCESS_TOKEN_EXPIRE_MINUTES", "120"))

_default_db = f"sqlite:///{(DATA_DIR / 'nb9.db').as_posix()}"
DATABASE_URL = os.getenv("DATABASE_URL") or _default_db
