"""The `tools` node logic: run the model's tool call against the procedure mirror and decide what's next.

Returns either a final LLMOutput (reply to Unity) or feedback text for a replan (a ToolMessage the model sees).
Policy: act first, and do exactly what was asked: the named/pointed objects (all of them only for 'all/them'),
plus the missing actions of the CURRENT step. A request that would skip several steps, an unasked confirm, or
an extra object is fed back to the model (bounded); after that it is trimmed or answered briefly, never an error.
"""

from dataclasses import dataclass, field

from horizonvr_contracts import ActionProposal, ActionType, AssistantRequest, Clarification, Gesture, ReplyKind

from horizonvr_backend.modules.assistant.agent import scope
from horizonvr_backend.modules.assistant.agent.deixis import mentions_deixis, referent
from horizonvr_backend.modules.assistant.graph.state import LLMOutput
from horizonvr_backend.modules.assistant.nodes.act_intent import wants_action
from horizonvr_backend.modules.assistant.nodes.ambiguity import as_clarification, find_ambiguity, trim_overreach
from horizonvr_backend.modules.assistant.nodes.validate import check_output
from horizonvr_backend.modules.assistant.planning import (
    MEMORY,
    RuleBook,
    World,
    plan_actions,
    reset_actions,
    undo_actions,
)

NOT_UNDERSTOOD = "Sorry, I didn't get that. Could you say it another way?"


@dataclass
class Step:
    output: LLMOutput | None = None  # final answer
    feedback: str | None = None  # replan: what to tell the model
    notes: list[str] = field(default_factory=list)  # trace details (prerequisites added, guards fired)


def _actions(args: dict) -> list[ActionProposal]:
    out = []
    for raw in args.get("actions") or []:
        if isinstance(raw, dict) and raw.get("destination_id") in ("", "null", "none"):
            raw = {**raw, "destination_id": None}
        out.append(ActionProposal.model_validate(raw))
    return out


def _guidance(text: str, notes: list[str]) -> Step:
    return Step(output=LLMOutput(kind=ReplyKind.GUIDANCE, speech=text), notes=notes)


def run_act(args: dict, req: AssistantRequest, can_replan: bool) -> Step:
    try:
        actions = _actions(args)
        out = LLMOutput(
            kind=ReplyKind.ACTION,
            speech=args.get("say") or "",
            actions=actions,
            gesture=args.get("gesture") or Gesture.NONE,
            highlight_ids=list(args.get("highlight_ids") or []),
        )
    except Exception as exc:  # noqa: BLE001 - malformed tool arguments
        return Step(feedback=f"Invalid act arguments: {exc}") if can_replan else _guidance(NOT_UNDERSTOOD, ["bad_args"])
    if not out.actions:
        return (
            Step(feedback="act needs at least one action; otherwise use answer or ask.")
            if can_replan
            else _guidance(out.speech or NOT_UNDERSTOOD, ["empty_act"])
        )
    out = trim_overreach(out, req)
    if issues := check_output(out, req):  # unknown IDs etc.
        if can_replan:
            return Step(
                feedback="Not usable: " + "; ".join(issues) + ". If the object isn't in the scene, answer "
                "briefly that you can't find it.",
                notes=["invalid_ids"],
            )
        return _guidance("I can't find that here.", ["invalid_ids"])
    ref, _ = referent(req)
    if not ref and (clar := find_ambiguity(out, req)):
        return Step(output=as_clarification(out, clar), notes=["clarify"])

    notes: list[str] = []
    if scope.unasked_confirm(out.actions, req):
        if can_replan:
            return Step(
                feedback="Don't confirm/finish unless the user says it's done. Do only what they asked.",
                notes=["unasked_confirm"],
            )
        out = out.model_copy(update={"actions": [a for a in out.actions if a.action.value != "confirm"]})
        notes.append("unasked_confirm")
    if extra := scope.extra_objects(out.actions, req):
        names = ", ".join(sorted({a.target_id for a in extra}))
        if can_replan:
            return Step(
                feedback=f"Only act on what the user named or pointed at; drop {names}.", notes=["extra_objects"]
            )
        out = out.model_copy(update={"actions": [a for a in out.actions if a not in extra]})
        notes.append("extra_objects")
    if not out.actions:
        return _guidance(out.speech or NOT_UNDERSTOOD, notes)

    rules = RuleBook(req.scene.procedure, req.scene)
    plan = plan_actions(out.actions, rules, World.from_scene(req.scene))
    notes += [f"prerequisites:{len(plan.added)}"] if plan.added else []
    if plan.ok:
        return Step(output=out.model_copy(update={"actions": plan.actions}), notes=notes)

    current = rules.current_step(plan.world) if plan.world else None
    now = f"{current.instruction}" if current else ""
    if plan.too_far and not plan.actions:  # would skip several steps: offer the current one instead
        if can_replan:
            return Step(
                feedback=f"That is for later (it needs {', '.join(plan.too_far)} first). Don't jump ahead: "
                f"if they only want the object, hold it; else answer briefly, offering the current "
                f"step ({now}).",
                notes=[*notes, "too_far"],
            )
        return _guidance(f"That comes later. First: {now} Want me to do that?", [*notes, "too_far"])

    refused = "; ".join(
        f"{a.action.value} {a.target_id}: {v.reason.value if v.reason else ''} {v.message}" for a, v in plan.rejected
    )
    if can_replan:
        return Step(
            feedback=f"Unity would refuse: {refused}. Current step: {now} Choose actions that work now "
            "(act), ask where if the destination is unclear, or answer briefly why not.",
            notes=[*notes, "replan"],
        )
    if plan.actions:  # keep what works, say briefly what didn't
        msg = plan.rejected[0][1].message
        speech = f"{out.speech} {msg}".strip() if msg else out.speech
        return Step(output=out.model_copy(update={"actions": plan.actions, "speech": speech}), notes=notes)
    return _guidance(plan.rejected[0][1].message or out.speech, [*notes, "refused"])


