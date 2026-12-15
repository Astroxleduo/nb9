"""请求与响应数据模型（含参数校验规则）。"""

import re
from datetime import datetime

from pydantic import BaseModel, ConfigDict, field_validator, model_validator

USERNAME_RE = re.compile(r"^[A-Za-z0-9_]+$")


class Credentials(BaseModel):
    username: str
    password: str

    @field_validator("username")
    @classmethod
    def normalize_username(cls, value: str) -> str:
        value = value.strip().lower()
        if not 3 <= len(value) <= 20:
            raise ValueError("用户名长度需为 3-20 位")
        if not USERNAME_RE.fullmatch(value):
            raise ValueError("用户名只能包含字母、数字和下划线")
        return value

    @field_validator("password")
    @classmethod
    def check_password(cls, value: str) -> str:
        # 演示阶段放宽到 3 位；正式上线建议改回 8 位以上
        if not 3 <= len(value) <= 64:
            raise ValueError("密码长度需为 3-64 位")
        # bcrypt 只处理前 72 字节，超长会被静默截断，这里直接拒绝
        if len(value.encode("utf-8")) > 72:
            raise ValueError("密码过长：UTF-8 编码后不能超过 72 字节")
        return value


class RegisterRequest(Credentials):
    @model_validator(mode="after")
    def password_not_same_as_username(self) -> "RegisterRequest":
        if self.password.lower() == self.username:
            raise ValueError("密码不能与用户名相同")
        return self


class LoginRequest(Credentials):
    pass


class UserOut(BaseModel):
    model_config = ConfigDict(from_attributes=True)

    id: int
    username: str
    created_at: datetime


class TokenResponse(BaseModel):
    token: str
    token_type: str = "bearer"
    expires_in: int  # 秒
    user: UserOut
