"""The active procedure's rules as Unity applies them (step gates, completion conditions, action effects).

Sent with each request so the backend can plan the way Unity will validate: do missing prerequisite steps
itself, in order, instead of proposing an action Unity will refuse. Unity stays authoritative (FR3, NFR1).
Mirrors HorizonVR.Scenarios (StepDefinition, ActionGate, StepCondition, ActionEffect).
"""

from enum import StrEnum

from pydantic import BaseModel, Field

from horizonvr_contracts.actions import ActionType


class ActionPatternSpec(BaseModel):
    """Matches an action by verb, target and destination. Empty target list / no destination = any."""

    action: ActionType
    target_ids: list[str] = Field(default_factory=list)
    destination_id: str | None = None


class GateSpec(BaseModel):
    """'This kind of action belongs to this step': refused (wrong_step) until the step's requirements are done."""

    pattern: ActionPatternSpec
    required_target_flag: str | None = Field(default=None, examples=["rinsed"])
    fail_message: str | None = None


class ConditionKind(StrEnum):
    IN_ZONE = "in_zone"
    HAS_FLAG = "has_flag"
    LACKS_FLAG = "lacks_flag"


class ConditionSpec(BaseModel):
    kind: ConditionKind
    object_ids: list[str] = Field(default_factory=list)
    zone_id: str | None = None
    flag: str | None = None


class StepSpec(BaseModel):
    id: str
    instruction: str = ""
    requires: list[str] = Field(default_factory=list, description="Step IDs that must be complete first")
    complete_when: list[ConditionSpec] = Field(default_factory=list)
    gates: list[GateSpec] = Field(default_factory=list)


class EffectSubject(StrEnum):
    TARGET = "target"
    DESTINATION = "destination"


class EffectSpec(BaseModel):
    """An accepted action matching `pattern` sets `flag` on its target (or destination)."""

    pattern: ActionPatternSpec
    subject: EffectSubject = EffectSubject.TARGET
    flag: str


class ProcedureSpec(BaseModel):
    id: str = Field(examples=["vegetable_bowl"])
    steps: list[StepSpec] = Field(default_factory=list)
    effects: list[EffectSpec] = Field(default_factory=list)
