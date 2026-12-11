"""
100% SYNTHETIC Golden Dataset Generators for PHASE 4.3 Evaluation STEP 2-4.

STRICT DATA ISOLATION GUARANTEE:
  - Contains ZERO records from Live DB, Pilot Study, or Main Study.
  - All IDs use explicit synthetic prefixes (SYN_*, GT-SYN-*).
  - Covers D0, D1, D2_OFF, D2_ON; missing relevance; empty rankings; IDCG = 0;
    complete & incomplete participants; failed tasks; outliers; zero differences;
    duplicate API retries; multi-previews; unlinked undos; and invalid rows.
"""

from __future__ import annotations

import json
from typing import Any, Dict

import numpy as np
import pandas as pd


def build_golden_ranking_fixtures() -> Dict[str, Any]:
    """Build synthetic ranking batches and independent ground truth (G-03 compliant)."""
    # Independent ground truth on 0..2 ordinal scale (PROVISIONAL G-03 Option A)
    gt_rows = [
        # Task T3 (LECTURER): W08 essential (2), W07/W06 supporting (1), rest 0
        ("T3", "W08", 2, "CONSENSUS_ADJUDICATED", "gt-golden-v1.0.0", "ADJUDICATOR_SYN"),
        ("T3", "W07", 1, "CONSENSUS_ADJUDICATED", "gt-golden-v1.0.0", "ADJUDICATOR_SYN"),
        ("T3", "W06", 1, "CONSENSUS_ADJUDICATED", "gt-golden-v1.0.0", "ADJUDICATOR_SYN"),
        ("T3", "W05", 0, "CONSENSUS_ADJUDICATED", "gt-golden-v1.0.0", "ADJUDICATOR_SYN"),
        ("T3", "W09", 0, "CONSENSUS_ADJUDICATED", "gt-golden-v1.0.0", "ADJUDICATOR_SYN"),
        ("T3", "W14", 0, "CONSENSUS_ADJUDICATED", "gt-golden-v1.0.0", "ADJUDICATOR_SYN"),
        ("T3", "W15", 0, "CONSENSUS_ADJUDICATED", "gt-golden-v1.0.0", "ADJUDICATOR_SYN"),
        # Task STU-T1 (STUDENT): W10 essential (2), W12 supporting (1), rest 0
        ("STU-T1", "W10", 2, "CONSENSUS_ADJUDICATED", "gt-golden-v1.0.0", "ADJUDICATOR_SYN"),
        ("STU-T1", "W12", 1, "CONSENSUS_ADJUDICATED", "gt-golden-v1.0.0", "ADJUDICATOR_SYN"),
        ("STU-T1", "W11", 0, "CONSENSUS_ADJUDICATED", "gt-golden-v1.0.0", "ADJUDICATOR_SYN"),
        ("STU-T1", "W13", 0, "CONSENSUS_ADJUDICATED", "gt-golden-v1.0.0", "ADJUDICATOR_SYN"),
        ("STU-T1", "W14", 0, "CONSENSUS_ADJUDICATED", "gt-golden-v1.0.0", "ADJUDICATOR_SYN"),
        ("STU-T1", "W15", 0, "CONSENSUS_ADJUDICATED", "gt-golden-v1.0.0", "ADJUDICATOR_SYN"),
        # Task ZERO-REL: edge case where ALL widgets have relevance 0 -> IDCG = 0
        ("ZERO-REL", "W01", 0, "CONSENSUS_ADJUDICATED", "gt-golden-v1.0.0", "ADJUDICATOR_SYN"),
        ("ZERO-REL", "W02", 0, "CONSENSUS_ADJUDICATED", "gt-golden-v1.0.0", "ADJUDICATOR_SYN"),
        ("ZERO-REL", "W03", 0, "CONSENSUS_ADJUDICATED", "gt-golden-v1.0.0", "ADJUDICATOR_SYN"),
    ]
    ground_truth_df = pd.DataFrame(
        gt_rows,
        columns=[
            "TaskCode",
            "WidgetCode",
            "RelevanceLabel",
            "AnnotationSource",
            "AnnotationVersion",
            "Annotator",
        ],
    )

    # Rankings for A0 (role-only) vs A3 (hybrid) + zero-IDCG batch + missing-GT batch
    rank_rows = []
    # Batch 1: A3 on T3 -> ideal order [W08, W07, W06, W05, W09] -> NDCG@1=1, NDCG@3=1, NDCG@5=1
    for rank, w in enumerate(["W08", "W07", "W06", "W05", "W09"], start=1):
        rank_rows.append(("SYN_B01", "SYN_P01", "A3", "T3", w, rank))
    # Batch 2: A0 on T3 -> role order [W05, W06, W07, W08, W09] -> W08 at rank 4
    for rank, w in enumerate(["W05", "W06", "W07", "W08", "W09"], start=1):
        rank_rows.append(("SYN_B02", "SYN_P01", "A0", "T3", w, rank))
    # Batch 3: A3 on STU-T1 -> [W10, W12, W11, W13, W14] -> ideal
    for rank, w in enumerate(["W10", "W12", "W11", "W13", "W14"], start=1):
        rank_rows.append(("SYN_B03", "SYN_P02", "A3", "STU-T1", w, rank))
    # Batch 4: A0 on STU-T1 -> [W11, W10, W13, W12, W14] -> W10 at rank 2, W12 at rank 4
    for rank, w in enumerate(["W11", "W10", "W13", "W12", "W14"], start=1):
        rank_rows.append(("SYN_B04", "SYN_P02", "A0", "STU-T1", w, rank))
    # Batch 5: ZERO-REL edge case (IDCG = 0)
    for rank, w in enumerate(["W01", "W02", "W03"], start=1):
        rank_rows.append(("SYN_B05_ZERO", "SYN_P03", "A1", "ZERO-REL", w, rank))
    # Batch 6: Task missing from ground truth entirely
    for rank, w in enumerate(["W01", "W02"], start=1):
        rank_rows.append(("SYN_B06_NOGT", "SYN_P03", "A2", "UNKNOWN-TASK", w, rank))

    rankings_df = pd.DataFrame(
        rank_rows,
        columns=["BatchId", "ParticipantCode", "AlgorithmCode", "TaskCode", "WidgetCode", "Rank"],
    )

    return {
        "ground_truth_df": ground_truth_df,
        "rankings_df": rankings_df,
    }


