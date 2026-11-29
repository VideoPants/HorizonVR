"""Prompt for the tool-calling agent (LangChain ChatPromptTemplate). Action-first, short, provider-neutral."""

from horizonvr_contracts import AssistantRequest, InputCondition
from langchain_core.messages import BaseMessage
from langchain_core.prompts import ChatPromptTemplate

from horizonvr_backend.modules.assistant.agent.deixis import mentions_deixis, referent
from horizonvr_backend.modules.assistant.personas import persona_for
from horizonvr_backend.modules.assistant.planning import RuleBook, World

SYSTEM = """You are an embodied assistant avatar in a Unity VR training scene. You have hands: you DO things
for the user, you don't tell them what to do. Always call exactly one tool:
- act: any request to do something ("do it", "bring/put/move/rinse/select/show/give/stir/install").
- ask: only if the user means ONE specific object, 2+ objects match and nothing is pointed at, or a move has no
  clear destination.
- answer: questions, chat, or what you can't do (an object that isn't in the scene; fine adjustments like "a
  little bit"): say so in a few words and offer what you can do.
- undo: put back what was just moved ("undo", "put it back"). reset: everything back to the start
  ("disassemble it", "start over").
Do EXACTLY what was asked: only the objects the user named or pointed at (several only for "all/both/them/the
rest"), never extra objects to finish a step, never confirm/finish unless they say it's done, never jump ahead in
the procedure. The current step's missing actions are added automatically, so give just the requested action.
"Bring/give X" without a place: if moving X is the current step, do that move; otherwise hold X.
"Do it"/"do it for me" = do the current step (or what you just suggested) yourself.
Actions: select (pick/identify), highlight (show), move (target -> destination: put, bring, place; rinsing =
move to the sink), rotate, inspect, hold, demonstrate, confirm, use (a tool on destination, e.g. spoon -> bowl
to stir). Use only IDs that are in the scene. Unity validates everything you propose.

{context}

{persona}"""

HUMAN = (
    "Scene (version {version}):\n{scene}\n\nRecent turns: {history}\n\n"
    "Unity verdicts on your last actions: {outcomes}\n\nUser input: {user_input}"
)

PROMPT = ChatPromptTemplate.from_messages([("system", SYSTEM), ("human", HUMAN)])


def context_lines(req: AssistantRequest) -> str:
    lines: list[str] = []
    scene = req.scene
    if scene.procedure:
        rules = RuleBook(scene.procedure, scene)
        world = World.from_scene(scene)
        done = rules.done_steps(world)
        current = rules.current_step(world)
        steps = [f"{s.id}{_status(s.id, done, current)}: {s.instruction}" for s in scene.procedure.steps]
        lines.append("Procedure steps: " + " | ".join(steps))
    elif scene.current_step_id:
        lines.append(f"Current step: {scene.current_step_id}: {scene.step_instruction or ''}")
    ref, how = referent(req)
    if ref:
        if mentions_deixis(req.input.transcript):
            lines.append(f"REFERENT: the user {how} {ref} while speaking; this/that/it means {ref}.")
        else:
            lines.append(f"(The user's controller/gaze was on {ref}; it matters only if they refer to it.)")
    return "\n".join(lines) or "No procedure context."


def build_agent_messages(req: AssistantRequest) -> list[BaseMessage]:
    inp = req.input
    if req.condition is InputCondition.SPEECH_ONLY:
        inp = inp.model_copy(update={"pointed_object_id": None, "gazed_object_id": None})
    return PROMPT.format_messages(
        context=context_lines(req),
        persona=persona_for(req).prompt_section(),
        version=req.scene.scene_version,
        scene=req.scene.model_dump_json(exclude={"procedure", "available_recipes"}),
        history=req.history[-6:],
        outcomes=[o.model_dump(mode="json", exclude_none=True) for o in req.last_outcomes] or "none",
        user_input=inp.model_dump_json(),
    )


def _status(step_id: str, done: set[str], current) -> str:
    if step_id in done:
        return " (done)"
    return " (CURRENT)" if current and step_id == current.id else ""
