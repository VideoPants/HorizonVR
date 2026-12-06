"""Tool-calling agent: acts on pointing/deixis, plans prerequisite steps, replans when Unity would refuse."""

import json

import pytest
from horizonvr_backend.core.config import REPO_ROOT
from horizonvr_backend.modules.assistant import service
from horizonvr_backend.modules.assistant.agent.deixis import mentions_deixis, referent
from horizonvr_backend.modules.assistant.planning import RuleBook, World, plan_actions
from horizonvr_backend.modules.evaluation.cases import load_cases
from horizonvr_backend.modules.llm import ModelHub
from horizonvr_backend.modules.llm.config import load_config
from horizonvr_contracts import ActionProposal, AssistantRequest, ReplyKind

from tests import fakes

CASES = load_cases(REPO_ROOT / "config" / "eval" / "cases.yaml")
VEG = ["KT01_Tomato", "KC01_Cucumber", "KL01_Lettuce"]


def _req(sample_request: dict, transcript: str, pointed: str | None = None) -> AssistantRequest:
    case = next(c for c in CASES.cases if c.id == "prereq-tomato-in-bowl")  # scene K2: procedure at "identify"
    base = case.to_request("alpha").model_dump(mode="json")
    base["input"] = {"transcript": transcript, "pointed_object_id": pointed}
    return AssistantRequest(**base)


def _act(*actions: dict, speech: str = "On it.") -> str:
    return json.dumps({"kind": "action", "speech": speech, "actions": list(actions)})


@pytest.fixture()
def hub(config_path):
    fakes.CALLS.clear()
    return ModelHub(load_config(config_path))


def test_deixis_and_referent(sample_request):
    assert mentions_deixis("bring me that one") and mentions_deixis("the one I'm pointing at")
    assert not mentions_deixis("put the bowl on the table")
    req = _req(sample_request, "bring that to the sink", pointed="KT01_Tomato")
    assert referent(req)[0] == "KT01_Tomato"


def test_planner_adds_prerequisite_steps(sample_request):
    req = _req(sample_request, "put the tomato in the bowl")
    rules = RuleBook(req.scene.procedure, req.scene)
    ask = [ActionProposal(action="move", target_id="KT01_Tomato", destination_id="KB01_Bowl")]
    far = plan_actions(ask, rules, World.from_scene(req.scene))
    assert not far.ok and far.too_far == ["identify", "bowl_ready"]  # never jumps several steps by default
    plan = plan_actions(ask, rules, World.from_scene(req.scene), max_steps_ahead=3)
    assert plan.ok and plan.actions[-1] == ask[0]
    moved = [(a.action.value, a.target_id, a.destination_id) for a in plan.actions]
    assert ("move", "KT01_Tomato", "KW01_Sink") in moved
    assert {t for v, t, _ in moved if v == "select"} == set(VEG)  # identify step done first


def test_planner_fills_only_the_current_step(sample_request):
    req = _req(sample_request, "bring the lettuce to the sink")
    rules = RuleBook(req.scene.procedure, req.scene)
    ask = [ActionProposal(action="move", target_id="KL01_Lettuce", destination_id="KW01_Sink")]
    plan = plan_actions(ask, rules, World.from_scene(req.scene))
    assert plan.ok and [a.action.value for a in plan.added] == ["select"] * 3 and plan.actions[-1] == ask[0]


@pytest.mark.asyncio
async def test_plural_request_runs_after_identify(hub, sample_request):
    fakes.script("a-main", _act(*({"action": "move", "target_id": v, "destination_id": "KW01_Sink"} for v in VEG)))
    reply = await service.propose(_req(sample_request, "bring all the vegetables to the sink"), hub)
    assert reply.kind is ReplyKind.ACTION
    sink = [a.target_id for a in reply.actions if a.destination_id == "KW01_Sink"]
    assert sink == VEG and reply.actions[0].action.value == "select"


@pytest.mark.asyncio
async def test_guidance_for_a_request_is_replanned_into_action(hub, sample_request):
    fakes.script(
        "a-main",
        json.dumps({"kind": "guidance", "speech": "Find the vegetables first."}),
        _act(*({"action": "select", "target_id": v} for v in VEG)),
    )
    reply = await service.propose(_req(sample_request, "Don't tell me, do it!"), hub)
    assert reply.kind is ReplyKind.ACTION and len(reply.actions) == 3


@pytest.mark.asyncio
async def test_question_while_pointing_is_replanned(hub, sample_request):
    clar = {
        "kind": "clarification",
        "speech": "Which one?",
        "clarification": {"question": "Which one?", "candidate_ids": VEG},
    }
    fakes.script(
        "a-main", json.dumps(clar), _act({"action": "move", "target_id": "KT01_Tomato", "destination_id": "KW01_Sink"})
    )
    reply = await service.propose(_req(sample_request, "bring that one to the sink", pointed="KT01_Tomato"), hub)
    assert reply.kind is ReplyKind.ACTION
    assert reply.actions[-1].target_id == "KT01_Tomato" and reply.actions[-1].destination_id == "KW01_Sink"


@pytest.mark.asyncio
async def test_structured_graph_still_selectable(hub, sample_request):
    fakes.script("a-main", _act({"action": "select", "target_id": "KT01_Tomato"}))
    res = await service.run_turn(_req(sample_request, "select the tomato"), hub, agent="structured")
    assert res.reply.kind is ReplyKind.ACTION and "propose" in res.trace


@pytest.mark.asyncio
async def test_agent_beats_structured_graph_on_live_failure_modes():
    from tests import eval_offline

    out = await eval_offline.main()
    goal = {k: int(v.split("goal ")[1].split("/")[0]) for k, v in out.items()}
    assert goal["literal/tools"] == 26 and goal["literal/tools"] > goal["literal/structured"]
    assert goal["hesitant/tools"] >= 20 and goal["hesitant/tools"] > goal["hesitant/structured"]
