from fastapi import APIRouter, HTTPException, UploadFile
from fastapi.concurrency import run_in_threadpool
from fastapi.responses import Response
from pydantic import BaseModel, Field

from horizonvr_backend.modules.speech import availability

router = APIRouter(prefix="/speech", tags=["speech"])


def _require(feature: str) -> None:
    if not availability()[feature]:
        raise HTTPException(503, f"{feature} not installed: run `uv sync --extra speech --extra cpu`")


@router.post("/transcribe")
async def transcribe(audio: UploadFile) -> dict[str, object]:
    _require("stt_whisper")
    from horizonvr_backend.modules.speech.stt import transcribe as stt

    return await run_in_threadpool(stt, audio.file)


class SynthesizeRequest(BaseModel):
    text: str = Field(max_length=1000)
    voice: str | None = None


@router.post("/synthesize", response_class=Response, responses={200: {"content": {"audio/wav": {}}}})
async def synthesize(req: SynthesizeRequest) -> Response:
    _require("tts_kokoro")
    from horizonvr_backend.modules.speech.tts import synthesize as tts

    return Response(await run_in_threadpool(tts, req.text, req.voice), media_type="audio/wav")
