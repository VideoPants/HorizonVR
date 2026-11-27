"""Text-to-speech with Kokoro-82M; returns 24 kHz mono WAV bytes."""

import io
from functools import lru_cache
from typing import Any

from horizonvr_backend.core.config import get_settings

SAMPLE_RATE = 24_000


@lru_cache
def _pipeline() -> Any:
    from kokoro import KPipeline

    return KPipeline(lang_code="a")  # American English


def synthesize(text: str, voice: str | None = None) -> bytes:
    import numpy as np
    import soundfile as sf

    chunks = [audio for _, _, audio in _pipeline()(text, voice=voice or get_settings().kokoro_voice)]
    buf = io.BytesIO()
    sf.write(buf, np.concatenate(chunks) if chunks else np.zeros(1), SAMPLE_RATE, format="WAV")
    return buf.getvalue()
