"""Speech-to-text with faster-whisper (CTranslate2 build of OpenAI Whisper)."""

from functools import lru_cache
from typing import IO, Any

from horizonvr_backend.core.config import get_settings

# Mitigation 4 (Report 2): bias recognition toward project vocabulary.
PROJECT_VOCABULARY = (
    "CPU, GPU, RAM, SSD, PSU, motherboard, CPU cooler, backplate, bracket, M.2 slot, bowl, stove, fridge, "
    "tomato, cucumber, lettuce, spoon, sink, rinse, stir"
)


@lru_cache
def _model() -> Any:
    from faster_whisper import WhisperModel

    s = get_settings()
    return WhisperModel(s.whisper_model, device=s.whisper_device, compute_type=s.whisper_compute_type)


def transcribe(audio: IO[bytes]) -> dict[str, object]:
    segments, info = _model().transcribe(
        audio,
        vad_filter=True,
        beam_size=get_settings().whisper_beam_size,
        initial_prompt=PROJECT_VOCABULARY,
    )
    segs = list(segments)
    return {
        "text": " ".join(s.text.strip() for s in segs).strip(),
        "language": info.language,
        "avg_logprob": (sum(s.avg_logprob for s in segs) / len(segs)) if segs else None,
    }
