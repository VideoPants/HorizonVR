"""Phase 4: ambiguous references become clarifications; provider failures (402 credits) become safe spoken errors."""

import json

import pytest
from horizonvr_backend.modules.assistant import service
from horizonvr_backend.modules.assistant.nodes.errors import LLM_CREDITS, classify_llm_error
from horizonvr_backend.modules.llm import ModelHub
from horizonvr_backend.modules.llm.config import load_config
from horizonvr_contracts import AssistantRequest, Gesture, ReplyKind

from tests import fakes

SPOONS = [
    {"id": "KS01_Spoon", "type": "spoon", "location": "CT01_InstructionTable"},
    {"id": "KS02_Spoon", "type": "spoon", "location": "CT01_InstructionTable"},
    {"id": "KB01_Bowl", "type": "bowl", "location": "KZ01_PreparationArea"},
]


def _select(*ids: str) -> str:
    actions = [{"action": "select", "target_id": i} for i in ids]
    return json.dumps({"kind": "action", "speech": "Here.", "actions": actions})


def _request(sample_request: dict, transcript: str, pointed: str | None = None) -> AssistantRequest:
    scene = {**sample_request["scene"], "objects": SPOONS}
    return AssistantRequest(
        **{**sample_request, "scene": scene, "input": {"transcript": transcript, "pointed_object_id": pointed}}
    )


@pytest.fixture()
def hub(config_path):
    fakes.CALLS.clear()
    return ModelHub(load_config(config_path))


@pytest.mark.asyncio
async def test_acting_on_both_spoons_becomes_a_clarification(hub, sample_request):
    fakes.script("a-main", _select("KS01_Spoon", "KS02_Spoon"))
    reply = await service.propose(_request(sample_request, "hand me the spoon"), hub)
    assert reply.kind is ReplyKind.CLARIFICATION and not reply.actions
    assert reply.clarification.candidate_ids == ["KS01_Spoon", "KS02_Spoon"]
    assert reply.highlight_ids == ["KS01_Spoon", "KS02_Spoon"] and reply.gesture is Gesture.POINT
    assert "KS01" in reply.speech


@pytest.mark.asyncio
async def test_guessing_one_spoon_for_the_spoon_is_clarified(hub, sample_request):
    fakes.script("a-main", _select("KS02_Spoon"))
    reply = await service.propose(_request(sample_request, "select the spoon"), hub)
    assert reply.kind is ReplyKind.CLARIFICATION


@pytest.mark.asyncio
@pytest.mark.parametrize(("transcript", "pointed"), [("select KS02", None), ("select the spoon", "KS02_Spoon")])
async def test_named_or_pointed_spoon_is_not_ambiguous(hub, sample_request, transcript, pointed):
    fakes.script("a-main", _select("KS02_Spoon"))
    reply = await service.propose(_request(sample_request, transcript, pointed), hub)
    assert reply.kind is ReplyKind.ACTION and reply.actions[0].target_id == "KS02_Spoon"


class _PaymentRequired(Exception):
    status_code = 402


@pytest.mark.asyncio
async def test_out_of_credits_is_a_safe_spoken_error(hub, sample_request):
    fakes.script("a-main", _PaymentRequired("Insufficient credits"))
    fakes.script("a-backup", _PaymentRequired("Insufficient credits"))
    reply = await service.propose(_request(sample_request, "select the bowl"), hub)
    assert reply.kind is ReplyKind.ERROR and reply.error == LLM_CREDITS
    assert not reply.actions and "credits" in reply.speech


def test_error_classification():
    assert classify_llm_error(Exception("Error code: 402 - more credits are required")) == LLM_CREDITS
    assert classify_llm_error(ValueError("boom")) == "llm_failure:ValueError"
