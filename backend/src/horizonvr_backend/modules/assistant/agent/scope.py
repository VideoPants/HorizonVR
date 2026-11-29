"""'Do exactly what was asked' guards: no extra objects, no unasked confirm, no lectures for fine adjustments.

Deterministic checks on the model's `act` call, applied before prerequisite planning (so required earlier
steps are still added, but never a different object the user did not name, point at or include with 'all').
"""

import re

from horizonvr_contracts import ActionProposal, ActionType, AssistantRequest

from horizonvr_backend.modules.assistant.agent.deixis import mentions_deixis, referent

_PLURAL = re.compile(
    r"\b(all|both|every|everything|each|them|they|those|these|rest|others|other ones|same|ingredients|vegetables"
    r"|veggies|parts|components|things|stuff)\b"
)
_CONFIRM = re.compile(r"\b(done|finish|finished|complete|completed|confirm|that's it|we're ready|it's ready)\b")
_FINE = re.compile(r"\b(a (little|bit|tiny)( bit)?|slightly|a few (cm|centimet\w*|inch\w*)|nudge|tilt)\b")

# Spoken names for scene object types/IDs that differ from the ID words.
_SYNONYMS = {
    "gpu": ["graphics", "video card"],
    "psu": ["power supply", "power"],
    "ssd": ["drive", "storage"],
    "cpu": ["processor", "chip"],
    "ram": ["memory"],
    "fan": ["cooler"],
    "case": ["tower", "pc case", "computer case"],
    "motherboard": ["board", "mainboard"],
    "powersupply": ["power supply", "psu"],
    "vegetable": ["veggie"],
}


def _words(object_id: str, object_type: str) -> set[str]:
    """Type, full name and head noun ("PF01_CaseFan" -> fan, case fan; not "case"), plus spoken synonyms."""
    core = object_id.split("_", 1)[1] if "_" in object_id else object_id
    parts = [p.lower() for p in re.findall(r"[A-Z]+(?![a-z])|[A-Z]?[a-z]+", core) if len(p) > 1]
    keys = {object_type.lower()} | (
        {parts[0]} if len(parts) == 1 else {parts[-1], parts[0] if parts[0] == object_type.lower() else ""}
    )
    words = set(keys) | {" ".join(parts)}
    for k in keys | {"".join(parts)}:
        words.update(_SYNONYMS.get(k, []))
    return {w for w in words if w}


def mentioned(object_id: str, req: AssistantRequest) -> bool:
    text = req.input.transcript.lower()
    obj = next((o for o in req.scene.objects if o.id == object_id), None)
    words = _words(object_id, obj.type if obj else "")
    return any(re.search(rf"\b{re.escape(w)}s?\b", text) for w in words)


def extra_objects(actions: list[ActionProposal], req: AssistantRequest) -> list[ActionProposal]:
    """Actions on objects the user did not name, point at or cover with a plural, when they named something."""
    text = req.input.transcript.lower()
    if _PLURAL.search(text):
        return []
    ref, _ = referent(req)
    allowed = {a.target_id for a in actions if mentioned(a.target_id, req)}
    if ref and mentions_deixis(text):
        allowed.add(ref)
    if not allowed:  # nothing specific named ("do it", "stir"): the model's choice stands
        return []
    return [a for a in actions if a.target_id not in allowed]


def unasked_confirm(actions: list[ActionProposal], req: AssistantRequest) -> bool:
    return any(a.action is ActionType.CONFIRM for a in actions) and not _CONFIRM.search(req.input.transcript.lower())


def fine_adjustment(transcript: str) -> bool:
    return bool(_FINE.search(transcript.lower()))


def only_later(req: AssistantRequest) -> bool:
    """The user named procedure objects whose steps are all still far ahead (answering beats acting)."""
    from horizonvr_backend.modules.assistant.planning import RuleBook, World
    from horizonvr_backend.modules.assistant.planning.prerequisites import MAX_STEPS_AHEAD

    rules, world = RuleBook(req.scene.procedure, req.scene), World.from_scene(req.scene)
    named = [o.id for o in req.scene.objects if mentioned(o.id, req)]
    return bool(named) and all(rules.only_later(o, world, MAX_STEPS_AHEAD) for o in named)


_NEXT = re.compile(r"\b(what('s| is)? next|(do|should) i do (now|next)|next step|what now|where do i start)\b", re.I)


def next_targets(req: AssistantRequest) -> list[str]:
    """For "what next?": the current step's objects, so the avatar shows them instead of only talking."""
    from horizonvr_backend.modules.assistant.planning import RuleBook, World

    if not _NEXT.search(req.input.transcript) or not req.scene.procedure:
        return []
    rules, world = RuleBook(req.scene.procedure, req.scene), World.from_scene(req.scene)
    step = rules.current_step(world)
    ids = {o.id for o in req.scene.objects}
    out = [i for c in (step.complete_when if step else []) for i in c.object_ids if i in ids]
    return list(dict.fromkeys(out))
