"""Unit tests for PHASE 4.3 Evaluation STEP 4: statistical_analysis.py."""

from __future__ import annotations

import math
from pathlib import Path
import sys

import numpy as np
import pandas as pd
import pytest
from scipy import stats

AI_SERVICE_ROOT = Path(__file__).resolve().parents[1]
if str(AI_SERVICE_ROOT) not in sys.path:
    sys.path.insert(0, str(AI_SERVICE_ROOT))

from evaluation.statistical_analysis import (
    StatisticalPolicyConfig,
    align_paired_conditions,
    bonferroni_adjust,
    cohens_dz_paired,
    compare_repeated_measures,
    descriptive_statistics,
    detect_outliers_iqr,
    friedman_omnibus_test,
    holm_bonferroni_adjust,
    paired_t_test,
    rank_biserial_paired,
    shapiro_wilk_on_differences,
    wilcoxon_signed_rank_test,
)
from tests.golden_datasets import build_golden_repeated_measures_fixtures


class TestDescriptivesAndEffectSizes:
    def test_descriptive_stats_and_deterministic_bootstrap(self) -> None:
        vals = [10.0, 20.0, 30.0, 40.0, 50.0, None, float("nan")]
        d1 = descriptive_statistics(vals, ci_level=0.95, bootstrap_resamples=1000, random_seed=42)
        d2 = descriptive_statistics(vals, ci_level=0.95, bootstrap_resamples=1000, random_seed=42)

        assert d1 == d2  # deterministic reproducibility
        assert d1["n"] == 5
        assert d1["n_missing"] == 2
        assert d1["mean"] == pytest.approx(30.0)
        assert d1["sd"] == pytest.approx(math.sqrt(250.0), abs=1e-12)
        assert d1["median"] == pytest.approx(30.0)
        assert d1["iqr"] == pytest.approx(20.0)
        # Verify exact Student-t 95% CI
        t_crit = stats.t.ppf(0.975, df=4)
        margin = t_crit * (math.sqrt(250.0) / math.sqrt(5))
        assert d1["ci_t"][0] == pytest.approx(30.0 - margin, abs=1e-12)
        assert d1["ci_t"][1] == pytest.approx(30.0 + margin, abs=1e-12)

    def test_descriptive_edge_cases_empty_single_and_constant(self) -> None:
        empty = descriptive_statistics([])
        assert empty["n"] == 0 and empty["mean"] is None and empty["ci_t"] is None

        single = descriptive_statistics([42.0])
        assert single["n"] == 1 and single["mean"] == 42.0 and single["sd"] is None and single["ci_t"] is None

        const = descriptive_statistics([5.0, 5.0, 5.0, 5.0])
        assert const["sd"] == 0.0
        assert const["ci_t"] == (5.0, 5.0)
        assert const["ci_bootstrap"] == (5.0, 5.0)

    def test_paired_cohens_dz_is_not_independent_d(self) -> None:
        # Paired arrays with high baseline correlation -> paired d_z >> independent d
        x_a = np.array([100.0, 120.0, 140.0, 160.0, 180.0, 200.0])
        x_b = np.array([98.0, 117.0, 138.0, 156.0, 177.0, 198.0])
        diffs = x_a - x_b  # [2, 3, 2, 4, 3, 2]
        expected_dz = np.mean(diffs) / np.std(diffs, ddof=1)
        independent_d = (np.mean(x_a) - np.mean(x_b)) / math.sqrt(
            (np.var(x_a, ddof=1) + np.var(x_b, ddof=1)) / 2.0
        )

        res = cohens_dz_paired(diffs)
        assert res["effect_size_type"] == "cohens_dz_paired"
        assert res["cohens_dz"] == pytest.approx(expected_dz, abs=1e-12)
        assert abs(res["cohens_dz"] - independent_d) > 2.0
        # Hedges g_z applies J(df=5) = 1 - 3/(4*5 - 1) = 1 - 3/19
        assert res["hedges_gz"] == pytest.approx(expected_dz * (1.0 - 3.0 / 19.0), abs=1e-12)

    def test_rank_biserial_exact_and_zero_differences(self) -> None:
        # All positive differences -> r_rb = +1.0
        r_pos = rank_biserial_paired([5.0, 3.0, 0.0, 2.0, 4.0, 1.0])
        assert r_pos["rank_biserial_r"] == pytest.approx(1.0)
        assert r_pos["n_effective_nonzero"] == 5

        # Mixed differences: [4, -2, 1, 0] -> abs nonzero [4, 2, 1] -> ranks [3, 2, 1]
        # W+ = 3 + 1 = 4, W- = 2 -> r_rb = (4 - 2) / 6 = 1/3
        r_mix = rank_biserial_paired([4.0, -2.0, 1.0, 0.0])
        assert r_mix["rank_biserial_r"] == pytest.approx(1.0 / 3.0, abs=1e-12)

        # All zero differences -> None
        r_zero = rank_biserial_paired([0.0, 0.0, 0.0])
        assert r_zero["status"] == "ALL_ZERO_DIFFERENCES"
        assert r_zero["rank_biserial_r"] is None


