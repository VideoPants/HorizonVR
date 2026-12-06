"""Node 3: contract/consistency checks on the model output.

This is NOT the authoritative action validation: per Report 2 (D3, Table 16 function 4) Unity checks the
object, destination, parameters and task prerequisites against live state. Here we only catch output
that is internally inconsistent or references IDs that were never in the request, so one cheap repair
pass can fix it before Unity ever sees it.
"""

from horizonvr_contracts import ActionProposal, ActionType, AssistantRequest, ReplyKind

from horizonvr_backend.modules.assistant.graph.state import AssistantState, LLMOutput
from horizonvr_backend.modules.assistant.nodes.act_intent import instruct_issue
from horizonvr_backend.modules.assistant.nodes.ambiguity import as_clarification, find_ambiguity, trim_overreach


def known_ids(req: AssistantRequest) -> set[str]:
    ids = {o.id for o in req.scene.objects} | set(req.scene.destinations)
    ids |= {req.input.pointed_object_id, req.input.gazed_object_id} - {None}
    return ids


def check_output(out: LLMOutput, req: AssistantRequest) -> list[str]:
    issues: list[str] = []
    if out.kind is ReplyKind.ACTION and not out.actions:
        issues.append("kind=action but `actions` is empty")
    if out.kind is ReplyKind.CLARIFICATION and out.clarification is None:
        issues.append("kind=clarification but `clarification` is missing")
    elif out.kind is ReplyKind.CLARIFICATION and not out.clarification.candidate_ids:
        issues.append("a clarification needs 2+ candidate IDs; if only one object matches, act on it (kind=action)")
    if out.kind is not ReplyKind.ACTION and out.actions:
        issues.append(f"kind={out.kind.value} must not contain actions")
    for a in out.actions:
        if a.action is ActionType.USE and not a.destination_id:
            issues.append(f"`use` on {a.target_id} needs destination_id (what the tool is applied to)")
    ids = known_ids(req)
    if ids:
        used = {i for a in out.actions for i in (a.target_id, a.destination_id) if i}
        if out.clarification:
            used |= set(out.clarification.candidate_ids)
        used |= set(out.highlight_ids)
        unknown = sorted(used - ids)
        if unknown:
            issues.append(f"unknown object/destination IDs not present in the scene: {unknown}")
    return issues


def single_candidate_as_highlight(out: LLMOutput) -> LLMOutput:
    """A 'clarification' with one candidate is not a question: show that object instead (no extra model call)."""
    ids = list(dict.fromkeys(out.clarification.candidate_ids)) if out.clarification else []
    if out.kind is not ReplyKind.CLARIFICATION or len(ids) != 1:
        return out
    action = ActionProposal(action=ActionType.HIGHLIGHT, target_id=ids[0])
    return out.model_copy(
        update={"kind": ReplyKind.ACTION, "actions": [action], "clarification": None, "highlight_ids": ids}
    )


def validate(state: AssistantState) -> AssistantState:
    trace = [*state.get("trace", []), "validate"]
    out = state.get("output")
    if state.get("error") or out is None:
        return {"trace": trace}
    out = single_candidate_as_highlight(trim_overreach(out, state["request"]))
    issues = check_output(out, state["request"])
    if not issues and state.get("repairs_left", 0) > 0 and (issue := instruct_issue(out, state["request"])):
        return {"issues": [issue], "trace": [*trace, "act_not_instruct"]}
    if not issues and (clarification := find_ambiguity(out, state["request"])):
        return {"issues": [], "output": as_clarification(out, clarification), "trace": [*trace, "clarify"]}
    return {"issues": issues, "output": out, "trace": trace}
