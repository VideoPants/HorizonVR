"""Declarative LLM configuration (config/models.yaml); swapping providers means editing it or an env var."""

import os
import re
from functools import lru_cache
from pathlib import Path
from typing import Any

import yaml
from pydantic import BaseModel, Field, model_validator


class ProviderCfg(BaseModel):
    """How to reach a provider. `model_provider` is a LangChain `init_chat_model` provider id
    (openai, ollama, google_genai, anthropic, ...). OpenAI-compatible servers (OpenRouter, LM Studio,
    OpenCode Zen, vLLM) all use `openai` + a `base_url`."""

    model_provider: str
    base_url: str | None = None
    api_key_env: str | None = Field(default=None, description="NAME of the env var holding the key")
    params: dict[str, Any] = Field(default_factory=dict)


class ModelCfg(BaseModel):
    provider: str
    model: str
    params: dict[str, Any] = Field(default_factory=dict, description="temperature, timeout, ...")
    structured: dict[str, Any] = Field(
        default_factory=dict, description="kwargs for with_structured_output (method, strict, ...)"
    )
    # USD per million tokens, for the Cost metric (Report 2 Table 13). Omit/0 for local models.
    price_per_mtok: dict[str, float] = Field(default_factory=dict, description="{input: x, output: y}")


class ProfileCfg(BaseModel):
    """A named deployment choice. Each role is an ordered chain: first = primary, rest = fallbacks."""

    enabled: bool = True  # disabled profiles stay declared but are not used unless explicitly named
    timeout_s: float = 8.0  # per attempt, per model
    retries: int = 0  # extra attempts per model before moving to the next fallback
    max_repairs: int = 1  # graph-level repair passes when the output is invalid
    deadline_s: float = 10.0  # hard cap for a whole turn (D3 V3: error feedback within 10 s)
    roles: dict[str, list[str]]

    @model_validator(mode="after")
    def _need_planner(self) -> "ProfileCfg":
        if not self.roles.get("planner"):
            raise ValueError("every profile needs a non-empty 'planner' role")
        return self


class EvalCfg(BaseModel):
    """Evaluation matrix (see docs/architecture/evaluation.md)."""

    cases_file: Path = Path("config/eval/cases.yaml")
    latency_target_s: float = 10.0  # D3 V3 proposal; selection rule says "meets latency target"
    profiles: list[str] | None = None  # None = every enabled profile


class LLMConfig(BaseModel):
    default_profile: str
    providers: dict[str, ProviderCfg]
    models: dict[str, ModelCfg]
    profiles: dict[str, ProfileCfg]
    eval: EvalCfg = Field(default_factory=EvalCfg)

    def eval_profiles(self) -> list[str]:
        return self.eval.profiles or [n for n, p in self.profiles.items() if p.enabled]

    @model_validator(mode="after")
    def _check_refs(self) -> "LLMConfig":
        if self.default_profile not in self.profiles:
            raise ValueError(f"default_profile {self.default_profile!r} is not a profile")
        if not self.profiles[self.default_profile].enabled:
            raise ValueError("default_profile must be enabled")
        for n in self.eval.profiles or []:
            if n not in self.profiles:
                raise ValueError(f"eval.profiles: unknown profile {n!r}")
        for alias, m in self.models.items():
            if m.provider not in self.providers:
                raise ValueError(f"model {alias!r}: unknown provider {m.provider!r}")
        for pname, p in self.profiles.items():
            for role, chain in p.roles.items():
                for alias in chain:
                    if alias not in self.models:
                        raise ValueError(f"profile {pname!r}/{role}: unknown model {alias!r}")
        return self


_ENV_REF = re.compile(r"\$\{([A-Za-z_][A-Za-z0-9_]*)(?::-([^}]*))?\}")


def expand_env(text: str) -> str:
    """Expand ${VAR} and ${VAR:-default} (hosts/ports only; secrets are referenced by NAME via api_key_env)."""
    return _ENV_REF.sub(lambda m: os.environ.get(m.group(1)) or m.group(2) or "", text)


def load_config(path: Path) -> LLMConfig:
    return LLMConfig.model_validate(yaml.safe_load(expand_env(path.read_text())))


@lru_cache
def cached_config(path: Path) -> LLMConfig:
    return load_config(path)
