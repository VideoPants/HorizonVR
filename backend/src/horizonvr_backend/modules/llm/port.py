"""The ONLY surface business modules may use to get a model (hexagonal 'port').

Business code never imports a provider SDK or a provider-specific LangChain package.
"""

from dataclasses import dataclass, field
from typing import Any, Protocol, TypeVar

from langchain_core.runnables import Runnable
from pydantic import BaseModel

T = TypeVar("T", bound=BaseModel)


class UnknownProfileError(KeyError):
    pass


class NoUsableModelError(RuntimeError):
    """No model in the role's chain could be constructed (e.g. every API key is missing)."""


class OutputParsingError(ValueError):
    """The model answered but not in the requested schema; triggers the next fallback / a repair."""


@dataclass(frozen=True)
class StructuredResult[T: BaseModel]:
    parsed: T
    model: str  # alias from config/models.yaml of the model that actually answered
    usage: dict[str, int] = field(default_factory=dict)  # input_tokens/output_tokens/total_tokens


@dataclass(frozen=True)
class ToolTurn:
    """One tool-calling model step: the AIMessage (with `tool_calls`) and who answered."""

    message: Any
    model: str
    usage: dict[str, int] = field(default_factory=dict)


class LLMPort(Protocol):
    def resolve_profile(self, profile: str | None) -> str: ...

    def max_repairs(self, profile: str | None) -> int: ...

    def deadline_s(self, profile: str | None) -> float: ...

    def get_chat_model(self, role: str, profile: str | None = None) -> Runnable:
        """Plain chat runnable (retries + fallbacks applied)."""

    def get_structured_model(
        self, role: str, schema: type[T], profile: str | None = None
    ) -> Runnable[object, StructuredResult[T]]:
        """Runnable: messages -> StructuredResult(schema instance). Retries/fallbacks applied."""

    def get_tool_model(
        self, role: str, tools: list[Any], profile: str | None = None, tool_choice: str | None = "any"
    ) -> Runnable[object, ToolTurn]:
        """Runnable: messages -> ToolTurn. `tools` are LangChain tools / Pydantic schemas (provider-agnostic)."""
