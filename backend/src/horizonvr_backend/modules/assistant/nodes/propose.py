"""Node 2: ask the model for a structured proposal (retries/fallbacks/timeouts live in the LLM layer)."""

from horizonvr_backend.modules.assistant.graph.state import AssistantState, LLMOutput
from horizonvr_backend.modules.assistant.nodes.errors import classify_llm_error
from horizonvr_backend.modules.llm import LLMPort, OutputParsingError


def make_propose(llm: LLMPort):
    async def propose(state: AssistantState) -> AssistantState:
        trace = [*state.get("trace", []), "propose"]
        try:
            chain = llm.get_structured_model(state["role"], LLMOutput, state["profile"])
            res = await chain.ainvoke(state["messages"])
        except OutputParsingError as exc:
            return {"output": None, "issues": [f"unparseable output: {exc}"], "error": None, "trace": trace}
        except Exception as exc:  # timeouts, auth, credits, network, provider errors -> safe error (NFR2)
            return {"output": None, "error": classify_llm_error(exc), "trace": trace}
        usage = {k: state.get("usage", {}).get(k, 0) + res.usage.get(k, 0) for k in res.usage}
        return {
            "output": res.parsed,
            "model": res.model,
            "issues": [],
            "error": None,
            "usage": usage,
            "trace": trace,
        }

    return propose
