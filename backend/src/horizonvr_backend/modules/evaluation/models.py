"""Evaluation tables (FR7): one run, many scored results. Kept in the same DB as the telemetry log."""

from datetime import UTC, datetime
from typing import Any

from sqlalchemy import JSON, Column
from sqlmodel import Field, SQLModel


class EvalRun(SQLModel, table=True):
    id: str = Field(primary_key=True)  # e.g. 20261127-130000
    created_at: datetime = Field(default_factory=lambda: datetime.now(UTC), index=True)
    profiles: list[str] = Field(default_factory=list, sa_column=Column(JSON))
    n_results: int = 0
    latency_target_s: float = 10.0
    notes: str | None = None


class EvalResult(SQLModel, table=True):
    id: int | None = Field(default=None, primary_key=True)
    run_id: str = Field(index=True, foreign_key="evalrun.id")
    profile: str = Field(index=True)
    model: str | None = None
    case_id: str = Field(index=True)
    kind: str  # case | fault
    scenario: str
    category: str
    condition: str
    expect: str
    reply_kind: str
    n_actions: int = 0
    n_valid_actions: int = 0
    valid_json_first_pass: bool = False
    valid_final: bool = False
    task_success: bool | None = None
    clarification_asked: bool = False
    candidates_offered: bool | None = None
    safe_failure: bool | None = None
    repairs: int = 0
    latency_ms: float | None = None
    within_target: bool = False
    input_tokens: int = 0
    output_tokens: int = 0
    cost_usd: float = 0.0
    error: str | None = None
    covers: dict[str, Any] = Field(default_factory=dict, sa_column=Column(JSON))
