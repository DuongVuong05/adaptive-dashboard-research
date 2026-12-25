#!/usr/bin/env python3
"""
Phase 4.4 End-to-End Evaluation CLI (`scripts/run_full_evaluation.py`).

Wires together all GVHD-approved Phase 4.4 modules (QD-1..QD-5):
  1. Loads processed CSV datasets (or extracts read-only from PostgreSQL via --from-db).
  2. Filters by --phase (PILOT|MAIN) when ExperimentPhase column is present.
  3. Runs repeated-measures statistical analysis on DurationMs (with success_col="IsSuccessful"),
     ClickCount, SUS, Raw NASA-TLX (with Delta_TLX = +5.0/100 safety check), TrustScore,
     McNemar on IsSuccessful, Planned Test Families (F1/F2/F3 Holm-Bonferroni),
     and D2_OFF vs D2_ON Carryover analysis.
  4. Runs offline ranking evaluation (Primary Axis 3A + optional Secondary Axis 2A, strictly
     unmerged per QD-1 PA-3 v1.1) when valid independent ground truth is provided.
  5. Exports JSON summary + matplotlib PNG charts into --output-dir.
"""

from __future__ import annotations

import argparse
import json
import sys
from pathlib import Path
from typing import Any, Dict

import pandas as pd

REPO_ROOT = Path(__file__).resolve().parents[1]
AI_SERVICE_DIR = REPO_ROOT / "ai-service"
if str(AI_SERVICE_DIR) not in sys.path:
    sys.path.insert(0, str(AI_SERVICE_DIR))

from evaluation import (  # noqa: E402
    DatabaseConfig,
    ExperimentDataCleaner,
    ExperimentDataExtractor,
    PostgresReadOnlyClient,
    load_independent_ground_truth,
    ranking_metrics,
    statistical_analysis,
    visualization,
)


def parse_args() -> argparse.Namespace:
    parser = argparse.ArgumentParser(description="Run AdaptiveDashboardResearch Phase 4.4 Evaluation Pipeline.")
    parser.add_argument("--input-dir", type=Path, default=REPO_ROOT / "data" / "processed", help="Directory containing processed CSVs.")
    parser.add_argument("--from-db", action="store_true", help="Extract live read-only data from PostgreSQL instead of reading CSVs.")
    parser.add_argument("--phase", type=str, default=None, choices=["PILOT", "MAIN"], help="Optional ExperimentPhase filter (PILOT or MAIN).")
    parser.add_argument("--ground-truth", type=Path, default=None, help="Path to independent Primary Axis 3A Ground Truth CSV.")
    parser.add_argument("--ground-truth-sha256", type=str, default=None, help="Optional expected SHA-256 freeze hash for Ground Truth CSV.")
    parser.add_argument("--secondary-ground-truth", type=Path, default=None, help="Optional Secondary Axis 2A Ground Truth CSV (never merged with 3A).")
    parser.add_argument("--output-dir", type=Path, default=REPO_ROOT / "results" / "evaluation", help="Output directory for JSON & PNG reports.")
    parser.add_argument("--no-plots", action="store_true", help="Skip matplotlib figure generation.")
    return parser.parse_args()


def _filter_phase(df: pd.DataFrame, phase: str | None) -> pd.DataFrame:
    if phase is None or df.empty or "ExperimentPhase" not in df.columns:
        return df
    return df[df["ExperimentPhase"].astype(str).str.strip().str.upper() == phase.upper()].copy()


