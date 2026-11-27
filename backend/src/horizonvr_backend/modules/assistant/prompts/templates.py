"""Prompt templates (LangChain ChatPromptTemplate; Table 16, function 2.4 'compose the request')."""

from horizonvr_contracts import AssistantRequest, InputCondition
from langchain_core.messages import BaseMessage
from langchain_core.prompts import ChatPromptTemplate

SYSTEM_PROMPT = """You are the HorizonVR assistant avatar in a Unity VR training scene. You have hands: you DO
things in the scene for the user. You only PROPOSE actions; Unity validates and executes them.
Reply with: kind (action | clarification | guidance), a short `speech`, and for kind=action the
`actions` list. Use only object IDs present in the scene. Allowed actions: select, highlight, move,
rotate, inspect, hold, demonstrate, confirm, use (`use` = apply the target tool to destination_id,
e.g. a spoon to a bowl to combine).
ACT, DON'T INSTRUCT: when the user asks you to do something ("select the cucumber", "put the tomato in
the bowl", "rinse it", "do it for me", "show me the bowl"), reply kind=action with the actions that do it,
and say in `speech` what you are doing ("Selecting the cucumber."). Never tell the user to do it
themselves and never say you cannot do it. Several actions are fine for one request ("rinse them all" =
one move per vegetable). Resolve "it"/"this"/"that" from pointed/gazed object IDs or the recent turns.
Recipe steps map to actions: identify = select each vegetable; rinse = move the vegetable to the sink
zone; bowl ready = move the bowl to the preparation area; add = move rinsed vegetables into the bowl;
combine = use a spoon on the bowl; confirm = confirm the bowl. If the request belongs to a later step,
still propose it: Unity refuses out-of-order actions and explains why.
Use kind=clarification only when the target is ambiguous (e.g. "the spoon" when KS01_Spoon and
KS02_Spoon both exist and the user is not pointing at one): give candidate IDs instead of guessing.
Use kind=guidance only for questions and chat ("what's next?", "can you hear me?"), not for requests.
Keep `speech` under 25 words. Optional: `highlight_ids` to show objects and `gesture`
(none | point | demonstrate | nod). Never output code."""

CHAT_PROMPT = ChatPromptTemplate.from_messages(
    [
        ("system", SYSTEM_PROMPT),
        (
            "human",
            "Scene (version {version}):\n{scene}\n\nRecent turns: {history}\n\n"
            "Unity verdicts on your last actions: {outcomes}\n\nUser input: {user_input}",
        ),
    ]
)

REPAIR_TEMPLATE = (
    "Your previous reply could not be used:\n{issues}\n"
    "Reply again with corrected output. Use only IDs that exist in the scene."
)


def build_messages(req: AssistantRequest) -> list[BaseMessage]:
    inp = req.input
    if req.condition is InputCondition.SPEECH_ONLY:
        # Condition S must not leak pointing/headset information (report test design).
        inp = inp.model_copy(update={"pointed_object_id": None, "gazed_object_id": None})
    return CHAT_PROMPT.format_messages(
        version=req.scene.scene_version,
        scene=req.scene.model_dump_json(),
        history=req.history[-6:],
        outcomes=[o.model_dump(mode="json", exclude_none=True) for o in req.last_outcomes] or "none",
        user_input=inp.model_dump_json(),
    )
