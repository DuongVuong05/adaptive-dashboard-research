"""Unit tests for PHASE 4.3 Evaluation STEP 2: ranking_metrics.py."""

from __future__ import annotations

import math
from pathlib import Path
import sys

import pandas as pd
import pytest

AI_SERVICE_ROOT = Path(__file__).resolve().parents[1]
if str(AI_SERVICE_ROOT) not in sys.path:
    sys.path.insert(0, str(AI_SERVICE_ROOT))

from evaluation.ranking_metrics import (
    RankingMetricsConfig,
    assert_independent_ground_truth,
    dcg_at_k,
    evaluate_ranking_batch,
    evaluate_ranking_dataframe,
    idcg_at_k,
    mrr_at_k,
    ndcg_at_k,
    precision_at_k,
)
from tests.golden_datasets import build_golden_ranking_fixtures


class TestPrecisionAtK:
    def test_exact_formula_multi_k_and_thresholds(self) -> None:
        rel = {"W08": 2, "W07": 1, "W06": 1, "W05": 0, "W09": 0}
        ranked = ["W05", "W08", "W07", "W06", "W09"]

        # Strict threshold >= 2 (only W08 at rank 2 is relevant)
        assert precision_at_k(ranked, rel, 1, relevance_threshold=2.0)["value"] == pytest.approx(0.0)
        assert precision_at_k(ranked, rel, 3, relevance_threshold=2.0)["value"] == pytest.approx(1.0 / 3.0)
        assert precision_at_k(ranked, rel, 5, relevance_threshold=2.0)["value"] == pytest.approx(1.0 / 5.0)

        # Sensitivity lenient threshold >= 1 (W08, W07, W06 are relevant)
        assert precision_at_k(ranked, rel, 3, relevance_threshold=1.0)["value"] == pytest.approx(2.0 / 3.0)
        assert precision_at_k(ranked, rel, 5, relevance_threshold=1.0)["value"] == pytest.approx(3.0 / 5.0)

    def test_list_shorter_than_k_both_denominator_modes(self) -> None:
        rel = {"W08": 2, "W07": 2}
        ranked = ["W08", "W05"]  # len = 2, K = 5

        res_k = precision_at_k(ranked, rel, 5, relevance_threshold=2.0, denominator_mode="k")
        assert res_k["value"] == pytest.approx(1.0 / 5.0)
        assert res_k["shorter_than_k"] is True
        assert res_k["denominator"] == 5

        res_min = precision_at_k(ranked, rel, 5, relevance_threshold=2.0, denominator_mode="min_k_n")
        assert res_min["value"] == pytest.approx(1.0 / 2.0)
        assert res_min["denominator"] == 2

    def test_empty_ranking_and_missing_relevance(self) -> None:
        res_empty = precision_at_k([], {"W08": 2}, 3)
        assert res_empty["value"] == 0.0
        assert res_empty["empty_ranking"] is True

        # Missing widgets in relevance_map default to 0.0 and are counted
        res_missing = precision_at_k(["W_UNKNOWN", "W08", "W_MISSING"], {"W08": 2}, 3)
        assert res_missing["value"] == pytest.approx(1.0 / 3.0)
        assert res_missing["missing_relevance_count"] == 2

        # No relevant items at all
        res_none = precision_at_k(["W01", "W02"], {"W01": 0, "W02": 0}, 2)
        assert res_none["value"] == 0.0
        assert res_none["no_relevant_items"] is True

    def test_duplicate_widgets_error_and_dedup_first(self) -> None:
        rel = {"W08": 2, "W05": 0}
        with pytest.raises(ValueError, match="Duplicate widget"):
            precision_at_k(["W08", "W08", "W05"], rel, 3, duplicate_policy="error")

        res_dedup = precision_at_k(["W08", "W08", "W05"], rel, 3, duplicate_policy="dedup_first")
        assert res_dedup["hits"] == 1
        assert res_dedup["duplicate_count"] == 1
        assert res_dedup["ranking_length"] == 2
        assert res_dedup["value"] == pytest.approx(1.0 / 3.0)

    def test_invalid_inputs_rejected(self) -> None:
        with pytest.raises(ValueError):
            precision_at_k(["W01"], {"W01": 2}, 0)
        with pytest.raises(ValueError):
            precision_at_k(["W01"], {"W01": -1}, 1)


