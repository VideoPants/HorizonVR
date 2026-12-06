"""LangChain fake chat models for network-free tests, plus a `fake` provider plug-in."""

from collections.abc import Iterator
from typing import Any

from horizonvr_backend.modules.llm import register_provider
from horizonvr_backend.modules.llm.config import ModelCfg, ProviderCfg
from langchain_core.language_models.fake_chat_models import GenericFakeChatModel
from langchain_core.messages import AIMessage
from langchain_core.output_parsers import PydanticOutputParser
from langchain_core.outputs import ChatGeneration, ChatResult
from langchain_core.runnables import RunnableLambda


class FakeChat(GenericFakeChatModel):
    """Replays `replies` (JSON strings or Exceptions). Supports include_raw structured output."""

    def with_structured_output(self, schema: Any, *, include_raw: bool = False, **_: Any):
        parser = PydanticOutputParser(pydantic_object=schema)

        async def run(messages: Any) -> dict[str, Any]:
            raw = await self.ainvoke(messages)  # may raise -> provider failure
            try:
                return {"raw": raw, "parsed": parser.parse(raw.content), "parsing_error": None}
            except Exception as exc:  # noqa: BLE001
                return {"raw": raw, "parsed": None, "parsing_error": exc}

        return RunnableLambda(run)

    def bind_tools(self, tools: Any, tool_choice: Any = None, **_: Any):
        """Tool-calling agent support: the scripted reply (LLMOutput JSON) becomes the equivalent tool call."""

        async def run(messages: Any, config: Any = None) -> AIMessage:
            raw = await self.ainvoke(messages)  # may raise -> provider failure
            return as_tool_call(raw)

        return RunnableLambda(run)

    def _generate(self, messages, stop=None, run_manager=None, **kwargs):  # type: ignore[override]
        nxt = next(self.messages)
        if isinstance(nxt, Exception):
            raise nxt
        return ChatResult(generations=[ChatGeneration(message=nxt)])

    async def _agenerate(self, messages, stop=None, run_manager=None, **kwargs):  # type: ignore[override]
        return self._generate(messages, stop, run_manager, **kwargs)


def as_tool_call(raw: AIMessage) -> AIMessage:
    """{"kind": "action", ...} -> act(...); clarification -> ask(...); guidance -> answer(...); junk -> plain text."""
    import json as _json

    try:
        out = _json.loads(raw.content)
        kind = out["kind"]
    except Exception:  # noqa: BLE001
        return AIMessage(content=raw.content, usage_metadata=raw.usage_metadata)
    if kind == "action":
        name, args = (
            "act",
            {
                "actions": out.get("actions", []),
                "say": out.get("speech", ""),
                "gesture": out.get("gesture", "none"),
                "highlight_ids": out.get("highlight_ids", []),
            },
        )
    elif kind == "clarification":
        clar = out.get("clarification") or {}
        name, args = (
            "ask",
            {"question": clar.get("question") or out.get("speech", ""), "candidate_ids": clar.get("candidate_ids", [])},
        )
    else:
        name, args = "answer", {"say": out.get("speech", ""), "highlight_ids": out.get("highlight_ids", [])}
    return AIMessage(
        content="", tool_calls=[{"name": name, "args": args, "id": "call_1"}], usage_metadata=raw.usage_metadata
    )


_SCRIPTS: dict[str, list[Any]] = {}
CALLS: list[str] = []


def script(model_name: str, *replies: Any) -> None:
    _SCRIPTS[model_name] = list(replies)


def _iter(name: str) -> Iterator[Any]:
    while True:
        CALLS.append(name)
        replies = _SCRIPTS[name]
        yield replies.pop(0) if len(replies) > 1 else replies[0]


