"""
P8.1 Data Validator (`ai-service/evaluation/data_validator.py`).
Performs all 10 mandatory data quality & integrity checks on the extracted PostgreSQL tables
and the 4 processed datasets:
  1. NULL checks on mandatory columns.
  2. Duplicate checks on Primary Keys and Domain Unique Constraints.
  3. SessionId format & linkage checks.
  4. ParticipantCode linkage checks against ExperimentSubjectMappings.
  5. UTC timestamp validity & chronological ordering checks.
  6. D0/D1/D2 condition domain checks.
  7. A0/A1/A2/A3 (+ POPULARITY/RECENCY_AWARE) algorithm domain checks.
  8. Cross-table consistency & score formula checks (SUS, NASA-TLX, Trust Score).
  9. Orphan record / foreign key integrity checks across all 10 tables.
  10. Actual sample size & paired experiment readiness counts.
"""

from __future__ import annotations

import logging
import re
from datetime import datetime, timezone
from typing import Any, Dict, List, Set

import pandas as pd

from .data_cleaner import derive_canonical_algorithm

logger = logging.getLogger("p8_evaluation.data_validator")

UUID_REGEX = re.compile(
    r"^[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}$"
)
VALID_MODES: Set[str] = {"D0", "D1", "D2", "D2_OFF", "D2_ON"}
VALID_ALGORITHMS: Set[str] = {"A0", "A1", "A2", "A3", "POPULARITY", "RECENCY_AWARE"}
ABLATION_CORE_ALGORITHMS: Set[str] = {"A0", "A1", "A2", "A3"}


def _is_valid_uuid(val: Any) -> bool:
    if val is None or pd.isna(val):
        return False
    return bool(UUID_REGEX.match(str(val).strip()))


def _is_valid_utc_iso(val: Any) -> bool:
    if val is None or pd.isna(val):
        return False
    s = str(val).strip()
    return s.endswith("Z") or "+00:00" in s


