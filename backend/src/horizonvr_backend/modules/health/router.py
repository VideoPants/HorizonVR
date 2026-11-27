from fastapi import APIRouter
from sqlalchemy import text

from horizonvr_backend.core.db import get_engine
from horizonvr_backend.modules.llm import get_hub
from horizonvr_backend.modules.speech import availability

router = APIRouter(tags=["health"])


@router.get("/health")
def health() -> dict[str, object]:
    try:
        with get_engine().connect() as conn:
            conn.execute(text("SELECT 1"))
        db = "ok"
    except Exception as exc:  # report, don't crash (NFR2)
        db = f"error: {exc.__class__.__name__}"
    hub = get_hub()
    return {
        "status": "ok",
        "database": db,
        "llm_profile": hub.resolve_profile(None),
        "llm_profiles": hub.profile_names(),
        "llm_profiles_enabled": hub.enabled_profile_names(),
        "speech": availability(),
    }