def main() -> int:
    args = parse_args()
    args.output_dir.mkdir(parents=True, exist_ok=True)

    gt_df = None
    gt_hash = None
    if args.ground_truth:
        gt_df, gt_hash = load_independent_ground_truth(args.ground_truth, args.ground_truth_sha256)

    sec_gt_df = None
    if args.secondary_ground_truth:
        sec_gt_df, _ = load_independent_ground_truth(args.secondary_ground_truth)

    if args.from_db:
        cfg = DatabaseConfig.from_environment()
        client = PostgresReadOnlyClient(cfg)
        extractor = ExperimentDataExtractor(client)
        raw_tables = extractor.extract_all_tables()
        if gt_df is not None:
            raw_tables["IndependentGroundTruth"] = gt_df
        cleaner = ExperimentDataCleaner()
        cleaned_tables = cleaner.clean_all_raw_tables(raw_tables)
        processed = cleaner.build_processed_datasets(cleaned_tables)
        exp_df = processed["experiment_dataset"]
        survey_df = processed["survey_dataset"]
        ranking_df = processed["ranking_dataset"]
    else:
        exp_path = args.input_dir / "experiment_dataset.csv"
        survey_path = args.input_dir / "survey_dataset.csv"
        rank_path = args.input_dir / "ranking_dataset.csv"
        exp_df = pd.read_csv(exp_path) if exp_path.exists() else pd.DataFrame()
        survey_df = pd.read_csv(survey_path) if survey_path.exists() else pd.DataFrame()
        ranking_df = pd.read_csv(rank_path) if rank_path.exists() else pd.DataFrame()

    exp_df = _filter_phase(exp_df, args.phase)
    survey_df = _filter_phase(survey_df, args.phase)
    ranking_df = _filter_phase(ranking_df, args.phase)

    summary: Dict[str, Any] = {
        "phase_filter": args.phase,
        "ground_truth_sha256": gt_hash,
        "experiment_rows": int(len(exp_df)),
        "survey_rows": int(len(survey_df)),
        "ranking_rows": int(len(ranking_df)),
        "statistical_analyses": {},
        "planned_test_families": {},
        "carryover_analyses": {},
        "nasa_tlx_safety_check": None,
        "ranking_evaluation": None,
        "generated_figures": [],
    }

    if not exp_df.empty and {"ParticipantCode", "DashboardCondition", "DurationMs"}.issubset(exp_df.columns):
        success_col = "IsSuccessful" if "IsSuccessful" in exp_df.columns else None
        dur_res = statistical_analysis.compare_repeated_measures(
            exp_df,
            participant_col="ParticipantCode",
            condition_col="DashboardCondition",
            value_col="DurationMs",
            pairs=[("D0", "D1"), ("D1", "D2_ON"), ("D0", "D2_ON")],
            success_col=success_col,
        )
        summary["statistical_analyses"]["DurationMs"] = dur_res
        summary["planned_test_families"]["F1_RQ1_RQ2_DurationMs"] = (
            statistical_analysis.apply_holm_to_recommended_tests(dur_res["primary"]["pairwise"])
        )
        if not args.no_plots:
            desc = dur_res.get("primary", {}).get("descriptives", {})
            fig_path = visualization.plot_condition_metric_bars(
                desc,
                title="Task Completion Time (ms) Across Conditions",
                ylabel="Duration (ms)",
                output_path=args.output_dir / "fig_duration_by_condition.png",
            )
            summary["generated_figures"].append(str(fig_path))

        if "ClickCount" in exp_df.columns:
            summary["statistical_analyses"]["ClickCount"] = statistical_analysis.compare_repeated_measures(
                exp_df,
                participant_col="ParticipantCode",
                condition_col="DashboardCondition",
                value_col="ClickCount",
                success_col=success_col,
            )

    if not survey_df.empty and {"ParticipantCode", "EvaluatedCondition"}.issubset(survey_df.columns):
        if "SusScore" in survey_df.columns:
            sus_res = statistical_analysis.compare_repeated_measures(
                survey_df,
                participant_col="ParticipantCode",
                condition_col="EvaluatedCondition",
                value_col="SusScore",
                pairs=[("D0", "D1"), ("D1", "D2_ON"), ("D0", "D2_ON")],
            )
            summary["statistical_analyses"]["SusScore"] = sus_res
            summary["planned_test_families"]["F2_RQ3_SusScore"] = (
                statistical_analysis.apply_holm_to_recommended_tests(sus_res["primary"]["pairwise"])
            )

        if "NasaTlxScore" in survey_df.columns:
            tlx_res = statistical_analysis.compare_repeated_measures(
                survey_df,
                participant_col="ParticipantCode",
                condition_col="EvaluatedCondition",
                value_col="NasaTlxScore",
            )
            summary["statistical_analyses"]["NasaTlxScore"] = tlx_res
            piv = survey_df.pivot_table(
                index="ParticipantCode", columns="EvaluatedCondition", values="NasaTlxScore", aggfunc="mean"
            )
            if {"D2_ON", "D1"}.issubset(piv.columns):
                paired_tlx = piv[["D2_ON", "D1"]].dropna()
                summary["nasa_tlx_safety_check"] = statistical_analysis.evaluate_nasa_tlx_safety_margin(
                    paired_tlx["D2_ON"].tolist(), paired_tlx["D1"].tolist(), margin=5.0
                )

        if "TrustScore" in survey_df.columns:
            trust_res = statistical_analysis.compare_repeated_measures(
                survey_df,
                participant_col="ParticipantCode",
                condition_col="EvaluatedCondition",
                value_col="TrustScore",
                pairs=[("D2_OFF", "D2_ON")],
            )
            summary["statistical_analyses"]["TrustScore"] = trust_res
            summary["planned_test_families"]["F3_RQ4_TrustScore"] = (
                statistical_analysis.apply_holm_to_recommended_tests(trust_res["primary"]["pairwise"])
            )
            if "D2ExplanationOrder" in survey_df.columns:
                summary["carryover_analyses"]["TrustScore"] = statistical_analysis.analyze_d2_carryover(
                    survey_df,
                    participant_col="ParticipantCode",
                    condition_col="EvaluatedCondition",
                    order_col="D2ExplanationOrder",
                    value_col="TrustScore",
                )

    if gt_df is not None and not ranking_df.empty and "TaskCode" in ranking_df.columns:
        summary["ranking_evaluation"] = ranking_metrics.evaluate_dual_axis_ranking(
            ranking_df,
            primary_gt_df=gt_df,
            secondary_gt_df=sec_gt_df,
        )

    out_json = args.output_dir / "evaluation_summary.json"
    out_json.write_text(json.dumps(summary, indent=2, default=str, ensure_ascii=False), encoding="utf-8")
    print(f"[OK] Evaluation summary written to: {out_json}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
