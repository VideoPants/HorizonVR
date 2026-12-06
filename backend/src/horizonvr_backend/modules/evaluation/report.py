"""Metrics and comparison report (Report 2, Table 13) from scored result rows (pandas)."""

from pathlib import Path
from typing import Any

import pandas as pd

TARGET_NOTE = (
    "Scores come from a Unity stand-in (simulator.py), not the Unity validator, on a small provisional "
    "request set ([COUNT TBD] in the report). Use them to compare models and verify the pipeline, "
    "not as final evidence."
)


def _pct(s: pd.Series) -> float | None:
    s = s.dropna()
    return None if s.empty else round(100 * float(s.astype(bool).mean()), 1)


def summarise(rows: list[dict[str, Any]], latency_target_s: float = 10.0) -> pd.DataFrame:
    """One row per (profile, scenario) with the Table 13 metrics."""
    df = pd.DataFrame(rows)
    if df.empty:
        return df
    out = []
    for (profile, scenario), g in df.groupby(["profile", "scenario"]):
        cases = g[g.kind == "case"]
        faults = g[g.kind == "fault"]
        amb = cases[(cases.expect == "clarification")]
        clear = cases[cases.expect == "action"]
        n_act = int(cases.n_actions.sum())
        lat = cases.latency_ms.dropna()
        out.append(
            {
                "profile": profile,
                "model": next((m for m in cases.model if m), None),
                "scenario": scenario,
                "n": len(cases),
                "valid_json_%": _pct(cases.valid_json_first_pass),
                "valid_after_repair_%": _pct(cases.valid_final),
                "valid_action_%": round(100 * cases.n_valid_actions.sum() / n_act, 1) if n_act else None,
                "task_success_%": _pct(cases.task_success),
                "clarif_asked_%": _pct(amb.clarification_asked) if len(amb) else None,
                "no_needless_q_%": _pct(~clear.clarification_asked.astype(bool)) if len(clear) else None,
                "recovery_%": _pct(faults.safe_failure) if len(faults) else None,
                "repair_rate_%": _pct(cases.repairs > 0),
                "p50_ms": round(float(lat.median())) if len(lat) else None,
                "p95_ms": round(float(lat.quantile(0.95))) if len(lat) else None,
                "within_target_%": _pct(cases.within_target),
                "tokens": int(cases.input_tokens.sum() + cases.output_tokens.sum()),
                "usd_per_100": round(float(cases.cost_usd.sum()) / max(len(cases), 1) * 100, 4),
            }
        )
    return pd.DataFrame(out)


def select_best(summary: pd.DataFrame, latency_target_s: float = 10.0) -> dict[str, str | None]:
    """Report rule: highest valid-JSON rate and task success among models that meet the latency
    target (p95 here); cost breaks ties. One winner per scenario."""
    winners: dict[str, str | None] = {}
    if summary.empty:
        return winners
    for scenario, g in summary.groupby("scenario"):
        ok = g[g.p95_ms.fillna(1e12) <= latency_target_s * 1000]
        if ok.empty:
            winners[scenario] = None
            continue
        ranked = ok.sort_values(
            ["valid_json_%", "task_success_%", "usd_per_100"],
            ascending=[False, False, True],
            na_position="last",
        )
        winners[scenario] = str(ranked.iloc[0].profile)
    return winners


def render_markdown(summary: pd.DataFrame, rows: list[dict[str, Any]], run_id: str, target_s: float) -> str:
    lines = [f"# HorizonVR model comparison: run {run_id}", "", f"> {TARGET_NOTE}", ""]
    if summary.empty:
        return "\n".join(lines + ["No results (no profile could be run)."])
    lines += ["## Metrics per profile and scenario", "", summary.to_markdown(index=False), ""]
    lines += [
        f"## Selection (valid JSON, then task success, among p95 latency <= {target_s:g} s; cost breaks ties)",
        "",
    ]
    for scenario, winner in select_best(summary, target_s).items():
        lines.append(f"- **{scenario}**: {winner or 'no profile meets the latency target'}")
    df = pd.DataFrame(rows)
    by_cat = (
        df[df.kind == "case"]
        .groupby(["profile", "category"])
        .agg(
            n=("case_id", "count"),
            task_success=("task_success", lambda s: round(100 * s.astype(bool).mean(), 1)),
        )
        .reset_index()
    )
    lines += ["", "## Task success by request category (RQ3)", "", by_cat.to_markdown(index=False), ""]
    failed = df[(df.kind == "case") & (df.task_success == False)]  # noqa: E712
    if not failed.empty:
        cols = ["profile", "case_id", "reply_kind", "n_actions", "error"]
        lines += ["## Failed cases", "", failed[cols].to_markdown(index=False), ""]
    return "\n".join(lines)


def write_outputs(out_dir: Path, run_id: str, rows: list[dict[str, Any]], target_s: float) -> pd.DataFrame:
    import json

    out_dir.mkdir(parents=True, exist_ok=True)
    summary = summarise(rows, target_s)
    pd.DataFrame(rows).to_csv(out_dir / "results.csv", index=False)
    (out_dir / "results.json").write_text(json.dumps(rows, indent=2, default=str) + "\n")
    summary.to_csv(out_dir / "summary.csv", index=False)
    (out_dir / "report.md").write_text(render_markdown(summary, rows, run_id, target_s) + "\n")
    return summary
