"""Undo / reset support from what the backend has already seen (no Unity change needed).

Unity sends the scene with every turn. Remembering the previous scene (per scenario run) gives the origin of the
moves Unity reports in `last_outcomes` (undo), and the first scene of the run gives the start layout (reset /
"disassemble it"). One headset per backend is assumed; a lower `scene_version` means a new run.
"""

from collections import Counter
from dataclasses import dataclass, field

from horizonvr_contracts import ActionProposal, ActionType, AssistantRequest, ConditionKind


@dataclass
class _Run:
    first: dict[str, str]
    last: dict[str, str]
    version: int


@dataclass
class SceneMemory:
    runs: dict[str, _Run] = field(default_factory=dict)
    _seen: dict[str, tuple[dict[str, str], dict[str, str]]] = field(default_factory=dict)

    @staticmethod
    def _key(req: AssistantRequest) -> str:
        return f"{req.scene.scenario.value}:{req.scene.recipe_id or ''}"

    def observe(self, req: AssistantRequest) -> tuple[dict[str, str], dict[str, str]]:
        """Record this turn's scene once; returns (start layout, previous turn's layout) for the run."""
        rid = str(req.request_id)
        if rid in self._seen:
            return self._seen[rid]
        locs = {o.id: o.location for o in req.scene.objects}
        key, version = self._key(req), req.scene.scene_version
        run = self.runs.get(key)
        if run is None or version < run.version:  # first turn we see of this run: infer where things started
            run = _Run(first=inferred_start(req), last=dict(locs), version=version)
        first, previous = run.first, run.last
        for obj, loc in locs.items():
            first.setdefault(obj, loc)
        self.runs[key] = _Run(first=first, last=locs, version=version)
        if len(self._seen) > 64:
            self._seen.clear()
        self._seen[rid] = (first, previous)
        return first, previous

    def clear(self) -> None:
        self.runs.clear()
        self._seen.clear()


MEMORY = SceneMemory()


def inferred_start(req: AssistantRequest) -> dict[str, str]:
    """Start layout when the run began before we saw it: objects already placed where a procedure step puts them
    (e.g. the CPU in the motherboard) started where the loose parts lie (the most common other location)."""
    locs = {o.id: o.location for o in req.scene.objects}
    placed: set[str] = set()
    for step in req.scene.procedure.steps if req.scene.procedure else []:
        for c in step.complete_when:
            if c.kind is ConditionKind.IN_ZONE:
                placed.update(o for o in c.object_ids if locs.get(o) == c.zone_id)
    loose = [loc for obj, loc in locs.items() if obj not in placed and loc not in locs]
    if not placed or not loose:
        return dict(locs)
    home = Counter(loose).most_common(1)[0][0]
    return {obj: home if obj in placed else loc for obj, loc in locs.items()}


def undo_actions(req: AssistantRequest, previous: dict[str, str]) -> list[ActionProposal]:
    """Moves putting back what the last turn moved (latest first)."""
    now = {o.id: o.location for o in req.scene.objects}
    out: list[ActionProposal] = []
    seen: set[str] = set()
    for o in reversed(req.last_outcomes):
        a = o.action
        if not o.accepted or a.action is not ActionType.MOVE or a.target_id in seen:
            continue
        seen.add(a.target_id)
        origin = previous.get(a.target_id)
        if origin and origin != now.get(a.target_id):
            out.append(ActionProposal(action=ActionType.MOVE, target_id=a.target_id, destination_id=origin))
    return out


def reset_actions(req: AssistantRequest, first: dict[str, str]) -> list[ActionProposal]:
    """Moves restoring the start layout; contents come out before their container ("disassemble")."""
    now = {o.id: o.location for o in req.scene.objects}
    displaced = {obj for obj, loc in now.items() if first.get(obj) and first[obj] != loc}
    out: list[ActionProposal] = []
    while displaced:
        free = sorted(x for x in displaced if not any(now.get(y) == x for y in displaced if y != x))
        if not free:  # cycle (should not happen): fall back to any order
            free = sorted(displaced)
        for x in free:
            out.append(ActionProposal(action=ActionType.MOVE, target_id=x, destination_id=first[x]))
            now[x] = first[x]
            displaced.discard(x)
    return out
