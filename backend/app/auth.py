"""认证路由：注册、登录、获取当前用户、退出登录。"""

import time
from collections import defaultdict

from fastapi import APIRouter, Depends, HTTPException, Response, status
from fastapi.security import HTTPAuthorizationCredentials, HTTPBearer
from sqlalchemy import select
from sqlalchemy.exc import IntegrityError
from sqlalchemy.orm import Session

from .db import get_db
from .models import User
from .schemas import LoginRequest, RegisterRequest, TokenResponse, UserOut
from .security import (
    create_access_token,
    decode_access_token,
    hash_password,
    verify_dummy_password,
    verify_password,
)

router = APIRouter(prefix="/auth", tags=["auth"])
bearer_scheme = HTTPBearer(auto_error=False)

# 简单的内存登录限流：同一用户名 5 分钟内最多失败 5 次
_MAX_FAILURES = 5
_WINDOW_SECONDS = 300
_failures: dict[str, list[float]] = defaultdict(list)


def _error(status_code: int, code: str, message: str) -> HTTPException:
    headers = {"WWW-Authenticate": "Bearer"} if status_code == 401 else None
    return HTTPException(status_code=status_code, detail={"code": code, "message": message}, headers=headers)


def _check_rate_limit(username: str) -> None:
    now = time.monotonic()
    recent = [t for t in _failures[username] if now - t < _WINDOW_SECONDS]
    _failures[username] = recent
    if len(recent) >= _MAX_FAILURES:
        retry_after = int(_WINDOW_SECONDS - (now - recent[0])) + 1
        raise _error(
            status.HTTP_429_TOO_MANY_REQUESTS,
            "TOO_MANY_ATTEMPTS",
            f"登录尝试过于频繁，请 {retry_after} 秒后再试",
        )


def _record_failure(username: str) -> None:
    _failures[username].append(time.monotonic())


def get_current_user(
    credentials: HTTPAuthorizationCredentials | None = Depends(bearer_scheme),
    db: Session = Depends(get_db),
) -> User:
    """受保护接口的统一登录校验依赖。"""
    if credentials is None or credentials.scheme.lower() != "bearer" or not credentials.credentials:
        raise _error(status.HTTP_401_UNAUTHORIZED, "TOKEN_MISSING", "未登录或登录已过期")

    user_id = decode_access_token(credentials.credentials)
    if user_id is None:
        raise _error(status.HTTP_401_UNAUTHORIZED, "TOKEN_INVALID", "登录已过期，请重新登录")

    user = db.get(User, user_id)
    if user is None:
        raise _error(status.HTTP_401_UNAUTHORIZED, "TOKEN_INVALID", "登录已过期，请重新登录")
    return user


@router.post("/register", response_model=UserOut, status_code=status.HTTP_201_CREATED)
def register(payload: RegisterRequest, db: Session = Depends(get_db)) -> User:
    """创建账号：只保存密码哈希，响应不包含任何密码字段。"""
    existing = db.scalar(select(User).where(User.username == payload.username))
    if existing is not None:
        raise _error(status.HTTP_409_CONFLICT, "USERNAME_EXISTS", "用户名已存在")

    user = User(username=payload.username, password_hash=hash_password(payload.password))
    db.add(user)
    try:
        db.commit()
    except IntegrityError:
        # 并发注册时依赖数据库唯一索引兜底
        db.rollback()
        raise _error(status.HTTP_409_CONFLICT, "USERNAME_EXISTS", "用户名已存在")
    db.refresh(user)
    return user


@router.post("/login", response_model=TokenResponse)
def login(payload: LoginRequest, db: Session = Depends(get_db)) -> TokenResponse:
    """校验账号密码，通过后签发 JWT 访问令牌。"""
    _check_rate_limit(payload.username)

    user = db.scalar(select(User).where(User.username == payload.username))
    if user is None:
        verify_dummy_password(payload.password)
        _record_failure(payload.username)
        raise _error(status.HTTP_401_UNAUTHORIZED, "INVALID_CREDENTIALS", "用户名或密码错误")

    if not verify_password(payload.password, user.password_hash):
        _record_failure(payload.username)
        raise _error(status.HTTP_401_UNAUTHORIZED, "INVALID_CREDENTIALS", "用户名或密码错误")

    _failures.pop(payload.username, None)
    token, expires_in = create_access_token(user.id)
    return TokenResponse(token=token, expires_in=expires_in, user=UserOut.model_validate(user))


@router.get("/me", response_model=UserOut)
def me(current_user: User = Depends(get_current_user)) -> User:
    """校验令牌是否仍有效，并返回当前用户信息（供客户端启动时自动登录校验）。"""
    return current_user


@router.post("/logout", status_code=status.HTTP_204_NO_CONTENT)
def logout(current_user: User = Depends(get_current_user)) -> Response:
    """JWT 无状态，服务端无需操作；客户端收到成功后删除本地令牌即可。"""
    return Response(status_code=status.HTTP_204_NO_CONTENT)
