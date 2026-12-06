"""FastAPI application factory. Each feature module contributes one router."""

from collections.abc import AsyncIterator
from contextlib import asynccontextmanager

from fastapi import FastAPI

from horizonvr_backend.core.config import get_settings
from horizonvr_backend.core.db import init_db
from horizonvr_backend.core.logging import configure_logging
from horizonvr_backend.modules.assistant.router import router as assistant_router
from horizonvr_backend.modules.health.router import router as health_router
from horizonvr_backend.modules.speech.router import router as speech_router
from horizonvr_backend.modules.speech.warmup import start_warmup
from horizonvr_backend.modules.telemetry.router import router as telemetry_router


@asynccontextmanager
async def lifespan(_: FastAPI) -> AsyncIterator[None]:
    configure_logging()
    init_db()
    if get_settings().speech_warmup:
        start_warmup()
    yield


def create_app() -> FastAPI:
    settings = get_settings()
    app = FastAPI(title="HorizonVR Backend", version="0.1.0", debug=settings.debug, lifespan=lifespan)
    app.include_router(health_router)
    app.include_router(assistant_router, prefix="/v1")
    app.include_router(speech_router, prefix="/v1")
    app.include_router(telemetry_router, prefix="/v1")
    return app


app = create_app()
