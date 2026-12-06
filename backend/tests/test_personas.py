"""Per-scenario assistant personas: data in config/personas.yaml, chosen by request key or scenario."""

from pathlib import Path

import pytest
from horizonvr_backend.core.config import REPO_ROOT
from horizonvr_backend.modules.assistant.personas import FALLBACK_KEY, load_personas, persona_for
from horizonvr_backend.modules.assistant.prompts import build_messages
from horizonvr_contracts import AssistantRequest

BOOK = load_personas(REPO_ROOT / "config" / "personas.yaml")

PC_SCENE = {
    "scene_version": 1,
    "scenario": "pc_assembly",
    "objects": [
        {"id": "PU01_CPU", "type": "cpu", "location": "PW01_Workbench"},
        {"id": "PM01_Motherboard", "type": "motherboard", "location": "PW01_Workbench"},
    ],
    "destinations": ["PM01_Motherboard", "PK01_PCCase", "PW01_Workbench"],
}


def _req(scene: dict, persona: str | None = None) -> AssistantRequest:
    return AssistantRequest(input={"transcript": "install the cpu"}, scene=scene, persona=persona)


@pytest.mark.parametrize(
    ("scenario", "key"), [("cooking", "chef"), ("pc_assembly", "pc_technician"), ("basic_move", "assistant")]
)
def test_each_scenario_has_its_own_default_persona(scenario, key):
    assert BOOK.resolve(None, scenario).key == key


def test_request_key_wins_and_unknown_keys_fall_back():
    assert BOOK.resolve("chef", "pc_assembly").key == "chef"
    assert BOOK.resolve("no_such_persona", "pc_assembly").key == "pc_technician"
    assert BOOK.resolve("no_such_persona", None).key == FALLBACK_KEY


def test_personas_differ_in_name_and_domain():
    chef, tech = BOOK.personas["chef"], BOOK.personas["pc_technician"]
    assert chef.name != tech.name
    assert "sink" in chef.domain and "motherboard" in tech.domain


def test_pc_prompt_uses_the_technician_and_keeps_the_shared_rules():
    system = build_messages(_req(PC_SCENE))[0].content
    assert "PERSONA: you are Sam" in system and "motherboard" in system
    assert "ACT, DON'T INSTRUCT" in system  # shared core is still there
    assert "rinse = move the vegetable" not in system  # no cooking rules in the PC scenario


def test_explicit_persona_key_from_unity(sample_request):
    req = AssistantRequest(**{**sample_request, "persona": "chef"})
    assert persona_for(req).key == "chef"
    assert "sink" in build_messages(req)[0].content


def test_missing_file_gives_generic_persona(tmp_path: Path):
    assert load_personas(tmp_path / "none.yaml").resolve("chef", "cooking").key == FALLBACK_KEY
