"""Offline A/B: structured graph vs tool-calling agent on the shipped cases, same deterministic fake models.

Models (tests/fakes oracles):
  literal  - proposes exactly the requested end actions, never the prerequisite steps (seen live: 'move tomato to
             sink' during 'identify' -> wrong_step, spoken as 'First: find the tomato...').
  hesitant - first reply to a request is guidance (or a question when something is pointed at), like the live
             'Which tomato are you referring to?'; answers properly only when pushed (second call).
Run: uv run python -m tests.eval_offline   (from backend/)
"""

import asyncio
import json

from horizonvr_backend.core.config import REPO_ROOT
from horizonvr_backend.modules.evaluation.cases import load_cases
from horizonvr_backend.modules.evaluation.runner import run_profile
from horizonvr_backend.modules.llm import ModelHub
from horizonvr_backend.modules.llm.config import LLMConfig

from tests import fakes

CASES = load_cases(REPO_ROOT / "config" / "eval" / "cases.yaml")
BY_TRANSCRIPT = {c.transcript: c for c in CASES.cases}
PERFECT = fakes.perfect(BY_TRANSCRIPT)


def hesitant(scene: dict, user: dict, pushed: bool) -> dict:
    good = PERFECT(scene, user)
    if pushed or good["kind"] != "action":
        return good
    if user.get("pointed_object_id"):
        return {
            "kind": "clarification",
            "speech": "Which one do you mean?",
            "clarification": {
                "question": "Which one do you mean?",
                "candidate_ids": [o["id"] for o in scene["objects"][:2]],
            },
        }
    return {"kind": "guidance", "speech": "First, find the vegetables on the table."}


def config() -> LLMConfig:
    return LLMConfig.model_validate(
        {
            "default_profile": "literal",
            "providers": {"vendor": {"model_provider": "oracle"}},
            "models": {
                "literal": {"provider": "vendor", "model": "literal"},
                "hesitant": {"provider": "vendor", "model": "hesitant"},
            },
            "profiles": {
                "literal": {"roles": {"planner": ["literal"]}},
                "hesitant": {"roles": {"planner": ["hesitant"]}},
            },
        }
    )


def summary(rows: list[dict]) -> str:
    act = [r for r in rows if r["expect"] == "action"]
    acted = sum(r["reply_kind"] == "action" and r["n_valid_actions"] > 0 for r in act)
    goal = sum(r["task_success"] for r in act)
    ok = sum(r["task_success"] for r in rows)
    return f"success {ok}/{len(rows)}; action cases: acted {acted}/{len(act)}, goal {goal}/{len(act)}"


async def main() -> dict:
    fakes.ORACLES["literal"] = PERFECT
    fakes.ORACLES["hesitant"] = hesitant
    hub = ModelHub(config())
    out = {}
    for profile in ("literal", "hesitant"):
        for agent in ("structured", "tools"):
            rows = await run_profile(hub, profile, CASES, include_faults=False, agent=agent)
            out[f"{profile}/{agent}"] = summary(rows)
            print(f"{profile:<9} {agent:<10} {out[f'{profile}/{agent}']}")
    return out


if __name__ == "__main__":
    print(json.dumps(asyncio.run(main()), indent=1))
