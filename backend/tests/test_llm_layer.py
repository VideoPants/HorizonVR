import ast
from pathlib import Path

import pytest
from horizonvr_backend.modules.llm import ModelHub
from horizonvr_backend.modules.llm.config import LLMConfig, load_config

REPO = Path(__file__).resolve().parents[2]
SRC = REPO / "backend" / "src" / "horizonvr_backend"
KEY_ENVS = ["OPENROUTER_API_KEY", "OPENCODE_API_KEY", "GEMINI_API_KEY", "ANTHROPIC_API_KEY"]


def test_shipped_config_is_valid():
    cfg = load_config(REPO / "config" / "models.yaml")
    assert cfg.default_profile in cfg.profiles


ALL_PROFILES = [
    "openrouter", "openrouter-free", "qwen-local", "gemma-local", "qwen-lmstudio", "gemma-lmstudio",
    "gemini", "claude", "opencode-zen", "local-smoke", "production-chain",
]  # fmt: skip


@pytest.mark.parametrize("profile", ALL_PROFILES)
def test_every_shipped_profile_builds_real_langchain_models(profile, monkeypatch):
    """No network: only constructs the provider chat classes from config (dummy keys)."""
    for k in KEY_ENVS:
        monkeypatch.setenv(k, "dummy-key")
    cfg = load_config(REPO / "config" / "models.yaml")
    hub = ModelHub(cfg, active_profile=profile)
    assert hub.get_chat_model("planner") is not None


def test_missing_key_primary_is_skipped_not_fatal(monkeypatch):
    monkeypatch.delenv("OPENROUTER_API_KEY", raising=False)
    monkeypatch.setenv("ANTHROPIC_API_KEY", "dummy")
    monkeypatch.setenv("GEMINI_API_KEY", "dummy")
    cfg = load_config(REPO / "config" / "models.yaml")
    assert ModelHub(cfg, active_profile="production-chain").get_chat_model("planner") is not None


def test_no_usable_model_raises(monkeypatch):
    from horizonvr_backend.modules.llm import NoUsableModelError

    monkeypatch.delenv("ANTHROPIC_API_KEY", raising=False)
    hub = ModelHub(load_config(REPO / "config" / "models.yaml"), active_profile="claude")
    with pytest.raises(NoUsableModelError):
        hub.get_chat_model("planner")


def test_config_rejects_dangling_references():
    with pytest.raises(ValueError):
        LLMConfig.model_validate(
            {
                "default_profile": "p",
                "providers": {},
                "models": {"m": {"provider": "ghost", "model": "x"}},
                "profiles": {"p": {"roles": {"planner": ["m"]}}},
            }
        )


def test_no_provider_imports_outside_llm_factory():
    """Business modules must not import provider SDKs/packages (that is what keeps swaps config-only)."""
    banned = (
        "langchain_openai", "langchain_ollama", "langchain_anthropic", "langchain_google",
        "openai", "anthropic", "ollama", "litellm",
    )  # fmt: skip
    offenders = []
    for path in SRC.rglob("*.py"):
        if "modules/llm" in path.as_posix():
            continue
        for node in ast.walk(ast.parse(path.read_text())):
            names = [a.name for a in node.names] if isinstance(node, ast.Import) else []
            if isinstance(node, ast.ImportFrom) and node.module:
                names.append(node.module)
            offenders += [f"{path.name}: {n}" for n in names if n.split(".")[0] in banned]
    assert offenders == []


def test_default_is_one_openrouter_model_no_fallback():
    cfg = load_config(REPO / "config" / "models.yaml")
    prof = cfg.profiles[cfg.default_profile]
    assert cfg.default_profile == "openrouter" and prof.enabled
    assert prof.roles["planner"] == ["or-gpt4o-mini"]  # single model: no silent switch to another model
    assert prof.deadline_s <= 10 and prof.timeout_s < prof.deadline_s  # D3: error feedback within 10 s
    assert cfg.eval_profiles() == ["openrouter"]
    assert all(not p.enabled for n, p in cfg.profiles.items() if n != "openrouter")


def test_disabled_profile_refused_per_request_but_allowed_for_eval():
    from horizonvr_backend.modules.llm import UnknownProfileError

    cfg = load_config(REPO / "config" / "models.yaml")
    with pytest.raises(UnknownProfileError):
        ModelHub(cfg).resolve_profile("qwen-local")
    assert ModelHub(cfg, allow_disabled=True).resolve_profile("qwen-local") == "qwen-local"


def test_local_hosts_come_from_env(monkeypatch, tmp_path):
    monkeypatch.setenv("OLLAMA_BASE_URL", "http://gpu-pc.lan:11434")
    monkeypatch.setenv("LMSTUDIO_BASE_URL", "http://gpu-pc.lan:1234/v1")
    cfg = load_config(REPO / "config" / "models.yaml")
    assert cfg.providers["ollama"].base_url == "http://gpu-pc.lan:11434"
    assert cfg.providers["lmstudio"].base_url == "http://gpu-pc.lan:1234/v1"
    monkeypatch.delenv("OLLAMA_BASE_URL")
    assert load_config(REPO / "config" / "models.yaml").providers["ollama"].base_url == "http://localhost:11434"
