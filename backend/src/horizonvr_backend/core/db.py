"""Database engine/session (SQLModel). Schema changes go through Alembic migrations."""

from collections.abc import Iterator
from functools import lru_cache
from pathlib import Path

from sqlalchemy.engine import Engine
from sqlmodel import Session, SQLModel, create_engine

from horizonvr_backend.core.config import get_settings


@lru_cache
def get_engine() -> Engine:
    url = get_settings().database_url
    if url.startswith("sqlite:///"):
        Path(url.removeprefix("sqlite:///")).parent.mkdir(parents=True, exist_ok=True)
    connect_args = {"connect_timeout": 5} if url.startswith("postgresql") else {}
    return create_engine(url, pool_pre_ping=True, connect_args=connect_args)


def init_db() -> None:
    """Dev convenience for SQLite; production/Postgres uses `alembic upgrade head`."""
    import horizonvr_backend.modules.evaluation.models  # noqa: F401  (register tables)
    import horizonvr_backend.modules.telemetry.models  # noqa: F401

    if get_settings().database_url.startswith("sqlite"):
        SQLModel.metadata.create_all(get_engine())


def get_session() -> Iterator[Session]:
    with Session(get_engine()) as session:
        yield session
