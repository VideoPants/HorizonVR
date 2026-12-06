from horizonvr_contracts import AssistantReply, AssistantRequest
from sqlmodel import Session, col, select

from horizonvr_backend.modules.telemetry.models import Event, Exchange


def record_exchange(session: Session, req: AssistantRequest, reply: AssistantReply) -> Exchange:
    row = Exchange(
        request_id=req.request_id,
        scenario=req.scene.scenario.value,
        condition=req.condition.value,
        model=reply.model,
        scene_version=req.scene.scene_version,
        transcript=req.input.transcript,
        kind=reply.kind.value,
        actions=[a.model_dump(mode="json") for a in reply.actions],
        error=reply.error,
        latency_ms=reply.latency_ms,
    )
    session.add(row)
    session.commit()
    session.refresh(row)
    return row


def add_event(session: Session, event: Event) -> Event:
    session.add(event)
    session.commit()
    session.refresh(event)
    return event


def list_events(session: Session, limit: int = 100) -> list[Event]:
    return list(session.exec(select(Event).order_by(col(Event.id).desc()).limit(limit)))
