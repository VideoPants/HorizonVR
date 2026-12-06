"""Turn provider failures into stable error codes and a short line the avatar can say (NFR2: fail safe)."""

LLM_CREDITS = "llm_unavailable:credits"
LLM_AUTH = "llm_unavailable:auth"
LLM_TIMEOUT = "llm_unavailable:timeout"

SPOKEN = {
    LLM_CREDITS: "My language model is out of credits right now. You can keep going by hand.",
    LLM_AUTH: "I can't reach my language model right now. You can keep going by hand.",
    LLM_TIMEOUT: "Sorry, that took too long. Please try again.",
    "deadline_exceeded": "Sorry, that took too long. Please try again.",
}
DEFAULT_SPOKEN = "Sorry, something went wrong on my side. Please try again."


def classify_llm_error(exc: Exception) -> str:
    status = getattr(exc, "status_code", None) or getattr(getattr(exc, "response", None), "status_code", None)
    text = f"{type(exc).__name__} {exc}".lower()
    if status == 402 or "402" in text or "credit" in text or "insufficient" in text:
        return LLM_CREDITS
    if status in (401, 403) or "auth" in text or "api key" in text:
        return LLM_AUTH
    if "timeout" in text or "timed out" in text:
        return LLM_TIMEOUT
    return f"llm_failure:{type(exc).__name__}"


def spoken_error(code: str | None) -> str:
    return SPOKEN.get(code or "", DEFAULT_SPOKEN)
