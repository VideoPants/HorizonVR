"""Phase 4 feedback: a clear request makes the avatar act (propose actions), not tell the user to do it."""

import json

import pytest
from horizonvr_backend.modules.assistant import service
from horizonvr_backend.modules.assistant.nodes.act_intent import wants_action
from horizonvr_backend.modules.assistant.prompts.templates import SYSTEM_PROMPT
from horizonvr_backend.modules.llm import ModelHub
from horizonvr_backend.modules.llm.config import load_config
from horizonvr_contracts import AssistantRequest, ReplyKind

from tests import fakes

VEG = [
    {"id": "KT01_Tomato", "type": "vegetable", "location": "CT01_InstructionTable"},
    {"id": "KC01_Cucumber", "type": "vegetable", "location": "CT01_InstructionTable"},
    {"id": "KL01_Lettuce", "type": "vegetable", "location": "CT01_InstructionTable"},
]
GUIDANCE = json.dumps({"kind": "guidance", "speech": "Please select the cucumber yourself."})


def _act(*moves: tuple[str, str | None]) -> str:
    actions = [
        {"action": "move" if dest else "select", "target_id": t, **({"destination_id": dest} if dest else {})}
        for t, dest in moves
    ]
    return json.dumps({"kind": "action", "speech": "On it.", "actions": actions})


def _request(sample_request: dict, transcript: str, pointed: str | None = None) -> AssistantRequest:
    scene = {**sample_request["scene"], "objects": VEG, "destinations": ["KW01_Sink", "CT01_InstructionTable"]}
    return AssistantRequest(
        **{**sample_request, "scene": scene, "input": {"transcript": transcript, "pointed_object_id": pointed}}
    )


@pytest.fixture()
def hub(config_path):
    fakes.CALLS.clear()
    return ModelHub(load_config(config_path))


@pytest.mark.parametrize(
    "text",
    ["select the cucumber", "Put the tomato in the bowl", "rinse it", "do it by yourself and show me the bowl"],
)
def test_requests_want_action(text):
    assert wants_action(text)


@pytest.mark.parametrize("text", ["what should I do next?", "Can you hear me?", "how do I rinse?"])
def test_questions_do_not(text):
    assert not wants_action(text)


def test_prompt_tells_the_avatar_to_act():
    assert "ACT, DON'T INSTRUCT" in SYSTEM_PROMPT and "Never tell the user to do it" in SYSTEM_PROMPT


@pytest.mark.asyncio
async def test_guidance_for_a_request_is_repaired_into_actions(hub, sample_request):
    fakes.script("a-main", GUIDANCE, _act(("KC01_Cucumber", None)))
    final = await service.build_graph(hub).ainvoke({"request": _request(sample_request, "select the cucumber")})
    assert "act_not_instruct" in final["trace"] and "repair" in final["trace"]
    reply = final["reply"]
    assert reply.kind is ReplyKind.ACTION and reply.actions[0].target_id == "KC01_Cucumber"


@pytest.mark.asyncio
async def test_guidance_for_a_question_passes(hub, sample_request):
    fakes.script("a-main", json.dumps({"kind": "guidance", "speech": "Find the vegetables first."}))
    reply = await service.propose(_request(sample_request, "what should I do next?"), hub)
    assert reply.kind is ReplyKind.GUIDANCE and fakes.CALLS.count("a-main") == 1


@pytest.mark.asyncio
async def test_still_guidance_after_repair_is_not_turned_into_an_error(hub, sample_request):
    fakes.script("a-main", GUIDANCE)
    reply = await service.propose(_request(sample_request, "select the cucumber"), hub)
    assert reply.kind is ReplyKind.GUIDANCE and reply.speech


@pytest.mark.asyncio
async def test_rinse_them_all_is_not_ambiguous(hub, sample_request):
    fakes.script("a-main", _act(*[(v["id"], "KW01_Sink") for v in VEG]))
    reply = await service.propose(_request(sample_request, "rinse them all"), hub)
    assert reply.kind is ReplyKind.ACTION and len(reply.actions) == 3


@pytest.mark.asyncio
async def test_named_object_trims_overreach_on_the_other_vegetables(hub, sample_request):
    fakes.script("a-main", _act(*[(v["id"], "KW01_Sink") for v in VEG]))
    reply = await service.propose(_request(sample_request, "put the tomato in the sink"), hub)
    assert reply.kind is ReplyKind.ACTION and [a.target_id for a in reply.actions] == ["KT01_Tomato"]


@pytest.mark.asyncio
async def test_do_it_for_me_on_several_vegetables_is_not_a_clarification(hub, sample_request):
    fakes.script("a-main", _act(*[(v["id"], None) for v in VEG]))
    reply = await service.propose(_request(sample_request, "do it by yourself"), hub)
    assert reply.kind is ReplyKind.ACTION and len(reply.actions) == 3


@pytest.mark.asyncio
async def test_single_candidate_clarification_becomes_a_highlight(hub, sample_request):
    one = json.dumps(
        {
            "kind": "clarification",
            "speech": "Which?",
            "clarification": {"question": "Which?", "candidate_ids": ["KC01_Cucumber"]},
        }
    )
    fakes.script("a-main", one)
    reply = await service.propose(_request(sample_request, "show me the cucumber"), hub)
    assert reply.kind is ReplyKind.ACTION and reply.actions[0].action.value == "highlight"
    assert fakes.CALLS.count("a-main") == 1  # converted, no repair call
