"""Regression tests for the live DeepSeek failures: cut-off tool JSON, over-acting, undo/reset, no-op moves."""

from horizonvr_backend.core.config import REPO_ROOT
from horizonvr_backend.modules.assistant.agent import scope
from horizonvr_backend.modules.assistant.agent.nodes import recover_tool_calls
from horizonvr_backend.modules.assistant.planning import RuleBook, World, reset_actions
from horizonvr_backend.modules.evaluation.cases import load_cases
from horizonvr_contracts import ActionProposal, ActionType, AssistantRequest
from langchain_core.messages import AIMessage

CASES = load_cases(REPO_ROOT / "config" / "eval" / "cases.yaml")


def _req(case_id: str, transcript: str | None = None) -> AssistantRequest:
    case = next(c for c in CASES.cases if c.id == case_id)
    req = case.to_request("alpha")
    if transcript:
        req = req.model_copy(update={"input": req.input.model_copy(update={"transcript": transcript})})
    return req


def _move(t: str, d: str) -> ActionProposal:
    return ActionProposal(action=ActionType.MOVE, target_id=t, destination_id=d)


def test_cut_off_tool_json_is_recovered():
    msg = AIMessage(
        content="",
        invalid_tool_calls=[
            {
                "name": "act",
                "id": "c1",
                "error": "bad json",
                "args": (
                    '{"say": "On it.", "actions": [{"action": "move", "target_id": "KS01_Spoon", '
                    '"destination_id": "KW01_Sink"'
                ),
            }
        ],
    )
    fixed = recover_tool_calls(msg)
    assert fixed.tool_calls[0]["name"] == "act"
    assert fixed.tool_calls[0]["args"]["actions"][0]["target_id"] == "KS01_Spoon"


def test_only_named_objects_are_moved():
    req = _req("real-gpu-still-there")
    acts = [_move("PG01_GPU", "PM01_Motherboard"), _move("PD01_SSD", "PM01_Motherboard")]
    assert [a.target_id for a in scope.extra_objects(acts, req)] == ["PD01_SSD"]
    assert scope.extra_objects(acts[:1], req) == []


def test_unasked_confirm_is_caught():
    req = _req("real-talking-about-gpu")
    assert scope.unasked_confirm([ActionProposal(action=ActionType.CONFIRM, target_id="PG01_GPU")], req)
    assert not scope.unasked_confirm(
        [ActionProposal(action=ActionType.CONFIRM, target_id="PG01_GPU")],
        _req("real-talking-about-gpu", "I'm done, confirm it."),
    )


def test_fine_adjustments_and_later_steps_are_answered():
    assert scope.fine_adjustment("can you move it a little bit?")
    assert scope.only_later(_req("real-bring-motherboard"))


def test_disassemble_takes_contents_out_before_the_board():
    req = _req("real-disassemble")
    first = {o.id: "PW01_Workbench" for o in req.scene.objects if o.id.startswith("P") and o.id[1] != "W"}
    order = [a.target_id for a in reset_actions(req, first)]
    assert order.index("PU01_CPU") < order.index("PM01_Motherboard")
    assert all(a.destination_id == "PW01_Workbench" for a in reset_actions(req, first))


def test_moving_to_current_place_is_refused():
    req = _req("real-power-supply")
    rules, world = RuleBook(req.scene.procedure, req.scene), World.from_scene(req.scene)
    here = next(o for o in req.scene.objects if o.id == "PS01_PowerSupply").location
    assert not rules.check(_move("PS01_PowerSupply", here), world).ok
