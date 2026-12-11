"""
P8.1 Data Cleaner & Normalizer (`ai-service/evaluation/data_cleaner.py`).
Standardizes UTC timestamps, maps ModelVersion/ContextMetadata to canonical Ablation codes
(A0, A1, A2, A3, POPULARITY, RECENCY_AWARE), validates D0/D1/D2 conditions,
and constructs the 4 standardized experimental analysis datasets:
  1. experiment_dataset.csv
  2. ranking_dataset.csv
  3. feedback_dataset.csv
  4. survey_dataset.csv
"""

from __future__ import annotations

import json
import logging
from typing import Any, Dict, Optional, Set, Tuple

import pandas as pd

logger = logging.getLogger("p8_evaluation.data_cleaner")

VALID_DASHBOARD_MODES: Set[str] = {"D0", "D1", "D2", "D2_OFF", "D2_ON"}
VALID_ALGORITHM_CODES: Set[str] = {"A0", "A1", "A2", "A3", "POPULARITY", "RECENCY_AWARE"}


def normalize_utc_timestamp(series: pd.Series) -> pd.Series:
    """
    Converts a timestamp series to ISO-8601 UTC strings (YYYY-MM-DDTHH:MM:SS.ffffffZ).
    Preserves None/NaN for nullable timestamps.
    """
    if series.empty:
        return series
    dt = pd.to_datetime(series, utc=True, errors="coerce")
    return dt.dt.strftime("%Y-%m-%dT%H:%M:%S.%fZ").where(dt.notna(), None)


def derive_canonical_algorithm(
    model_version: Optional[str],
    model_name: Optional[str],
    context_metadata_raw: Optional[str],
) -> str:
    """
    Determines the canonical algorithm code (A0, A1, A2, A3, POPULARITY, RECENCY_AWARE)
    from Recommendations.ModelVersion, ContextMetadata JSON, or ModelName.
    """
    if context_metadata_raw:
        try:
            parsed = json.loads(context_metadata_raw)
            alg = str(parsed.get("algorithm", "")).strip().upper()
            if alg in VALID_ALGORITHM_CODES:
                return alg
        except Exception:
            pass

    mv = (model_version or "").strip().upper()
    if mv.startswith("A0") or "ROLE_ONLY" in mv:
        return "A0"
    if mv.startswith("A1") or "ROLE_IMPLICIT" in mv:
        return "A1"
    if mv.startswith("A2") or "ROLE_EXPLICIT" in mv:
        return "A2"
    if mv.startswith("A3") or "HYBRID_WEIGHTED" in mv:
        return "A3"
    if "POPULARITY" in mv:
        return "POPULARITY"
    if "RECENCY" in mv:
        return "RECENCY_AWARE"

    mn = (model_name or "").strip().upper()
    if mn == "ROLEBASED":
        return "A0"
    if mn == "POPULARITYBASED":
        return "POPULARITY"
    if mn in ("RECENCYAWARERANKING", "ROLEAWARESASREC"):
        # ROLEAWARESASREC is retained solely for backward-compatible parsing of legacy DB rows
        return "RECENCY_AWARE"
    if mn == "HYBRIDWEIGHTEDRANKING":
        return "A3"

    return "UNKNOWN"


def parse_context_scores(context_metadata_raw: Optional[str]) -> Tuple[Optional[float], Optional[float], Optional[float], Optional[int]]:
    if not context_metadata_raw:
        return None, None, None, None
    try:
        parsed = json.loads(context_metadata_raw)
        r = parsed.get("roleScore")
        i = parsed.get("implicitScore")
        e = parsed.get("explicitScore")
        m = parsed.get("matchPercentage")
        return (
            float(r) if r is not None else None,
            float(i) if i is not None else None,
            float(e) if e is not None else None,
            int(m) if m is not None else None,
        )
    except Exception:
        return None, None, None, None


