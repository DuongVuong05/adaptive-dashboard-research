-- =============================================================================
-- Migration: 006_Phase43_TelemetryCondition_Up.sql
-- Phase:     Phase 4.3 – Pre-Pilot Telemetry & Freeze Integrity Patch (Option 1)
--            Adds nullable DashboardCondition (varchar(20) NULL) to the 4
--            telemetry/feedback tables so within-subjects D2_OFF vs D2_ON
--            (RQ4/H4) and D0/D1/D2 behaviors can be separated cleanly in SQL,
--            M10 exports, and Python evaluation without mutating DashboardMode:
--              1. Recommendations."DashboardCondition"
--              2. RecommendationFeedbacks."DashboardCondition"
--              3. UserInteractions."DashboardCondition"
--              4. WidgetFeedbacks."DashboardCondition"
--            Also adds 4 domain CHECK constraints (nullable 5-condition domain)
--            and 2 partial indexes for session/condition queries.
-- Safety:    Additive-only, nullable (O(1) metadata-only on PostgreSQL 16),
--            idempotent, single transaction. 100% backward compatible with
--            pre-pilot-20261210 and phase43c-step2 backend images.
-- Target:    Apply ONLY on isolated Test DB (port 5443) until separately
--            approved for Live DB after pg_dump backup (ROT-01 pattern).
-- =============================================================================

BEGIN;

DO $$
BEGIN
    IF to_regclass('public."Recommendations"') IS NULL
       OR to_regclass('public."RecommendationFeedbacks"') IS NULL
       OR to_regclass('public."UserInteractions"') IS NULL
       OR to_regclass('public."WidgetFeedbacks"') IS NULL THEN
        RAISE EXCEPTION 'PRECONDITION FAILED: One or more target telemetry tables do not exist.';
    END IF;
END $$;

-- 1. Four nullable additive DashboardCondition columns (metadata-only O(1))
ALTER TABLE "Recommendations"
    ADD COLUMN IF NOT EXISTS "DashboardCondition" character varying(20) NULL;

ALTER TABLE "RecommendationFeedbacks"
    ADD COLUMN IF NOT EXISTS "DashboardCondition" character varying(20) NULL;

ALTER TABLE "UserInteractions"
    ADD COLUMN IF NOT EXISTS "DashboardCondition" character varying(20) NULL;

ALTER TABLE "WidgetFeedbacks"
    ADD COLUMN IF NOT EXISTS "DashboardCondition" character varying(20) NULL;

-- 2. Idempotent nullable 5-condition domain CHECK constraints
DO $$
BEGIN
    IF NOT EXISTS (
        SELECT 1 FROM pg_constraint
         WHERE conname = 'CK_Recommendations_DashboardCondition'
           AND conrelid = 'public."Recommendations"'::regclass
    ) THEN
        ALTER TABLE "Recommendations"
            ADD CONSTRAINT "CK_Recommendations_DashboardCondition"
            CHECK ("DashboardCondition" IS NULL OR "DashboardCondition" IN ('D0', 'D1', 'D2', 'D2_OFF', 'D2_ON'));
    END IF;

    IF NOT EXISTS (
        SELECT 1 FROM pg_constraint
         WHERE conname = 'CK_RecommendationFeedbacks_DashboardCondition'
           AND conrelid = 'public."RecommendationFeedbacks"'::regclass
    ) THEN
        ALTER TABLE "RecommendationFeedbacks"
            ADD CONSTRAINT "CK_RecommendationFeedbacks_DashboardCondition"
            CHECK ("DashboardCondition" IS NULL OR "DashboardCondition" IN ('D0', 'D1', 'D2', 'D2_OFF', 'D2_ON'));
    END IF;

    IF NOT EXISTS (
        SELECT 1 FROM pg_constraint
         WHERE conname = 'CK_UserInteractions_DashboardCondition'
           AND conrelid = 'public."UserInteractions"'::regclass
    ) THEN
        ALTER TABLE "UserInteractions"
            ADD CONSTRAINT "CK_UserInteractions_DashboardCondition"
            CHECK ("DashboardCondition" IS NULL OR "DashboardCondition" IN ('D0', 'D1', 'D2', 'D2_OFF', 'D2_ON'));
    END IF;

    IF NOT EXISTS (
        SELECT 1 FROM pg_constraint
         WHERE conname = 'CK_WidgetFeedbacks_DashboardCondition'
           AND conrelid = 'public."WidgetFeedbacks"'::regclass
    ) THEN
        ALTER TABLE "WidgetFeedbacks"
            ADD CONSTRAINT "CK_WidgetFeedbacks_DashboardCondition"
            CHECK ("DashboardCondition" IS NULL OR "DashboardCondition" IN ('D0', 'D1', 'D2', 'D2_OFF', 'D2_ON'));
    END IF;
END $$;

-- 3. Partial indexes for fast session/condition analytics & D2_OFF/D2_ON batch separation
CREATE INDEX IF NOT EXISTS "IX_Recommendations_Session_Condition"
    ON "Recommendations" ("ExperimentSessionId", "DashboardCondition")
    WHERE "ExperimentSessionId" IS NOT NULL;

CREATE INDEX IF NOT EXISTS "IX_WidgetFeedbacks_SessionId"
    ON "WidgetFeedbacks" ("SessionId")
    WHERE "SessionId" IS NOT NULL;

COMMIT;
