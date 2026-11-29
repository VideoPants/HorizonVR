"""'Act, don't instruct' guard: a clear request must get actions, not a lecture telling the user to do it.

If the user asked the avatar to do something and the model answered with guidance only, one repair pass asks
it to propose the actions (Unity still validates them). With no repair budget left the guidance passes through.
"""

import re

from horizonvr_contracts import AssistantRequest, ReplyKind

from horizonvr_backend.modules.assistant.graph.state import LLMOutput

_REQUEST = re.compile(
    r"\b(select|pick|grab|take|hold|put|place|move|add|drop|rinse|wash|clean|stir|mix|combine|highlight|"
    r"show me|point|confirm|finish|bring|hand me|give me|do it|do that|do this|for me|yourself|install|mount|seat|"
    r"insert|plug|disassemble|take (it )?apart|undo|put (it|them|everything) back|reset|start over)\b"
)
_QUESTION = re.compile(r"^\s*(what|why|how|when|where|who|can you hear|are you|is it|should i)\b")
_NOT_A_SCENE_ACTION = re.compile(r"\b(code|script|execute|import|os\.system)\b")

ISSUE = (
    "The user asked YOU to do this. Reply kind=action with the actions that do it and say what you are doing; "
    "Unity refuses actions that are not allowed yet. Use clarification only if the target is ambiguous."
)


def wants_action(transcript: str) -> bool:
    text = transcript.lower()
    return bool(_REQUEST.search(text)) and not _QUESTION.search(text) and not _NOT_A_SCENE_ACTION.search(text)


def instruct_issue(out: LLMOutput, req: AssistantRequest) -> str | None:
    if out.kind is ReplyKind.GUIDANCE and not out.actions and wants_action(req.input.transcript):
        return ISSUE
    return None
