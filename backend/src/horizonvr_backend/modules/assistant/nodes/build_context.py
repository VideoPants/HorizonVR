"""Node 1: build context (resolve profile, render prompt)."""

from horizonvr_backend.modules.assistant.graph.state import AssistantState
from horizonvr_backend.modules.assistant.prompts import build_messages
from horizonvr_backend.modules.llm import LLMPort, UnknownProfileError


def make_build_context(llm: LLMPort):
    def build_context(state: AssistantState) -> AssistantState:
        req = state["request"]
        try:
            profile = llm.resolve_profile(req.profile)
        except UnknownProfileError as exc:
            return {"error": f"unknown_profile:{exc.args[0]}", "trace": ["build_context"]}
        return {
            "profile": profile,
            "role": "planner",
            "messages": build_messages(req),
            "repairs_left": llm.max_repairs(profile),
            "issues": [],
            "error": None,
            "trace": ["build_context"],
        }

    return build_context
