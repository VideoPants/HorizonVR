"""Assistant use case: run one turn of the LangGraph flow, enforce the turn deadline, time it."""

import asyncio
import time
from dataclasses import dataclass, field

import structlog
from horizonvr_contracts import AssistantReply, AssistantRequest, ReplyKind

from horizonvr_backend.core.config import get_settings
from horizonvr_backend.modules.assistant.agent import build_agent_graph
from horizonvr_backend.modules.assistant.graph import build_graph
from horizonvr_backend.modules.assistant.nodes.errors import spoken_error
from horizonvr_backend.modules.llm import LLMPort, UnknownProfileError, get_hub

log = structlog.get_logger(__name__)


@dataclass
class TurnResult:
    """A reply plus what the evaluation pipeline needs to score it (Report 2 Table 13)."""

    reply: AssistantReply
    trace: list[str] = field(default_factory=list)
    issues: list[str] = field(default_factory=list)  # validation problems left in the final output
    usage: dict[str, int] = field(default_factory=dict)

    @property
    def repairs(self) -> int:
        return self.trace.count("repair")

    @property
    def first_pass_valid(self) -> bool:
        """Valid-JSON action rate numerator: right schema + approved actions/IDs on the first try."""
        return self.reply.kind is not ReplyKind.ERROR and self.repairs == 0 and not self.issues

    @property
    def final_valid(self) -> bool:
        return self.reply.kind is not ReplyKind.ERROR and not self.issues


def graph_for(llm: LLMPort, agent: str | None = None):
    """The assistant flow: the tool-calling agent (default) or the earlier structured graph (A/B evals)."""
    kind = agent or get_settings().assistant_agent
    return build_graph(llm) if kind == "structured" else build_agent_graph(llm)


async def run_turn(req: AssistantRequest, llm: LLMPort | None = None, agent: str | None = None) -> TurnResult:
    llm = llm or get_hub()
    start = time.perf_counter()
    try:
        deadline: float | None = llm.deadline_s(req.profile)
    except UnknownProfileError:
        deadline = None  # the graph reports unknown_profile itself
    try:
        async with asyncio.timeout(deadline):
            final = await graph_for(llm, agent).ainvoke({"request": req})
        result = TurnResult(
            reply=final["reply"],
            trace=list(final.get("trace", [])),
            issues=list(final.get("issues") or []),
            usage=dict(final.get("usage") or {}),
        )
    except TimeoutError:
        reply = AssistantReply(
            request_id=req.request_id,
            scene_version=req.scene.scene_version,
            kind=ReplyKind.ERROR,
            error="deadline_exceeded",
            speech=spoken_error("deadline_exceeded"),
            profile=req.profile,
        )
        result = TurnResult(reply=reply)
    result.reply.latency_ms = round((time.perf_counter() - start) * 1000, 1)
    log.info(  # one line per turn: explains slow turns (replans, parse retries) without the DB
        "assistant_turn",
        request_id=req.request_id,
        kind=result.reply.kind.value,
        latency_ms=result.reply.latency_ms,
        model=result.reply.model,
        trace=",".join(result.trace),
        tokens=sum(result.usage.values()) if result.usage else 0,
        error=result.reply.error,
    )
    return result


async def propose(req: AssistantRequest, llm: LLMPort | None = None) -> AssistantReply:
    return (await run_turn(req, llm)).reply
