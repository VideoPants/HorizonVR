"""Shared message contracts between the Unity VR client and the AI backend.

STATUS: DRAFT v0. Field names follow Report 2 (Deliverable 3 copy), Table 16 and
FR1-FR7. The agreed action format is owned by Imaad (AI interaction/backend
planning); update these models once that format is agreed, then re-export the
JSON Schemas with `uv run horizonvr-export-schemas`.
"""

from horizonvr_contracts.actions import (
    ActionProposal,
    ActionType,
    AssistantReply,
    Clarification,
    Gesture,
    ReplyKind,
)
from horizonvr_contracts.context import (
    AssistantRequest,
    InputCondition,
    MultimodalInput,
    RecipeSummary,
    Scenario,
    SceneObject,
    SceneState,
)
from horizonvr_contracts.outcomes import ActionOutcome, ValidationReason

__all__ = [
    "ActionOutcome",
    "ActionProposal",
    "ActionType",
    "AssistantReply",
    "AssistantRequest",
    "Clarification",
    "Gesture",
    "InputCondition",
    "MultimodalInput",
    "RecipeSummary",
    "ReplyKind",
    "Scenario",
    "SceneObject",
    "SceneState",
    "ValidationReason",
]

SCHEMA_VERSION = "0.2.0-draft"
