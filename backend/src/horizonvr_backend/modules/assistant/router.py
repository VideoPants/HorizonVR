from typing import Annotated

from fastapi import APIRouter, Depends
from horizonvr_contracts import AssistantReply, AssistantRequest
from sqlmodel import Session

from horizonvr_backend.core.db import get_session
from horizonvr_backend.modules.assistant.service import propose
from horizonvr_backend.modules.telemetry.repository import record_exchange

router = APIRouter(prefix="/assistant", tags=["assistant"])


@router.post("/propose", response_model=AssistantReply)
async def propose_action(req: AssistantRequest, session: Annotated[Session, Depends(get_session)]) -> AssistantReply:
    reply = await propose(req)
    record_exchange(session, req, reply)  # FR7 evaluation log
    return reply
