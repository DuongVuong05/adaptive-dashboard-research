"""
P8.1 Data Extractor (`ai-service/evaluation/data_extractor.py`).
Extracts real data from the 10 core audited PostgreSQL tables and essential dimension tables
(AspNetRoles, AspNetUsers, Widgets, WidgetRolePermissions, DashboardLayoutItems, ExperimentTasks)
using exact schema-verified column names.
"""

from __future__ import annotations

import logging
from typing import Any, Dict, List

import pandas as pd

from .database import PostgresReadOnlyClient

logger = logging.getLogger("p8_evaluation.data_extractor")


class ExperimentDataExtractor:
    """
    Read-only data extractor for the 10 audited P8 tables plus supporting reference tables.
    Never modifies the PostgreSQL database and never generates synthetic rows.
    """

    REQUIRED_CORE_TABLES: List[str] = [
        "UserInteractions",
        "UserPreferences",
        "WidgetFeedbacks",
        "Recommendations",
        "RecommendationFeedbacks",
        "DashboardLayouts",
        "ExperimentSubjectMappings",
        "ExperimentSessions",
        "ExperimentResults",
        "ExperimentSurveyResponses",
    ]

    SUPPORTING_REFERENCE_TABLES: List[str] = [
        "AspNetRoles",
        "AspNetUsers",
        "Widgets",
        "WidgetRolePermissions",
        "DashboardLayoutItems",
        "ExperimentTasks",
    ]

    def __init__(self, db_client: PostgresReadOnlyClient) -> None:
        self.db = db_client

    def verify_schema_readiness(self) -> Dict[str, Any]:
        all_tables = self.REQUIRED_CORE_TABLES + self.SUPPORTING_REFERENCE_TABLES
        return self.db.verify_connection_and_tables(all_tables)

    def extract_all_tables(self) -> Dict[str, pd.DataFrame]:
        """
        Extracts all 10 required core tables and 6 reference dimension tables as pandas DataFrames.
        """
        logger.info("Starting read-only extraction of P8 tables from PostgreSQL...")

        datasets: Dict[str, pd.DataFrame] = {
            # 10 Core Audited Tables
            "UserInteractions": self.extract_user_interactions(),
            "UserPreferences": self.extract_user_preferences(),
            "WidgetFeedbacks": self.extract_widget_feedbacks(),
            "Recommendations": self.extract_recommendations(),
            "RecommendationFeedbacks": self.extract_recommendation_feedbacks(),
            "DashboardLayouts": self.extract_dashboard_layouts(),
            "ExperimentSubjectMappings": self.extract_experiment_subject_mappings(),
            "ExperimentSessions": self.extract_experiment_sessions(),
            "ExperimentResults": self.extract_experiment_results(),
            "ExperimentSurveyResponses": self.extract_experiment_survey_responses(),
            # Supporting Reference Tables for Relational Joins & Integrity Checks
            "AspNetRoles": self.extract_roles(),
            "AspNetUsers": self.extract_users(),
            "Widgets": self.extract_widgets(),
            "WidgetRolePermissions": self.extract_widget_role_permissions(),
            "DashboardLayoutItems": self.extract_dashboard_layout_items(),
            "ExperimentTasks": self.extract_experiment_tasks(),
        }

        for name, df in datasets.items():
            logger.info("Extracted table %-28s -> %d rows", name, len(df))

        return datasets

    def extract_user_interactions(self) -> pd.DataFrame:
        sql = """
        SELECT
            ui."Id"::text AS "Id",
            ui."SequenceNumber",
            ui."UserId"::text AS "UserId",
            ui."RoleId"::text AS "RoleId",
            r."Code" AS "RoleCode",
            ui."WidgetId"::text AS "WidgetId",
            w."Code" AS "WidgetCode",
            ui."ActionType",
            ui."SessionId"::text AS "SessionId",
            ui."ExperimentSessionId"::text AS "ExperimentSessionId",
            ui."ExperimentTaskId"::text AS "ExperimentTaskId",
            ui."DashboardMode",
            ui."DashboardCondition",
            ui."DwellTimeMs",
            ui."ClientSequence",
            ui."IsResearchEligible",
            ui."Metadata"::text AS "Metadata",
            ui."OccurredAt",
            ui."ReceivedAt"
        FROM "UserInteractions" ui
        LEFT JOIN "AspNetRoles" r ON r."Id" = ui."RoleId"
        LEFT JOIN "Widgets" w ON w."Id" = ui."WidgetId"
        ORDER BY ui."OccurredAt" ASC, ui."SequenceNumber" ASC;
        """
        return pd.DataFrame(self.db.fetch_all(sql))

    def extract_user_preferences(self) -> pd.DataFrame:
        sql = """
        SELECT
            up."Id"::text AS "Id",
            up."UserId"::text AS "UserId",
            up."RoleId"::text AS "RoleId",
            r."Code" AS "RoleCode",
            up."WidgetId"::text AS "WidgetId",
            w."Code" AS "WidgetCode",
            up."ImplicitScore",
            up."ExplicitScore",
            up."PreferenceScore",
            up."ViewCount",
            up."MeaningfulInteractionCount",
            up."LastInteractedAt",
            up."UpdatedAt"
        FROM "UserPreferences" up
        LEFT JOIN "AspNetRoles" r ON r."Id" = up."RoleId"
        LEFT JOIN "Widgets" w ON w."Id" = up."WidgetId"
        ORDER BY up."UserId", up."RoleId", up."PreferenceScore" DESC;
        """
        return pd.DataFrame(self.db.fetch_all(sql))

    def extract_widget_feedbacks(self) -> pd.DataFrame:
        sql = """
        SELECT
            wf."Id"::text AS "Id",
            wf."UserId"::text AS "UserId",
            wf."RoleId"::text AS "RoleId",
            r."Code" AS "RoleCode",
            wf."WidgetId"::text AS "WidgetId",
            w."Code" AS "WidgetCode",
            wf."FeedbackType",
            wf."RatingValue",
            wf."Comment",
            wf."SessionId"::text AS "SessionId",
            wf."DashboardCondition",
            wf."CreatedAt"
        FROM "WidgetFeedbacks" wf
        LEFT JOIN "AspNetRoles" r ON r."Id" = wf."RoleId"
        LEFT JOIN "Widgets" w ON w."Id" = wf."WidgetId"
        ORDER BY wf."CreatedAt" ASC;
        """
        return pd.DataFrame(self.db.fetch_all(sql))

    def extract_recommendations(self) -> pd.DataFrame:
        sql = """
        SELECT
            rec."Id"::text AS "Id",
            rec."BatchId"::text AS "BatchId",
            rec."UserId"::text AS "UserId",
            rec."RoleId"::text AS "RoleId",
            r."Code" AS "RoleCode",
            rec."WidgetId"::text AS "WidgetId",
            w."Code" AS "WidgetCode",
            w."Name" AS "WidgetTitle",
            w."Category" AS "WidgetCategory",
            rec."Score",
            rec."Rank",
            rec."ModelName",
            rec."ModelVersion",
            rec."RecommendationReason",
            rec."Status",
            rec."ExperimentSessionId"::text AS "ExperimentSessionId",
            rec."DashboardCondition",
            rec."ContextMetadata"::text AS "ContextMetadata",
            rec."CreatedAt",
            rec."RespondedAt"
        FROM "Recommendations" rec
        LEFT JOIN "AspNetRoles" r ON r."Id" = rec."RoleId"
        LEFT JOIN "Widgets" w ON w."Id" = rec."WidgetId"
        ORDER BY rec."CreatedAt" ASC, rec."BatchId", rec."Rank" ASC;
        """
        return pd.DataFrame(self.db.fetch_all(sql))

    def extract_recommendation_feedbacks(self) -> pd.DataFrame:
        sql = """
        SELECT
            rf."Id"::text AS "Id",
            rf."RecommendationId"::text AS "RecommendationId",
            rf."UserId"::text AS "UserId",
            rf."SessionId"::text AS "SessionId",
            rf."FeedbackAction",
            rf."PreviousAction",
            rf."DashboardCondition",
            rf."UsefulnessScore",
            rf."TrustScore",
            rf."Comment",
            rf."RejectionReason",
            rf."InteractionLatencyMs",
            rf."CreatedAt",
            rf."EvaluatedAt",
            rec."BatchId"::text AS "BatchId",
            rec."RoleId"::text AS "RoleId",
            r."Code" AS "RoleCode",
            rec."WidgetId"::text AS "WidgetId",
            w."Code" AS "WidgetCode",
            rec."ModelName",
            rec."ModelVersion",
            rec."Rank",
            rec."Score",
            rec."RecommendationReason"
        FROM "RecommendationFeedbacks" rf
        LEFT JOIN "Recommendations" rec ON rec."Id" = rf."RecommendationId"
        LEFT JOIN "AspNetRoles" r ON r."Id" = rec."RoleId"
        LEFT JOIN "Widgets" w ON w."Id" = rec."WidgetId"
        ORDER BY rf."CreatedAt" ASC;
        """
        return pd.DataFrame(self.db.fetch_all(sql))

    def extract_dashboard_layouts(self) -> pd.DataFrame:
        sql = """
        SELECT
            dl."Id"::text AS "Id",
            dl."UserId"::text AS "UserId",
            dl."RoleId"::text AS "RoleId",
            r."Code" AS "RoleCode",
            dl."DashboardMode",
            dl."VersionNumber",
            dl."LayoutName",
            dl."IsActive",
            dl."TriggerSource",
            dl."ParentLayoutId"::text AS "ParentLayoutId",
            dl."GridColumns",
            dl."Metadata"::text AS "Metadata",
            dl."CreatedAt"
        FROM "DashboardLayouts" dl
        LEFT JOIN "AspNetRoles" r ON r."Id" = dl."RoleId"
        ORDER BY dl."UserId", dl."DashboardMode", dl."VersionNumber" ASC;
        """
        return pd.DataFrame(self.db.fetch_all(sql))

    def extract_dashboard_layout_items(self) -> pd.DataFrame:
        sql = """
        SELECT
            dli."Id"::text AS "Id",
            dli."LayoutId"::text AS "LayoutId",
            dli."WidgetId"::text AS "WidgetId",
            w."Code" AS "WidgetCode",
            dli."PositionX",
            dli."PositionY",
            dli."Width",
            dli."Height",
            dli."DisplayOrder",
            dli."IsVisible",
            dli."IsPinned"
        FROM "DashboardLayoutItems" dli
        LEFT JOIN "Widgets" w ON w."Id" = dli."WidgetId"
        ORDER BY dli."LayoutId", dli."DisplayOrder" ASC;
        """
        return pd.DataFrame(self.db.fetch_all(sql))

    def extract_experiment_subject_mappings(self) -> pd.DataFrame:
        sql = """
        SELECT
            esm."Id"::text AS "Id",
            esm."ParticipantCode",
            esm."UserId"::text AS "UserId",
            esm."ConsentVerified",
            esm."CreatedAt"
        FROM "ExperimentSubjectMappings" esm
        ORDER BY esm."CreatedAt" ASC;
        """
        return pd.DataFrame(self.db.fetch_all(sql))

    def extract_experiment_sessions(self) -> pd.DataFrame:
        sql = """
        SELECT
            es."Id"::text AS "Id",
            es."ParticipantCode",
            esm."UserId"::text AS "MappedUserId",
            es."RoleId"::text AS "RoleId",
            r."Code" AS "RoleCode",
            es."ConditionOrder",
            es."CurrentCondition",
            es."ExperimentPhase",
            es."ShowExplanations",
            es."AlgorithmVersion",
            es."IsProfileFrozen",
            es."ModelEvaluated",
            es."Status",
            COALESCE(u."IsDemoAccount", FALSE) AS "IsDemoAccount",
            es."SatisfactionScore",
            es."SusScore",
            es."NasaTlxScore",
            es."TrustScore",
            es."FeedbackNotes",
            es."StartedAt",
            es."CompletedAt"
        FROM "ExperimentSessions" es
        LEFT JOIN "ExperimentSubjectMappings" esm ON esm."ParticipantCode" = es."ParticipantCode"
        LEFT JOIN "AspNetUsers" u ON u."Id" = esm."UserId"
        LEFT JOIN "AspNetRoles" r ON r."Id" = es."RoleId"
        ORDER BY es."StartedAt" ASC;
        """
        return pd.DataFrame(self.db.fetch_all(sql))

    def extract_experiment_results(self) -> pd.DataFrame:
        sql = """
        SELECT
            er."Id"::text AS "Id",
            er."ExperimentSessionId"::text AS "ExperimentSessionId",
            es."ParticipantCode",
            esm."UserId"::text AS "MappedUserId",
            es."RoleId"::text AS "RoleId",
            r."Code" AS "RoleCode",
            er."ExperimentTaskId"::text AS "ExperimentTaskId",
            et."TaskCode",
            et."Title" AS "TaskTitle",
            et."TargetWidgetId"::text AS "TargetWidgetId",
            w."Code" AS "TargetWidgetCode",
            et."ExpectedDurationSeconds",
            et."DifficultyLevel",
            er."DashboardCondition",
            er."ConditionSequenceIndex",
            er."DurationMs",
            er."IsCompleted",
            er."IsSuccessful",
            er."ClickCount",
            er."InteractionCount",
            er."RecommendationAcceptedCount",
            er."UserRating",
            er."RecordedAt"
        FROM "ExperimentResults" er
        LEFT JOIN "ExperimentSessions" es ON es."Id" = er."ExperimentSessionId"
        LEFT JOIN "ExperimentSubjectMappings" esm ON esm."ParticipantCode" = es."ParticipantCode"
        LEFT JOIN "AspNetRoles" r ON r."Id" = es."RoleId"
        LEFT JOIN "ExperimentTasks" et ON et."Id" = er."ExperimentTaskId"
        LEFT JOIN "Widgets" w ON w."Id" = et."TargetWidgetId"
        ORDER BY er."RecordedAt" ASC;
        """
        return pd.DataFrame(self.db.fetch_all(sql))

    def extract_experiment_survey_responses(self) -> pd.DataFrame:
        sql = """
        SELECT
            esr."Id"::text AS "Id",
            esr."ExperimentSessionId"::text AS "ExperimentSessionId",
            esr."UserId"::text AS "UserId",
            esr."ParticipantCode",
            es."RoleId"::text AS "RoleId",
            r."Code" AS "RoleCode",
            esr."EvaluatedCondition",
            esr."Sus1",
            esr."Sus2",
            esr."Sus3",
            esr."Sus4",
            esr."Sus5",
            esr."Sus6",
            esr."Sus7",
            esr."Sus8",
            esr."Sus9",
            esr."Sus10",
            esr."SusScore",
            esr."NasaMentalDemand",
            esr."NasaPhysicalDemand",
            esr."NasaTemporalDemand",
            esr."NasaPerformance",
            esr."NasaEffort",
            esr."NasaFrustration",
            esr."NasaScoringMethod",
            esr."NasaTlxScore",
            esr."Trust1",
            esr."Trust2",
            esr."Trust3",
            esr."Trust4",
            esr."Trust5",
            esr."TrustScore",
            esr."RawAnswersJson"::text AS "RawAnswersJson",
            esr."GeneralComment",
            esr."SubmittedAt"
        FROM "ExperimentSurveyResponses" esr
        LEFT JOIN "ExperimentSessions" es ON es."Id" = esr."ExperimentSessionId"
        LEFT JOIN "AspNetRoles" r ON r."Id" = es."RoleId"
        ORDER BY esr."SubmittedAt" ASC;
        """
        return pd.DataFrame(self.db.fetch_all(sql))

    def extract_roles(self) -> pd.DataFrame:
        sql = """
        SELECT
            r."Id"::text AS "Id",
            r."Code",
            r."Name",
            r."IsSystemRole"
        FROM "AspNetRoles" r
        ORDER BY r."Code";
        """
        return pd.DataFrame(self.db.fetch_all(sql))

    def extract_users(self) -> pd.DataFrame:
        """
        Extracts non-sensitive user research metadata (strictly excluding PasswordHash / SecurityStamp).
        """
        sql = """
        SELECT
            u."Id"::text AS "Id",
            u."UserName",
            u."ActiveRoleId"::text AS "ActiveRoleId",
            r."Code" AS "ActiveRoleCode",
            u."PreferredDashboardMode",
            u."AnonymizedSubjectCode",
            u."ResearchConsent",
            u."ResearchConsentAt",
            u."IsActive",
            u."CreatedAt"
        FROM "AspNetUsers" u
        LEFT JOIN "AspNetRoles" r ON r."Id" = u."ActiveRoleId"
        ORDER BY u."CreatedAt" ASC;
        """
        return pd.DataFrame(self.db.fetch_all(sql))

    def extract_widgets(self) -> pd.DataFrame:
        sql = """
        SELECT
            w."Id"::text AS "Id",
            w."Code",
            w."Name",
            w."Category",
            w."DefaultPriority",
            w."DefaultWidth",
            w."DefaultHeight",
            w."Status"
        FROM "Widgets" w
        ORDER BY w."Code" ASC;
        """
        return pd.DataFrame(self.db.fetch_all(sql))

    def extract_widget_role_permissions(self) -> pd.DataFrame:
        sql = """
        SELECT
            wrp."Id"::text AS "Id",
            wrp."WidgetId"::text AS "WidgetId",
            w."Code" AS "WidgetCode",
            wrp."RoleId"::text AS "RoleId",
            r."Code" AS "RoleCode",
            wrp."IsAllowed",
            wrp."IsDefaultForRole",
            wrp."IsMandatoryForRole",
            wrp."RolePriorityOrder"
        FROM "WidgetRolePermissions" wrp
        LEFT JOIN "Widgets" w ON w."Id" = wrp."WidgetId"
        LEFT JOIN "AspNetRoles" r ON r."Id" = wrp."RoleId"
        ORDER BY r."Code", wrp."RolePriorityOrder" ASC;
        """
        return pd.DataFrame(self.db.fetch_all(sql))

    def extract_experiment_tasks(self) -> pd.DataFrame:
        sql = """
        SELECT
            et."Id"::text AS "Id",
            et."TaskCode",
            et."RoleId"::text AS "RoleId",
            r."Code" AS "RoleCode",
            et."TargetWidgetId"::text AS "TargetWidgetId",
            w."Code" AS "TargetWidgetCode",
            et."Title",
            et."ExpectedDurationSeconds",
            et."DifficultyLevel",
            et."IsActive"
        FROM "ExperimentTasks" et
        LEFT JOIN "AspNetRoles" r ON r."Id" = et."RoleId"
        LEFT JOIN "Widgets" w ON w."Id" = et."TargetWidgetId"
        ORDER BY et."TaskCode" ASC;
        """
        return pd.DataFrame(self.db.fetch_all(sql))
