-- =============================================================================
-- Migration: 002_Phase42_ExperimentControl_Up.sql
-- Phase:     Phase 4.2B – Wave 2 (Batch C: Server-side Experiment Control,
--            6-Permutation Counterbalancing, D2 2-Phase Freeze, D2-OFF/D2-ON Within-Subjects)
-- Safety:    Additive-only, idempotent, single transaction. NEVER auto-run on app startup.
-- Target:    Apply ONLY after pg_dump backup and explicit verification of target database.
-- =============================================================================

BEGIN;

-- Precondition checks (fail-closed)
DO $$
BEGIN
    IF to_regclass('"ExperimentSessions"') IS NULL THEN
        RAISE EXCEPTION 'PRECONDITION FAILED: Table "ExperimentSessions" does not exist.';
    END IF;
    IF to_regclass('"ExperimentResults"') IS NULL THEN
        RAISE EXCEPTION 'PRECONDITION FAILED: Table "ExperimentResults" does not exist.';
    END IF;
    IF to_regclass('"ExperimentSurveyResponses"') IS NULL THEN
        RAISE EXCEPTION 'PRECONDITION FAILED: Table "ExperimentSurveyResponses" does not exist.';
    END IF;
    IF to_regclass('"IX_ExperimentSurveyResponses_Session_Condition"') IS NULL THEN
        RAISE EXCEPTION 'PRECONDITION FAILED: Migration 001 (IX_ExperimentSurveyResponses_Session_Condition) must be applied first.';
    END IF;
END $$;

-- 1. ExperimentSessions: widen ConditionOrder & add controlled-protocol columns
ALTER TABLE "ExperimentSessions"
    ALTER COLUMN "ConditionOrder" TYPE varchar(50);

ALTER TABLE "ExperimentSessions"
    ADD COLUMN IF NOT EXISTS "AlgorithmVersion" varchar(50) NOT NULL DEFAULT 'A3-HYBRID_WEIGHTED';

ALTER TABLE "ExperimentSessions"
    ADD COLUMN IF NOT EXISTS "D2Stage" varchar(20) NOT NULL DEFAULT 'LEARNING';

ALTER TABLE "ExperimentSessions"
    ADD COLUMN IF NOT EXISTS "IsProfileFrozen" boolean NOT NULL DEFAULT false;

ALTER TABLE "ExperimentSessions"
    ADD COLUMN IF NOT EXISTS "ProfileFrozenAt" timestamptz NULL;

ALTER TABLE "ExperimentSessions"
    ADD COLUMN IF NOT EXISTS "D2ExplanationOrder" varchar(20) NULL;

ALTER TABLE "ExperimentSessions"
    DROP CONSTRAINT IF EXISTS "CK_ExperimentSessions_CurrentCondition";
ALTER TABLE "ExperimentSessions"
    ADD CONSTRAINT "CK_ExperimentSessions_CurrentCondition"
    CHECK ("CurrentCondition" IN ('D0', 'D1', 'D2', 'D2_OFF', 'D2_ON'));

ALTER TABLE "ExperimentSessions"
    DROP CONSTRAINT IF EXISTS "CK_ExperimentSessions_D2Stage";
ALTER TABLE "ExperimentSessions"
    ADD CONSTRAINT "CK_ExperimentSessions_D2Stage"
    CHECK ("D2Stage" IN ('LEARNING', 'EVALUATION'));

ALTER TABLE "ExperimentSessions"
    DROP CONSTRAINT IF EXISTS "CK_ExperimentSessions_D2ExplanationOrder";
ALTER TABLE "ExperimentSessions"
    ADD CONSTRAINT "CK_ExperimentSessions_D2ExplanationOrder"
    CHECK ("D2ExplanationOrder" IS NULL OR "D2ExplanationOrder" IN ('OFF_FIRST', 'ON_FIRST'));

-- 2. ExperimentResults: expand condition domain & sequence index 1..4 (preserves legacy 'D2')
ALTER TABLE "ExperimentResults"
    DROP CONSTRAINT IF EXISTS "CK_ExperimentResults_Condition";
ALTER TABLE "ExperimentResults"
    ADD CONSTRAINT "CK_ExperimentResults_Condition"
    CHECK ("DashboardCondition" IN ('D0', 'D1', 'D2', 'D2_OFF', 'D2_ON'));

ALTER TABLE "ExperimentResults"
    DROP CONSTRAINT IF EXISTS "CK_ExperimentResults_SeqIndex";
ALTER TABLE "ExperimentResults"
    ADD CONSTRAINT "CK_ExperimentResults_SeqIndex"
    CHECK ("ConditionSequenceIndex" BETWEEN 1 AND 4);

-- 3. ExperimentSurveyResponses: expand EvaluatedCondition domain (keeps unique Session+Condition)
ALTER TABLE "ExperimentSurveyResponses"
    DROP CONSTRAINT IF EXISTS "CK_ExperimentSurveyResponses_EvaluatedCondition";
ALTER TABLE "ExperimentSurveyResponses"
    ADD CONSTRAINT "CK_ExperimentSurveyResponses_EvaluatedCondition"
    CHECK ("EvaluatedCondition" IN ('D0', 'D1', 'D2', 'D2_OFF', 'D2_ON'));

COMMIT;
