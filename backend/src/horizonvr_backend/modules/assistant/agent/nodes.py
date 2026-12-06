"""LangGraph nodes of the tool-calling agent: context -> agent (LLM + tools) -> tools (plan check) -> respond."""

import json

import structlog
from langchain_core.messages import AIMessage, HumanMessage, ToolMessage
from langchain_core.utils.json import parse_partial_json

from horizonvr_backend.modules.assistant.agent.execute import NOT_UNDERSTOOD, RUNNERS, Step
from horizonvr_backend.modules.assistant.agent.prompt import build_agent_messages
from horizonvr_backend.modules.assistant.agent.tools import TOOLS
from horizonvr_backend.modules.assistant.graph.state import AssistantState
from horizonvr_backend.modules.assistant.nodes.errors import classify_llm_error
from horizonvr_backend.modules.assistant.planning import MEMORY
from horizonvr_backend.modules.llm import LLMPort, OutputParsingError, UnknownProfileError

log = structlog.get_logger(__name__)

MAX_REPLANS = 2


def make_context(llm: LLMPort):
    def context(state: AssistantState) -> AssistantState:
        req = state["request"]
        try:
            profile = llm.resolve_profile(req.profile)
        except UnknownProfileError as exc:
            return {"error": f"unknown_profile:{exc.args[0]}", "trace": ["context"]}
        MEMORY.observe(req)  # undo/reset need the layout before this turn
        return {
            "profile": profile,
            "role": "planner",
            "messages": build_agent_messages(req),
            "repairs_left": MAX_REPLANS,
            "issues": [],
            "error": None,
            "output": None,
            "trace": ["context"],
        }

    return context


PARSE_RETRIES = 1  # one more call when the reply had no usable tool call (cut-off/garbled arguments)


def recover_tool_calls(msg: AIMessage) -> AIMessage:
    """Tolerant parsing: repair cut-off tool-call JSON (seen with DeepSeek) instead of failing the turn."""
    if msg.tool_calls or not getattr(msg, "invalid_tool_calls", None):
        return msg
    fixed = []
    for bad in msg.invalid_tool_calls:
        args = bad.get("args")
        parsed = parse_partial_json(args) if isinstance(args, str) else args
        if bad.get("name") in RUNNERS and isinstance(parsed, dict):
            fixed.append({"name": bad["name"], "args": parsed, "id": bad.get("id") or "call_recovered"})
    return AIMessage(content=msg.content, tool_calls=fixed, usage_metadata=msg.usage_metadata) if fixed else msg


def _usable(msg: AIMessage) -> bool:
    text = msg.content if isinstance(msg.content, str) else json.dumps(msg.content)
    return bool(msg.tool_calls) or bool(text.strip())


def make_agent(llm: LLMPort):
    async def agent(state: AssistantState) -> AssistantState:
        trace = [*state.get("trace", []), "agent"]
        usage = dict(state.get("usage", {}))
        model = state.get("model")
        msg = AIMessage(content="")
        for attempt in range(PARSE_RETRIES + 1):
            try:
                res = await llm.get_tool_model(state["role"], TOOLS, state["profile"]).ainvoke(state["messages"])
            except Exception as exc:  # timeouts, auth, credits, network -> safe error (NFR2)
                if attempt and isinstance(exc, OutputParsingError):
                    break  # a garbled retry: answer politely below instead of an error
                return {"error": classify_llm_error(exc), "trace": trace}
            for k, v in res.usage.items():
                usage[k] = usage.get(k, 0) + v
            model = res.model
            raw = res.message
            if not isinstance(raw, AIMessage):
                raw = AIMessage(content=str(getattr(raw, "content", raw)))
            msg = recover_tool_calls(raw)
            if msg is not raw:
                trace.append("recovered_args")
            if _usable(msg):
                break
            trace.append("parse_retry")
            log.warning(
                "agent_no_tool_call", model=res.model, invalid=str(getattr(raw, "invalid_tool_calls", ""))[:300]
            )
        return {"messages": [*state["messages"], msg], "model": model, "usage": usage, "trace": trace}

    return agent


def _call(msg: AIMessage) -> tuple[str, dict, str]:
    """The tool call to run; several parallel `act` calls are merged; plain text counts as `answer`."""
    calls = [c for c in msg.tool_calls if c.get("name") in RUNNERS]
    if not calls:  # plain text (or nothing usable): speak it as an answer, never an error
        text = msg.content if isinstance(msg.content, str) else json.dumps(msg.content)
        return "answer", {"say": text.strip()[:300] or NOT_UNDERSTOOD, "_plain_text": not text.strip()}, ""
    acts = [c for c in calls if c["name"] == "act"]
    if len(acts) > 1:
        merged = {
            "actions": [a for c in acts for a in c["args"].get("actions", [])],
            "say": " ".join(c["args"].get("say", "") for c in acts).strip(),
        }
        return "act", merged, acts[0].get("id") or ""
    first = acts[0] if acts else calls[0]
    return first["name"], first.get("args") or {}, first.get("id") or ""


def _retry_label(step: Step) -> str:
    """'nudge' = a valid answer pushed towards acting; 'repair' = output that was wrong (scored as not first-pass)."""
    return "nudge" if "act_not_instruct" in step.notes else "repair"


def tools(state: AssistantState) -> AssistantState:
    trace = [*state.get("trace", []), "tools"]
    msg = state["messages"][-1]
    name, args, call_id = _call(msg)
    left = state.get("repairs_left", 0)
    step: Step = RUNNERS[name](args, state["request"], can_replan=left > 0)
    trace += [f"{name}"] + step.notes
    if step.feedback is not None:
        # Every tool call needs its ToolMessage (OpenAI-style APIs reject dangling calls); plain text gets a human turn.
        replies = [
            ToolMessage(content=step.feedback if c.get("id") == call_id else "Not run.", tool_call_id=c["id"])
            for c in msg.tool_calls
            if c.get("id")
        ] or [HumanMessage(content=step.feedback)]
        return {
            "messages": [*state["messages"], *replies],
            "repairs_left": left - 1,
            "output": None,
            "issues": [step.feedback],
            "trace": [*trace, _retry_label(step)],
        }
    if step.output is None:
        return {"output": None, "issues": ["unusable tool call"], "trace": trace}
    return {"output": step.output, "issues": [], "trace": trace}
