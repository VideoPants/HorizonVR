"""Python mirror of Unity's procedure rules (HorizonVR.Scenarios.RecipeRules / StepEvaluator).

Used to check a plan before it is sent (the 'validator as a tool' of the agent) and to work out which steps
are missing. Unity remains authoritative: anything this mirror cannot know (catalogue permissions, physics)
is still checked there, and its verdicts come back in `last_outcomes`.
"""

from dataclasses import dataclass, field

from horizonvr_contracts import (
    ActionPatternSpec,
    ActionProposal,
    ActionType,
    ConditionKind,
    ConditionSpec,
    EffectSubject,
    ProcedureSpec,
    SceneState,
    StepSpec,
    ValidationReason,
)

HIGHLIGHTED = "highlighted"  # mirrors ObjectFlags.Highlighted


@dataclass
class Verdict:
    ok: bool
    reason: ValidationReason | None = None
    message: str = ""


@dataclass
class World:
    """Object locations and flags, as in the request's scene (copied, then changed by planned actions)."""

    locations: dict[str, str | None]
    flags: dict[str, set[str]]
    zones: set[str] = field(default_factory=set)

    @classmethod
    def from_scene(cls, scene: SceneState) -> "World":
        flags = {o.id: {k for k, v in o.state.items() if v is True} for o in scene.objects}
        return cls({o.id: o.location for o in scene.objects}, flags, set(scene.destinations))

    def copy(self) -> "World":
        return World(dict(self.locations), {k: set(v) for k, v in self.flags.items()}, set(self.zones))

    def has(self, obj: str) -> bool:
        return obj in self.locations

    def has_flag(self, obj: str, flag: str) -> bool:
        return flag in self.flags.get(obj, set())


def matches(p: ActionPatternSpec, a: ActionProposal) -> bool:
    return (
        p.action == a.action
        and (not p.target_ids or a.target_id in p.target_ids)
        and (not p.destination_id or p.destination_id == a.destination_id)
    )


def holds(c: ConditionSpec, world: World) -> bool:
    if not c.object_ids:
        return False
    for obj in c.object_ids:
        if not world.has(obj):
            return False
        if c.kind is ConditionKind.IN_ZONE and world.locations.get(obj) != c.zone_id:
            return False
        if c.kind is ConditionKind.HAS_FLAG and not world.has_flag(obj, c.flag or ""):
            return False
        if c.kind is ConditionKind.LACKS_FLAG and world.has_flag(obj, c.flag or ""):
            return False
    return True


class RuleBook:
    """Checks and applies actions against a procedure, like Unity's executor does (one action at a time)."""

    def __init__(self, procedure: ProcedureSpec | None, scene: SceneState) -> None:
        self.procedure = procedure
        self.scene = scene
        self.steps: dict[str, StepSpec] = {s.id: s for s in procedure.steps} if procedure else {}

    # --- progress (StepEvaluator) ---
    def done_steps(self, world: World) -> set[str]:
        done: set[str] = set()
        changed = True
        while changed and self.procedure:
            changed = False
            for step in self.procedure.steps:
                if step.id in done:
                    continue
                if (
                    set(step.requires) <= done
                    and step.complete_when
                    and all(holds(c, world) for c in step.complete_when)
                ):
                    done.add(step.id)
                    changed = True
        return done

    def current_step(self, world: World) -> StepSpec | None:
        if not self.procedure:
            return None
        done = self.done_steps(world)
        first = None
        for step in self.procedure.steps:
            if step.id in done:
                continue
            first = first or step
            if set(step.requires) <= done:
                return step
        return first

    def missing_for(self, step_id: str, world: World) -> list[str]:
        """Incomplete steps `step_id` needs first (transitively), in procedure order."""
        done = self.done_steps(world)
        need: set[str] = set()
        todo = list(self.steps[step_id].requires) if step_id in self.steps else []
        while todo:
            sid = todo.pop()
            if sid in done or sid in need or sid not in self.steps:
                continue
            need.add(sid)
            todo.extend(self.steps[sid].requires)
        return [s.id for s in self.procedure.steps if s.id in need] if self.procedure else []

    def only_later(self, obj: str, world: World, ahead: int) -> bool:
        """True if every open step that involves `obj` still needs more than `ahead` other steps first."""
        done = self.done_steps(world)
        steps = [
            s.id for s in self.steps.values() if s.id not in done and any(obj in c.object_ids for c in s.complete_when)
        ]
        return bool(steps) and all(len(self.missing_for(s, world)) > ahead for s in steps)

    # --- validation (basic catalogue checks + RecipeRules gates) ---
    def check(self, a: ActionProposal, world: World) -> Verdict:
        if not world.has(a.target_id):
            return Verdict(False, ValidationReason.UNKNOWN_TARGET, f"There is no {a.target_id} here.")
        if a.action in (ActionType.MOVE, ActionType.USE):
            if not a.destination_id:
                return Verdict(False, ValidationReason.MISSING_DESTINATION, f"Where should {a.target_id} go?")
            if a.destination_id not in world.zones and not world.has(a.destination_id):
                return Verdict(False, ValidationReason.UNKNOWN_DESTINATION, f"{a.destination_id} is not available.")
        if a.action is ActionType.MOVE and world.locations.get(a.target_id) == a.destination_id:
            return Verdict(False, ValidationReason.DESTINATION_UNAVAILABLE, "It is already there.")
        if not self.procedure:
            return Verdict(True)
        done = None
        for step in self.procedure.steps:
            for gate in step.gates:
                if not matches(gate.pattern, a):
                    continue
                done = done if done is not None else self.done_steps(world)
                if not set(step.requires) <= done:
                    current = self.current_step(world)
                    msg = f"First: {current.instruction}" if current else "That step is not needed now."
                    return Verdict(False, ValidationReason.WRONG_STEP, msg)
                if gate.required_target_flag and not world.has_flag(a.target_id, gate.required_target_flag):
                    return Verdict(
                        False,
                        ValidationReason.PRECONDITION_FAILED,
                        gate.fail_message or f"{a.target_id} must be {gate.required_target_flag} first.",
                    )
        return Verdict(True)

    def apply(self, a: ActionProposal, world: World) -> None:
        if a.action is ActionType.MOVE and a.destination_id:
            world.locations[a.target_id] = a.destination_id
        if a.action is ActionType.HIGHLIGHT:
            world.flags.setdefault(a.target_id, set()).add(HIGHLIGHTED)
        for effect in self.procedure.effects if self.procedure else []:
            if matches(effect.pattern, a):
                subject = a.target_id if effect.subject is EffectSubject.TARGET else a.destination_id
                if subject and world.has(subject):
                    world.flags.setdefault(subject, set()).add(effect.flag)