def build_golden_user_acceptance_fixtures() -> Dict[str, pd.DataFrame]:
    """Build synthetic session, recommendation, feedback, interaction & widget feedback tables."""
    # Sessions: 2 valid DEVELOPMENT COMPLETED, plus ABORTED, IN_PROGRESS, ADMIN, DEMO, MAIN, CORRUPT
    sessions_df = pd.DataFrame(
        [
            ("SYN_S01", "SYN_P01", "STUDENT", "DEVELOPMENT", "COMPLETED", "A3-HYBRID_WEIGHTED", False, False),
            ("SYN_S02", "SYN_P02", "STUDENT", "DEVELOPMENT", "COMPLETED", "A3-HYBRID_WEIGHTED", False, False),
            ("SYN_S03_ABORT", "SYN_P03", "STUDENT", "DEVELOPMENT", "ABORTED", "A3-HYBRID_WEIGHTED", False, False),
            ("SYN_S04_INPROG", "SYN_P04", "STUDENT", "DEVELOPMENT", "IN_PROGRESS", "A3-HYBRID_WEIGHTED", False, False),
            ("SYN_S05_ADMIN", "SYN_ADMIN", "ADMIN", "DEVELOPMENT", "COMPLETED", "A3-HYBRID_WEIGHTED", True, False),
            ("SYN_S06_DEMO", "SYN_DEMO", "STUDENT", "DEVELOPMENT", "COMPLETED", "A3-HYBRID_WEIGHTED", False, True),
            ("SYN_S07_MAIN", "SYN_P05", "STUDENT", "MAIN", "COMPLETED", "A3-HYBRID_WEIGHTED", False, False),
            ("SYN_S08_BADST", "SYN_P06", "STUDENT", "DEVELOPMENT", "CORRUPT_STATUS", "A3-HYBRID_WEIGHTED", False, False),
            ("", "SYN_P07", "STUDENT", "DEVELOPMENT", "COMPLETED", "A3-HYBRID_WEIGHTED", False, False),
        ],
        columns=[
            "ExperimentSessionId",
            "ParticipantCode",
            "RoleCode",
            "ExperimentPhase",
            "Status",
            "AlgorithmVersion",
            "IsAdminAccount",
            "IsDemoAccount",
        ],
    )

    # Recommendations across D2_OFF and D2_ON (+ duplicate rec ID + unlinked rec + aborted session rec)
    recommendations_df = pd.DataFrame(
        [
            # SYN_S01 in D2_OFF (batch B1): 1 ACCEPTED, 1 REJECTED, 1 IGNORED
            ("R01", "B1", "SYN_S01", "D2_OFF", "W10", "ACCEPTED"),
            ("R01", "B1", "SYN_S01", "D2_OFF", "W10", "ACCEPTED"),  # exact duplicate ID -> deduped
            ("R02", "B1", "SYN_S01", "D2_OFF", "W11", "REJECTED"),
            ("R03", "B1", "SYN_S01", "D2_OFF", "W12", "IGNORED"),
            # SYN_S01 in D2_ON (batch B2): 2 ACCEPTED, 1 PENDING (was ACCEPTED then UNDONE)
            ("R04", "B2", "SYN_S01", "D2_ON", "W10", "ACCEPTED"),
            ("R05", "B2", "SYN_S01", "D2_ON", "W12", "ACCEPTED"),
            ("R06", "B2", "SYN_S01", "D2_ON", "W13", "PENDING"),
            # SYN_S02 in D2_ON (batch B3): 1 ACCEPTED, 1 REJECTED
            ("R07", "B3", "SYN_S02", "D2_ON", "W10", "ACCEPTED"),
            ("R08", "B3", "SYN_S02", "D2_ON", "W11", "REJECTED"),
            # Unlinked (SessionId None) and ABORTED session -> must be excluded
            ("R99_ORPHAN", "B99", None, "D2_ON", "W10", "ACCEPTED"),
            ("R98_ABORT", "B98", "SYN_S03_ABORT", "D2_ON", "W10", "ACCEPTED"),
        ],
        columns=["RecommendationId", "BatchId", "ExperimentSessionId", "DashboardCondition", "WidgetCode", "Status"],
    )

    # RecommendationFeedbacks (including linked UNDO from ACCEPTED & orphan SessionId=None)
    recommendation_feedbacks_df = pd.DataFrame(
        [
            ("RF01", "R01", "SYN_S01", "D2_OFF", "ACCEPTED", "", ""),
            ("RF02", "R02", "SYN_S01", "D2_OFF", "REJECTED", "", ""),
            ("RF04", "R04", "SYN_S01", "D2_ON", "ACCEPTED", "", ""),
            ("RF05", "R05", "SYN_S01", "D2_ON", "ACCEPTED", "", ""),
            # R06 was ACCEPTED then UNDONE via Recommendation Undo
            ("RF06", "R06", "SYN_S01", "D2_ON", "UNDO", "ACCEPTED", json.dumps({"previousAction": "ACCEPTED"})),
            ("RF07", "R07", "SYN_S02", "D2_ON", "ACCEPTED", "", ""),
            ("RF08", "R08", "SYN_S02", "D2_ON", "REJECTED", "", ""),
            # Orphan feedback (simulating GAP-P1-01 Reject SessionId=None)
            ("RF99_ORPHAN", "R99_ORPHAN", None, "D2_ON", "REJECTED", "", ""),
        ],
        columns=["Id", "RecommendationId", "SessionId", "DashboardCondition", "FeedbackAction", "PreviousAction", "Comment"],
    )

    # Interactions: multi-preview, API retry dup, system auto-VIEW, UNPIN-as-CLICK, PIN, HIDE, manual undo, ineligible
    interactions_df = pd.DataFrame(
        [
            # Multi-preview: R01 previewed 3 times in D2_OFF -> collapses to 1 unique rec previewed!
            ("I01", "U01", "CS1", 1, "SYN_S01", "D2_OFF", "STU-T1", "W10", "VIEW", True,
             json.dumps({"action": "PREVIEW_RECOMMENDATION_LAYOUT", "recommendationId": "R01", "batchId": "B1", "isMetaAction": True})),
            ("I02", "U01", "CS1", 2, "SYN_S01", "D2_OFF", "STU-T1", "W10", "VIEW", True,
             json.dumps({"action": "PREVIEW_RECOMMENDATION_LAYOUT", "recommendationId": "R01", "batchId": "B1", "isMetaAction": True})),
            ("I03", "U01", "CS1", 3, "SYN_S01", "D2_OFF", "STU-T1", "W10", "VIEW", True,
             json.dumps({"action": "PREVIEW_RECOMMENDATION_LAYOUT", "recommendationId": "R01", "batchId": "B1", "isMetaAction": True})),
            # Preview on R04 in D2_ON + exact API retry with same (U01, CS1, ClientSequence=4)
            ("I04", "U01", "CS1", 4, "SYN_S01", "D2_ON", "STU-T1", "W10", "VIEW", True,
             json.dumps({"action": "PREVIEW_RECOMMENDATION_LAYOUT", "recommendationId": "R04", "batchId": "B2", "isMetaAction": True})),
            ("I04_RETRY", "U01", "CS1", 4, "SYN_S01", "D2_ON", "STU-T1", "W10", "VIEW", True,
             json.dumps({"action": "PREVIEW_RECOMMENDATION_LAYOUT", "recommendationId": "R04", "batchId": "B2", "isMetaAction": True})),
            # Real PIN events (2 in SYN_S01: W10 & W12; 1 in SYN_S02: W10) + 1 retry dup
            ("I05", "U01", "CS1", 5, "SYN_S01", "D2_OFF", "STU-T1", "W10", "PIN", True, json.dumps({"isPinned": True})),
            ("I05_RETRY", "U01", "CS1", 5, "SYN_S01", "D2_OFF", "STU-T1", "W10", "PIN", True, json.dumps({"isPinned": True})),
            ("I06", "U01", "CS1", 6, "SYN_S01", "D2_ON", "STU-T2", "W12", "PIN", True, json.dumps({"isPinned": True})),
            ("I07", "U02", "CS2", 1, "SYN_S02", "D2_ON", "STU-T1", "W10", "PIN", True, json.dumps({"isPinned": True})),
            # UNPIN masquerading as CLICK (isPinned: false) -> must be separated, NOT counted as PIN
            ("I08", "U01", "CS1", 7, "SYN_S01", "D2_ON", "STU-T2", "W12", "CLICK", True, json.dumps({"isPinned": False})),
            # Real HIDE event (1 in SYN_S02 on W13)
            ("I09", "U02", "CS2", 2, "SYN_S02", "D2_ON", "STU-T1", "W13", "HIDE", True, "{}"),
            # System auto-VIEW on DASHBOARD_CONTAINER (unmarked) -> must be flagged as meta/system
            ("I10", "U01", "CS1", 8, "SYN_S01", "D0", "STU-T1", "DASHBOARD_CONTAINER", "VIEW", True,
             json.dumps({"note": "Active role STUDENT under D0"})),
            # Manual layout undo (not AI_ADAPTATION) + Unlinked layout undo
            ("I11", "U01", "CS1", 9, "SYN_S01", "D2_ON", "STU-T2", "DASHBOARD_CONTAINER", "CLICK", True,
             json.dumps({"action": "UNDO_LAYOUT", "undoneTriggerSource": "USER_MANUAL", "isMetaAction": True})),
            ("I12", "U02", "CS2", 3, "SYN_S02", "D2_ON", "STU-T1", "DASHBOARD_CONTAINER", "CLICK", True,
             json.dumps({"action": "UNDO_LAYOUT", "isMetaAction": True})),
            # Research-ineligible PIN -> must be excluded
            ("I13_INELIG", "U01", "CS1", 10, "SYN_S01", "D2_ON", "STU-T2", "W11", "PIN", False, "{}"),
            # D0/D1 regular clicks (no recommendations/pin/hide)
            ("I14_D1", "U01", "CS1", 11, "SYN_S01", "D1", "STU-T1", "W10", "CLICK", True, "{}"),
        ],
        columns=[
            "Id",
            "UserId",
            "SessionId",
            "ClientSequence",
            "ExperimentSessionId",
            "DashboardCondition",
            "TaskCode",
            "WidgetCode",
            "ActionType",
            "IsResearchEligible",
            "Metadata",
        ],
    )

    # WidgetFeedbacks: rapid retry (0.5s apart -> deduped), valid LIKE/DISLIKE, RESET, and orphan
    widget_feedbacks_df = pd.DataFrame(
        [
            ("WF01", "U01", "SYN_S01", "D2_OFF", "W10", "LIKE", "2026-12-10T08:00:00Z"),
            ("WF01_RETRY", "U01", "SYN_S01", "D2_OFF", "W10", "LIKE", "2026-12-10T08:00:00.500Z"),  # rapid retry
            ("WF02", "U01", "SYN_S01", "D2_ON", "W12", "LIKE", "2026-12-10T08:05:00Z"),
            ("WF03", "U01", "SYN_S01", "D2_ON", "W13", "DISLIKE", "2026-12-10T08:06:00Z"),
            ("WF04", "U02", "SYN_S02", "D2_ON", "W10", "LIKE", "2026-12-10T08:10:00Z"),
            ("WF05", "U02", "SYN_S02", "D2_ON", "W11", "DISLIKE", "2026-12-10T08:11:00Z"),
            ("WF06_RESET", "U02", "SYN_S02", "D2_ON", "W11", "RESET", "2026-12-10T08:12:00Z"),  # resets final dislike
            ("WF99_ORPHAN", "U02", None, "D2_ON", "W10", "LIKE", "2026-12-10T08:15:00Z"),  # orphan SessionId=None
        ],
        columns=["Id", "UserId", "SessionId", "DashboardCondition", "WidgetCode", "FeedbackType", "CreatedAt"],
    )

    return {
        "sessions_df": sessions_df,
        "recommendations_df": recommendations_df,
        "recommendation_feedbacks_df": recommendation_feedbacks_df,
        "interactions_df": interactions_df,
        "widget_feedbacks_df": widget_feedbacks_df,
    }


