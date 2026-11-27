"""What Unity reports back after validating a proposal (FR3). Fed to telemetry and the next turn's context."""

from enum import StrEnum

from pydantic import BaseModel, Field

from horizonvr_contracts.actions import ActionProposal


class ValidationReason(StrEnum):
    """Why Unity refused a proposal. Mirrors HorizonVR.Actions.ValidationReason in C#."""

    UNKNOWN_ACTION = "unknown_action"
    UNKNOWN_TARGET = "unknown_target"
    NOT_ALLOWED_FOR_TARGET = "not_allowed_for_target"
    MISSING_DESTINATION = "missing_destination"
    UNKNOWN_DESTINATION = "unknown_destination"
    DESTINATION_UNAVAILABLE = "destination_unavailable"
    PRECONDITION_FAILED = "precondition_failed"
    WRONG_STEP = "wrong_step"
    STALE_SCENE_VERSION = "stale_scene_version"


class ActionOutcome(BaseModel):
    action: ActionProposal
    accepted: bool
    reason: ValidationReason | None = None
    message: str | None = Field(default=None, description="Short human-readable explanation")
