"""后端配置：从 backend/.env 读取密钥与令牌有效期。"""

import os
from pathlib import Path

from dotenv import load_dotenv

BASE_DIR = Path(__file__).resolve().parent.parent
DATA_DIR = BASE_DIR / "data"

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
