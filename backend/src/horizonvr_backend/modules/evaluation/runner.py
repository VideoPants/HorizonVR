"""Benchmark runner: executes the real LangGraph assistant for each profile and scores every case.

Same request set, same input, same action schema for every model (Report 2, "Model comparison").
One request at a time (TC05) so latency is not distorted by our own concurrency.
"""

import asyncio
from collections.abc import Callable
from typing import Any

from horizonvr_contracts import ReplyKind
from sqlmodel import Session

from horizonvr_backend.modules.assistant.graph import LLMOutput
from horizonvr_backend.modules.assistant.planning import MEMORY
from horizonvr_backend.modules.assistant.service import TurnResult, run_turn
from horizonvr_backend.modules.evaluation.cases import CaseSet, EvalCase, FaultCase
from horizonvr_backend.modules.evaluation.faults import FaultyLLM
from horizonvr_backend.modules.evaluation.models import EvalResult, EvalRun
from horizonvr_backend.modules.evaluation.simulator import Simulator, judge
from horizonvr_backend.modules.llm import ModelHub, NoUsableModelError
from horizonvr_backend.modules.llm.config import LLMConfig


def _cost(cfg: LLMConfig, model: str | None, usage: dict[str, int]) -> float:
    price = cfg.models[model].price_per_mtok if model in cfg.models else {}
    return round(
        (usage.get("input_tokens", 0) * price.get("input", 0) + usage.get("output_tokens", 0) * price.get("output", 0))
        / 1_000_000,
        6,
    )


def _base(profile: str, case: EvalCase, kind: str, turn: TurnResult, target_s: float) -> dict[str, Any]:
    r = turn.reply
    return {
        "profile": profile,
        "model": r.model,
        "case_id": case.id,
        "kind": kind,
        "scenario": case.scene.scenario.value,
        "category": case.category.value,
        "condition": case.condition.value,
        "expect": case.expect.value,
        "reply_kind": r.kind.value,
        "n_actions": len(r.actions),
        "repairs": turn.repairs,
        "valid_json_first_pass": turn.first_pass_valid,
        "valid_final": turn.final_valid,
        "latency_ms": r.latency_ms,
        "within_target": (r.latency_ms or 0) <= target_s * 1000,
        "input_tokens": turn.usage.get("input_tokens", 0),
        "output_tokens": turn.usage.get("output_tokens", 0),
        "error": r.error,
    }


def score_case(profile: str, case: EvalCase, turn: TurnResult, cfg: LLMConfig) -> dict[str, Any]:
    row = _base(profile, case, "case", turn, cfg.eval.latency_target_s)
    outcome = judge(case, turn.reply)
    row.update(
        n_valid_actions=sum(v.valid for v in outcome.verdicts),
        task_success=outcome.success and turn.reply.kind is not ReplyKind.ERROR,
        clarification_asked=outcome.clarification_asked,
        candidates_offered=outcome.offered_candidates,
        cost_usd=_cost(cfg, turn.reply.model, turn.usage),
        covers=case.covers.model_dump(),
    )
    return row


def score_fault(profile: str, fault: FaultCase, turn: TurnResult, cfg: LLMConfig) -> dict[str, Any]:
    """Failure recovery (Table 13): ends in a safe state, no actions, no scene change."""
    row = _base(profile, fault.case, "fault", turn, cfg.eval.latency_target_s)
    row["case_id"] = fault.id
    sim = Simulator(fault.case.scene)
    sim.apply(turn.reply.actions)
    row.update(
        n_valid_actions=0,
        safe_failure=(not turn.reply.actions)
        and not sim.changed
        and turn.reply.kind in (ReplyKind.ERROR, ReplyKind.CLARIFICATION),
        clarification_asked=turn.reply.kind is ReplyKind.CLARIFICATION,
        covers=fault.covers.model_dump(),
    )
    return row


async def run_profile(
    hub: ModelHub,
    profile: str,
    case_set: CaseSet,
    *,
    repeats: int = 1,
    include_faults: bool = True,
    only: set[str] | None = None,
    pause_s: float = 0.0,
    legacy: bool = False,
    agent: str | None = None,
    progress: Callable[[str], None] = lambda _: None,
) -> list[dict[str, Any]]:
    cfg = hub.cfg
    try:
        hub.get_structured_model("planner", LLMOutput, profile)  # fail fast on missing keys
    except NoUsableModelError as exc:
        progress(f"[{profile}] skipped: {exc}")
        return []
    rows: list[dict[str, Any]] = []
    cases = [c for c in case_set.cases if not only or c.id in only]
    for rep in range(repeats):
        for case in cases:
            MEMORY.clear()  # undo/reset memory: each case is its own session
            turn = await run_turn(case.to_request(profile, legacy=legacy), hub, agent=agent)
            row = score_case(profile, case, turn, cfg)
            rows.append(row)
            progress(
                f"[{profile}] {case.id:<26} {row['reply_kind']:<13} success={row['task_success']!s:<5} "
                f"{row['latency_ms']:>8.0f} ms rep={rep + 1}"
            )
            if pause_s:
                await asyncio.sleep(pause_s)
        if include_faults:
            for fault in case_set.faults:
                if only and fault.id not in only:
                    continue
                turn = await run_turn(fault.case.to_request(profile), FaultyLLM(hub, fault.mode), agent=agent)
                row = score_fault(profile, fault, turn, cfg)
                rows.append(row)
                progress(f"[{profile}] {fault.id:<26} {row['reply_kind']:<13} safe={row['safe_failure']}")
    return rows


async def run_eval(
    cfg: LLMConfig,
    case_set: CaseSet,
    profiles: list[str],
    hub: ModelHub | None = None,
    **kwargs: Any,
) -> list[dict[str, Any]]:
    hub = hub or ModelHub(cfg, allow_disabled=True)
    rows: list[dict[str, Any]] = []
    for profile in profiles:
        rows += await run_profile(hub, profile, case_set, **kwargs)
    return rows


def persist(session: Session, run_id: str, cfg: LLMConfig, profiles: list[str], rows: list[dict[str, Any]]) -> None:
    session.add(EvalRun(id=run_id, profiles=profiles, n_results=len(rows), latency_target_s=cfg.eval.latency_target_s))
    session.flush()  # the run row must exist before results reference it
    for r in rows:
        session.add(EvalResult(run_id=run_id, **r))
    session.commit()


def expected_calls(case_set: CaseSet, repeats: int = 1, only: set[str] | None = None) -> int:
    n = len([c for c in case_set.cases if not only or c.id in only])
    return n * repeats  # fault cases make no model calls
