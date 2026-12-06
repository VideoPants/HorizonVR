"""The agent's tools: the 9-action catalogue behind `act`, plus `ask`, `answer`, `undo` and `reset`.

Plain OpenAI-style function schemas (what `bind_tools` sends to every provider). Deliberately flat: no `$ref`,
`anyOf`, `default` or optional enums, which some OpenAI-compatible APIs (DeepSeek) truncate or mangle, and
`say` comes first so a cut-off reply still carries its words. Execution happens in the graph's `tools` node.
"""

from horizonvr_contracts import ActionType


def _fn(name: str, description: str, properties: dict, required: list[str]) -> dict:
    return {
        "type": "function",
        "function": {
            "name": name,
            "description": description,
            "parameters": {"type": "object", "properties": properties, "required": required},
        },
    }


_SAY = {"type": "string", "description": "Very short spoken sentence, max 12 words."}
_ACTION = {
    "type": "object",
    "properties": {
        "action": {"type": "string", "enum": [a.value for a in ActionType]},
        "target_id": {"type": "string", "description": "Object ID from the scene"},
        "destination_id": {"type": "string", "description": "Zone/object ID (move, use only)"},
    },
    "required": ["action", "target_id"],
}

ACT = _fn(
    "act",
    'DO what the user asked, in the scene (move, put, bring, rinse, select, show, give, stir, "do it"). One action '
    "per object the user named or pointed at; several only if they said all/both/them. Missing earlier steps of "
    "the CURRENT step are added automatically.",
    {"say": _SAY, "actions": {"type": "array", "items": _ACTION, "description": "In order. Scene IDs only."}},
    ["say", "actions"],
)
ASK = _fn(
    "ask",
    "Ask ONLY when the user means one specific object, 2+ objects match and nothing is pointed at; or when a "
    "move has no clear destination.",
    {
        "question": {"type": "string", "description": "Short question naming the options"},
        "candidate_ids": {"type": "array", "items": {"type": "string"}, "description": "Matching object IDs"},
    },
    ["question"],
)
ANSWER = _fn(
    "answer",
    "Reply without acting: questions, chat, or something you cannot do (unknown object, fine adjustments).",
    {
        "say": {"type": "string", "description": "Short spoken answer, max 25 words."},
        "highlight_ids": {"type": "array", "items": {"type": "string"}, "description": "Objects to show"},
    },
    ["say"],
)
UNDO = _fn(
    "undo",
    'Put back what was just moved: "undo that", "put it back", "go back to how it was".',
    {"say": _SAY},
    ["say"],
)
RESET = _fn(
    "reset",
    'Take everything back to the start: "disassemble it", "start over", "put everything back".',
    {"say": _SAY},
    ["say"],
)

TOOLS = [ACT, ASK, ANSWER, UNDO, RESET]