class TestNdcgAndMrrAtK:
    def test_hand_calculated_dcg_idcg_ndcg_exponential(self) -> None:
        # Ground truth: W08=2 (gain=3), W07=1 (gain=1), W06=1 (gain=1), W05=0, W09=0
        rel = {"W08": 2, "W07": 1, "W06": 1, "W05": 0, "W09": 0}
        # Ideal order top-3: [2, 1, 1] -> 3/log2(2) + 1/log2(3) + 1/log2(4)
        expected_idcg3 = 3.0 / math.log2(2) + 1.0 / math.log2(3) + 1.0 / math.log2(4)
        assert idcg_at_k(rel, 3) == pytest.approx(expected_idcg3, abs=1e-12)

        # Ideal ranking yields NDCG = 1.0 exactly
        ideal = ndcg_at_k(["W08", "W07", "W06", "W05", "W09"], rel, 3)
        assert ideal["value"] == pytest.approx(1.0, abs=1e-12)
        assert ideal["idcg_zero"] is False

        # Suboptimal ranking [W05(0), W06(1), W07(1), W08(2), W09(0)]
        # DCG@3 = 0/log2(2) + 1/log2(3) + 1/log2(4)
        expected_dcg3 = 1.0 / math.log2(3) + 1.0 / math.log2(4)
        sub = ndcg_at_k(["W05", "W06", "W07", "W08", "W09"], rel, 3)
        assert sub["dcg"] == pytest.approx(expected_dcg3, abs=1e-12)
        assert sub["value"] == pytest.approx(expected_dcg3 / expected_idcg3, abs=1e-12)

        # DCG@5 includes W08(2) at rank 4 -> + 3/log2(5)
        expected_dcg5 = expected_dcg3 + 3.0 / math.log2(5)
        sub5 = ndcg_at_k(["W05", "W06", "W07", "W08", "W09"], rel, 5)
        assert sub5["dcg"] == pytest.approx(expected_dcg5, abs=1e-12)
        assert sub5["idcg"] == pytest.approx(expected_idcg3, abs=1e-12)  # remaining ideal rels are 0
        assert sub5["value"] == pytest.approx(expected_dcg5 / expected_idcg3, abs=1e-12)

    def test_linear_gain_mode(self) -> None:
        rel = {"A": 2, "B": 1, "C": 0}
        # Linear: ideal [2, 1] -> 2/1 + 1/log2(3); ranked [1, 2] -> 1/1 + 2/log2(3)
        exp_idcg = 2.0 + 1.0 / math.log2(3)
        exp_dcg = 1.0 + 2.0 / math.log2(3)
        res = ndcg_at_k(["B", "A", "C"], rel, 2, gain_mode="linear")
        assert res["value"] == pytest.approx(exp_dcg / exp_idcg, abs=1e-12)

    def test_idcg_zero_and_empty_ranking_policies(self) -> None:
        all_zero = {"W01": 0, "W02": 0, "W03": 0}
        res_zero = ndcg_at_k(["W01", "W02"], all_zero, 3, zero_idcg_policy="zero")
        assert res_zero["idcg"] == 0.0
        assert res_zero["idcg_zero"] is True
        assert res_zero["value"] == 0.0

        res_nan = ndcg_at_k(["W01", "W02"], all_zero, 3, zero_idcg_policy="nan")
        assert res_nan["idcg_zero"] is True
        assert math.isnan(res_nan["value"])

        # Empty ranking with non-zero GT -> NDCG = 0.0
        res_empty = ndcg_at_k([], {"W01": 2}, 3, zero_idcg_policy="nan")
        assert res_empty["empty_ranking"] is True
        assert res_empty["value"] == 0.0

        # Empty ranking with empty GT -> IDCG = 0 -> NaN when policy='nan'
        res_both_empty = ndcg_at_k([], {}, 3, zero_idcg_policy="nan")
        assert math.isnan(res_both_empty["value"])

    def test_mrr_at_k_exact(self) -> None:
        rel = {"W08": 2, "W07": 1, "W05": 0}
        assert mrr_at_k(["W05", "W07", "W08"], rel, k=2, relevance_threshold=2.0)["value"] == 0.0
        res3 = mrr_at_k(["W05", "W07", "W08"], rel, k=3, relevance_threshold=2.0)
        assert res3["value"] == pytest.approx(1.0 / 3.0)
        assert res3["first_relevant_rank"] == 3
        assert mrr_at_k([], rel, k=3)["value"] == 0.0


