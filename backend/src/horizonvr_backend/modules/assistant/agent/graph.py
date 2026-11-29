"""LangGraph tool-calling agent for one assistant turn.

context -> agent -> tools -+-> respond              (final reply, or provider error)
             ^             |
             +-- replan <--+  (plan refused / question while pointing / guidance for a request; bounded)
`tools` checks every `act` against the procedure mirror (validator as the tool result) and adds missing
prerequisite steps itself; Unity still validates and executes the final proposal.
"""

from typing import Literal

from langgraph.graph import END, START, StateGraph

from horizonvr_backend.modules.assistant.agent import nodes
from horizonvr_backend.modules.assistant.graph.state import AssistantState
from horizonvr_backend.modules.assistant.nodes.respond import respond
from horizonvr_backend.modules.llm import LLMPort


def _after_context(state: AssistantState) -> Literal["agent", "respond"]:
    return "respond" if state.get("error") else "agent"


def _after_agent(state: AssistantState) -> Literal["tools", "respond"]:
    return "respond" if state.get("error") else "tools"


def _after_tools(state: AssistantState) -> Literal["agent", "respond"]:
    if state.get("output") is None and state.get("issues") and state.get("trace", [])[-1:] in (["repair"], ["nudge"]):
        return "agent"
    return "respond"


def build_agent_graph(llm: LLMPort):
    g = StateGraph(AssistantState)
    g.add_node("context", nodes.make_context(llm))
    g.add_node("agent", nodes.make_agent(llm))
    g.add_node("tools", nodes.tools)
    g.add_node("respond", respond)
    g.add_edge(START, "context")
    g.add_conditional_edges("context", _after_context)
    g.add_conditional_edges("agent", _after_agent)
    g.add_conditional_edges("tools", _after_tools)
    g.add_edge("respond", END)
    return g.compile()
