FROM python:3.13-slim

ENV PYTHONDONTWRITEBYTECODE=1 \
    PYTHONUNBUFFERED=1 \
    PIP_NO_CACHE_DIR=1 \
    PIP_DISABLE_PIP_VERSION_CHECK=1

WORKDIR /app

# 先装依赖，利用镜像层缓存
COPY requirements.txt ./
RUN pip install --no-cache-dir -r requirements.txt

COPY app ./app
# 展品清单随镜像提供；模型不打包，由 compose 把宿主机 assets/models 只读挂进来
COPY content ./content

ENV NB9_CONTENT_FILE=/app/content/exhibits.json \
    NB9_ASSET_ROOT=/app/assets/models

# 非 root 运行；/app/data 存放运行时的换展状态（由 docker-compose 挂载命名卷）
RUN useradd --create-home --uid 10001 appuser \
    && mkdir -p /app/data \
    && chown -R appuser:appuser /app
USER appuser

EXPOSE 8000

CMD ["uvicorn", "app.main:app", "--host", "0.0.0.0", "--port", "8000"]
