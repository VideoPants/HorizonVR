"""LangGraph StateGraph for one assistant turn.

build_context -> propose -> validate -+-> respond            (ok, or provider error)
                    ^                 |
                    +----- repair <---+  (invalid output and repair budget left)
When the repair budget is exhausted, respond() turns the problem into a clarification, never an action.
"""

from typing import Literal

from langgraph.graph import END, START, StateGraph

from horizonvr_backend.modules.assistant import nodes
from horizonvr_backend.modules.assistant.graph.state import AssistantState
from horizonvr_backend.modules.llm import LLMPort


def _after_context(state: AssistantState) -> Literal["propose", "respond"]:
    return "respond" if state.get("error") else "propose"


def _after_validate(state: AssistantState) -> Literal["repair", "respond"]:
    if state.get("error"):
        return "respond"
    if state.get("issues") and state.get("repairs_left", 0) > 0:
        return "repair"
    return "respond"


def build_graph(llm: LLMPort):
    g = StateGraph(AssistantState)
    g.add_node("build_context", nodes.make_build_context(llm))
    g.add_node("propose", nodes.make_propose(llm))
    g.add_node("validate", nodes.validate)
    g.add_node("repair", nodes.repair)
    g.add_node("respond", nodes.respond)
    g.add_edge(START, "build_context")
    g.add_conditional_edges("build_context", _after_context)
    g.add_edge("propose", "validate")
    g.add_conditional_edges("validate", _after_validate)
    g.add_edge("repair", "propose")
    g.add_edge("respond", END)
    return g.compile()
