"""What Unity sends to the backend: scene/task context plus multimodal input (FR2, FR4)."""

from enum import StrEnum
from typing import Any
from uuid import UUID, uuid4

from pydantic import BaseModel, Field

from horizonvr_contracts.outcomes import ActionOutcome
from horizonvr_contracts.procedure import ProcedureSpec


class Scenario(StrEnum):
    """Scenarios in the current scope (Report 2 Table 5; Rubik's Cube was replaced)."""

    COOKING = "cooking"
    PC_ASSEMBLY = "pc_assembly"
    BASIC_MOVE = "basic_move"  # D3 first slice: move an item between tables


class InputCondition(StrEnum):
    """Evaluation conditions. B (video baseline) never calls the assistant."""

    MULTIMODAL = "M"  # speech + pointing + headset direction
    SPEECH_ONLY = "S"  # speech + scene/task context only


class SceneObject(BaseModel):
    """One scene-graph node. `id` must be the stable Unity ID (e.g. KB01_Bowl)."""

    id: str = Field(examples=["KB01_Bowl"])
    type: str = Field(examples=["bowl"])
    location: str | None = Field(default=None, description="Containing zone/surface ID")
    state: dict[str, Any] = Field(default_factory=dict)
    relations: dict[str, list[str]] = Field(default_factory=dict)


class RecipeSummary(BaseModel):
    """A recipe the assistant may suggest (D3 UC-01: dietary needs, time limit, available items)."""

    id: str = Field(examples=["vegetable_bowl"])
    name: str
    ingredients: list[str] = Field(default_factory=list, description="Object IDs needed")
    dietary_tags: list[str] = Field(default_factory=list, examples=[["vegetarian", "vegan"]])
    minutes: int | None = None
    playable: bool = True


class SceneState(BaseModel):
    """Filtered scene branch + task progress, owned and versioned by Unity."""

    scene_version: int = Field(ge=0, description="Monotonic; lets Unity reject stale proposals")
    scenario: Scenario
    task_step: str | None = None
    objects: list[SceneObject] = Field(default_factory=list)
    destinations: list[str] = Field(default_factory=list, description="Currently available targets")
    recipe_id: str | None = Field(default=None, description="Active recipe/procedure, if any")
    current_step_id: str | None = Field(default=None, description="Derived by Unity from world state")
    step_instruction: str | None = None
    completed_step_ids: list[str] = Field(default_factory=list)
    available_recipes: list[RecipeSummary] = Field(default_factory=list)
    procedure: ProcedureSpec | None = Field(
        default=None, description="The active procedure's rules (gates, conditions, effects) for planning"
    )


class MultimodalInput(BaseModel):
    transcript: str = Field(description="Whisper transcript of the user's request")
    pointed_object_id: str | None = Field(
        default=None, description="M only: controller/mouse ray target captured while the user was speaking"
    )
    gazed_object_id: str | None = Field(default=None, description="M only: headset-direction cue (not eye tracking)")


class AssistantRequest(BaseModel):
    request_id: UUID = Field(default_factory=uuid4)
    condition: InputCondition = InputCondition.MULTIMODAL
    input: MultimodalInput
    scene: SceneState
    history: list[str] = Field(default_factory=list, max_length=6, description="Last six turns (D2 store)")
    last_outcomes: list[ActionOutcome] = Field(
        default_factory=list, max_length=8, description="Unity verdicts on the previous reply's actions"
    )
    profile: str | None = Field(
        default=None,
        description="Optional LLM profile override (see config/models.yaml); default = server env",
    )
    persona: str | None = Field(
        default=None,
        examples=["chef", "pc_technician"],
        description="Assistant persona key (config/personas.yaml); default = the scenario's persona",
    )
