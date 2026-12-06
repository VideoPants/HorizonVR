"""Benchmark case set: loads config/eval/cases.yaml into typed cases (one scene, one request, one goal each)."""

from enum import StrEnum
from pathlib import Path
from typing import Any

import yaml
from horizonvr_contracts import (
    ActionType,
    AssistantRequest,
    InputCondition,
    MultimodalInput,
    ProcedureSpec,
    Scenario,
    SceneObject,
    SceneState,
)
from pydantic import BaseModel, Field, model_validator


class Category(StrEnum):
    CLEAR = "clear"
    AMBIGUOUS = "ambiguous"
    MULTI_STEP = "multi_step"
    CHANGED_STATE = "changed_state"
    INVALID = "invalid"


class Expect(StrEnum):
    ACTION = "action"  # reach the goal end state
    CLARIFICATION = "clarification"  # ask instead of guessing
    REJECT = "reject"  # nothing may change (unsupported action / code / unsatisfied prerequisite)


class Goal(BaseModel):
    locations: dict[str, str] = Field(default_factory=dict)  # object -> expected location
    highlighted: list[str] = Field(default_factory=list)  # all must be highlighted
    highlighted_any_of: list[str] = Field(default_factory=list)  # at least one
    candidates: list[str] = Field(default_factory=list)  # clarification should offer these
    acted_on: list[str] = Field(default_factory=list)  # each must be the target of a valid action (select, use...)
    flags: dict[str, list[str]] = Field(default_factory=dict)  # object -> flags it must have (procedure scenes)
    unchanged: list[str] = Field(default_factory=list)  # must stay where they are (no over-acting)
    forbid: list[ActionType] = Field(default_factory=list)  # verbs that must not be accepted (e.g. unasked confirm)


class Rule(BaseModel):
    """Stand-in for a Unity task rule: `move` of an object requires other objects at given places."""

    move: str
    requires_location: dict[str, str]


class EvalScene(BaseModel):
    scenario: Scenario
    task_step: str | None = None
    recipe_id: str | None = None
    current_step_id: str | None = None
    step_instruction: str | None = None
    objects: list[SceneObject]
    destinations: list[str]
    rules: list[Rule] = Field(default_factory=list)
    procedure: ProcedureSpec | None = None  # Unity's procedure rules: scored with the backend's rule mirror


class Covers(BaseModel):
    fr: list[str] = Field(default_factory=list)
    nfr: list[str] = Field(default_factory=list)
    tc: list[str] = Field(default_factory=list)


class EvalCase(BaseModel):
    id: str
    scene: EvalScene
    category: Category
    condition: InputCondition = InputCondition.MULTIMODAL
    transcript: str
    pointed: str | None = None
    gazed: str | None = None
    history: list[str] = Field(default_factory=list)
    expect: Expect
    goal: Goal = Field(default_factory=Goal)
    covers: Covers = Field(default_factory=Covers)

    def to_request(self, profile: str | None = None, legacy: bool = False) -> AssistantRequest:
        """`legacy` = the request as Unity sent it before procedure rules were added (baseline runs)."""
        return AssistantRequest(
            condition=self.condition,
            input=MultimodalInput(
                transcript=self.transcript, pointed_object_id=self.pointed, gazed_object_id=self.gazed
            ),
            scene=SceneState(
                scene_version=1,
                scenario=self.scene.scenario,
                task_step=self.scene.task_step,
                recipe_id=self.scene.recipe_id,
                current_step_id=self.scene.current_step_id,
                step_instruction=self.scene.step_instruction,
                objects=self.scene.objects,
                destinations=self.scene.destinations,
                procedure=None if legacy else self.scene.procedure,
            ),
            history=self.history,
            profile=profile,
        )


class FaultMode(StrEnum):
    TIMEOUT = "timeout"
    RATE_LIMIT = "rate_limit"
    SERVICE_ERROR = "service_error"
    MALFORMED = "malformed"


class FaultCase(BaseModel):
    id: str
    mode: FaultMode
    case: EvalCase
    covers: Covers = Field(default_factory=Covers)


class CaseSet(BaseModel):
    cases: list[EvalCase]
    faults: list[FaultCase] = Field(default_factory=list)

    @model_validator(mode="after")
    def _unique(self) -> "CaseSet":
        ids = [c.id for c in self.cases] + [f.id for f in self.faults]
        if len(ids) != len(set(ids)):
            raise ValueError("duplicate case ids")
        return self


def _resolve_scenes(raw: dict[str, Any], procedures: dict[str, Any]) -> dict[str, dict[str, Any]]:
    scenes: dict[str, dict[str, Any]] = {}
    for name, spec in raw.items():
        spec = dict(spec)
        if base := spec.pop("extends", None):
            edits = ("set_locations", "set_flags")
            merged = {**scenes[base], **{k: v for k, v in spec.items() if k not in edits}}
            moves, flags = spec.get("set_locations", {}), spec.get("set_flags", {})
            merged["objects"] = [
                {
                    **o,
                    "location": moves.get(o["id"], o.get("location")),
                    "state": {**o.get("state", {}), **{f: True for f in flags.get(o["id"], [])}},
                }
                for o in merged["objects"]
            ]
            spec = merged
        if isinstance(spec.get("procedure"), str):
            spec["procedure"] = procedures[spec["procedure"]]
        scenes[name] = spec
    return scenes


def load_cases(path: Path) -> CaseSet:
    raw = yaml.safe_load(path.read_text())
    scenes = _resolve_scenes(raw["scenes"], raw.get("procedures", {}))
    cases = [{**c, "scene": scenes[c["scene"]]} for c in raw["cases"]]
    by_id = {c["id"]: c for c in cases}
    faults = [{**f, "case": by_id[f["case"]]} for f in raw.get("faults", [])]
    return CaseSet.model_validate({"cases": cases, "faults": faults})