def run_ask(args: dict, req: AssistantRequest, can_replan: bool) -> Step:
    ref, how = referent(req)
    candidates = list(dict.fromkeys(args.get("candidate_ids") or []))
    if ref and can_replan and (ref in candidates or mentions_deixis(req.input.transcript) or not candidates):
        return Step(
            feedback=f"Don't ask: the user {how} {ref}. If the request is about {ref}, do it with act; "
            "ask only if it clearly isn't.",
            notes=["referent_instead_of_question"],
        )
    if len(candidates) == 1:  # nothing to choose between: show it instead of asking
        only = candidates[0]
        return Step(
            output=LLMOutput(
                kind=ReplyKind.ACTION,
                speech=args.get("question") or "This one.",
                actions=[ActionProposal(action="highlight", target_id=only)],
                highlight_ids=[only],
                gesture=Gesture.POINT,
            ),
            notes=["single_candidate"],
        )
    question = args.get("question") or "Which one do you mean? You can point at it."
    return Step(
        output=LLMOutput(
            kind=ReplyKind.CLARIFICATION,
            speech=question,
            clarification=Clarification(question=question, candidate_ids=candidates),
            highlight_ids=candidates,
            gesture=Gesture.POINT if candidates else Gesture.NONE,
        )
    )


def run_answer(args: dict, req: AssistantRequest, can_replan: bool) -> Step:
    text = req.input.transcript
    if (
        wants_action(text)
        and can_replan
        and not args.get("_plain_text")
        and not scope.fine_adjustment(text)
        and not scope.only_later(req)
    ):
        hint = ""
        ref, _ = referent(req)
        if ref and mentions_deixis(text):
            hint = f" 'That/it' = {ref}."
        return Step(
            feedback="The user asked YOU to do this: call act with the actions (the current step's missing "
            f"actions are added automatically), or answer if it is impossible.{hint}",
            notes=["act_not_instruct"],
        )
    speech = args.get("say") or NOT_UNDERSTOOD
    ids = {o.id for o in req.scene.objects}
    show = [i for i in args.get("highlight_ids") or [] if i in ids] or scope.next_targets(req)
    if show:  # guidance replies carry no highlights to Unity: show them as highlight actions
        acts = [ActionProposal(action=ActionType.HIGHLIGHT, target_id=i) for i in show[:3]]
        return Step(output=LLMOutput(kind=ReplyKind.ACTION, speech=speech, actions=acts), notes=["answer_highlight"])
    return Step(output=LLMOutput(kind=ReplyKind.GUIDANCE, speech=speech))


def _restore(actions: list[ActionProposal], args: dict, req: AssistantRequest, empty: str, note: str) -> Step:
    rules = RuleBook(req.scene.procedure, req.scene)
    plan = plan_actions(actions, rules, World.from_scene(req.scene), fill_prerequisites=False)
    if not plan.actions:
        return _guidance(empty, [note, "nothing"])
    speech = args.get("say") or "Putting it back."
    return Step(
        output=LLMOutput(kind=ReplyKind.ACTION, speech=speech, actions=plan.actions),
        notes=[note, f"moves:{len(plan.actions)}"],
    )


def run_undo(args: dict, req: AssistantRequest, can_replan: bool) -> Step:
    _, previous = MEMORY.observe(req)
    return _restore(undo_actions(req, previous), args, req, "There's nothing I just moved to put back.", "undo")


def run_reset(args: dict, req: AssistantRequest, can_replan: bool) -> Step:
    first, _ = MEMORY.observe(req)
    return _restore(reset_actions(req, first), args, req, "Everything is already where it started.", "reset")


RUNNERS = {"act": run_act, "ask": run_ask, "answer": run_answer, "undo": run_undo, "reset": run_reset}