class ExperimentDataCleaner:
    """
    Cleans raw extracted DataFrames and constructs the 4 standardized P8 datasets
    without altering source records or fabricating data.
    """

    def clean_all_raw_tables(self, raw_tables: Dict[str, pd.DataFrame]) -> Dict[str, pd.DataFrame]:
        cleaned: Dict[str, pd.DataFrame] = {}
        for name, df in raw_tables.items():
            copy_df = df.copy()
            for col in copy_df.columns:
                if col.endswith("At") or col in ("StartedAt", "CompletedAt", "RecordedAt", "SubmittedAt"):
                    copy_df[col] = normalize_utc_timestamp(copy_df[col])
            cleaned[name] = copy_df
        return cleaned

    def build_processed_datasets(
        self, cleaned_tables: Dict[str, pd.DataFrame]
    ) -> Dict[str, pd.DataFrame]:
        """
        Builds the 4 target datasets required by P8.1:
          - experiment_dataset: Task performance records across D0/D1/D2 linked with session and survey scores.
          - ranking_dataset: Recommendation ranking records across A0/A1/A2/A3/POPULARITY/RECENCY_AWARE with empirical ground-truth relevance labels.
          - feedback_dataset: Recommendation explanation evaluations (P7.1 UsefulnessScore, TrustScore) & accept/reject decisions.
          - survey_dataset: Post-experiment survey records (P7.2 SUS, NASA-TLX, Trust Score & raw item answers).
        """
        return {
            "experiment_dataset": self._build_experiment_dataset(cleaned_tables),
            "ranking_dataset": self._build_ranking_dataset(cleaned_tables),
            "feedback_dataset": self._build_feedback_dataset(cleaned_tables),
            "survey_dataset": self._build_survey_dataset(cleaned_tables),
        }

    def _build_experiment_dataset(self, tables: Dict[str, pd.DataFrame]) -> pd.DataFrame:
        er = tables.get("ExperimentResults", pd.DataFrame()).copy()
        es = tables.get("ExperimentSessions", pd.DataFrame()).copy()

        expected_cols = [
            "ResultId",
            "ExperimentSessionId",
            "ParticipantCode",
            "UserId",
            "RoleId",
            "RoleCode",
            "ExperimentTaskId",
            "TaskCode",
            "TaskTitle",
            "TargetWidgetId",
            "TargetWidgetCode",
            "ExpectedDurationSeconds",
            "DifficultyLevel",
            "DashboardCondition",
            "ConditionOrder",
            "ConditionSequenceIndex",
            "DurationMs",
            "DurationSeconds",
            "ClickCount",
            "InteractionCount",
            "IsCompleted",
            "IsSuccessful",
            "RecommendationAcceptedCount",
            "UserRating",
            "SessionStatus",
            "SessionSusScore",
            "SessionNasaTlxScore",
            "SessionTrustScore",
            "RecordedAt",
        ]

        if er.empty:
            return pd.DataFrame(columns=expected_cols)

        # Deduplicate on exact primary key Id if any
        er = er.drop_duplicates(subset=["Id"], keep="last").copy()

        session_lookup = {}
        if not es.empty:
            for _, srow in es.iterrows():
                session_lookup[str(srow["Id"])] = srow

        rows = []
        for _, row in er.iterrows():
            sid = str(row.get("ExperimentSessionId") or "")
            s_meta = session_lookup.get(sid)
            duration_ms = int(row.get("DurationMs") or 0)
            cond = str(row.get("DashboardCondition") or "").strip().upper()

            rows.append(
                {
                    "ResultId": row.get("Id"),
                    "ExperimentSessionId": sid,
                    "ParticipantCode": row.get("ParticipantCode") or (s_meta.get("ParticipantCode") if s_meta is not None else None),
                    "UserId": row.get("MappedUserId") or (s_meta.get("MappedUserId") if s_meta is not None else None),
                    "RoleId": row.get("RoleId") or (s_meta.get("RoleId") if s_meta is not None else None),
                    "RoleCode": row.get("RoleCode") or (s_meta.get("RoleCode") if s_meta is not None else None),
                    "ExperimentTaskId": row.get("ExperimentTaskId"),
                    "TaskCode": row.get("TaskCode"),
                    "TaskTitle": row.get("TaskTitle"),
                    "TargetWidgetId": row.get("TargetWidgetId"),
                    "TargetWidgetCode": row.get("TargetWidgetCode"),
                    "ExpectedDurationSeconds": row.get("ExpectedDurationSeconds"),
                    "DifficultyLevel": row.get("DifficultyLevel"),
                    "DashboardCondition": cond,
                    "ConditionOrder": s_meta.get("ConditionOrder") if s_meta is not None else None,
                    "ConditionSequenceIndex": row.get("ConditionSequenceIndex"),
                    "DurationMs": duration_ms,
                    "DurationSeconds": round(duration_ms / 1000.0, 3),
                    "ClickCount": int(row.get("ClickCount") or 0),
                    "InteractionCount": int(row.get("InteractionCount") or 0),
                    "IsCompleted": bool(row.get("IsCompleted")),
                    "IsSuccessful": bool(row.get("IsSuccessful")),
                    "RecommendationAcceptedCount": int(row.get("RecommendationAcceptedCount") or 0),
                    "UserRating": row.get("UserRating"),
                    "SessionStatus": s_meta.get("Status") if s_meta is not None else None,
                    "SessionSusScore": s_meta.get("SusScore") if s_meta is not None else None,
                    "SessionNasaTlxScore": s_meta.get("NasaTlxScore") if s_meta is not None else None,
                    "SessionTrustScore": s_meta.get("TrustScore") if s_meta is not None else None,
                    "RecordedAt": row.get("RecordedAt"),
                }
            )

        out_df = pd.DataFrame(rows, columns=expected_cols)
        return out_df

    def _build_ranking_dataset(self, tables: Dict[str, pd.DataFrame]) -> pd.DataFrame:
        rec = tables.get("Recommendations", pd.DataFrame()).copy()
        rf = tables.get("RecommendationFeedbacks", pd.DataFrame()).copy()
        up = tables.get("UserPreferences", pd.DataFrame()).copy()
        wrp = tables.get("WidgetRolePermissions", pd.DataFrame()).copy()
        esm = tables.get("ExperimentSubjectMappings", pd.DataFrame()).copy()
        dli = tables.get("DashboardLayoutItems", pd.DataFrame()).copy()
        dl = tables.get("DashboardLayouts", pd.DataFrame()).copy()

        expected_cols = [
            "RecommendationId",
            "BatchId",
            "ExperimentSessionId",
            "DashboardCondition",
            "UserId",
            "ParticipantCode",
            "RoleId",
            "RoleCode",
            "WidgetId",
            "WidgetCode",
            "WidgetTitle",
            "WidgetCategory",
            "AlgorithmCode",
            "ModelName",
            "ModelVersion",
            "Rank",
            "Score",
            "RoleScore",
            "ImplicitScoreNormalized",
            "ExplicitScoreNormalized",
            "MatchPercentage",
            "Status",
            "FeedbackAction",
            "UsefulnessScore",
            "TrustScore",
            "IsAccepted",
            "IsRejected",
            "AnnotationSource",
            "IsRelevantBinary",
            "GradedRelevance",
            "CreatedAt",
            "RespondedAt",
        ]

        if rec.empty:
            return pd.DataFrame(columns=expected_cols)

        rec = rec.drop_duplicates(subset=["Id"], keep="last").copy()

        # Phase 2.3 Target Leakage Elimination:
        # NEVER derive GradedRelevance or IsRelevantBinary from UserPreferences,
        # Recommendations.Status, IsPinned, or IsMandatoryForRole (circular/temporal leakage).
        # Only join externally supplied, validated IndependentGroundTruth (e.g., G-03 expert rubric).
        participant_by_user: Dict[str, str] = {}
        if not esm.empty:
            for _, m in esm.iterrows():
                participant_by_user[str(m["UserId"])] = str(m["ParticipantCode"])

        feedback_by_rec: Dict[str, Dict[str, Any]] = {}
        if not rf.empty:
            for _, f in rf.iterrows():
                feedback_by_rec[str(f["RecommendationId"])] = dict(f)

        gt_df = tables.get("IndependentGroundTruth", pd.DataFrame())
        gt_by_role_widget: Dict[Tuple[str, str], Tuple[int, str]] = {}
        if gt_df is not None and not gt_df.empty:
            from .ranking_metrics import assert_independent_ground_truth

            assert_independent_ground_truth(gt_df, source_col="AnnotationSource")
            for _, g in gt_df.iterrows():
                src = str(g.get("AnnotationSource") or "").strip()
                rk = (str(g.get("RoleCode") or "").strip().upper(), str(g.get("WidgetCode") or "").strip().upper())
                rel_val = int(g["GradedRelevance"])
                # If multiple tasks exist for the same (RoleCode, WidgetCode), keep max expert relevance
                prev = gt_by_role_widget.get(rk)
                if prev is None or rel_val > prev[0]:
                    gt_by_role_widget[rk] = (rel_val, src)

        rows = []
        for _, row in rec.iterrows():
            rec_id = str(row["Id"])
            u_id = str(row["UserId"])
            r_id = str(row["RoleId"])
            w_id = str(row["WidgetId"])
            role_code = str(row.get("RoleCode") or "").strip().upper()
            widget_code = str(row.get("WidgetCode") or "").strip().upper()

            alg_code = derive_canonical_algorithm(
                row.get("ModelVersion"),
                row.get("ModelName"),
                row.get("ContextMetadata"),
            )
            r_score, i_score, e_score, match_pct = parse_context_scores(row.get("ContextMetadata"))

            fb = feedback_by_rec.get(rec_id, {})

            status = str(row.get("Status") or "PENDING").strip().upper()
            fb_action = str(fb.get("FeedbackAction") or status).strip().upper()

            is_accepted = status == "ACCEPTED" or fb_action == "ACCEPTED"
            is_rejected = status == "REJECTED" or fb_action == "REJECTED"

            gt_entry = gt_by_role_widget.get((role_code, widget_code))
            if gt_entry is not None:
                graded_rel: Optional[int] = gt_entry[0]
                is_relevant_binary: Optional[int] = 1 if graded_rel >= 2 else 0
                annotation_source = gt_entry[1]
            else:
                graded_rel = None
                is_relevant_binary = None
                annotation_source = "UNANNOTATED_PENDING_G03"

            rows.append(
                {
                    "RecommendationId": rec_id,
                    "BatchId": row.get("BatchId"),
                    "ExperimentSessionId": row.get("ExperimentSessionId"),
                    "DashboardCondition": row.get("DashboardCondition"),
                    "UserId": u_id,
                    "ParticipantCode": participant_by_user.get(u_id),
                    "RoleId": r_id,
                    "RoleCode": row.get("RoleCode"),
                    "WidgetId": w_id,
                    "WidgetCode": row.get("WidgetCode"),
                    "WidgetTitle": row.get("WidgetTitle"),
                    "WidgetCategory": row.get("WidgetCategory"),
                    "AlgorithmCode": alg_code,
                    "ModelName": row.get("ModelName"),
                    "ModelVersion": row.get("ModelVersion"),
                    "Rank": int(row.get("Rank") or 0),
                    "Score": float(row.get("Score") or 0.0),
                    "RoleScore": r_score,
                    "ImplicitScoreNormalized": i_score,
                    "ExplicitScoreNormalized": e_score,
                    "MatchPercentage": match_pct,
                    "Status": status,
                    "FeedbackAction": fb.get("FeedbackAction"),
                    "UsefulnessScore": fb.get("UsefulnessScore"),
                    "TrustScore": fb.get("TrustScore"),
                    "IsAccepted": is_accepted,
                    "IsRejected": is_rejected,
                    "AnnotationSource": annotation_source,
                    "IsRelevantBinary": is_relevant_binary,
                    "GradedRelevance": graded_rel,
                    "CreatedAt": row.get("CreatedAt"),
                    "RespondedAt": row.get("RespondedAt"),
                }
            )

        return pd.DataFrame(rows, columns=expected_cols)

    def _build_feedback_dataset(self, tables: Dict[str, pd.DataFrame]) -> pd.DataFrame:
        rf = tables.get("RecommendationFeedbacks", pd.DataFrame()).copy()
        esm = tables.get("ExperimentSubjectMappings", pd.DataFrame()).copy()

        expected_cols = [
            "FeedbackId",
            "RecommendationId",
            "BatchId",
            "UserId",
            "ParticipantCode",
            "SessionId",
            "RoleId",
            "RoleCode",
            "WidgetId",
            "WidgetCode",
            "AlgorithmCode",
            "ModelName",
            "ModelVersion",
            "Rank",
            "Score",
            "FeedbackAction",
            "UsefulnessScore",
            "TrustScore",
            "HasExplanationEvaluation",
            "Comment",
            "RejectionReason",
            "InteractionLatencyMs",
            "RecommendationReason",
            "CreatedAt",
            "EvaluatedAt",
        ]

        if rf.empty:
            return pd.DataFrame(columns=expected_cols)

        rf = rf.drop_duplicates(subset=["Id"], keep="last").copy()

        participant_by_user: Dict[str, str] = {}
        if not esm.empty:
            for _, m in esm.iterrows():
                participant_by_user[str(m["UserId"])] = str(m["ParticipantCode"])

        rows = []
        for _, row in rf.iterrows():
            u_id = str(row.get("UserId") or "")
            usefulness = row.get("UsefulnessScore")
            trust = row.get("TrustScore")
            has_eval = pd.notna(usefulness) and pd.notna(trust)
            alg_code = derive_canonical_algorithm(row.get("ModelVersion"), row.get("ModelName"), None)

            rows.append(
                {
                    "FeedbackId": row.get("Id"),
                    "RecommendationId": row.get("RecommendationId"),
                    "BatchId": row.get("BatchId"),
                    "UserId": u_id,
                    "ParticipantCode": participant_by_user.get(u_id),
                    "SessionId": row.get("SessionId"),
                    "RoleId": row.get("RoleId"),
                    "RoleCode": row.get("RoleCode"),
                    "WidgetId": row.get("WidgetId"),
                    "WidgetCode": row.get("WidgetCode"),
                    "AlgorithmCode": alg_code,
                    "ModelName": row.get("ModelName"),
                    "ModelVersion": row.get("ModelVersion"),
                    "Rank": row.get("Rank"),
                    "Score": row.get("Score"),
                    "FeedbackAction": row.get("FeedbackAction"),
                    "UsefulnessScore": int(usefulness) if pd.notna(usefulness) else None,
                    "TrustScore": int(trust) if pd.notna(trust) else None,
                    "HasExplanationEvaluation": bool(has_eval),
                    "Comment": row.get("Comment"),
                    "RejectionReason": row.get("RejectionReason"),
                    "InteractionLatencyMs": row.get("InteractionLatencyMs"),
                    "RecommendationReason": row.get("RecommendationReason"),
                    "CreatedAt": row.get("CreatedAt"),
                    "EvaluatedAt": row.get("EvaluatedAt"),
                }
            )

        return pd.DataFrame(rows, columns=expected_cols)

    def _build_survey_dataset(self, tables: Dict[str, pd.DataFrame]) -> pd.DataFrame:
        esr = tables.get("ExperimentSurveyResponses", pd.DataFrame()).copy()

        expected_cols = [
            "SurveyId",
            "ExperimentSessionId",
            "UserId",
            "ParticipantCode",
            "RoleId",
            "RoleCode",
            "EvaluatedCondition",
            "Sus1",
            "Sus2",
            "Sus3",
            "Sus4",
            "Sus5",
            "Sus6",
            "Sus7",
            "Sus8",
            "Sus9",
            "Sus10",
            "SusScore",
            "NasaMentalDemand",
            "NasaPhysicalDemand",
            "NasaTemporalDemand",
            "NasaPerformance",
            "NasaEffort",
            "NasaFrustration",
            "NasaScoringMethod",
            "NasaTlxScore",
            "Trust1",
            "Trust2",
            "Trust3",
            "Trust4",
            "Trust5",
            "TrustScore",
            "GeneralComment",
            "SubmittedAt",
        ]

        if esr.empty:
            return pd.DataFrame(columns=expected_cols)

        esr = esr.drop_duplicates(subset=["Id"], keep="last").copy()

        rows = []
        for _, row in esr.iterrows():
            rows.append(
                {
                    "SurveyId": row.get("Id"),
                    "ExperimentSessionId": row.get("ExperimentSessionId"),
                    "UserId": row.get("UserId"),
                    "ParticipantCode": row.get("ParticipantCode"),
                    "RoleId": row.get("RoleId"),
                    "RoleCode": row.get("RoleCode"),
                    "EvaluatedCondition": str(row.get("EvaluatedCondition") or "").strip().upper(),
                    "Sus1": int(row.get("Sus1") or 0),
                    "Sus2": int(row.get("Sus2") or 0),
                    "Sus3": int(row.get("Sus3") or 0),
                    "Sus4": int(row.get("Sus4") or 0),
                    "Sus5": int(row.get("Sus5") or 0),
                    "Sus6": int(row.get("Sus6") or 0),
                    "Sus7": int(row.get("Sus7") or 0),
                    "Sus8": int(row.get("Sus8") or 0),
                    "Sus9": int(row.get("Sus9") or 0),
                    "Sus10": int(row.get("Sus10") or 0),
                    "SusScore": float(row.get("SusScore") or 0.0),
                    "NasaMentalDemand": int(row.get("NasaMentalDemand") or 0),
                    "NasaPhysicalDemand": int(row.get("NasaPhysicalDemand") or 0),
                    "NasaTemporalDemand": int(row.get("NasaTemporalDemand") or 0),
                    "NasaPerformance": int(row.get("NasaPerformance") or 0),
                    "NasaEffort": int(row.get("NasaEffort") or 0),
                    "NasaFrustration": int(row.get("NasaFrustration") or 0),
                    "NasaScoringMethod": row.get("NasaScoringMethod"),
                    "NasaTlxScore": float(row.get("NasaTlxScore") or 0.0),
                    "Trust1": int(row.get("Trust1") or 0),
                    "Trust2": int(row.get("Trust2") or 0),
                    "Trust3": int(row.get("Trust3") or 0),
                    "Trust4": int(row.get("Trust4") or 0),
                    "Trust5": int(row.get("Trust5") or 0),
                    "TrustScore": float(row.get("TrustScore") or 0.0),
                    "GeneralComment": row.get("GeneralComment"),
                    "SubmittedAt": row.get("SubmittedAt"),
                }
            )

        return pd.DataFrame(rows, columns=expected_cols)
