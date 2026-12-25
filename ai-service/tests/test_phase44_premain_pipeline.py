"""Phase 4.4 Pre-Main Python Pipeline Verification Tests (B1, B2, QD-2 PA-D, QD-3 Patch 6)."""

from __future__ import annotations

import pandas as pd
import pytest

from evaluation import ranking_metrics, statistical_analysis, user_acceptance_metrics, weight_sensitivity


def test_b1_dual_axis_ranking_never_merges_primary_and_secondary():
    rankings_df = pd.DataFrame(
        [
            {"BatchId": "B1", "AlgorithmCode": "A3", "TaskCode": "T1", "ParticipantCode": "P1", "WidgetCode": "W06", "Rank": 1, "Cohort": "overall_warm"},
            {"BatchId": "B1", "AlgorithmCode": "A3", "TaskCode": "T1", "ParticipantCode": "P1", "WidgetCode": "W05", "Rank": 2, "Cohort": "overall_warm"},
            {"BatchId": "B1", "AlgorithmCode": "A3", "TaskCode": "T1", "ParticipantCode": "P1", "WidgetCode": "W07", "Rank": 3, "Cohort": "overall_warm"},
        ]
    )
    primary_gt = pd.DataFrame(
        [
            {"TaskCode": "T1", "WidgetCode": "W06", "RelevanceLabel": 2, "AnnotationSource": "EXPERT_RUBRIC_V1"},
            {"TaskCode": "T1", "WidgetCode": "W05", "RelevanceLabel": 1, "AnnotationSource": "EXPERT_RUBRIC_V1"},
            {"TaskCode": "T1", "WidgetCode": "W07", "RelevanceLabel": 0, "AnnotationSource": "EXPERT_RUBRIC_V1"},
        ]
    )
    secondary_gt = pd.DataFrame(
        [
            {"ParticipantCode": "P1", "WidgetCode": "W05", "RelevanceLabel": 2, "AnnotationSource": "PARTICIPANT_2A_PILOT"},
            {"ParticipantCode": "P1", "WidgetCode": "W06", "RelevanceLabel": 1, "AnnotationSource": "PARTICIPANT_2A_PILOT"},
            {"ParticipantCode": "P1", "WidgetCode": "W07", "RelevanceLabel": 0, "AnnotationSource": "PARTICIPANT_2A_PILOT"},
        ]
    )

    res = ranking_metrics.evaluate_dual_axis_ranking(
        rankings_df, primary_gt_df=primary_gt, secondary_gt_df=secondary_gt
    )
    assert res["primary_axis_3a"] is not None
    assert res["secondary_axis_2a"] is not None
    assert res["primary_axis_3a"]["strict_rel_ge_2"]["by_algorithm"]["A3"]["precision@1"]["mean"] == 1.0
    assert res["secondary_axis_2a"]["strict_rel_ge_2"]["by_algorithm"]["A3"]["precision@1"]["mean"] == 0.0
    assert "overall_warm" in res["by_cohort"]


def test_b2_holm_carryover_power_and_nasa_tlx_safety():
    # Carryover analysis (6 OFF_FIRST + 6 ON_FIRST)
    rows = []
    for i in range(6):
        rows.append({"ParticipantCode": f"P_OFF_{i}", "EvaluatedCondition": "D2_OFF", "D2ExplanationOrder": "OFF_FIRST", "TrustScore": 3.0 + 0.1 * i})
        rows.append({"ParticipantCode": f"P_OFF_{i}", "EvaluatedCondition": "D2_ON", "D2ExplanationOrder": "OFF_FIRST", "TrustScore": 4.2 + 0.1 * i})
    for i in range(6):
        rows.append({"ParticipantCode": f"P_ON_{i}", "EvaluatedCondition": "D2_OFF", "D2ExplanationOrder": "ON_FIRST", "TrustScore": 3.1 + 0.1 * i})
        rows.append({"ParticipantCode": f"P_ON_{i}", "EvaluatedCondition": "D2_ON", "D2ExplanationOrder": "ON_FIRST", "TrustScore": 4.3 + 0.1 * i})
    df = pd.DataFrame(rows)

    carry = statistical_analysis.analyze_d2_carryover(df)
    assert carry["status"] == "OK"
    assert carry["n_off_first"] == 6
    assert carry["n_on_first"] == 6
    assert carry["first_period_supplementary_off_vs_on"]["status"] == "OK"

    # Power & MDE for N=24 and N=36
    pwr = statistical_analysis.compute_paired_power_and_mde(sd_diff=12.0, sample_sizes=(24, 36), observed_mean_diff=8.0)
    assert 24 in pwr["by_sample_size"] and 36 in pwr["by_sample_size"]
    assert pwr["by_sample_size"][36]["mde_cohens_dz"] < pwr["by_sample_size"][24]["mde_cohens_dz"]

    # NASA-TLX safety margin Delta_TLX = +5.0
    tlx_safe = statistical_analysis.evaluate_nasa_tlx_safety_margin(
        d2_on_values=[20, 22, 19, 21, 20, 23],
        comparator_values=[25, 24, 22, 23, 24, 25],
        margin=5.0,
    )
    assert tlx_safe["status"] == "OK"
    assert tlx_safe["safety_pass"] is True


