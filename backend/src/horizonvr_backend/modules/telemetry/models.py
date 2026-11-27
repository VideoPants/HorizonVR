"""Evaluation log tables (FR7, NFR7: minimal data, no camera video)."""

from datetime import UTC, datetime
from typing import Any
from uuid import UUID

from sqlalchemy import JSON, Column
from sqlmodel import Field, SQLModel


def _now() -> datetime:
    return datetime.now(UTC)


class Exchange(SQLModel, table=True):
    """One assistant request/response pair as seen by the backend."""

    id: int | None = Field(default=None, primary_key=True)
    created_at: datetime = Field(default_factory=_now, index=True)
    request_id: UUID = Field(index=True)
    session_id: str | None = Field(default=None, index=True)
    scenario: str
    condition: str
    model: str | None = None
    scene_version: int
    transcript: str
    kind: str
    actions: list[dict[str, Any]] = Field(default_factory=list, sa_column=Column(JSON))
    error: str | None = None
    latency_ms: float | None = None


class Event(SQLModel, table=True):
    """Unity-side outcomes: validation accept/reject, corrections, task results, timings."""

    id: int | None = Field(default=None, primary_key=True)
    created_at: datetime = Field(default_factory=_now, index=True)
    request_id: UUID | None = Field(default=None, index=True)
    session_id: str | None = Field(default=None, index=True)
    type: str = Field(index=True)  # e.g. action_accepted, action_rejected, task_completed
    payload: dict[str, Any] = Field(default_factory=dict, sa_column=Column(JSON))
