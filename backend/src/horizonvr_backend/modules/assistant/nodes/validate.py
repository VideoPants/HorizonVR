"""Node 3: contract/consistency checks on the model output.

This is NOT the authoritative action validation: per Report 2 (D3, Table 16 function 4) Unity checks the
object, destination, parameters and task prerequisites against live state. Here we only catch output
that is internally inconsistent or references IDs that were never in the request, so one cheap repair
pass can fix it before Unity ever sees it.
"""

from horizonvr_contracts import AssistantRequest, ReplyKind

from horizonvr_backend.modules.assistant.graph.state import AssistantState, LLMOutput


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
    if out.kind is not ReplyKind.ACTION and out.actions:
        issues.append(f"kind={out.kind.value} must not contain actions")
    ids = known_ids(req)
    if ids:
        used = {i for a in out.actions for i in (a.target_id, a.destination_id) if i}
        if out.clarification:
            used |= set(out.clarification.candidate_ids)
        unknown = sorted(used - ids)
        if unknown:
            issues.append(f"unknown object/destination IDs not present in the scene: {unknown}")
    return issues


def validate(state: AssistantState) -> AssistantState:
    trace = [*state.get("trace", []), "validate"]
    out = state.get("output")
    if state.get("error") or out is None:
        return {"trace": trace}
    return {"issues": check_output(out, state["request"]), "trace": trace}
