"""Deterministic ambiguity guard (D3: "the spoon" with KS01 and KS02 present must be clarified, not guessed).

Models sometimes act on every candidate or silently pick one. When the user refers to one object of a type
that has several instances and nothing (pointing, gaze, an ID in the words) says which, we ask instead.
"""

import re

from horizonvr_contracts import AssistantRequest, Clarification, Gesture, ReplyKind

from horizonvr_backend.modules.assistant.graph.state import LLMOutput

_SINGULAR = r"\b(the|that|this|a|an|one)\s+{noun}\b(?!s)"
_PLURAL = re.compile(r"\b(all|each|every|both|them|these|those|everything)\b")


def _candidates(req: AssistantRequest, obj_type: str) -> list[str]:
    return sorted(o.id for o in req.scene.objects if o.type == obj_type)


def _resolved(req: AssistantRequest, candidates: list[str]) -> bool:
    words = req.input.transcript.lower()
    if any(c.lower() in words or c.split("_")[0].lower() in words for c in candidates):
        return True  # the user named one (e.g. "KS02")
    return bool({req.input.pointed_object_id, req.input.gazed_object_id} & set(candidates))


def _unique_names(candidates: list[str]) -> dict[str, str]:
    """name part of each ID ("KT01_Tomato" -> "tomato") when it tells the candidates apart."""
    names = {c: c.split("_", 1)[-1].lower() for c in candidates}
    counts = list(names.values())
    return {c: n for c, n in names.items() if counts.count(n) == 1}


def _plural(text: str, obj_type: str) -> bool:
    return bool(_PLURAL.search(text) or re.search(rf"\b{re.escape(obj_type)}s\b", text))


def trim_overreach(out: LLMOutput, req: AssistantRequest) -> LLMOutput:
    """ "Put the tomato in the bowl" must not also move the cucumber: drop actions on same-type objects the user
    did not name (only when the user named some by their distinct name and did not ask for several)."""
    text = req.input.transcript.lower()
    types = {o.id: o.type for o in req.scene.objects}
    drop: set[str] = set()
    for obj_type in {types[a.target_id] for a in out.actions if a.target_id in types}:
        candidates = _candidates(req, obj_type)
        named = {c for c, n in _unique_names(candidates).items() if re.search(rf"\b{re.escape(n)}\b", text)}
        if named and not _plural(text, obj_type):
            drop |= set(candidates) - named
    if not drop:
        return out
    kept = [a for a in out.actions if a.target_id not in drop]
    return out.model_copy(update={"actions": kept}) if kept else out


def find_ambiguity(out: LLMOutput, req: AssistantRequest) -> Clarification | None:
    text = req.input.transcript.lower()
    types = {o.id: o.type for o in req.scene.objects}
    targets = [types[a.target_id] for a in out.actions if a.target_id in types]
    for obj_type in dict.fromkeys(targets):
        candidates = _candidates(req, obj_type)
        if len(candidates) < 2 or _resolved(req, candidates):
            continue
        noun = re.escape(obj_type)
        said_one = re.search(_SINGULAR.format(noun=noun), text)
        several_for_one_noun = (
            targets.count(obj_type) > 1 and re.search(rf"\b{noun}\b", text) and not _plural(text, obj_type)
        )
        if said_one or several_for_one_noun:
            names = " or ".join(c.split("_")[0] for c in candidates)
            return Clarification(
                question=f"Which {obj_type} do you mean, {names}? You can point at it.", candidate_ids=candidates
            )
    return None


def as_clarification(out: LLMOutput, clarification: Clarification) -> LLMOutput:
    return out.model_copy(
        update={
            "kind": ReplyKind.CLARIFICATION,
            "speech": clarification.question,
            "actions": [],
            "clarification": clarification,
            "highlight_ids": clarification.candidate_ids,
            "gesture": Gesture.POINT,
        }
    )
