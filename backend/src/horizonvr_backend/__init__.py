"""HorizonVR backend service."""


def main() -> None:
    """Console entry point: `uv run horizonvr-backend`."""
    import uvicorn

    from horizonvr_backend.core.config import get_settings

    s = get_settings()
    uvicorn.run("horizonvr_backend.app:app", host=s.host, port=s.port, reload=s.debug)
