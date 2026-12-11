"""
Phase 2.8 Pipeline Integration & Scientific Validity Tests
(`ai-service/tests/test_stage2_pipeline_validity.py`).

Verifies:
  1. Target Leakage Elimination: ExperimentDataCleaner NEVER derives GradedRelevance from
     UserPreferences, Recommendations.Status, IsPinned, or IsMandatoryForRole.
  2. Independent Ground Truth Loader: accepts valid EXPERT_RUBRIC_G03, verifies SHA-256,
     and rejects forbidden circular sources (e.g., USER_PREFERENCES).
  3. Phase 4.3 Schema Alignment: D2_OFF/D2_ON accepted by validator/cleaner; multi-condition
     surveys (same ExperimentSessionId, distinct EvaluatedCondition) are NOT flagged as duplicates.
  4. Chronological User Split: no future-to-past leakage within any user.
  5. McNemar's Paired Binary Test: exact binomial & zero-discordant edge cases.
  6. DatabaseConfig: supports POSTGRES_* fallback variables from .env.example.
"""

from __future__ import annotations

import os
import sys
from pathlib import Path

import pandas as pd
import pytest

AI_SERVICE_DIR = Path(__file__).resolve().parents[1]
if str(AI_SERVICE_DIR) not in sys.path:
    sys.path.insert(0, str(AI_SERVICE_DIR))

from evaluation import (  # noqa: E402
    DatabaseConfig,
    ExperimentDataCleaner,
    ExperimentDataValidator,
    compute_file_sha256,
    load_independent_ground_truth,
    split_interactions_by_user_chronological,
    statistical_analysis,
)
from evaluation.data_validator import VALID_MODES  # noqa: E402


def test_phase23_cleaner_eliminates_circular_target_leakage():
    cleaner = ExperimentDataCleaner()

    tables = {
        "Recommendations": pd.DataFrame(
            [
                {
                    "Id": "00000000-0000-0000-0000-000000000001",
                    "BatchId": "00000000-0000-0000-0000-000000000010",
                    "ExperimentSessionId": "00000000-0000-0000-0000-000000000100",
                    "DashboardCondition": "D2_ON",
                    "UserId": "u-1",
                    "RoleId": "r-lec",
                    "RoleCode": "LECTURER",
                    "WidgetId": "w-5",
                    "WidgetCode": "W05",
                    "WidgetTitle": "Tiến độ bài tập",
                    "WidgetCategory": "ACADEMIC",
                    "ModelName": "HybridWeightedRanking",
                    "ModelVersion": "A3",
                    "Rank": 1,
                    "Score": 0.92,
                    "Status": "ACCEPTED",
                    "ContextMetadata": '{"algorithm":"A3","r":0.8,"i":1.0,"e":1.0}',
                    "CreatedAt": "2026-12-11T00:00:00Z",
                    "RespondedAt": "2026-12-11T00:01:00Z",
                }
            ]
        ),
        "UserPreferences": pd.DataFrame(
            [
                {
                    "UserId": "u-1",
                    "RoleId": "r-lec",
                    "WidgetId": "w-5",
                    "ImplicitScore": 10.0,
                    "ExplicitScore": 3.0,
                    "MeaningfulInteractionCount": 12,
                }
            ]
        ),
        "RecommendationFeedbacks": pd.DataFrame(),
        "WidgetRolePermissions": pd.DataFrame(
            [{"RoleId": "r-lec", "WidgetId": "w-5", "IsMandatoryForRole": True}]
        ),
        "ExperimentSubjectMappings": pd.DataFrame([{"UserId": "u-1", "ParticipantCode": "P001"}]),
        "DashboardLayouts": pd.DataFrame(),
        "DashboardLayoutItems": pd.DataFrame(),
    }

    ranking_df = cleaner._build_ranking_dataset(tables)
    assert len(ranking_df) == 1
    row = ranking_df.iloc[0]

    # Without external independent ground truth, GradedRelevance MUST remain None (never leaked from ACCEPTED/ImplicitScore)
    assert pd.isna(row["GradedRelevance"])
    assert pd.isna(row["IsRelevantBinary"])
    assert row["AnnotationSource"] == "UNANNOTATED_PENDING_G03"
    assert row["DashboardCondition"] == "D2_ON"


def test_phase21_independent_ground_truth_loader_and_anti_leakage(tmp_path: Path):
    good_csv = tmp_path / "gt_valid.csv"
    good_csv.write_text(
        "RoleCode,TaskCode,WidgetCode,GradedRelevance,AnnotationSource\n"
        "LECTURER,T1,W06,3,EXPERT_RUBRIC_G03\n"
        "LECTURER,T1,W05,1,EXPERT_RUBRIC_G03\n",
        encoding="utf-8",
    )
    expected_hash = compute_file_sha256(good_csv)
    df, actual_hash = load_independent_ground_truth(good_csv, expected_sha256=expected_hash)
    assert actual_hash == expected_hash
    assert list(df["GradedRelevance"]) == [3, 1]
    assert list(df["IsRelevantBinary"]) == [1, 0]

    # Mismatched SHA-256 must fail
    with pytest.raises(ValueError, match="SHA-256 mismatch"):
        load_independent_ground_truth(good_csv, expected_sha256="0" * 64)

    # Circular source must fail
    bad_csv = tmp_path / "gt_leaked.csv"
    bad_csv.write_text(
        "RoleCode,TaskCode,WidgetCode,GradedRelevance,AnnotationSource\n"
        "LECTURER,T1,W06,3,USER_PREFERENCES\n",
        encoding="utf-8",
    )
    with pytest.raises(ValueError):
        load_independent_ground_truth(bad_csv)