class TestInferentialAndMultipleComparisons:
    def test_paired_t_and_wilcoxon_match_scipy_reference(self) -> None:
        x_a = [52.0, 48.0, 61.0, 45.0, 55.0, 50.0, 47.0]
        x_b = [41.0, 39.0, 46.0, 36.0, 44.0, 40.0, 38.0]
        cfg = StatisticalPolicyConfig(min_paired_n=5)

        t_res = paired_t_test(x_a, x_b, config=cfg)
        ref_t = stats.ttest_rel(x_a, x_b)
        assert t_res["status"] == "OK"
        assert t_res["df"] == 6
        assert t_res["t_statistic"] == pytest.approx(float(ref_t.statistic), abs=1e-12)
        assert t_res["p_value"] == pytest.approx(float(ref_t.pvalue), abs=1e-12)
        assert t_res["normality_check"]["status"] == "OK"

        w_res = wilcoxon_signed_rank_test(x_a, x_b, config=cfg)
        ref_w = stats.wilcoxon(x_a, x_b, zero_method="wilcox")
        assert w_res["status"] == "OK"
        assert w_res["w_statistic"] == pytest.approx(float(ref_w.statistic), abs=1e-12)
        assert w_res["p_value"] == pytest.approx(float(ref_w.pvalue), abs=1e-12)
        assert w_res["effect_size"]["rank_biserial_r"] == pytest.approx(1.0)

    def test_small_sample_and_zero_difference_guards(self) -> None:
        cfg = StatisticalPolicyConfig(min_paired_n=5)
        # Only 4 pairs (< 5) -> NEVER fabricates p-value
        t_small = paired_t_test([10, 20, 30, 40], [8, 18, 28, 37], config=cfg)
        assert t_small["status"] == "INSUFFICIENT_SAMPLE"
        assert t_small["p_value"] is None

        # 6 pairs, but 2 zero differences -> n_effective = 4 < 5 -> Wilcoxon INSUFFICIENT_SAMPLE
        w_zero_drop = wilcoxon_signed_rank_test(
            [10, 20, 30, 40, 50, 60],
            [10, 20, 25, 35, 45, 55],
            config=cfg,
        )
        assert w_zero_drop["n_zero_differences"] == 2
        assert w_zero_drop["n_effective_nonzero"] == 4
        assert w_zero_drop["status"] == "INSUFFICIENT_SAMPLE"
        assert w_zero_drop["p_value"] is None

        # All zero differences -> ZERO_VARIANCE / ALL_ZERO_DIFFERENCES safely handled
        t_const = paired_t_test([1, 2, 3, 4, 5], [1, 2, 3, 4, 5], config=cfg)
        assert t_const["status"] == "ZERO_VARIANCE"
        assert t_const["p_value"] == 1.0
        assert shapiro_wilk_on_differences([0.0] * 5)["status"] == "ZERO_VARIANCE"

        w_all_zero = wilcoxon_signed_rank_test([1, 2, 3, 4, 5], [1, 2, 3, 4, 5], config=cfg)
        assert w_all_zero["status"] == "ALL_ZERO_DIFFERENCES"
        assert w_all_zero["p_value"] is None

    def test_holm_bonferroni_and_bonferroni_exact_step_down(self) -> None:
        # Classic Holm example with a None entry preserved
        raw_p = [0.04, 0.01, None, 0.03]  # m = 3 valid tests
        # Sorted valid: 0.01 (*3 = 0.03), 0.03 (*2 = 0.06), 0.04 (*1 = 0.04 -> monotonicity max -> 0.06)
        holm = holm_bonferroni_adjust(raw_p, alpha=0.05)
        assert holm[1]["p_adjusted"] == pytest.approx(0.03, abs=1e-12)
        assert holm[1]["significant_adjusted"] is True
        assert holm[3]["p_adjusted"] == pytest.approx(0.06, abs=1e-12)
        assert holm[3]["significant_adjusted"] is False
        assert holm[0]["p_adjusted"] == pytest.approx(0.06, abs=1e-12)
        assert holm[2]["p_adjusted"] is None
        assert holm[0]["m_tests"] == 3

        bonf = bonferroni_adjust(raw_p, alpha=0.05)
        assert bonf[1]["p_adjusted"] == pytest.approx(0.03, abs=1e-12)
        assert bonf[3]["p_adjusted"] == pytest.approx(0.09, abs=1e-12)
        assert bonf[0]["p_adjusted"] == pytest.approx(0.12, abs=1e-12)
        assert bonf[2]["p_adjusted"] is None


