"""Kitchen phase 2: `use` action, highlight/gesture output, recipe step context and Unity outcomes."""

import json

import pytest
from horizonvr_backend.modules.assistant import service
from horizonvr_backend.modules.assistant.graph.state import LLMOutput
from horizonvr_backend.modules.assistant.nodes.validate import check_output
from horizonvr_backend.modules.assistant.prompts import build_messages
from horizonvr_backend.modules.llm import ModelHub
from horizonvr_backend.modules.llm.config import load_config
from horizonvr_contracts import AssistantRequest, Gesture, ReplyKind

from tests import fakes

COMBINE = {
    "kind": "action",
    "speech": "Stir the bowl with the spoon.",
    "actions": [{"action": "use", "target_id": "KS01_Spoon", "destination_id": "KB01_Bowl"}],
    "highlight_ids": ["KS01_Spoon"],
    "gesture": "point",
}


def recipe_request(sample_request: dict) -> dict:
    scene = {
        **sample_request["scene"],
        "objects": [
            {"id": "KB01_Bowl", "type": "bowl", "location": "KZ01_PreparationArea"},
            {"id": "KS01_Spoon", "type": "spoon", "location": "KZ01_PreparationArea"},
        ],
        "recipe_id": "vegetable_bowl",
        "current_step_id": "combine",
        "step_instruction": "Combine the ingredients with a spoon.",
        "completed_step_ids": ["identify", "rinse", "bowl_ready", "add_ingredients"],
    }
    outcomes = [
        {
            "action": {"action": "move", "target_id": "KT01_Tomato", "destination_id": "KB01_Bowl"},
            "accepted": False,
            "reason": "precondition_failed",
            "message": "Rinse the tomato first.",
        }
    ]
    return {**sample_request, "scene": scene, "last_outcomes": outcomes}


@pytest.fixture()
def hub(config_path):
    fakes.CALLS.clear()
    return ModelHub(load_config(config_path))


@pytest.mark.asyncio
async def test_use_action_with_highlight_and_gesture(hub, sample_request):
    fakes.script("a-main", json.dumps(COMBINE))
    reply = await service.propose(AssistantRequest(**recipe_request(sample_request)), hub)
    assert reply.kind is ReplyKind.ACTION
    assert reply.actions[0].action.value == "use"
    assert reply.highlight_ids == ["KS01_Spoon"] and reply.gesture is Gesture.POINT


def test_use_without_destination_is_flagged(sample_request):
    req = AssistantRequest(**recipe_request(sample_request))
    bad = LLMOutput(**{**COMBINE, "actions": [{"action": "use", "target_id": "KS01_Spoon"}]})
    assert any("destination_id" in i for i in check_output(bad, req))


def test_unknown_highlight_id_is_flagged(sample_request):
    req = AssistantRequest(**recipe_request(sample_request))
    bad = LLMOutput(**{**COMBINE, "highlight_ids": ["XX99_Ghost"]})
    assert any("XX99_Ghost" in i for i in check_output(bad, req))


def test_prompt_carries_step_and_outcomes(sample_request):
    msgs = build_messages(AssistantRequest(**recipe_request(sample_request)))
    human = msgs[-1].content
    assert "current_step_id" in human and "combine" in human
    assert "precondition_failed" in human
    assert "use" in msgs[0].content


def test_old_requests_still_valid(sample_request):
    """New fields are additive: a phase-1 request without them still parses."""
    req = AssistantRequest(**sample_request)
    assert req.last_outcomes == [] and req.scene.recipe_id is None
