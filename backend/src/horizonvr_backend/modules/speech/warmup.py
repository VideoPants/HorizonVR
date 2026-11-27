"""Load the speech models in the background at startup (first real turn would otherwise pay ~20 s)."""

import io
import logging
import threading
import wave

from horizonvr_backend.modules.speech import availability

log = logging.getLogger(__name__)


def _silence_wav(seconds: float = 0.5, rate: int = 16_000) -> io.BytesIO:
    buf = io.BytesIO()
    with wave.open(buf, "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(rate)
        w.writeframes(b"\x00\x00" * int(seconds * rate))
    buf.seek(0)
    return buf


def _run() -> None:
    try:
        avail = availability()
        if avail["stt_whisper"]:
            from horizonvr_backend.modules.speech.stt import transcribe

            transcribe(_silence_wav())
        if avail["tts_kokoro"]:
            from horizonvr_backend.modules.speech.tts import synthesize

            synthesize("Ready.")
        log.info("speech models warm")
    except Exception:  # noqa: BLE001 - warm-up is best effort
        log.exception("speech warm-up failed")


def start_warmup() -> None:
    threading.Thread(target=_run, name="speech-warmup", daemon=True).start()
