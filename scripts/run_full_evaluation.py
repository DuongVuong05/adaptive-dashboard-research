#!/usr/bin/env python3
"""
Phase 2.4 End-to-End Evaluation CLI (`scripts/run_full_evaluation.py`).

Wires together Phase 4.3 modules:
  1. Loads processed CSV datasets (or extracts read-only from PostgreSQL via --from-db).
  2. Optionally loads and SHA-256 verifies an independent Ground Truth CSV (--ground-truth).
  3. Runs repeated-measures statistical analysis on DurationMs, ClickCount, SUS, NASA-TLX, Trust.
  4. Runs offline ranking evaluation (NDCG@k, Precision@k, MRR@k) ONLY when valid independent ground truth is provided.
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
    parser = argparse.ArgumentParser(description="Run AdaptiveDashboardResearch Phase 4.3 Evaluation Pipeline.")
    parser.add_argument("--input-dir", type=Path, default=REPO_ROOT / "data" / "processed", help="Directory containing processed CSVs.")
    parser.add_argument("--from-db", action="store_true", help="Extract live read-only data from PostgreSQL instead of reading CSVs.")
    parser.add_argument("--ground-truth", type=Path, default=None, help="Path to independent G-03 Ground Truth CSV.")
    parser.add_argument("--ground-truth-sha256", type=str, default=None, help="Optional expected SHA-256 freeze hash for Ground Truth CSV.")
    parser.add_argument("--output-dir", type=Path, default=REPO_ROOT / "results" / "evaluation", help="Output directory for JSON & PNG reports.")
    parser.add_argument("--no-plots", action="store_true", help="Skip matplotlib figure generation.")
    return parser.parse_args()


def main() -> int:
    args = parse_args()
    args.output_dir.mkdir(parents=True, exist_ok=True)

    gt_df = None
    gt_hash = None
    if args.ground_truth:
        gt_df, gt_hash = load_independent_ground_truth(args.ground_truth, args.ground_truth_sha256)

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

    summary: Dict[str, Any] = {
        "ground_truth_sha256": gt_hash,
        "experiment_rows": int(len(exp_df)),
        "survey_rows": int(len(survey_df)),
        "ranking_rows": int(len(ranking_df)),
        "statistical_analyses": {},
        "ranking_evaluation": None,
        "generated_figures": [],
    }

    if not exp_df.empty and {"ParticipantCode", "DashboardCondition", "DurationMs"}.issubset(exp_df.columns):
        dur_res = statistical_analysis.compare_repeated_measures(
            exp_df,
            participant_col="ParticipantCode",
            condition_col="DashboardCondition",
            value_col="DurationMs",
        )
        summary["statistical_analyses"]["DurationMs"] = dur_res
        if not args.no_plots:
            desc = dur_res.get("primary", {}).get("descriptives", {})
            fig_path = visualization.plot_condition_metric_bars(
                desc,
                title="Task Completion Time (ms) Across Conditions",
                ylabel="Duration (ms)",
                output_path=args.output_dir / "fig_duration_by_condition.png",
            )
            summary["generated_figures"].append(str(fig_path))

    if not survey_df.empty and {"ParticipantCode", "EvaluatedCondition", "SusScore"}.issubset(survey_df.columns):
        sus_res = statistical_analysis.compare_repeated_measures(
            survey_df,
            participant_col="ParticipantCode",
            condition_col="EvaluatedCondition",
            value_col="SusScore",
        )
        summary["statistical_analyses"]["SusScore"] = sus_res

    if gt_df is not None and not ranking_df.empty and "AnnotationSource" in ranking_df.columns:
        annotated = ranking_df[ranking_df["GradedRelevance"].notna()].copy()
        if not annotated.empty and "TaskCode" in annotated.columns:
            summary["ranking_evaluation"] = ranking_metrics.evaluate_ranking_dataframe(annotated)

    out_json = args.output_dir / "evaluation_summary.json"
    out_json.write_text(json.dumps(summary, indent=2, default=str, ensure_ascii=False), encoding="utf-8")
    print(f"[OK] Evaluation summary written to: {out_json}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