def test_phase22_validator_supports_d2_off_d2_on_and_multi_condition_surveys():
    assert {"D0", "D1", "D2", "D2_OFF", "D2_ON"}.issubset(VALID_MODES)

    validator = ExperimentDataValidator()
    surveys = pd.DataFrame(
        [
            {"Id": "s1", "ExperimentSessionId": "sess-1", "EvaluatedCondition": "D0", "SusScore": 70.0, "NasaTlxScore": 45.0, "TrustScore": 3.5, "SubmittedAt": "2026-12-11T00:00:00Z"},
            {"Id": "s2", "ExperimentSessionId": "sess-1", "EvaluatedCondition": "D2_OFF", "SusScore": 78.0, "NasaTlxScore": 35.0, "TrustScore": 3.8, "SubmittedAt": "2026-12-11T00:10:00Z"},
            {"Id": "s3", "ExperimentSessionId": "sess-1", "EvaluatedCondition": "D2_ON", "SusScore": 86.0, "NasaTlxScore": 28.0, "TrustScore": 4.6, "SubmittedAt": "2026-12-11T00:20:00Z"},
        ]
    )
    res = validator._check_table_counts_nulls_and_duplicates({"ExperimentSurveyResponses": surveys})
    assert res["ExperimentSurveyResponses"]["businessKeyDuplicateCount"] == 0


def test_phase21_chronological_user_split_prevents_temporal_leakage():
    df = pd.DataFrame(
        [
            {"UserId": "u1", "OccurredAt": "2026-12-11T01:00:00Z", "WidgetCode": "W05"},
            {"UserId": "u1", "OccurredAt": "2026-12-11T02:00:00Z", "WidgetCode": "W06"},
            {"UserId": "u1", "OccurredAt": "2026-12-11T03:00:00Z", "WidgetCode": "W07"},
            {"UserId": "u1", "OccurredAt": "2026-12-11T04:00:00Z", "WidgetCode": "W08"},
            {"UserId": "u2", "OccurredAt": "2026-12-11T01:30:00Z", "WidgetCode": "W10"},
        ]
    )
    train_df, test_df = split_interactions_by_user_chronological(df, train_ratio=0.75)
    u1_train = train_df[train_df["UserId"] == "u1"]
    u1_test = test_df[test_df["UserId"] == "u1"]
    assert len(u1_train) == 3
    assert len(u1_test) == 1
    assert u1_train["OccurredAt"].max() < u1_test["OccurredAt"].min()
    # Single-interaction user u2 stays strictly in train
    assert len(train_df[train_df["UserId"] == "u2"]) == 1
    assert len(test_df[test_df["UserId"] == "u2"]) == 0


def test_phase25_mcnemar_paired_binary_test():
    # 10 pairs: 8 discordant all favoring B (0->1) -> exact binomial p = 2 * 0.5^8 = 0.0078125
    a = [1, 1, 0, 0, 0, 0, 0, 0, 0, 0]
    b = [1, 1, 1, 1, 1, 1, 1, 1, 1, 1]
    res = statistical_analysis.mcnemar_paired_binary_test(a, b)
    assert res["method"] == "exact_binomial"
    assert res["discordant_pairs"] == 8
    assert pytest.approx(res["p_value"], abs=1e-5) == 0.0078125

    # Zero discordant pairs -> p = 1.0
    same = statistical_analysis.mcnemar_paired_binary_test([1, 0, 1], [1, 0, 1])
    assert same["p_value"] == 1.0


def test_phase22_database_config_reads_postgres_fallback_env(monkeypatch):
    for key in ["ADAPTIVE_DASHBOARD_DB_CONNECTION", "ADAPTIVE_DASHBOARD_TEST_DB_CONNECTION", "DATABASE_URL", "PGHOST", "PGPORT", "PGDATABASE", "PGUSER", "PGPASSWORD"]:
        monkeypatch.delenv(key, raising=False)
    monkeypatch.setenv("POSTGRES_HOST", "127.0.0.1")
    monkeypatch.setenv("POSTGRES_PORT", "5442")
    monkeypatch.setenv("POSTGRES_DB", "adaptive_dashboard_db")
    monkeypatch.setenv("POSTGRES_USER", "adaptive_user")
    monkeypatch.setenv("POSTGRES_PASSWORD", "test_secret")

    cfg = DatabaseConfig.from_environment(env_file=Path("__nonexistent__.env"))
    assert cfg.host == "127.0.0.1"
    assert cfg.port == 5442
    assert cfg.dbname == "adaptive_dashboard_db"
    assert cfg.password == "test_secret"