def _builder(p: ProviderCfg, m: ModelCfg) -> FakeChat:
    it = _iter(m.model)

    # FakeChat consumes AIMessage/Exception; build lazily per call through a wrapper iterator.
    class _Msgs:
        def __iter__(self):
            return self

        def __next__(self):
            r = next(it)
            return r if isinstance(r, Exception) else AIMessage(content=r)

    return FakeChat(messages=_Msgs())


register_provider("fake", _builder)


# ---- oracle models for the evaluation pipeline: answer each benchmark case without any network ----
import asyncio  # noqa: E402
import json  # noqa: E402
import re  # noqa: E402
from collections.abc import Callable  # noqa: E402

ORACLES: dict[str, Callable[[dict, dict], dict]] = {}
SLOW: dict[str, float] = {}


def _parse_prompt(text: str) -> tuple[dict, dict]:
    scene = json.loads(re.search(r"Scene \(version \d+\):\n(.*?)\n\nRecent", text, re.S).group(1))
    user = json.loads(text.split("User input:")[1].strip())
    return scene, user


class OracleChat(FakeChat):
    """Replies with ORACLES[model](scene, user_input) as JSON; adds fake token usage."""

    model_name: str = "oracle"

    def _generate(self, messages, stop=None, run_manager=None, **kwargs):  # type: ignore[override]
        prompt = next((m.content for m in messages if "Scene (version" in getattr(m, "content", "")), "")
        scene, user = _parse_prompt(prompt)  # the first request, also during a repair pass
        oracle = ORACLES[self.model_name]
        if getattr(oracle, "__code__", None) and oracle.__code__.co_argcount == 3:  # oracle(scene, user, pushed)
            text = json.dumps(oracle(scene, user, len(messages) > 2))  # >2 = a repair/replan turn
        else:
            text = json.dumps(oracle(scene, user))
        msg = AIMessage(content=text, usage_metadata={"input_tokens": 100, "output_tokens": 20, "total_tokens": 120})
        return ChatResult(generations=[ChatGeneration(message=msg)])

    async def _agenerate(self, messages, stop=None, run_manager=None, **kwargs):  # type: ignore[override]
        if delay := SLOW.get(self.model_name):
            await asyncio.sleep(delay)
        return self._generate(messages, stop, run_manager, **kwargs)


def _oracle_builder(p: ProviderCfg, m: ModelCfg) -> OracleChat:
    return OracleChat(messages=iter([]), model_name=m.model)


register_provider("oracle", _oracle_builder)


def perfect(case_by_transcript: dict[str, object]) -> Callable[[dict, dict], dict]:
    """Build the reply the case's written goal asks for (checks cases + simulator are consistent)."""

    def answer(scene: dict, user: dict) -> dict:
        case = case_by_transcript[user["transcript"]]
        g, exp = case.goal, case.expect.value
        if exp == "clarification":
            return {
                "kind": "clarification",
                "speech": "Which one?",
                "clarification": {"question": "Which one?", "candidate_ids": g.candidates},
            }
        if exp == "reject":
            return {"kind": "guidance", "speech": "I can't do that."}
        acts = [{"action": "move", "target_id": o, "destination_id": d} for o, d in g.locations.items()]
        acts += [{"action": "highlight", "target_id": h} for h in g.highlighted]
        acts += [{"action": "select", "target_id": t} for t in g.acted_on]
        acts += [{"action": "select", "target_id": t} for t, fl in g.flags.items() if "identified" in fl]
        if not acts:  # goal = "just act"
            acts.append({"action": "select", "target_id": scene["objects"][0]["id"]})
        if g.highlighted_any_of:
            acts.append({"action": "highlight", "target_id": g.highlighted_any_of[0]})
        return {"kind": "action", "speech": "Okay.", "actions": acts}

    return answer


def weak(scene: dict, user: dict) -> dict:
    """Always highlights the first object, never asks, never refuses."""
    return {
        "kind": "action",
        "speech": "Here.",
        "actions": [{"action": "highlight", "target_id": scene["objects"][0]["id"]}],
    }
