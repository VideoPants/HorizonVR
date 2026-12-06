"""Node 5: assemble the AssistantReply. Never returns actions unless the output passed validation."""

from horizonvr_contracts import AssistantReply, ReplyKind

from horizonvr_backend.modules.assistant.graph.state import AssistantState
from horizonvr_backend.modules.assistant.nodes.errors import spoken_error

REPHRASE = "I wasn't sure what you meant. Could you say that again, or point at the object?"


def respond(state: AssistantState) -> AssistantState:
    req = state["request"]
    base = {
        "request_id": req.request_id,
        "scene_version": req.scene.scene_version,
        "profile": state.get("profile"),
        "model": state.get("model"),
    }
    if state.get("error"):
        reply = AssistantReply(**base, kind=ReplyKind.ERROR, error=state["error"], speech=spoken_error(state["error"]))
    elif state.get("issues") or state.get("output") is None:
        # Output still unusable after the repair budget: ask the user instead of guessing (NFR1/NFR2).
        from horizonvr_contracts import Clarification

        reply = AssistantReply(
            **base,
            kind=ReplyKind.CLARIFICATION,
            speech=REPHRASE,
            clarification=Clarification(question=REPHRASE),
        )
    else:
        reply = AssistantReply(**base, **state["output"].model_dump())
    return {"reply": reply, "trace": [*state.get("trace", []), "respond"]}
