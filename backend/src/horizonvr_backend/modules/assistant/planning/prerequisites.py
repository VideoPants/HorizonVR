"""Prerequisite planner: turn 'rinse the tomato' during 'identify' into identify-all, then rinse.

When an action is refused for a missing step (wrong_step) or a missing target flag (precondition_failed), the
planner derives the actions that satisfy it from the procedure itself (completion conditions + effects), in
order, recursively and with a hard cap. Nothing scenario-specific lives here: new procedures work unchanged.
"""

from dataclasses import dataclass, field

from horizonvr_contracts import (
    ActionProposal,
    ActionType,
    ConditionKind,
    ConditionSpec,
    EffectSubject,
    StepSpec,
    ValidationReason,
)

from horizonvr_backend.modules.assistant.planning.rules import RuleBook, Verdict, World, matches

# Verb preference when several actions would set a flag ("identified" via select/highlight/inspect/hold).
_PREFERRED = [
    ActionType.SELECT,
    ActionType.MOVE,
    ActionType.USE,
    ActionType.HIGHLIGHT,
    ActionType.INSPECT,
    ActionType.HOLD,
    ActionType.CONFIRM,
    ActionType.ROTATE,
    ActionType.DEMONSTRATE,
]
MAX_ADDED = 16
MAX_DEPTH = 4
MAX_STEPS_AHEAD = 1  # fill the CURRENT step's missing actions only; never jump several steps ahead


@dataclass
class PlanResult:
    actions: list[ActionProposal] = field(default_factory=list)  # the full plan, prerequisites first
    added: list[ActionProposal] = field(default_factory=list)  # prerequisite actions the planner inserted
    rejected: list[tuple[ActionProposal, Verdict]] = field(default_factory=list)
    world: World | None = None
    too_far: list[str] = field(default_factory=list)  # steps a request would have skipped (not filled)

    @property
    def ok(self) -> bool:
        return not self.rejected and bool(self.actions)


class _Planner:
    def __init__(self, rules: RuleBook, world: World, max_steps_ahead: int = MAX_STEPS_AHEAD) -> None:
        self.rules = rules
        self.world = world
        self.max_steps_ahead = max_steps_ahead
        self.result = PlanResult(world=world)

    def add(self, a: ActionProposal, depth: int, requested: bool) -> bool:
        v = self.rules.check(a, self.world)
        for _ in range(3):  # e.g. wrong_step (identify first), then precondition_failed (rinse first)
            if v.ok or depth >= MAX_DEPTH or len(self.result.added) >= MAX_ADDED or not self._unblock(a, v, depth):
                break
            v = self.rules.check(a, self.world)
        if not v.ok:
            if requested:
                self.result.rejected.append((a, v))
            return False
        self.rules.apply(a, self.world)
        self.result.actions.append(a)
        if not requested:
            self.result.added.append(a)
        return True

    def _unblock(self, a: ActionProposal, v: Verdict, depth: int) -> bool:
        if v.reason is ValidationReason.WRONG_STEP:
            step = self._gated_step(a)
            if step is None:
                return False
            missing = self.rules.missing_for(step.id, self.world)
            if len(missing) > self.max_steps_ahead:  # e.g. "mount the motherboard" before the CPU and RAM
                self.result.too_far = missing
                return False
            return all(self._complete(r, depth + 1) for r in step.requires)
        if v.reason is ValidationReason.PRECONDITION_FAILED:
            flag = self._required_flag(a)
            return flag is not None and self._set_flag(a.target_id, flag, depth + 1)
        return False

    def _gated_step(self, a: ActionProposal) -> StepSpec | None:
        for step in self.rules.procedure.steps if self.rules.procedure else []:
            if any(matches(g.pattern, a) for g in step.gates):
                return step
        return None

    def _required_flag(self, a: ActionProposal) -> str | None:
        for step in self.rules.procedure.steps if self.rules.procedure else []:
            for g in step.gates:
                if matches(g.pattern, a) and g.required_target_flag:
                    return g.required_target_flag
        return None

    def _complete(self, step_id: str, depth: int) -> bool:
        if step_id in self.rules.done_steps(self.world):
            return True
        step = self.rules.steps.get(step_id)
        if step is None or depth > MAX_DEPTH or not step.complete_when:
            return False
        if not all(self._complete(r, depth + 1) for r in step.requires):
            return False
        for cond in step.complete_when:
            if not self._satisfy(cond, depth):
                return False
        return step_id in self.rules.done_steps(self.world)

    def _satisfy(self, cond: ConditionSpec, depth: int) -> bool:
        ok = True
        for obj in cond.object_ids:
            if cond.kind is ConditionKind.IN_ZONE and self.world.locations.get(obj) != cond.zone_id:
                ok &= self.add(
                    ActionProposal(action=ActionType.MOVE, target_id=obj, destination_id=cond.zone_id),
                    depth,
                    requested=False,
                )
            elif cond.kind is ConditionKind.HAS_FLAG and not self.world.has_flag(obj, cond.flag or ""):
                ok &= self._set_flag(obj, cond.flag or "", depth)
            elif cond.kind is ConditionKind.LACKS_FLAG and self.world.has_flag(obj, cond.flag or ""):
                ok = False  # nothing in the catalogue clears a flag
        return ok

    def _set_flag(self, obj: str, flag: str, depth: int) -> bool:
        candidates: list[ActionProposal] = []
        for e in self.rules.procedure.effects if self.rules.procedure else []:
            if e.flag != flag:
                continue
            p = e.pattern
            if e.subject is EffectSubject.TARGET and (not p.target_ids or obj in p.target_ids):
                candidates.append(ActionProposal(action=p.action, target_id=obj, destination_id=p.destination_id))
            elif (
                e.subject is EffectSubject.DESTINATION
                and p.target_ids
                and (not p.destination_id or p.destination_id == obj)
            ):
                candidates.append(ActionProposal(action=p.action, target_id=p.target_ids[0], destination_id=obj))
        candidates.sort(key=lambda c: _PREFERRED.index(c.action) if c.action in _PREFERRED else 99)
        for c in candidates:
            if self.add(c, depth, requested=False) and self.world.has_flag(obj, flag):
                return True
        return False


def plan_actions(
    actions: list[ActionProposal],
    rules: RuleBook,
    world: World,
    fill_prerequisites: bool = True,
    max_steps_ahead: int = MAX_STEPS_AHEAD,
) -> PlanResult:
    """Check `actions` in order on a copy of `world`; insert missing prerequisite actions before the ones that
    need them. Duplicates of an already-planned action are dropped."""
    planner = _Planner(rules, world.copy(), max_steps_ahead)
    for a in actions:
        if any(a == done for done in planner.result.actions):
            continue
        if fill_prerequisites:
            planner.add(a, 0, requested=True)
        else:
            v = rules.check(a, planner.world)
            if v.ok:
                rules.apply(a, planner.world)
                planner.result.actions.append(a)
            else:
                planner.result.rejected.append((a, v))
    return planner.result
