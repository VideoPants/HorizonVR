from collections.abc import Iterator
from pathlib import Path

import pytest
import yaml
from fastapi.testclient import TestClient

from tests import fakes  # noqa: F401  (registers the `fake` provider)

FAKE_CONFIG = {
    "default_profile": "alpha",
    "providers": {
        "vendor-a": {"model_provider": "fake"},
        "vendor-b": {"model_provider": "fake"},
    },
    "models": {
        "a-main": {"provider": "vendor-a", "model": "a-main"},
        "a-backup": {"provider": "vendor-a", "model": "a-backup"},
        "b-main": {"provider": "vendor-b", "model": "b-main"},
    },
    "profiles": {
        "alpha": {"timeout_s": 5, "retries": 0, "roles": {"planner": ["a-main", "a-backup"]}},
        "beta": {"timeout_s": 5, "retries": 0, "roles": {"planner": ["b-main"]}},
    },
}


@pytest.fixture()
def config_path(tmp_path: Path) -> Path:
    p = tmp_path / "models.yaml"
    p.write_text(yaml.safe_dump(FAKE_CONFIG))
    return p


@pytest.fixture()
def client(tmp_path: Path, config_path: Path, monkeypatch: pytest.MonkeyPatch) -> Iterator[TestClient]:
    monkeypatch.setenv("HVR_DATABASE_URL", f"sqlite:///{tmp_path / 'test.db'}")
    monkeypatch.setenv("HVR_MODELS_FILE", str(config_path))
    monkeypatch.setenv("HVR_LLM_PROFILE", "alpha")
    monkeypatch.setenv("HVR_SPEECH_WARMUP", "false")  # never load real speech models in tests
    from horizonvr_backend.core.config import get_settings
    from horizonvr_backend.core.db import get_engine
    from horizonvr_backend.modules.llm import get_hub

    for f in (get_settings, get_engine, get_hub):
        f.cache_clear()
    from horizonvr_backend.app import create_app

    with TestClient(create_app()) as c:
        yield c
    for f in (get_settings, get_engine, get_hub):
        f.cache_clear()


@pytest.fixture()
def sample_request() -> dict:
    return {
        "condition": "M",
        "input": {"transcript": "put the bowl on the preparation area", "pointed_object_id": "KB01_Bowl"},
        "scene": {
            "scene_version": 3,
            "scenario": "basic_move",
            "objects": [{"id": "KB01_Bowl", "type": "bowl", "location": "CT01_InstructionTable"}],
            "destinations": ["KZ01_PreparationArea"],
        },
    }