def test_qd2_weight_sensitivity_canonical_determinism_and_variants():
    snapshot = {
        "sessionId": "S-001",
        "profileFrozenAtUtc": "2026-12-24T12:00:00Z",
        "widgets": [
            {"widgetCode": "W05", "rolePriorityOrder": 1, "roleScore": 1.0, "rawExplicitScore": None},
            {"widgetCode": "W06", "rolePriorityOrder": 2, "roleScore": 0.85, "rawExplicitScore": 1.5},
            {"widgetCode": "W07", "rolePriorityOrder": 3, "roleScore": 0.70, "rawExplicitScore": None},
            {"widgetCode": "W08", "rolePriorityOrder": 4, "roleScore": 0.55, "rawExplicitScore": -1.5},
        ],
    }
    interactions = {
        "S-001": [
            {"WidgetCode": "W08", "ActionType": "SEARCH", "OccurredAt": "2026-12-24T11:55:00Z"},
            {"WidgetCode": "W08", "ActionType": "PIN", "OccurredAt": "2026-12-24T11:56:00Z"},
            {"WidgetCode": "W08", "ActionType": "PIN", "OccurredAt": "2026-12-24T11:57:00Z"},
            {"WidgetCode": "W08", "ActionType": "PIN", "OccurredAt": "2026-12-24T11:58:00Z"},
            {"WidgetCode": "W08", "ActionType": "VIEW", "DwellTimeMs": 15000, "OccurredAt": "2026-12-24T11:59:00Z"},
            # Post-freeze interaction MUST be ignored
            {"WidgetCode": "W07", "ActionType": "PIN", "OccurredAt": "2026-12-24T12:05:00Z"},
        ]
    }

    rep1 = weight_sensitivity.run_qd2_weight_sensitivity([snapshot], interactions)
    rep2 = weight_sensitivity.run_qd2_weight_sensitivity([snapshot], interactions)

    # V1a: Deterministic SHA-256 hash
    assert rep1["canonical_sha256"] == rep2["canonical_sha256"]
    assert set(rep1["variants"]) == {"W_BASE", "W_CORE6", "W_UNIFORM", "W_CAP20"}
    # W08 raw implicit = 1.5 + 3 + 3 + 3 + (0.1 + 0.5) = 11.1 > 10.0 -> saturated_gt_10 == True in W_BASE
    assert rep1["saturation_gt_10"]["W_BASE"]["saturated_pairs"] == 1
    # Snapshot rawExplicitScore=None preserved
    w05_row = [r for r in rep1["rankings"]["W_BASE"]["S-001"] if r["widgetCode"] == "W05"][0]
    assert w05_row["rawExplicitScore"] is None
    assert w05_row["explicitScore"] == 0.5


def test_qd3_patch6_impression_integrity_before_canonical_and_undo_replay():
    # Same EventId E_CONFLICT appears in BOTH canonical B1 and non-canonical B_OTHER with different payloads -> MUST detect DQI!
    impressions = pd.DataFrame(
        [
            {"EventId": "E1", "ExperimentSessionId": "S1", "DashboardCondition": "D2_ON", "CanonicalBatchId": "B1", "RecommendationId": "R1", "WidgetCode": "W05", "VisibilityRatio": 0.8, "VisibleDurationMs": 1500, "IsResearchEligible": True},
            {"EventId": "E1", "ExperimentSessionId": "S1", "DashboardCondition": "D2_ON", "CanonicalBatchId": "B1", "RecommendationId": "R1", "WidgetCode": "W05", "VisibilityRatio": 0.8, "VisibleDurationMs": 1500, "IsResearchEligible": True},
            {"EventId": "E2", "ExperimentSessionId": "S1", "DashboardCondition": "D2_ON", "CanonicalBatchId": "B1", "RecommendationId": "R2", "WidgetCode": "W06", "VisibilityRatio": 0.9, "VisibleDurationMs": 1200, "IsResearchEligible": True},
            {"EventId": "E_CONFLICT", "ExperimentSessionId": "S1", "DashboardCondition": "D2_ON", "CanonicalBatchId": "B1", "RecommendationId": "R3", "WidgetCode": "W07", "VisibilityRatio": 0.9, "VisibleDurationMs": 1200, "IsResearchEligible": True},
            {"EventId": "E_CONFLICT", "ExperimentSessionId": "S1", "DashboardCondition": "D2_ON", "CanonicalBatchId": "B_OTHER", "RecommendationId": "R3", "WidgetCode": "W07", "VisibilityRatio": 0.9, "VisibleDurationMs": 1200, "IsResearchEligible": True},
        ]
    )
    # R1: ACCEPT -> UNDO -> ACCEPT => ACCEPTED
    # R2: ACCEPT -> UNDO => PENDING (NOT accepted)
    decisions = pd.DataFrame(
        [
            {"RecommendationId": "R1", "EventType": "ACCEPT", "EventSequence": 1},
            {"RecommendationId": "R1", "EventType": "UNDO", "EventSequence": 2},
            {"RecommendationId": "R1", "EventType": "ACCEPT", "EventSequence": 3},
            {"RecommendationId": "R2", "EventType": "ACCEPT", "EventSequence": 1},
            {"RecommendationId": "R2", "EventType": "UNDO", "EventSequence": 2},
        ]
    )

    out = user_acceptance_metrics.compute_impression_based_acceptance_and_preview(
        impressions,
        decisions,
        canonical_batch_ids=["B1"],
        previewed_recommendation_ids=["R1"],
    )
    assert any(d["code"] == "DQI_EVENT_ID_PAYLOAD_CONFLICT" for d in out["dqi_records"])
    assert out["n_actually_displayed"] == 2
    assert out["n_accepted"] == 1
    assert out["acceptance_rate"] == pytest.approx(0.5)
    assert out["preview_rate"] == pytest.approx(0.5)

    # Zero denominator MUST return None (not 0.0)
    empty_out = user_acceptance_metrics.compute_impression_based_acceptance_and_preview(
        impressions.iloc[0:0], decisions.iloc[0:0], canonical_batch_ids=["B1"]
    )
    assert empty_out["acceptance_rate"] is None
    assert empty_out["preview_rate"] is None