class TestRepeatedMeasuresGoldenOrchestration:
    def test_complete_and_missing_pairs_failed_tasks_and_outliers(self) -> None:
        fx = build_golden_repeated_measures_fixtures()
        cfg = StatisticalPolicyConfig(
            min_paired_n=5,
            failed_task_policy="dual_sensitivity",
            outlier_method="iqr_3x",
            multiple_comparison_method="holm",
            random_seed=20261210,
        )

        res = compare_repeated_measures(
            fx["task_df"],
            participant_col="ParticipantCode",
            condition_col="DashboardCondition",
            value_col="DurationMs",
            conditions=("D0", "D1", "D2_OFF", "D2_ON"),
            pairs=[("D0", "D1"), ("D1", "D2_OFF"), ("D2_OFF", "D2_ON")],
            success_col="IsSuccessful",
            config=cfg,
        )

        # Policy metadata marked PROVISIONAL_PENDING_GVHD
        assert res["policy_metadata"]["policy_status"] == "PROVISIONAL_PENDING_GVHD"
        assert "STAT-POL-01" in res["policy_metadata"]["gvhd_references"]

        # Corrupt rows cleaned cleanly (2 corrupt rows: NOT_A_NUMBER, NaN)
        assert res["primary"]["invalid_numeric_rows_excluded"] == 2
        assert res["failed_task_count_observed"] == 2

        # Friedman omnibus uses only the 8 complete 4-condition participants (SYN_P09 & SYN_P10 missing)
        omnibus = res["primary"]["omnibus_friedman"]
        assert omnibus["status"] == "OK"
        assert omnibus["n_total_participants"] == 10
        assert omnibus["n_complete_cases"] == 8
        assert omnibus["missing_participants"] == ["SYN_P09", "SYN_P10"]
        assert omnibus["p_value"] < 0.01
        assert omnibus["kendalls_w"] == pytest.approx(1.0, abs=1e-12)  # strictly monotonic D0>D1>D2_OFF>D2_ON

        # Pairwise pairing strictly uses participant-level complete pairs (not 2*N pseudo-replicated tasks!)
        pair_map = {p["pair"]: p for p in res["primary"]["pairwise"]}
        # D0 vs D1: SYN_P01..SYN_P09 (9 complete pairs; SYN_P10 missing D1)
        assert pair_map["D0_vs_D1"]["n_complete_pairs"] == 9
        assert pair_map["D0_vs_D1"]["missing_participants"] == ["SYN_P10"]
        # D2_OFF vs D2_ON: SYN_P01..SYN_P08 + SYN_P10 (9 complete pairs; SYN_P09 missing D2_ON)
        assert pair_map["D2_OFF_vs_D2_ON"]["n_complete_pairs"] == 9
        assert pair_map["D2_OFF_vs_D2_ON"]["missing_participants"] == ["SYN_P09"]
        # Holm-adjusted p-value present on every pair
        for p in res["primary"]["pairwise"]:
            assert p["wilcoxon_signed_rank"]["p_adjusted"] is not None
            assert p["wilcoxon_signed_rank"]["adjustment_method"] == "holm"

        # Outlier detection caught SYN_P08 (950000 ms in D0) non-destructively and ran sensitivity!
        assert res["primary"]["outliers"]["D0"]["outlier_count"] == 1
        assert "without_flagged_outliers" in res["sensitivity"]
        assert res["sensitivity"]["without_flagged_outliers"]["flagged_participants"] == ["SYN_P08"]
        assert (
            res["sensitivity"]["without_flagged_outliers"]["analysis"]["omnibus_friedman"]["n_complete_cases"]
            == 7
        )

        # Dual sensitivity for failed tasks was also computed!
        assert "successful_tasks_only" in res["sensitivity"]

    def test_rq4_trust_score_paired_with_zero_diff_and_missing_pair(self) -> None:
        fx = build_golden_repeated_measures_fixtures()
        aligned = align_paired_conditions(
            fx["survey_df"],
            participant_col="ParticipantCode",
            condition_col="DashboardCondition",
            value_col="TrustScore",
            cond_a="D2_ON",
            cond_b="D2_OFF",
        )
        assert aligned["n_total_participants"] == 9
        assert aligned["n_complete_pairs"] == 8
        assert aligned["missing_participants"] == ["SYN_P09"]
        assert aligned["n_zero_differences"] == 1  # SYN_P04: 3.8 vs 3.8
        assert aligned["n_effective_nonzero"] == 7

        w = wilcoxon_signed_rank_test(aligned["x_a"], aligned["x_b"])
        assert w["status"] == "OK"
        assert w["p_value"] < 0.05
        assert w["effect_size"]["rank_biserial_r"] == pytest.approx(1.0)

    def test_deterministic_reproducibility(self) -> None:
        fx = build_golden_repeated_measures_fixtures()
        cfg = StatisticalPolicyConfig(random_seed=20261210, bootstrap_resamples=500)
        r1 = compare_repeated_measures(fx["task_df"], success_col="IsSuccessful", config=cfg)
        r2 = compare_repeated_measures(fx["task_df"], success_col="IsSuccessful", config=cfg)
        assert r1 == r2
