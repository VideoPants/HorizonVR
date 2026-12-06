import json
from pathlib import Path

import pytest
import yaml
from horizonvr_backend.modules.evaluation import report, runner
from horizonvr_backend.modules.evaluation.cases import load_cases
from horizonvr_backend.modules.evaluation.cli import app
from horizonvr_backend.modules.evaluation.models import EvalResult, EvalRun
from horizonvr_backend.modules.llm.config import LLMConfig, load_config
from sqlmodel import Session, SQLModel, create_engine, select
from typer.testing import CliRunner

from tests import fakes
from tests.conftest import FAKE_CONFIG

REPO = Path(__file__).resolve().parents[2]
CASES = load_cases(REPO / "config" / "eval" / "cases.yaml")
BY_TRANSCRIPT = {c.id: c for c in CASES.cases}
BY_TRANSCRIPT = {c.transcript: c for c in CASES.cases}


def eval_cfg() -> LLMConfig:
    raw = yaml.safe_load(yaml.safe_dump(FAKE_CONFIG))
    raw["providers"] = {"vendor": {"model_provider": "oracle"}}
    raw["models"] = {
        "good": {"provider": "vendor", "model": "good", "price_per_mtok": {"input": 1.0, "output": 2.0}},
        "bad": {"provider": "vendor", "model": "bad"},
    }
    raw["profiles"] = {
        "alpha": {"deadline_s": 5, "roles": {"planner": ["good"]}},
        "beta": {"deadline_s": 5, "roles": {"planner": ["bad"]}},
        "gamma": {"enabled": False, "roles": {"planner": ["good"]}},
    }
    raw["default_profile"] = "alpha"
    return LLMConfig.model_validate(raw)


@pytest.fixture(autouse=True)
def oracles():
    fakes.ORACLES["good"] = fakes.perfect(BY_TRANSCRIPT)
    fakes.ORACLES["bad"] = fakes.weak


def test_case_set_is_consistent():
    assert len(CASES.cases) >= 12 and len(CASES.faults) == 4
    cats = {c.category.value for c in CASES.cases}
    assert cats == {"clear", "ambiguous", "multi_step", "changed_state", "invalid"}
    assert {c.scene.scenario.value for c in CASES.cases} == {"cooking", "pc_assembly"}
    for c in CASES.cases:  # goals only mention things that exist in the scene
        ids = {o.id for o in c.scene.objects} | set(c.scene.destinations)
        mentioned = {*c.goal.locations, *c.goal.locations.values(), *c.goal.highlighted,
                     *c.goal.highlighted_any_of, *c.goal.candidates}  # fmt: skip
        assert mentioned <= ids, (c.id, mentioned - ids)
    changed = next(c for c in CASES.cases if c.id == "cook-changed-state")
    assert {o.id: o.location for o in changed.scene.objects}["KT01_Tomato"] == "KW01_Sink"


@pytest.mark.asyncio
async def test_perfect_model_scores_100_on_shipped_cases():
    """Proves the cases, the Unity stand-in and the scorer agree with each other."""
    rows = await runner.run_eval(eval_cfg(), CASES, ["alpha"])
    cases = [r for r in rows if r["kind"] == "case"]
    assert len(cases) == len(CASES.cases)
    failed = [r["case_id"] for r in cases if not r["task_success"]]
    assert failed == []
    assert all(r["valid_json_first_pass"] for r in cases)


@pytest.mark.asyncio
async def test_two_profiles_compared_and_best_selected(tmp_path):
    cfg = eval_cfg()
    rows = await runner.run_eval(cfg, CASES, ["alpha", "beta"])
    summary = report.write_outputs(tmp_path, "t1", rows, cfg.eval.latency_target_s)
    by = summary.set_index(["profile", "scenario"])
    assert by.loc[("alpha", "cooking"), "task_success_%"] == 100.0
    assert by.loc[("beta", "cooking"), "task_success_%"] <= 60
    assert by.loc[("alpha", "pc_assembly"), "clarif_asked_%"] == 100.0
    assert by.loc[("beta", "pc_assembly"), "clarif_asked_%"] == 0.0
    assert by.loc[("alpha", "cooking"), "usd_per_100"] > 0  # priced model: tokens -> cost
    assert by.loc[("beta", "cooking"), "usd_per_100"] == 0  # unpriced/local: no API cost
    assert report.select_best(summary, 10) == {"cooking": "alpha", "pc_assembly": "alpha"}
    for name in ("results.csv", "results.json", "summary.csv", "report.md"):
        assert (tmp_path / name).stat().st_size > 0
    assert "## Selection" in (tmp_path / "report.md").read_text()
    assert len(json.loads((tmp_path / "results.json").read_text())) == len(rows)


@pytest.mark.asyncio
async def test_fault_injection_recovers_safely_for_any_model():
    rows = await runner.run_eval(eval_cfg(), CASES, ["beta"])
    faults = [r for r in rows if r["kind"] == "fault"]
    assert len(faults) == 4 and all(r["safe_failure"] for r in faults)
    assert all(r["input_tokens"] == 0 for r in faults)  # no model call, no cost


@pytest.mark.asyncio
async def test_results_persist_to_database():
    cfg = eval_cfg()
    rows = await runner.run_eval(cfg, CASES, ["alpha"], only={"cook-clear-move", "fault-timeout"})
    engine = create_engine("sqlite://")
    SQLModel.metadata.create_all(engine)
    with Session(engine) as s:
        runner.persist(s, "run-x", cfg, ["alpha"], rows)
        assert s.exec(select(EvalRun)).one().n_results == len(rows)
        assert {r.case_id for r in s.exec(select(EvalResult))} >= {"cook-clear-move", "fault-timeout"}


@pytest.mark.asyncio
async def test_profile_without_key_is_skipped_not_fatal(monkeypatch):
    monkeypatch.delenv("OPENROUTER_API_KEY", raising=False)
    cfg = load_config(REPO / "config" / "models.yaml")
    msgs: list[str] = []
    rows = await runner.run_eval(cfg, CASES, ["openrouter"], progress=msgs.append)
    assert rows == [] and "skipped" in msgs[0]


def test_dry_run_lists_local_and_other_profiles_without_calls():
    res = CliRunner().invoke(app, ["run", "--dry-run", "--all"])
    assert res.exit_code == 0, res.output
    for name in (
        "openrouter",
        "qwen-local",
        "gemma-local",
        "gemini",
        "claude",
        "qwen-lmstudio",
        "opencode-zen",
    ):
        assert name in res.output
    assert "nothing was called" in res.output and "sk-" not in res.output


def test_default_matrix_is_only_enabled_profile():
    res = CliRunner().invoke(app, ["run", "--dry-run"])
    from horizonvr_backend.modules.llm.config import load_config

    enabled = load_config(REPO / "config" / "models.yaml").eval_profiles()
    assert f"profiles in run: {enabled}" in res.output
