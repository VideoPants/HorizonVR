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