def build_golden_repeated_measures_fixtures() -> Dict[str, pd.DataFrame]:
    """Build synthetic 4-condition repeated-measures dataset with full edge cases.

    Includes:
      - 8 complete participants (SYN_P01..SYN_P08) across D0, D1, D2_OFF, D2_ON
        with 2 tasks per condition (verifying participant-level aggregation).
      - 2 incomplete participants (SYN_P09 missing D2_ON; SYN_P10 missing D1).
      - Failed tasks (IsSuccessful=False) on SYN_P03 (D0) and SYN_P06 (D1).
      - 1 extreme outlier on SYN_P08 (D0: DurationMs=950000).
      - 2 invalid/corrupt rows (non-numeric DurationMs and NaN).
    """
    rows = []
    # Base participant-level duration profiles (ms): D0 > D1 > D2_OFF >= D2_ON
    profiles = {
        "SYN_P01": {"D0": (52000, 54000), "D1": (41000, 43000), "D2_OFF": (33000, 35000), "D2_ON": (30000, 32000)},
        "SYN_P02": {"D0": (48000, 50000), "D1": (39000, 41000), "D2_OFF": (31000, 33000), "D2_ON": (29000, 31000)},
        "SYN_P03": {"D0": (61000, 65000), "D1": (46000, 48000), "D2_OFF": (36000, 38000), "D2_ON": (34000, 36000)},
        "SYN_P04": {"D0": (45000, 47000), "D1": (36000, 38000), "D2_OFF": (28000, 30000), "D2_ON": (27000, 29000)},
        "SYN_P05": {"D0": (55000, 57000), "D1": (44000, 46000), "D2_OFF": (35000, 37000), "D2_ON": (33000, 35000)},
        "SYN_P06": {"D0": (50000, 52000), "D1": (40000, 42000), "D2_OFF": (32000, 34000), "D2_ON": (30000, 32000)},
        "SYN_P07": {"D0": (47000, 49000), "D1": (38000, 40000), "D2_OFF": (30000, 32000), "D2_ON": (28000, 30000)},
        # SYN_P08 has extreme outlier in D0
        "SYN_P08": {"D0": (950000, 950000), "D1": (42000, 44000), "D2_OFF": (34000, 36000), "D2_ON": (31000, 33000)},
        # Incomplete participants (missing conditions)
        "SYN_P09": {"D0": (51000, 53000), "D1": (40000, 42000), "D2_OFF": (32000, 34000)},
        "SYN_P10": {"D0": (49000, 51000), "D2_OFF": (33000, 35000), "D2_ON": (31000, 33000)},
    }

    for p_code, cond_map in profiles.items():
        for cond, (d1, d2) in cond_map.items():
            # Mark 2 failed tasks for dual-sensitivity testing
            succ1 = not (p_code == "SYN_P03" and cond == "D0")
            succ2 = not (p_code == "SYN_P06" and cond == "D1")
            rows.append((p_code, cond, "STU-T1", d1, succ1))
            rows.append((p_code, cond, "STU-T2", d2, succ2))

    # Add 2 invalid/corrupt rows
    rows.append(("SYN_P01", "D0", "STU-T3", "NOT_A_NUMBER", True))
    rows.append(("SYN_P02", "D1", "STU-T3", np.nan, True))

    task_df = pd.DataFrame(
        rows,
        columns=["ParticipantCode", "DashboardCondition", "TaskCode", "DurationMs", "IsSuccessful"],
    )

    # Survey dataset for TrustScore (RQ4: D2_ON vs D2_OFF) with 1 zero-difference pair (SYN_P04)
    survey_rows = [
        ("SYN_P01", "D2_OFF", 3.2), ("SYN_P01", "D2_ON", 4.4),
        ("SYN_P02", "D2_OFF", 3.4), ("SYN_P02", "D2_ON", 4.6),
        ("SYN_P03", "D2_OFF", 3.0), ("SYN_P03", "D2_ON", 4.2),
        ("SYN_P04", "D2_OFF", 3.8), ("SYN_P04", "D2_ON", 3.8),  # exact zero difference
        ("SYN_P05", "D2_OFF", 3.1), ("SYN_P05", "D2_ON", 4.5),
        ("SYN_P06", "D2_OFF", 3.5), ("SYN_P06", "D2_ON", 4.3),
        ("SYN_P07", "D2_OFF", 3.3), ("SYN_P07", "D2_ON", 4.7),
        ("SYN_P08", "D2_OFF", 3.6), ("SYN_P08", "D2_ON", 4.4),
        ("SYN_P09", "D2_OFF", 3.4),  # missing D2_ON pair
    ]
    survey_df = pd.DataFrame(
        survey_rows,
        columns=["ParticipantCode", "DashboardCondition", "TrustScore"],
    )

    return {
        "task_df": task_df,
        "survey_df": survey_df,
    }
