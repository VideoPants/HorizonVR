"""What the backend returns: a *proposal* only. Unity validates and executes (FR3, NFR1)."""

from enum import StrEnum
from typing import Any
from uuid import UUID

from pydantic import BaseModel, Field


class ActionType(StrEnum):
    """Shared action catalogue (FR5). Not all are implemented in the first build."""

    SELECT = "select"
    HIGHLIGHT = "highlight"
    MOVE = "move"
    ROTATE = "rotate"
    INSPECT = "inspect"
    HOLD = "hold"
    DEMONSTRATE = "demonstrate"
    CONFIRM = "confirm"
    USE = "use"  # apply a tool to a target, e.g. spoon -> bowl (combine); keeps the catalogue scenario-neutral


class ReplyKind(StrEnum):
    ACTION = "action"
    CLARIFICATION = "clarification"
    GUIDANCE = "guidance"
    ERROR = "error"


class Gesture(StrEnum):
    """Optional avatar body cue that accompanies the speech (embodied guidance)."""

    NONE = "none"
    POINT = "point"
    DEMONSTRATE = "demonstrate"
    NOD = "nod"


class ActionProposal(BaseModel):
    action: ActionType
    target_id: str = Field(examples=["KB01_Bowl"])
    destination_id: str | None = Field(default=None, examples=["KZ01_PreparationArea"])
    parameters: dict[str, Any] = Field(default_factory=dict)


class Clarification(BaseModel):
    question: str
    candidate_ids: list[str] = Field(default_factory=list, description="Targets to highlight")


class AssistantReply(BaseModel):
    """Envelope returned to Unity. `scene_version` echoes the request for staleness checks."""

    request_id: UUID
    scene_version: int
    kind: ReplyKind
    speech: str = Field(default="", description="Short instruction (V3 suggests <= 30 words)")
    actions: list[ActionProposal] = Field(default_factory=list)
    clarification: Clarification | None = None
    highlight_ids: list[str] = Field(default_factory=list, description="Objects Unity should highlight")
    gesture: Gesture = Gesture.NONE
    error: str | None = None
    profile: str | None = None
    model: str | None = Field(default=None, description="Model alias that produced the reply")
    latency_ms: float | None = None
