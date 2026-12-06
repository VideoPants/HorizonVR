import json

import pytest
from horizonvr_backend.modules.assistant import service
from horizonvr_backend.modules.assistant.graph import build_graph
from horizonvr_backend.modules.llm import ModelHub
from horizonvr_backend.modules.llm.config import load_config
from horizonvr_contracts import AssistantRequest, ReplyKind
from langchain_core.messages import BaseMessage

from tests import fakes

GOOD = json.dumps(
    {
        "kind": "action",
        "speech": "Moving the bowl.",
        "actions": [{"action": "move", "target_id": "KB01_Bowl", "destination_id": "KZ01_PreparationArea"}],
    }
)
HALLUCINATED = GOOD.replace("KB01_Bowl", "XX99_Ghost")


@pytest.fixture()
def hub(config_path):
    fakes.CALLS.clear()
    return ModelHub(load_config(config_path))


async def run(req, hub):
    return await service.propose(AssistantRequest(**req), hub)


@pytest.mark.asyncio
async def test_happy_path(hub, sample_request):
    fakes.script("a-main", GOOD)
    reply = await run(sample_request, hub)
    assert reply.kind is ReplyKind.ACTION and reply.actions[0].target_id == "KB01_Bowl"
    assert (reply.profile, reply.model) == ("alpha", "a-main")
    assert reply.scene_version == 3 and reply.latency_ms is not None


@pytest.mark.asyncio
async def test_provider_swap_by_profile_only(hub, sample_request):
    """Same graph, same code: only the profile name changes which provider answers."""
    fakes.script("a-main", GOOD)
    fakes.script("b-main", GOOD.replace("Moving the bowl.", "From vendor B."))
    a = await run(sample_request, hub)
    b = await run({**sample_request, "profile": "beta"}, hub)
    assert (a.model, a.speech) == ("a-main", "Moving the bowl.")
    assert (b.model, b.speech, b.profile) == ("b-main", "From vendor B.", "beta")


@pytest.mark.asyncio
async def test_provider_swap_by_env_only(config_path, sample_request, monkeypatch):
    from horizonvr_backend.core.config import get_settings
    from horizonvr_backend.modules.llm import get_hub

    monkeypatch.setenv("HVR_MODELS_FILE", str(config_path))
    fakes.script("a-main", GOOD)
    fakes.script("b-main", GOOD)
    seen = []
    for profile in ("alpha", "beta"):
        monkeypatch.setenv("HVR_LLM_PROFILE", profile)
        get_settings.cache_clear()
        get_hub.cache_clear()
        seen.append((await service.propose(AssistantRequest(**sample_request))).model)
    get_settings.cache_clear()
    get_hub.cache_clear()
    assert seen == ["a-main", "b-main"]


@pytest.mark.asyncio
async def test_fallback_when_primary_fails(hub, sample_request):
    fakes.script("a-main", TimeoutError("boom"))
    fakes.script("a-backup", GOOD)
    reply = await run(sample_request, hub)
    assert reply.kind is ReplyKind.ACTION and reply.model == "a-backup"


@pytest.mark.asyncio
async def test_fallback_on_unparseable_output(hub, sample_request):
    fakes.script("a-main", "not json at all")
    fakes.script("a-backup", GOOD)
    assert (await run(sample_request, hub)).model == "a-backup"


@pytest.mark.asyncio
async def test_all_providers_down_gives_safe_error(hub, sample_request):
    fakes.script("a-main", TimeoutError())
    fakes.script("a-backup", ConnectionError())
    reply = await run(sample_request, hub)
    assert reply.kind is ReplyKind.ERROR and reply.actions == [] and reply.speech  # spoken, never an action
    assert reply.error.startswith(("llm_failure:", "llm_unavailable:"))


@pytest.mark.asyncio
async def test_hallucinated_id_triggers_repair(hub, sample_request):
    fakes.script("a-main", HALLUCINATED, GOOD)
    graph = build_graph(hub)
    final = await graph.ainvoke({"request": AssistantRequest(**sample_request)})
    assert final["trace"] == [
        "build_context", "propose", "validate", "repair", "propose", "validate", "respond",
    ]  # fmt: skip
    assert final["reply"].kind is ReplyKind.ACTION and final["reply"].actions[0].target_id == "KB01_Bowl"
    repair_msg = final["messages"][-1]
    assert isinstance(repair_msg, BaseMessage) and "XX99_Ghost" in repair_msg.content


@pytest.mark.asyncio
async def test_unrepairable_output_becomes_a_short_answer_never_actions(hub, sample_request):
    fakes.script("a-main", HALLUCINATED)  # repeats forever
    reply = await run(sample_request, hub)
    assert reply.kind in (ReplyKind.CLARIFICATION, ReplyKind.GUIDANCE) and reply.actions == []
    assert reply.speech and reply.error is None


@pytest.mark.asyncio
async def test_unknown_profile_is_safe_error(hub, sample_request):
    reply = await run({**sample_request, "profile": "nope"}, hub)
    assert reply.kind is ReplyKind.ERROR and reply.error == "unknown_profile:nope"


def test_speech_only_strips_pointing(sample_request):
    from horizonvr_backend.modules.assistant.prompts import build_messages

    sample_request["condition"] = "S"
    text = build_messages(AssistantRequest(**sample_request))[1].content
    assert '"pointed_object_id":null' in text.split("User input:")[1]


@pytest.mark.asyncio
async def test_turn_deadline_gives_error_not_hang(config_path, sample_request):
    import yaml

    from tests.conftest import FAKE_CONFIG

    cfg = yaml.safe_load(yaml.safe_dump(FAKE_CONFIG))
    cfg["providers"]["slow"] = {"model_provider": "oracle"}
    cfg["models"]["slow-m"] = {"provider": "slow", "model": "slow-m"}
    cfg["profiles"]["slowp"] = {"timeout_s": 5, "deadline_s": 0.2, "roles": {"planner": ["slow-m"]}}
    fakes.ORACLES["slow-m"] = fakes.weak
    fakes.SLOW["slow-m"] = 2.0
    from horizonvr_backend.modules.llm.config import LLMConfig

    reply = await service.propose(
        AssistantRequest(**{**sample_request, "profile": "slowp"}), ModelHub(LLMConfig.model_validate(cfg))
    )
    assert reply.kind is ReplyKind.ERROR and reply.error == "deadline_exceeded" and reply.actions == []
    assert reply.latency_ms < 1000
