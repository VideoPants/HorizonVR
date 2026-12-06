"""Speech module: Whisper STT + Kokoro TTS (optional `speech` extra)."""

from importlib.util import find_spec


def availability() -> dict[str, bool]:
    return {
        "stt_whisper": find_spec("faster_whisper") is not None,
        "tts_kokoro": find_spec("kokoro") is not None,
    }
