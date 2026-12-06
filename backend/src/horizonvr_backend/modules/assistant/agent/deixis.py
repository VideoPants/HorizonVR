"""Deictic references ("this", "that", "it", "the one I'm pointing at") resolved to the pointed/gazed object."""

import re

from horizonvr_contracts import AssistantRequest, InputCondition

_DEICTIC = re.compile(
    r"\b(this|that|these|those|it|here|there|this one|that one|the one i'?m (pointing|looking) (at|to))\b"
)


def mentions_deixis(transcript: str) -> bool:
    return bool(_DEICTIC.search(transcript.lower()))


def referent(req: AssistantRequest) -> tuple[str | None, str | None]:
    """(object id, how it was indicated) — the controller ray wins over the headset direction."""
    if req.condition is InputCondition.SPEECH_ONLY:
        return None, None
    ids = {o.id for o in req.scene.objects}
    if req.input.pointed_object_id in ids:
        return req.input.pointed_object_id, "pointed at with the controller"
    if req.input.gazed_object_id in ids:
        return req.input.gazed_object_id, "looked at"
    return None, None
