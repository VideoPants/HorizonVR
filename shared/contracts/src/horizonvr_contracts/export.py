"""Export JSON Schemas so the Unity client (C#) can validate/generate types."""

import json
import sys
from pathlib import Path

from pydantic import BaseModel

from horizonvr_contracts import AssistantReply, AssistantRequest

MODELS: dict[str, type[BaseModel]] = {
    "assistant_request": AssistantRequest,
    "assistant_reply": AssistantReply,
}


def main() -> None:
    out = Path(sys.argv[1]) if len(sys.argv) > 1 else Path(__file__).parents[2] / "schemas"
    out.mkdir(parents=True, exist_ok=True)
    for name, model in MODELS.items():
        path = out / f"{name}.schema.json"
        path.write_text(json.dumps(model.model_json_schema(), indent=2) + "\n")
        print(f"wrote {path}")


if __name__ == "__main__":
    main()