class TestRankingDataFrameAndAntiLeakage:
    def test_anti_leakage_rejects_circular_ground_truth(self) -> None:
        for forbidden in ("USER_PREFERENCES", "RANKING_SCORE", "A3_RANKING", "PREFERENCE_SCORE"):
            bad_gt = pd.DataFrame(
                [("T3", "W08", 2, forbidden)],
                columns=["TaskCode", "WidgetCode", "RelevanceLabel", "AnnotationSource"],
            )
            with pytest.raises(ValueError, match="Anti-leakage violation"):
                assert_independent_ground_truth(bad_gt)

    def test_golden_dataframe_evaluation_and_provisional_metadata(self) -> None:
        fixtures = build_golden_ranking_fixtures()
        cfg = RankingMetricsConfig(k_values=(1, 3, 5), zero_idcg_policy="nan")
        out = evaluate_ranking_dataframe(
            fixtures["rankings_df"], fixtures["ground_truth_df"], config=cfg
        )

        # Policy metadata explicitly carries PROVISIONAL_PENDING_GVHD & G-03
        assert out["policy_metadata"]["policy_status"] == "PROVISIONAL_PENDING_GVHD"
        assert "G-03" in out["policy_metadata"]["gvhd_references"]

        # A3 achieved ideal ranking on both T3 and STU-T1 -> NDCG@3 = 1.0, MRR@3 = 1.0
        assert out["by_algorithm"]["A3"]["ndcg@3"]["mean"] == pytest.approx(1.0, abs=1e-12)
        assert out["by_algorithm"]["A3"]["mrr@3"]["mean"] == pytest.approx(1.0, abs=1e-12)
        assert out["by_algorithm"]["A3"]["ndcg@3"]["mean"] > out["by_algorithm"]["A0"]["ndcg@3"]["mean"]

        # Diagnostics capture IDCG=0 (ZERO-REL & UNKNOWN-TASK) and missing GT batch
        assert out["diagnostics"]["total_batches"] == 6
        assert out["diagnostics"]["missing_gt_batches"] == 1
        assert out["diagnostics"]["idcg_zero_batches"] == 2

        # A1 (ZERO-REL) has 0 valid non-NaN NDCG under zero_idcg_policy='nan'
        assert out["by_algorithm"]["A1"]["ndcg@3"]["n_valid"] == 0
        assert out["by_algorithm"]["A1"]["ndcg@3"]["mean"] is None

    def test_deterministic_reproducibility(self) -> None:
        fixtures = build_golden_ranking_fixtures()
        cfg = RankingMetricsConfig()
        run1 = evaluate_ranking_dataframe(fixtures["rankings_df"], fixtures["ground_truth_df"], config=cfg)
        run2 = evaluate_ranking_dataframe(fixtures["rankings_df"], fixtures["ground_truth_df"], config=cfg)
        pd.testing.assert_frame_equal(run1["per_batch"], run2["per_batch"])
        assert run1["by_algorithm"] == run2["by_algorithm"]
