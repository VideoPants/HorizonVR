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
    ReplyKind,
)
from horizonvr_contracts.context import (
    AssistantRequest,
    InputCondition,
    MultimodalInput,
    Scenario,
    SceneObject,
    SceneState,
)

__all__ = [
    "ActionProposal",
    "ActionType",
    "AssistantReply",
    "AssistantRequest",
    "Clarification",
    "InputCondition",
    "MultimodalInput",
    "ReplyKind",
    "Scenario",
    "SceneObject",
    "SceneState",
]

SCHEMA_VERSION = "0.1.0-draft"
