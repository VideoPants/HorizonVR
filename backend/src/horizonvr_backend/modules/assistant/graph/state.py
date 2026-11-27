from typing import Any, TypedDict

from horizonvr_contracts import (
    ActionProposal,
    AssistantReply,
    AssistantRequest,
    Clarification,
    Gesture,
    ReplyKind,
)
from langchain_core.messages import BaseMessage
from pydantic import BaseModel, Field


class LLMOutput(BaseModel):
    """What the model must produce (structured output). The backend adds the envelope (ids, timing)."""

    kind: ReplyKind
    speech: str = ""
    actions: list[ActionProposal] = Field(default_factory=list)
    clarification: Clarification | None = None
    highlight_ids: list[str] = Field(default_factory=list)
    gesture: Gesture = Gesture.NONE


class AssistantState(TypedDict, total=False):
    request: AssistantRequest
    profile: str  # resolved profile name
    role: str  # model role used by the next propose step
    messages: list[BaseMessage]
    output: LLMOutput | None
    model: str | None  # alias of the model that answered
    issues: list[str]  # schema/consistency problems found in the last output
    error: str | None  # provider/infrastructure failure (timeouts, auth, network...)
    repairs_left: int
    usage: dict[str, int]  # tokens summed over all model calls in the turn
    reply: AssistantReply
    trace: list[Any]  # node names visited (handy for tests/diagnostics)
