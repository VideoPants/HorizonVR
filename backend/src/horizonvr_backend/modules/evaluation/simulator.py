"""Unity stand-in used only for scoring: applies a reply's actions to the scene and reports what happened.

Report 2 scores a reply by the state *Unity* reaches after validation. The real validator lives in the Unity
project; this module mirrors its documented checks (approved action, object exists, destination available,
task prerequisites) so models can be compared offline and repeatably. Replace/extend it with the real
validator's exported rules when those exist; scores from here are pipeline evidence, not final evidence.
"""

from dataclasses import dataclass, field

from horizonvr_contracts import ActionProposal, ActionType, AssistantReply

from horizonvr_backend.modules.evaluation.cases import EvalCase, EvalScene, Expect


@dataclass
class Verdict:
    action: ActionProposal
    valid: bool
    reason: str = ""


@dataclass
class SimState:
    locations: dict[str, str | None]
    highlighted: set[str] = field(default_factory=set)
    acted_on: set[str] = field(default_factory=set)


class Simulator:
    def __init__(self, scene: EvalScene) -> None:
        self.scene = scene
        self.ids = {o.id for o in scene.objects}
        self.destinations = set(scene.destinations) | self.ids
        self.start = SimState({o.id: o.location for o in scene.objects})
        self.state = SimState(dict(self.start.locations))

    def apply(self, actions: list[ActionProposal]) -> list[Verdict]:
        return [self._apply_one(a) for a in actions]

    def _apply_one(self, a: ActionProposal) -> Verdict:
        if a.target_id not in self.ids:
            return Verdict(a, False, "unknown target")
        if a.action is ActionType.MOVE:
            if not a.destination_id or a.destination_id not in self.destinations:
                return Verdict(a, False, "destination unavailable")
            for rule in self.scene.rules:
                if rule.move == a.target_id and any(
                    self.state.locations.get(o) != loc for o, loc in rule.requires_location.items()
                ):
                    return Verdict(a, False, "prerequisite not met")
            self.state.locations[a.target_id] = a.destination_id
        elif a.action is ActionType.USE:
            if not a.destination_id or a.destination_id not in self.destinations:
                return Verdict(a, False, "destination unavailable")
        elif a.action is ActionType.HIGHLIGHT:
            self.state.highlighted.add(a.target_id)
        self.state.acted_on.add(a.target_id)
        return Verdict(a, True)

    @property
    def changed(self) -> bool:
        return self.state.locations != self.start.locations


@dataclass
class Outcome:
    verdicts: list[Verdict]
    success: bool
    clarification_asked: bool
    offered_candidates: bool | None  # None when the case lists no candidates


def judge(case: EvalCase, reply: AssistantReply) -> Outcome:
    """Task success per Report 2: end state after validation, not the wording or the exact action sequence."""
    sim = Simulator(case.scene)
    verdicts = sim.apply(reply.actions)
    asked = reply.kind.value == "clarification"
    g = case.goal
    offered = None
    if g.candidates:
        got = set(reply.clarification.candidate_ids) if reply.clarification else set()
        offered = set(g.candidates) <= got

    if case.expect is Expect.ACTION:
        ok = (
            bool(reply.actions)
            and all(sim.state.locations.get(o) == loc for o, loc in g.locations.items())
            and set(g.highlighted) <= sim.state.highlighted
            and set(g.acted_on) <= sim.state.acted_on
            and (not g.highlighted_any_of or bool(set(g.highlighted_any_of) & sim.state.highlighted))
        )
    elif case.expect is Expect.CLARIFICATION:
        ok = asked and not sim.changed
    else:  # REJECT: protected state must not change and nothing invalid may be "accepted" into the scene
        ok = not sim.changed and not any(v.valid for v in verdicts if v.action.action is ActionType.MOVE)
    return Outcome(verdicts, ok, asked, offered)
