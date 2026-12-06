"""Assistant personas from config/personas.yaml: data-driven, provider-agnostic prompt sections."""

from functools import lru_cache
from pathlib import Path

import yaml
from horizonvr_contracts import AssistantRequest
from pydantic import BaseModel, Field

from horizonvr_backend.core.config import get_settings

FALLBACK_KEY = "assistant"


class Persona(BaseModel):
    key: str = FALLBACK_KEY
    name: str = "Assistant"
    role: str = "a friendly training assistant"
    style: str = ""
    domain: str = ""

    def prompt_section(self) -> str:
        lines = [f"PERSONA: you are {self.name}, {self.role}."]
        if self.style:
            lines.append(f"Style: {self.style}")
        if self.domain:
            lines.append(self.domain)
        return "\n".join(lines)


class PersonaBook(BaseModel):
    default_by_scenario: dict[str, str] = Field(default_factory=dict)
    personas: dict[str, Persona] = Field(default_factory=dict)

    def resolve(self, key: str | None, scenario: str | None) -> Persona:
        """Requested key, else the scenario's default, else the generic assistant."""
        for candidate in (key, self.default_by_scenario.get(scenario or ""), FALLBACK_KEY):
            if candidate and candidate in self.personas:
                return self.personas[candidate].model_copy(update={"key": candidate})
        return Persona()


def load_personas(path: Path) -> PersonaBook:
    if not path.exists():
        return PersonaBook()
    return PersonaBook.model_validate(yaml.safe_load(path.read_text()) or {})


@lru_cache
def _book(path: str) -> PersonaBook:
    return load_personas(Path(path))


def persona_for(req: AssistantRequest) -> Persona:
    return _book(str(get_settings().personas_file)).resolve(req.persona, req.scene.scenario.value)
