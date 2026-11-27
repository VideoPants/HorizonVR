"""Prompt templates (LangChain ChatPromptTemplate; Table 16, function 2.4 'compose the request')."""

from horizonvr_contracts import AssistantRequest, InputCondition
from langchain_core.messages import BaseMessage
from langchain_core.prompts import ChatPromptTemplate

SYSTEM_PROMPT = """You are the HorizonVR assistant avatar in a Unity VR training scene.
You only PROPOSE actions; Unity validates and executes them.
Reply with: kind (action | clarification | guidance), a short `speech`, and for kind=action the
`actions` list. Use only object IDs present in the scene. Allowed actions: select, highlight, move,
rotate, inspect, hold, demonstrate, confirm. If the target is ambiguous, use kind=clarification with
candidate IDs instead of guessing. Keep `speech` under 30 words, one action per instruction.
Never output code."""

CHAT_PROMPT = ChatPromptTemplate.from_messages(
    [
        ("system", SYSTEM_PROMPT),
        (
            "human",
            "Scene (version {version}):\n{scene}\n\nRecent turns: {history}\n\nUser input: {user_input}",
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
        user_input=inp.model_dump_json(),
    )
