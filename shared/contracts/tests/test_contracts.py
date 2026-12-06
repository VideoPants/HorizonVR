from horizonvr_contracts import AssistantReply, AssistantRequest


def test_schemas_export():
    assert "scene" in AssistantRequest.model_json_schema()["properties"]
    assert "actions" in AssistantReply.model_json_schema()["properties"]


def test_history_limited_to_six_turns():
    import pytest
    from pydantic import ValidationError

    with pytest.raises(ValidationError):
        AssistantRequest(
            input={"transcript": "hi"},
            scene={"scene_version": 0, "scenario": "cooking"},
            history=["t"] * 7,
        )


def test_use_action_and_outcome_round_trip():
    from horizonvr_contracts import ActionOutcome, ActionType, ValidationReason

    o = ActionOutcome(
        action={"action": "use", "target_id": "KS01_Spoon", "destination_id": "KB01_Bowl"},
        accepted=False,
        reason="wrong_step",
    )
    assert o.action.action is ActionType.USE and o.reason is ValidationReason.WRONG_STEP
    assert ActionOutcome.model_validate_json(o.model_dump_json()) == o


def test_reply_defaults_are_backward_compatible():
    from uuid import uuid4

    r = AssistantReply(request_id=uuid4(), scene_version=0, kind="guidance")
    assert r.highlight_ids == [] and r.gesture.value == "none"


def test_scene_recipe_fields():
    from horizonvr_contracts import SceneState

    s = SceneState(
        scene_version=1,
        scenario="cooking",
        recipe_id="vegetable_bowl",
        current_step_id="rinse",
        available_recipes=[{"id": "vegetable_bowl", "name": "Vegetable bowl", "dietary_tags": ["vegan"]}],
    )
    assert s.available_recipes[0].playable is True
