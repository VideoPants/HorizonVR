from typing import Annotated, Any
from uuid import UUID

from fastapi import APIRouter, Depends, Query
from pydantic import BaseModel, Field
from sqlmodel import Session

from horizonvr_backend.core.db import get_session
from horizonvr_backend.modules.telemetry import repository
from horizonvr_backend.modules.telemetry.models import Event

router = APIRouter(prefix="/telemetry", tags=["telemetry"])
SessionDep = Annotated[Session, Depends(get_session)]


class EventIn(BaseModel):
    type: str = Field(examples=["action_rejected"])
    request_id: UUID | None = None
    session_id: str | None = None
    payload: dict[str, Any] = Field(default_factory=dict)


@router.post("/events", response_model=Event, status_code=201)
def create_event(body: EventIn, session: SessionDep) -> Event:
    return repository.add_event(session, Event(**body.model_dump()))


@router.get("/events", response_model=list[Event])
def get_events(session: SessionDep, limit: Annotated[int, Query(le=1000)] = 100) -> list[Event]:
    return repository.list_events(session, limit)
