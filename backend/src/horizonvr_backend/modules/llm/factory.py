"""LangChain-backed implementation of the LLM port, driven entirely by config/models.yaml.

All provider differences live in config; `init_chat_model` maps provider ids to the right LangChain
class lazily. To support a brand-new provider type, `register_provider()` one builder function.
"""

import asyncio
import os
from collections.abc import Callable
from functools import lru_cache
from typing import Any

import structlog
from langchain_core.language_models import BaseChatModel
from langchain_core.runnables import Runnable, RunnableLambda

from horizonvr_backend.core.config import get_settings
from horizonvr_backend.modules.llm.config import LLMConfig, ModelCfg, ProviderCfg, cached_config
from horizonvr_backend.modules.llm.port import (
    NoUsableModelError,
    OutputParsingError,
    StructuredResult,
    ToolTurn,
    UnknownProfileError,
)

log = structlog.get_logger()

_USAGE_KEYS = ("input_tokens", "output_tokens", "total_tokens")
Builder = Callable[[ProviderCfg, ModelCfg], BaseChatModel]
_BUILDERS: dict[str, Builder] = {}


class MissingCredentialsError(RuntimeError):
    pass


def register_provider(model_provider: str, builder: Builder) -> None:
    """Extension point (also used by tests to plug in fake chat models)."""
    _BUILDERS[model_provider] = builder


def _default_builder(p: ProviderCfg, m: ModelCfg) -> BaseChatModel:
    from langchain.chat_models import init_chat_model

    kwargs: dict[str, Any] = {**p.params, **m.params}
    if p.base_url:
        kwargs["base_url"] = p.base_url
    if p.api_key_env:
        key = os.environ.get(p.api_key_env)
        if not key:
            raise MissingCredentialsError(f"env var {p.api_key_env} is not set")
        kwargs["api_key"] = key
    return init_chat_model(m.model, model_provider=p.model_provider, **kwargs)


def _build(cfg: LLMConfig, alias: str) -> BaseChatModel:
    m = cfg.models[alias]
    p = cfg.providers[m.provider]
    return _BUILDERS.get(p.model_provider, _default_builder)(p, m)


def _with_deadline(inner: Runnable, seconds: float) -> Runnable:
    async def run(value: Any, config: Any = None) -> Any:
        async with asyncio.timeout(seconds):
            return await inner.ainvoke(value, config)

    return RunnableLambda(run)


class ModelHub:
    """Implements `LLMPort`. Stateless apart from the loaded config."""

    def __init__(self, cfg: LLMConfig, active_profile: str | None = None, *, allow_disabled: bool = False) -> None:
        self.cfg = cfg
        self.active_profile = active_profile
        self.allow_disabled = allow_disabled  # evaluation runner may name disabled profiles explicitly

    # --- port ---
    def profile_names(self) -> list[str]:
        return sorted(self.cfg.profiles)

    def enabled_profile_names(self) -> list[str]:
        return sorted(n for n, p in self.cfg.profiles.items() if p.enabled)

    def resolve_profile(self, profile: str | None) -> str:
        name = profile or self.active_profile or self.cfg.default_profile
        if name not in self.cfg.profiles:
            raise UnknownProfileError(name)
        if profile and not self.cfg.profiles[name].enabled and not self.allow_disabled:
            raise UnknownProfileError(name)  # per-request override of a disabled profile is refused
        return name

    def deadline_s(self, profile: str | None) -> float:
        return self.cfg.profiles[self.resolve_profile(profile)].deadline_s

    def max_repairs(self, profile: str | None) -> int:
        return self.cfg.profiles[self.resolve_profile(profile)].max_repairs

    def get_chat_model(self, role: str, profile: str | None = None) -> Runnable:
        return self._chain(role, profile, schema=None)

    def get_structured_model(self, role: str, schema: type, profile: str | None = None) -> Runnable:
        return self._chain(role, profile, schema=schema)

    def get_tool_model(
        self, role: str, tools: list[Any], profile: str | None = None, tool_choice: str | None = "any"
    ) -> Runnable:
        return self._chain(role, profile, schema=None, tools=(tools, tool_choice))

    # --- internals ---
    def _chain(self, role: str, profile: str | None, schema: type | None, tools: tuple | None = None) -> Runnable:
        pname = self.resolve_profile(profile)
        prof = self.cfg.profiles[pname]
        aliases = prof.roles.get(role) or prof.roles["planner"]
        links: list[Runnable] = []
        for i, alias in enumerate(aliases):
            try:
                model = _build(self.cfg, alias)
            except MissingCredentialsError as exc:
                log.warning("llm_model_skipped", profile=pname, model=alias, reason=str(exc))
                continue
            if tools is not None:
                strict = i < len(aliases) - 1  # earlier links: no tool call -> try the next model
                links.append(self._wrap_tools(model, alias, tools, prof.timeout_s, prof.retries, strict))
                continue
            links.append(self._wrap(model, alias, schema, prof.timeout_s, prof.retries))
        if not links:
            raise NoUsableModelError(f"profile {pname!r} role {role!r}: no model could be built")
        return links[0].with_fallbacks(links[1:]) if len(links) > 1 else links[0]

    def _wrap_tools(
        self, model: BaseChatModel, alias: str, tools: tuple, timeout_s: float, retries: int, strict: bool = False
    ) -> Runnable:
        specs, choice = tools
        runnable: Runnable = model.bind_tools(specs, tool_choice=choice) if choice else model.bind_tools(specs)
        runnable = _with_deadline(runnable, timeout_s)
        if retries > 0:
            runnable = runnable.with_retry(stop_after_attempt=retries + 1, wait_exponential_jitter=False)

        def tag(msg: Any) -> ToolTurn:
            if strict and choice == "any" and not getattr(msg, "tool_calls", None):  # broken tool use -> next model
                raise OutputParsingError(f"{alias}: no tool call in reply")  # (the last model's reply is kept and
            # repaired/retried by the agent node instead of failing the turn)
            meta = getattr(msg, "usage_metadata", None) or {}
            usage = {k: int(v) for k, v in meta.items() if k in _USAGE_KEYS and isinstance(v, int)}
            return ToolTurn(message=msg, model=alias, usage=usage)

        return runnable | RunnableLambda(tag)

    def _wrap(self, model: BaseChatModel, alias: str, schema: type | None, timeout_s: float, retries: int) -> Runnable:
        runnable: Runnable = model
        if schema is not None:
            runnable = model.with_structured_output(schema, include_raw=True, **self.cfg.models[alias].structured)
        runnable = _with_deadline(runnable, timeout_s)
        if retries > 0:
            runnable = runnable.with_retry(stop_after_attempt=retries + 1, wait_exponential_jitter=False)
        if schema is None:
            return runnable

        def check(out: dict[str, Any]) -> StructuredResult:
            if out.get("parsed") is None:
                raise OutputParsingError(str(out.get("parsing_error") or "no parsed output"))
            meta = getattr(out.get("raw"), "usage_metadata", None) or {}
            usage = {k: int(v) for k, v in meta.items() if k in _USAGE_KEYS and isinstance(v, int)}
            return StructuredResult(parsed=out["parsed"], model=alias, usage=usage)

        return runnable | RunnableLambda(check)


@lru_cache
def get_hub() -> ModelHub:
    s = get_settings()
    return ModelHub(cached_config(s.models_file), active_profile=s.llm_profile)
