"""Typed settings from environment / .env (pydantic-settings)."""

from functools import lru_cache
from pathlib import Path

from dotenv import load_dotenv
from pydantic_settings import BaseSettings, SettingsConfigDict

REPO_ROOT = Path(__file__).resolve().parents[4]


class Settings(BaseSettings):
    model_config = SettingsConfigDict(env_prefix="HVR_", env_file=(REPO_ROOT / ".env", ".env"), extra="ignore")

    host: str = "0.0.0.0"  # Quest/Unity on the LAN must reach it (Quest Link / Air Link)
    port: int = 8000
    debug: bool = False
    log_level: str = "INFO"

    # SQLite works out of the box; docker compose provides Postgres (see .env.example).
    database_url: str = f"sqlite:///{REPO_ROOT / 'var' / 'horizonvr.db'}"

    # LLM layer: providers/models/profiles live in config/models.yaml; this env var picks the profile
    # (HVR_LLM_PROFILE=openrouter|local|lmstudio|gemini|claude|...). Unset = default_profile in the YAML.
    models_file: Path = REPO_ROOT / "config" / "models.yaml"
    llm_profile: str | None = None
    # Assistant flow: "tools" = LangGraph tool-calling agent (action-first, plans prerequisites); "structured" = the
    # earlier single structured-output graph (kept for A/B evaluation).
    assistant_agent: str = "tools"
    # Assistant personas (who the avatar is, how a scenario's steps map to actions): data, provider-agnostic.
    personas_file: Path = REPO_ROOT / "config" / "personas.yaml"

    whisper_model: str = "base.en"  # ~3x faster than small.en on CPU for short commands; small.en on GPU
    whisper_device: str = "auto"
    whisper_compute_type: str = "int8"  # fastest on CPU; "float16" on the RTX PC
    whisper_beam_size: int = 1  # greedy: short commands don't need beam search, ~2x faster
    speech_warmup: bool = True  # load Whisper + Kokoro at startup so the first turn isn't 20 s
    kokoro_voice: str = "af_heart"


@lru_cache
def get_settings() -> Settings:
    # Export .env into os.environ (without overriding real env vars) so provider API keys such as
    # OPENROUTER_API_KEY are visible to the LLM layer. Keys are never logged or stored in Settings.
    load_dotenv(REPO_ROOT / ".env", override=False)
    return Settings()
