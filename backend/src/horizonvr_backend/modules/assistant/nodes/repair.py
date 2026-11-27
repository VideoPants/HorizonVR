"""Node 4: one repair pass - feed the problems back to the (cheaper) `fast` role and re-propose."""

from langchain_core.messages import AIMessage, HumanMessage

from horizonvr_backend.modules.assistant.graph.state import AssistantState
from horizonvr_backend.modules.assistant.prompts import REPAIR_TEMPLATE


def repair(state: AssistantState) -> AssistantState:
    msgs = list(state["messages"])
    if (out := state.get("output")) is not None:
        msgs.append(AIMessage(content=out.model_dump_json()))
    msgs.append(HumanMessage(content=REPAIR_TEMPLATE.format(issues="\n".join(f"- {i}" for i in state["issues"]))))
    return {
        "messages": msgs,
        "role": "fast",
        "repairs_left": state["repairs_left"] - 1,
        "trace": [*state.get("trace", []), "repair"],
    }