class ExperimentDataValidator:
    """
    Executes comprehensive data quality and relational integrity checks on real extracted data.
    """

    MANDATORY_COLUMNS_BY_TABLE: Dict[str, List[str]] = {
        "UserInteractions": [
            "Id",
            "SequenceNumber",
            "UserId",
            "RoleId",
            "ActionType",
            "SessionId",
            "DashboardMode",
            "OccurredAt",
            "ReceivedAt",
        ],
        "UserPreferences": [
            "Id",
            "UserId",
            "RoleId",
            "WidgetId",
            "ImplicitScore",
            "PreferenceScore",
            "ViewCount",
            "MeaningfulInteractionCount",
            "UpdatedAt",
        ],
        "WidgetFeedbacks": [
            "Id",
            "UserId",
            "RoleId",
            "WidgetId",
            "FeedbackType",
            "CreatedAt",
        ],
        "Recommendations": [
            "Id",
            "BatchId",
            "UserId",
            "RoleId",
            "WidgetId",
            "Score",
            "Rank",
            "ModelName",
            "ModelVersion",
            "Status",
            "CreatedAt",
        ],
        "RecommendationFeedbacks": [
            "Id",
            "RecommendationId",
            "UserId",
            "FeedbackAction",
            "CreatedAt",
        ],
        "DashboardLayouts": [
            "Id",
            "UserId",
            "RoleId",
            "DashboardMode",
            "VersionNumber",
            "IsActive",
            "TriggerSource",
            "CreatedAt",
        ],
        "ExperimentSubjectMappings": [
            "Id",
            "ParticipantCode",
            "UserId",
            "ConsentVerified",
            "CreatedAt",
        ],
        "ExperimentSessions": [
            "Id",
            "ParticipantCode",
            "RoleId",
            "ConditionOrder",
            "CurrentCondition",
            "Status",
            "StartedAt",
        ],
        "ExperimentResults": [
            "Id",
            "ExperimentSessionId",
            "ExperimentTaskId",
            "DashboardCondition",
            "DurationMs",
            "ClickCount",
            "IsCompleted",
            "IsSuccessful",
            "RecordedAt",
        ],
        "ExperimentSurveyResponses": [
            "Id",
            "ExperimentSessionId",
            "UserId",
            "ParticipantCode",
            "EvaluatedCondition",
            "SusScore",
            "NasaTlxScore",
            "TrustScore",
            "SubmittedAt",
        ],
    }

    def validate_all(
        self,
        cleaned_tables: Dict[str, pd.DataFrame],
        processed_datasets: Dict[str, pd.DataFrame],
        schema_info: Dict[str, Any],
    ) -> Dict[str, Any]:
        now_utc = datetime.now(timezone.utc).strftime("%Y-%m-%dT%H:%M:%S.%fZ")

        table_stats = self._check_table_counts_nulls_and_duplicates(cleaned_tables)
        session_check = self._check_session_ids(cleaned_tables)
        participant_check = self._check_participant_codes(cleaned_tables)
        timestamp_check = self._check_utc_timestamps(cleaned_tables)
        mode_check = self._check_d0_d1_d2_modes(cleaned_tables)
        algorithm_check = self._check_a0_a3_algorithms(cleaned_tables, processed_datasets)
        orphan_check = self._check_foreign_key_orphans(cleaned_tables)
        consistency_check = self._check_cross_table_and_formula_consistency(cleaned_tables)
        sample_size_report = self._compute_actual_sample_sizes(cleaned_tables, processed_datasets)

        total_null_violations = sum(t["mandatoryNullViolationCount"] for t in table_stats.values())
        total_duplicate_violations = sum(
            t["primaryKeyDuplicateCount"] + t["businessKeyDuplicateCount"]
            for t in table_stats.values()
        )
        total_orphan_records = orphan_check["totalOrphanRecordCount"]
        total_invalid_modes = mode_check["totalInvalidModeCount"]
        total_invalid_algorithms = algorithm_check["invalidAlgorithmRowCount"]
        total_formula_mismatches = consistency_check["totalFormulaMismatchCount"]

        overall_valid = (
            schema_info.get("allRequiredTablesPresent", False)
            and total_null_violations == 0
            and total_duplicate_violations == 0
            and total_orphan_records == 0
            and total_invalid_modes == 0
            and total_invalid_algorithms == 0
            and total_formula_mismatches == 0
        )

        return {
            "generatedAtUtc": now_utc,
            "pipelineStage": "P8.1_EXPERIMENTAL_DATA_PIPELINE",
            "overallIntegrityPass": overall_valid,
            "databaseConnection": schema_info,
            "summaryMetrics": {
                "totalCoreTablesAudited": len(self.MANDATORY_COLUMNS_BY_TABLE),
                "totalRowsAcrossCoreTables": sum(t["rowCount"] for t in table_stats.values()),
                "totalMandatoryNullViolations": total_null_violations,
                "totalDuplicateViolations": total_duplicate_violations,
                "totalOrphanRecords": total_orphan_records,
                "totalInvalidDashboardModes": total_invalid_modes,
                "totalInvalidAlgorithms": total_invalid_algorithms,
                "totalScoreFormulaMismatches": total_formula_mismatches,
            },
            "tableQualityBreakdown": table_stats,
            "mandatoryChecks": {
                "1_nullCheck": {
                    "passed": total_null_violations == 0,
                    "totalViolations": total_null_violations,
                },
                "2_duplicateCheck": {
                    "passed": total_duplicate_violations == 0,
                    "totalViolations": total_duplicate_violations,
                },
                "3_sessionIdCheck": session_check,
                "4_participantCodeCheck": participant_check,
                "5_utcTimestampCheck": timestamp_check,
                "6_d0D1D2ConditionCheck": mode_check,
                "7_a0A1A2A3AlgorithmCheck": algorithm_check,
                "8_crossTableConsistencyCheck": consistency_check,
                "9_foreignKeyOrphanCheck": orphan_check,
                "10_actualSampleSizeCheck": sample_size_report,
            },
            "processedDatasetSummaries": {
                name: {
                    "rowCount": int(len(df)),
                    "columnCount": int(len(df.columns)),
                    "columns": list(df.columns),
                }
                for name, df in processed_datasets.items()
            },
        }

    def _check_table_counts_nulls_and_duplicates(
        self, tables: Dict[str, pd.DataFrame]
    ) -> Dict[str, Dict[str, Any]]:
        business_keys: Dict[str, List[str]] = {
            "UserInteractions": ["SequenceNumber"],
            "UserPreferences": ["UserId", "RoleId", "WidgetId"],
            "Recommendations": ["BatchId", "Rank"],
            "RecommendationFeedbacks": ["RecommendationId"],
            "DashboardLayouts": ["UserId", "RoleId", "DashboardMode", "VersionNumber"],
            "ExperimentSubjectMappings": ["ParticipantCode", "UserId"],
            "ExperimentResults": ["ExperimentSessionId", "ExperimentTaskId", "DashboardCondition"],
            "ExperimentSurveyResponses": ["ExperimentSessionId", "EvaluatedCondition"],
        }

        results: Dict[str, Dict[str, Any]] = {}
        for table_name, req_cols in self.MANDATORY_COLUMNS_BY_TABLE.items():
            df = tables.get(table_name, pd.DataFrame())
            row_count = int(len(df))
            col_nulls: Dict[str, int] = {}
            col_missing_rates: Dict[str, float] = {}
            mandatory_null_violations = 0

            if not df.empty:
                for col in df.columns:
                    null_cnt = int(df[col].isna().sum())
                    col_nulls[col] = null_cnt
                    col_missing_rates[col] = round((null_cnt / row_count) * 100.0, 2) if row_count > 0 else 0.0

                for rcol in req_cols:
                    if rcol in df.columns:
                        mandatory_null_violations += int(df[rcol].isna().sum())
                    else:
                        mandatory_null_violations += row_count
            else:
                for rcol in req_cols:
                    col_nulls[rcol] = 0
                    col_missing_rates[rcol] = 0.0

            pk_dups = 0
            if not df.empty and "Id" in df.columns:
                pk_dups = int(df.duplicated(subset=["Id"]).sum())

            bkey_dups = 0
            bkey_cols = business_keys.get(table_name, [])
            if not df.empty and bkey_cols and all(c in df.columns for c in bkey_cols):
                bkey_dups = int(df.duplicated(subset=bkey_cols).sum())

            results[table_name] = {
                "rowCount": row_count,
                "mandatoryColumns": req_cols,
                "mandatoryNullViolationCount": mandatory_null_violations,
                "primaryKeyDuplicateCount": pk_dups,
                "businessKeyColumns": bkey_cols,
                "businessKeyDuplicateCount": bkey_dups,
                "nullCountByColumn": col_nulls,
                "missingRatePercentByColumn": col_missing_rates,
            }

        return results

    def _check_session_ids(self, tables: Dict[str, pd.DataFrame]) -> Dict[str, Any]:
        ui = tables.get("UserInteractions", pd.DataFrame())
        es = tables.get("ExperimentSessions", pd.DataFrame())
        rf = tables.get("RecommendationFeedbacks", pd.DataFrame())

        invalid_interaction_session_uuids = 0
        distinct_interaction_sessions = 0
        if not ui.empty and "SessionId" in ui.columns:
            valid_mask = ui["SessionId"].apply(_is_valid_uuid)
            invalid_interaction_session_uuids = int((~valid_mask).sum())
            distinct_interaction_sessions = int(ui["SessionId"].nunique())

        invalid_experiment_session_uuids = 0
        distinct_experiment_sessions = 0
        exp_session_ids: Set[str] = set()
        if not es.empty and "Id" in es.columns:
            valid_mask = es["Id"].apply(_is_valid_uuid)
            invalid_experiment_session_uuids = int((~valid_mask).sum())
            distinct_experiment_sessions = int(es["Id"].nunique())
            exp_session_ids = set(es["Id"].astype(str))

        unlinked_feedback_session_ids = 0
        linked_feedback_session_count = 0
        if not rf.empty and "SessionId" in rf.columns:
            non_null_sids = rf["SessionId"].dropna().astype(str)
            linked_feedback_session_count = int(len(non_null_sids))
            for sid in non_null_sids:
                if sid not in exp_session_ids:
                    unlinked_feedback_session_ids += 1

        passed = (
            invalid_interaction_session_uuids == 0
            and invalid_experiment_session_uuids == 0
            and unlinked_feedback_session_ids == 0
        )

        return {
            "passed": passed,
            "distinctInteractionSessions": distinct_interaction_sessions,
            "invalidInteractionSessionUuidCount": invalid_interaction_session_uuids,
            "distinctExperimentSessions": distinct_experiment_sessions,
            "invalidExperimentSessionUuidCount": invalid_experiment_session_uuids,
            "feedbacksLinkedToExperimentSessionCount": linked_feedback_session_count,
            "unlinkedFeedbackSessionIdCount": unlinked_feedback_session_ids,
        }

    def _check_participant_codes(self, tables: Dict[str, pd.DataFrame]) -> Dict[str, Any]:
        esm = tables.get("ExperimentSubjectMappings", pd.DataFrame())
        es = tables.get("ExperimentSessions", pd.DataFrame())
        esr = tables.get("ExperimentSurveyResponses", pd.DataFrame())

        mapped_codes: Set[str] = set()
        unconsented_mappings = 0
        if not esm.empty:
            mapped_codes = set(esm["ParticipantCode"].dropna().astype(str))
            if "ConsentVerified" in esm.columns:
                unconsented_mappings = int((esm["ConsentVerified"] != True).sum())  # noqa: E712

        unmapped_session_codes: List[str] = []
        if not es.empty and "ParticipantCode" in es.columns:
            for code in es["ParticipantCode"].dropna().astype(str).unique():
                if code not in mapped_codes:
                    unmapped_session_codes.append(code)

        unmapped_survey_codes: List[str] = []
        if not esr.empty and "ParticipantCode" in esr.columns:
            for code in esr["ParticipantCode"].dropna().astype(str).unique():
                if code not in mapped_codes:
                    unmapped_survey_codes.append(code)

        passed = (
            unconsented_mappings == 0
            and len(unmapped_session_codes) == 0
            and len(unmapped_survey_codes) == 0
        )

        return {
            "passed": passed,
            "totalMappedParticipants": len(mapped_codes),
            "mappedParticipantCodes": sorted(mapped_codes),
            "unconsentedMappingCount": unconsented_mappings,
            "unmappedSessionParticipantCodes": unmapped_session_codes,
            "unmappedSurveyParticipantCodes": unmapped_survey_codes,
        }

    def _check_utc_timestamps(self, tables: Dict[str, pd.DataFrame]) -> Dict[str, Any]:
        non_utc_violations = 0
        future_clock_skew_violations = 0

        for tname, df in tables.items():
            if df.empty:
                continue
            for col in df.columns:
                if col.endswith("At") or col in ("StartedAt", "CompletedAt", "RecordedAt", "SubmittedAt"):
                    non_null = df[col].dropna()
                    invalid_utc = int((~non_null.apply(_is_valid_utc_iso)).sum())
                    non_utc_violations += invalid_utc

            if tname == "UserInteractions" and "OccurredAt" in df.columns and "ReceivedAt" in df.columns:
                occ = pd.to_datetime(df["OccurredAt"], utc=True, errors="coerce")
                rec = pd.to_datetime(df["ReceivedAt"], utc=True, errors="coerce")
                skew = (occ - rec).dt.total_seconds() > 300.0
                future_clock_skew_violations += int(skew.sum())

        return {
            "passed": non_utc_violations == 0 and future_clock_skew_violations == 0,
            "nonUtcFormatViolationCount": non_utc_violations,
            "occurredAfterReceivedSkewViolationCount": future_clock_skew_violations,
        }

    def _check_d0_d1_d2_modes(self, tables: Dict[str, pd.DataFrame]) -> Dict[str, Any]:
        mode_sources = [
            ("UserInteractions", "DashboardMode"),
            ("DashboardLayouts", "DashboardMode"),
            ("ExperimentSessions", "CurrentCondition"),
            ("ExperimentResults", "DashboardCondition"),
            ("ExperimentSurveyResponses", "EvaluatedCondition"),
        ]

        invalid_count = 0
        distribution_by_table: Dict[str, Dict[str, int]] = {}

        for tname, col in mode_sources:
            df = tables.get(tname, pd.DataFrame())
            dist: Dict[str, int] = {"D0": 0, "D1": 0, "D2": 0}
            if not df.empty and col in df.columns:
                vals = df[col].dropna().astype(str).str.strip().str.upper()
                for v, cnt in vals.value_counts().items():
                    if v in VALID_MODES:
                        dist[v] = int(cnt)
                    else:
                        dist[v] = int(cnt)
                        invalid_count += int(cnt)
            distribution_by_table[f"{tname}.{col}"] = dist

        return {
            "passed": invalid_count == 0,
            "totalInvalidModeCount": invalid_count,
            "modeDistributionByTable": distribution_by_table,
        }

    def _check_a0_a3_algorithms(
        self,
        tables: Dict[str, pd.DataFrame],
        processed_datasets: Dict[str, pd.DataFrame],
    ) -> Dict[str, Any]:
        ranking_df = processed_datasets.get("ranking_dataset", pd.DataFrame())
        alg_counts: Dict[str, int] = {a: 0 for a in sorted(VALID_ALGORITHMS)}
        batch_counts: Dict[str, int] = {a: 0 for a in sorted(VALID_ALGORITHMS)}
        invalid_alg_rows = 0

        if not ranking_df.empty and "AlgorithmCode" in ranking_df.columns:
            for alg, grp in ranking_df.groupby("AlgorithmCode"):
                alg_str = str(alg).strip().upper()
                if alg_str in VALID_ALGORITHMS:
                    alg_counts[alg_str] = int(len(grp))
                    batch_counts[alg_str] = int(grp["BatchId"].nunique())
                else:
                    invalid_alg_rows += int(len(grp))

        ablation_present = sorted([a for a in ABLATION_CORE_ALGORITHMS if alg_counts.get(a, 0) > 0])
        ablation_missing = sorted([a for a in ABLATION_CORE_ALGORITHMS if alg_counts.get(a, 0) == 0])

        return {
            "passed": invalid_alg_rows == 0,
            "invalidAlgorithmRowCount": invalid_alg_rows,
            "recommendationRowCountByAlgorithm": alg_counts,
            "distinctBatchCountByAlgorithm": batch_counts,
            "ablationAlgorithmsWithPersistedBatches": ablation_present,
            "ablationAlgorithmsWithoutPersistedBatches": ablation_missing,
        }

    def _check_foreign_key_orphans(self, tables: Dict[str, pd.DataFrame]) -> Dict[str, Any]:
        users = set(tables.get("AspNetUsers", pd.DataFrame()).get("Id", pd.Series(dtype=str)).astype(str))
        roles = set(tables.get("AspNetRoles", pd.DataFrame()).get("Id", pd.Series(dtype=str)).astype(str))
        widgets = set(tables.get("Widgets", pd.DataFrame()).get("Id", pd.Series(dtype=str)).astype(str))
        recs = set(tables.get("Recommendations", pd.DataFrame()).get("Id", pd.Series(dtype=str)).astype(str))
        sessions = set(tables.get("ExperimentSessions", pd.DataFrame()).get("Id", pd.Series(dtype=str)).astype(str))
        tasks = set(tables.get("ExperimentTasks", pd.DataFrame()).get("Id", pd.Series(dtype=str)).astype(str))
        mappings = set(
            tables.get("ExperimentSubjectMappings", pd.DataFrame())
            .get("ParticipantCode", pd.Series(dtype=str))
            .astype(str)
        )

        def count_missing(df: pd.DataFrame, col: str, valid_set: Set[str], allow_null: bool = False) -> int:
            if df.empty or col not in df.columns:
                return 0
            series = df[col]
            if allow_null:
                series = series.dropna()
            return int((~series.astype(str).isin(valid_set)).sum())

        ui = tables.get("UserInteractions", pd.DataFrame())
        up = tables.get("UserPreferences", pd.DataFrame())
        wf = tables.get("WidgetFeedbacks", pd.DataFrame())
        rec_df = tables.get("Recommendations", pd.DataFrame())
        rf = tables.get("RecommendationFeedbacks", pd.DataFrame())
        dl = tables.get("DashboardLayouts", pd.DataFrame())
        esm = tables.get("ExperimentSubjectMappings", pd.DataFrame())
        es = tables.get("ExperimentSessions", pd.DataFrame())
        er = tables.get("ExperimentResults", pd.DataFrame())
        esr = tables.get("ExperimentSurveyResponses", pd.DataFrame())

        orphan_details = {
            "UserInteractions.UserId->AspNetUsers": count_missing(ui, "UserId", users),
            "UserInteractions.RoleId->AspNetRoles": count_missing(ui, "RoleId", roles),
            "UserInteractions.WidgetId->Widgets": count_missing(ui, "WidgetId", widgets, allow_null=True),
            "UserPreferences.UserId->AspNetUsers": count_missing(up, "UserId", users),
            "UserPreferences.RoleId->AspNetRoles": count_missing(up, "RoleId", roles),
            "UserPreferences.WidgetId->Widgets": count_missing(up, "WidgetId", widgets),
            "WidgetFeedbacks.UserId->AspNetUsers": count_missing(wf, "UserId", users),
            "WidgetFeedbacks.WidgetId->Widgets": count_missing(wf, "WidgetId", widgets),
            "Recommendations.UserId->AspNetUsers": count_missing(rec_df, "UserId", users),
            "Recommendations.RoleId->AspNetRoles": count_missing(rec_df, "RoleId", roles),
            "Recommendations.WidgetId->Widgets": count_missing(rec_df, "WidgetId", widgets),
            "RecommendationFeedbacks.RecommendationId->Recommendations": count_missing(rf, "RecommendationId", recs),
            "RecommendationFeedbacks.UserId->AspNetUsers": count_missing(rf, "UserId", users),
            "RecommendationFeedbacks.SessionId->ExperimentSessions": count_missing(
                rf, "SessionId", sessions, allow_null=True
            ),
            "DashboardLayouts.UserId->AspNetUsers": count_missing(dl, "UserId", users),
            "DashboardLayouts.RoleId->AspNetRoles": count_missing(dl, "RoleId", roles),
            "ExperimentSubjectMappings.UserId->AspNetUsers": count_missing(esm, "UserId", users),
            "ExperimentSessions.ParticipantCode->ExperimentSubjectMappings": count_missing(
                es, "ParticipantCode", mappings
            ),
            "ExperimentSessions.RoleId->AspNetRoles": count_missing(es, "RoleId", roles),
            "ExperimentResults.ExperimentSessionId->ExperimentSessions": count_missing(
                er, "ExperimentSessionId", sessions
            ),
            "ExperimentResults.ExperimentTaskId->ExperimentTasks": count_missing(
                er, "ExperimentTaskId", tasks
            ),
            "ExperimentSurveyResponses.ExperimentSessionId->ExperimentSessions": count_missing(
                esr, "ExperimentSessionId", sessions
            ),
            "ExperimentSurveyResponses.UserId->AspNetUsers": count_missing(esr, "UserId", users),
        }

        total_orphans = sum(orphan_details.values())
        return {
            "passed": total_orphans == 0,
            "totalOrphanRecordCount": total_orphans,
            "orphanCountByRelationship": orphan_details,
        }

    def _check_cross_table_and_formula_consistency(
        self, tables: Dict[str, pd.DataFrame]
    ) -> Dict[str, Any]:
        esr = tables.get("ExperimentSurveyResponses", pd.DataFrame())
        dl = tables.get("DashboardLayouts", pd.DataFrame())

        sus_mismatches = 0
        nasa_mismatches = 0
        trust_mismatches = 0

        if not esr.empty:
            for _, row in esr.iterrows():
                # 1. Verify SUS standard formula
                sus_items = [int(row[f"Sus{i}"]) for i in range(1, 11)]
                contrib = sum((v - 1) if (idx + 1) % 2 == 1 else (5 - v) for idx, v in enumerate(sus_items))
                expected_sus = round(contrib * 2.5, 2)
                actual_sus = round(float(row["SusScore"]), 2)
                if abs(expected_sus - actual_sus) > 0.05:
                    sus_mismatches += 1

                # 2. Verify Raw NASA-TLX formula
                nasa_items = [
                    int(row["NasaMentalDemand"]),
                    int(row["NasaPhysicalDemand"]),
                    int(row["NasaTemporalDemand"]),
                    int(row["NasaPerformance"]),
                    int(row["NasaEffort"]),
                    int(row["NasaFrustration"]),
                ]
                expected_nasa = round(sum(nasa_items) / 6.0, 2)
                actual_nasa = round(float(row["NasaTlxScore"]), 2)
                if abs(expected_nasa - actual_nasa) > 0.05:
                    nasa_mismatches += 1

                # 3. Verify Trust Score formula
                trust_items = [int(row[f"Trust{i}"]) for i in range(1, 6)]
                expected_trust = round(sum(trust_items) / 5.0, 2)
                actual_trust = round(float(row["TrustScore"]), 2)
                if abs(expected_trust - actual_trust) > 0.05:
                    trust_mismatches += 1

        # Verify at most 1 active layout per (UserId, RoleId, DashboardMode)
        active_layout_duplicate_groups = 0
        if not dl.empty:
            active_dl = dl[dl["IsActive"] == True]  # noqa: E712
            if not active_dl.empty:
                grp_sizes = active_dl.groupby(["UserId", "RoleId", "DashboardMode"]).size()
                active_layout_duplicate_groups = int((grp_sizes > 1).sum())

        total_mismatches = (
            sus_mismatches + nasa_mismatches + trust_mismatches + active_layout_duplicate_groups
        )
        return {
            "passed": total_mismatches == 0,
            "totalFormulaMismatchCount": total_mismatches,
            "susScoreMismatchCount": sus_mismatches,
            "nasaTlxScoreMismatchCount": nasa_mismatches,
            "trustScoreMismatchCount": trust_mismatches,
            "multipleActiveLayoutsViolationCount": active_layout_duplicate_groups,
        }

    def _compute_actual_sample_sizes(
        self,
        tables: Dict[str, pd.DataFrame],
        processed_datasets: Dict[str, pd.DataFrame],
    ) -> Dict[str, Any]:
        exp_df = processed_datasets.get("experiment_dataset", pd.DataFrame())
        rank_df = processed_datasets.get("ranking_dataset", pd.DataFrame())
        fb_df = processed_datasets.get("feedback_dataset", pd.DataFrame())
        surv_df = processed_datasets.get("survey_dataset", pd.DataFrame())
        ui_df = tables.get("UserInteractions", pd.DataFrame())
        up_df = tables.get("UserPreferences", pd.DataFrame())

        # 1. Task performance sample counts by condition D0, D1, D2
        task_results_by_condition: Dict[str, int] = {"D0": 0, "D1": 0, "D2": 0}
        paired_participants_d0_d1_d2 = 0
        if not exp_df.empty and "DashboardCondition" in exp_df.columns:
            for cond, cnt in exp_df["DashboardCondition"].value_counts().items():
                task_results_by_condition[str(cond)] = int(cnt)

            p_conds = exp_df.groupby("ParticipantCode")["DashboardCondition"].apply(set)
            paired_participants_d0_d1_d2 = int(
                sum(1 for cond_set in p_conds if {"D0", "D1", "D2"}.issubset(cond_set))
            )

        # 2. Survey sample counts by condition D0, D1, D2
        surveys_by_condition: Dict[str, int] = {"D0": 0, "D1": 0, "D2": 0}
        if not surv_df.empty and "EvaluatedCondition" in surv_df.columns:
            for cond, cnt in surv_df["EvaluatedCondition"].value_counts().items():
                surveys_by_condition[str(cond)] = int(cnt)

        # 3. Ranking & Ablation sample counts
        users_with_persisted_recommendations = (
            int(rank_df["UserId"].nunique()) if not rank_df.empty else 0
        )
        users_with_all_4_ablation_algorithms = 0
        if not rank_df.empty:
            u_algs = rank_df.groupby("UserId")["AlgorithmCode"].apply(set)
            users_with_all_4_ablation_algorithms = int(
                sum(1 for aset in u_algs if {"A0", "A1", "A2", "A3"}.issubset(aset))
            )

        # 4. Explanation feedback sample counts (P7.1)
        total_feedback_rows = int(len(fb_df))
        explanation_evaluated_rows = (
            int(fb_df["HasExplanationEvaluation"].sum()) if not fb_df.empty else 0
        )
        accepted_feedback_rows = (
            int((fb_df["FeedbackAction"] == "ACCEPTED").sum()) if not fb_df.empty else 0
        )
        rejected_feedback_rows = (
            int((fb_df["FeedbackAction"] == "REJECTED").sum()) if not fb_df.empty else 0
        )

        return {
            "distinctInteractingUsers": int(ui_df["UserId"].nunique()) if not ui_df.empty else 0,
            "distinctUsersWithPreferences": int(up_df["UserId"].nunique()) if not up_df.empty else 0,
            "taskPerformanceResultsByCondition": task_results_by_condition,
            "participantsWithCompletePairedD0D1D2Tasks": paired_participants_d0_d1_d2,
            "surveysByEvaluatedCondition": surveys_by_condition,
            "distinctParticipantsWithSurveys": (
                int(surv_df["ParticipantCode"].nunique()) if not surv_df.empty else 0
            ),
            "usersWithPersistedRecommendations": users_with_persisted_recommendations,
            "usersWithAllFourAblationAlgorithmsPersisted": users_with_all_4_ablation_algorithms,
            "totalRecommendationFeedbackRows": total_feedback_rows,
            "explanationEvaluatedRowsP71": explanation_evaluated_rows,
            "acceptedRecommendationCount": accepted_feedback_rows,
            "rejectedRecommendationCount": rejected_feedback_rows,
            "statisticalTestReadiness": {
                "minPairedSampleThreshold": 5,
                "d0D1D2PairedTaskTestReady": paired_participants_d0_d1_d2 >= 5,
                "ablationPersistedPairedTestReady": users_with_all_4_ablation_algorithms >= 5,
                "note": (
                    "Sufficient paired samples (>=5) available for inferential tests."
                    if paired_participants_d0_d1_d2 >= 5
                    else f"Database currently has {paired_participants_d0_d1_d2} complete D0/D1/D2 paired participant(s) and {users_with_all_4_ablation_algorithms} user(s) with all 4 persisted A0-A3 batches. Descriptive metrics work immediately; Paired t-test & Wilcoxon require collecting N>=5 real participant sessions."
                ),
            },
        }
