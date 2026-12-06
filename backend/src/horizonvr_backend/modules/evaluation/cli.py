"""`uv run horizonvr-eval ...` (or `make eval`). Typer CLI around the runner."""

import asyncio
import os
from datetime import UTC, datetime
from pathlib import Path
from typing import Annotated

import pandas as pd
import typer

from horizonvr_backend.core.config import REPO_ROOT, get_settings
from horizonvr_backend.modules.evaluation import report, runner
from horizonvr_backend.modules.evaluation.cases import load_cases
from horizonvr_backend.modules.llm.config import LLMConfig, load_config

app = typer.Typer(add_completion=False, help="Compare LLM profiles on the HorizonVR benchmark request set.")


def _load() -> tuple[LLMConfig, Path]:
    s = get_settings()  # also loads .env so API keys are visible
    cfg = load_config(s.models_file)
    cases = cfg.eval.cases_file
    return cfg, cases if cases.is_absolute() else REPO_ROOT / cases


def matrix(cfg: LLMConfig, profiles: list[str] | None, all_profiles: bool) -> list[str]:
    if profiles:
        unknown = [p for p in profiles if p not in cfg.profiles]
        if unknown:
            raise typer.BadParameter(f"unknown profile(s): {unknown}; known: {sorted(cfg.profiles)}")
        return profiles
    return sorted(cfg.profiles) if all_profiles else cfg.eval_profiles()


def describe(cfg: LLMConfig, names: list[str]) -> pd.DataFrame:
    rows = []
    for n in sorted(cfg.profiles):
        p = cfg.profiles[n]
        chain = [f"{cfg.models[a].provider}:{cfg.models[a].model}" for a in p.roles["planner"]]
        keyenv = {cfg.providers[cfg.models[a].provider].api_key_env for a in p.roles["planner"]} - {None}
        rows.append(
            {
                "profile": n,
                "enabled": p.enabled,
                "in_this_run": n in names,
                "planner_chain": " -> ".join(chain),
                "base_url": cfg.providers[cfg.models[p.roles["planner"][0]].provider].base_url or "(provider default)",
                "key_env": ",".join(sorted(keyenv)) or "-",
                "key_present": all(bool(os.environ.get(k)) for k in keyenv) if keyenv else None,
                "timeout_s/deadline_s": f"{p.timeout_s:g}/{p.deadline_s:g}",
            }
        )
    return pd.DataFrame(rows)


@app.command("run")
def run_cmd(
    profiles: Annotated[
        list[str] | None, typer.Option("--profile", "-p", help="Profile(s); default = eval matrix")
    ] = None,
    all_profiles: Annotated[bool, typer.Option("--all", help="Every declared profile, even disabled ones")] = False,
    repeats: Annotated[int, typer.Option(help="Repeats of the whole case set")] = 1,
    only: Annotated[list[str] | None, typer.Option("--case", help="Only these case ids")] = None,
    no_faults: Annotated[bool, typer.Option(help="Skip TC06 fault injection")] = False,
    pause: Annotated[float, typer.Option(help="Seconds between requests (rate limits)")] = 0.0,
    out: Annotated[Path | None, typer.Option(help="Output dir (default var/eval/<run id>)")] = None,
    no_db: Annotated[bool, typer.Option(help="Do not write results to the database")] = False,
    dry_run: Annotated[bool, typer.Option(help="Show what would run; make no model calls")] = False,
) -> None:
    cfg, cases_path = _load()
    case_set = load_cases(cases_path)
    names = matrix(cfg, profiles, all_profiles)
    only_ids = set(only) if only else None
    n_calls = runner.expected_calls(case_set, repeats, only_ids) * len(names)

    typer.echo(describe(cfg, names).to_markdown(index=False))
    typer.echo(
        f"\ncases: {len(case_set.cases)} + {len(case_set.faults)} fault cases | profiles in run: {names}"
        f"\nmodel calls: about {n_calls} (+ repairs); fault cases make none"
    )
    if dry_run:
        typer.echo("\n--dry-run: nothing was called.")
        return

    run_id = datetime.now(UTC).strftime("%Y%m%d-%H%M%S")
    rows = asyncio.run(
        runner.run_eval(
            cfg, case_set, names, repeats=repeats, include_faults=not no_faults, only=only_ids,
            pause_s=pause, progress=typer.echo,
        )
    )  # fmt: skip
    out_dir = out or REPO_ROOT / "var" / "eval" / run_id
    summary = report.write_outputs(out_dir, run_id, rows, cfg.eval.latency_target_s)
    if not no_db and rows:
        try:
            from sqlmodel import Session

            from horizonvr_backend.core.db import get_engine, init_db

            init_db()
            with Session(get_engine()) as session:
                runner.persist(session, run_id, cfg, names, rows)
            typer.echo(f"saved {len(rows)} results to the database (run {run_id})")
        except Exception as exc:  # DB down must not lose the file outputs
            typer.echo(f"warning: database not updated ({type(exc).__name__}); files were written")
    typer.echo(f"\n{summary.to_markdown(index=False) if not summary.empty else 'no results'}")
    typer.echo(f"\nfiles: {out_dir}/(results.csv, results.json, summary.csv, report.md)")


@app.command("profiles")
def profiles_cmd() -> None:
    """List declared profiles and whether they are enabled / have keys."""
    cfg, _ = _load()
    typer.echo(describe(cfg, cfg.eval_profiles()).to_markdown(index=False))


def main() -> None:
    app()


if __name__ == "__main__":
    main()
