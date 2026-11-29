"""Fault injection for TC06 / NFR2: wrap an LLMPort so the model call fails in a chosen way."""

import asyncio
from typing import Any

from langchain_core.runnables import Runnable, RunnableLambda

from horizonvr_backend.modules.evaluation.cases import FaultMode
from horizonvr_backend.modules.llm import LLMPort, OutputParsingError


class InjectedRateLimit(Exception):
    pass


class InjectedServiceError(Exception):
    pass


def _raise(mode: FaultMode) -> Exception:
    return {
        FaultMode.TIMEOUT: TimeoutError("injected timeout"),
        FaultMode.RATE_LIMIT: InjectedRateLimit("injected 429"),
        FaultMode.SERVICE_ERROR: InjectedServiceError("injected 5xx"),
        FaultMode.MALFORMED: OutputParsingError("injected malformed output"),
    }[mode]


class FaultyLLM:
    """Delegates profile logic to the real port; only the model call is replaced by a failure."""

    def __init__(self, inner: LLMPort, mode: FaultMode) -> None:
        self._inner, self._mode = inner, mode

    def resolve_profile(self, profile: str | None) -> str:
        return self._inner.resolve_profile(profile)

    def max_repairs(self, profile: str | None) -> int:
        return self._inner.max_repairs(profile)

    def deadline_s(self, profile: str | None) -> float:
        return self._inner.deadline_s(profile)

    def _failing(self) -> Runnable:
        async def boom(_: Any) -> Any:
            await asyncio.sleep(0)
            raise _raise(self._mode)

        return RunnableLambda(boom)

    def get_chat_model(self, role: str, profile: str | None = None) -> Runnable:
        return self._failing()

    def get_structured_model(self, role: str, schema: type, profile: str | None = None) -> Runnable:
        return self._failing()

    def get_tool_model(self, role: str, tools: Any, profile: str | None = None, tool_choice: Any = "any") -> Runnable:
        return self._failing()
