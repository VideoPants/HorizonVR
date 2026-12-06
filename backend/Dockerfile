# Built from repo root context (see infra/docker-compose.yml). Uses uv's official image.
FROM ghcr.io/astral-sh/uv:python3.12-bookworm-slim
WORKDIR /app
ENV UV_COMPILE_BYTECODE=1 UV_LINK_MODE=copy
COPY pyproject.toml uv.lock .python-version ./
COPY shared ./shared
COPY backend ./backend
COPY config ./config
RUN uv sync --frozen --no-dev --package horizonvr-backend
ENV PATH="/app/.venv/bin:$PATH"
WORKDIR /app/backend
CMD ["sh", "-c", "alembic upgrade head && uvicorn horizonvr_backend.app:app --host 0.0.0.0 --port 8000"]
