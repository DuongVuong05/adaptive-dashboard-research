-- =============================================================================
-- Migration: 003_Phase42_TaskValidation_Up.sql
-- Phase:     Phase 4.2B – Wave 2 (Batch D: DEC-03 CorrectAnswer, Server-Side Validation,
--            Equivalent Condition Variants M1, StartedAt Server Timing)
-- Safety:    Additive-only, idempotent, single transaction. NEVER auto-run on app startup.
-- Target:    Apply ONLY after pg_dump backup and explicit verification of target database.
-- =============================================================================

BEGIN;

DO $$
BEGIN
    IF to_regclass('"ExperimentTasks"') IS NULL THEN
        RAISE EXCEPTION 'PRECONDITION FAILED: Table "ExperimentTasks" does not exist.';
    END IF;
    IF to_regclass('"ExperimentResults"') IS NULL THEN
        RAISE EXCEPTION 'PRECONDITION FAILED: Table "ExperimentResults" does not exist.';
    END IF;
END $$;

-- 1. ExperimentTasks: server-side validation & M1 equivalent condition variants columns
ALTER TABLE "ExperimentTasks"
    ADD COLUMN IF NOT EXISTS "AnswerValidationType" varchar(30) NOT NULL DEFAULT 'NONE';

ALTER TABLE "ExperimentTasks"
    ADD COLUMN IF NOT EXISTS "CorrectAnswer" varchar(255) NULL;

ALTER TABLE "ExperimentTasks"
    ADD COLUMN IF NOT EXISTS "AnswerTolerance" double precision NULL;

ALTER TABLE "ExperimentTasks"
    ADD COLUMN IF NOT EXISTS "AnswerOptionsJson" jsonb NULL;

ALTER TABLE "ExperimentTasks"
    ADD COLUMN IF NOT EXISTS "ValidationEvaluatorKey" varchar(80) NULL;

ALTER TABLE "ExperimentTasks"
    ADD COLUMN IF NOT EXISTS "ConditionVariantsJson" jsonb NULL;

ALTER TABLE "ExperimentTasks"
    DROP CONSTRAINT IF EXISTS "CK_ExperimentTasks_AnswerValidationType";
ALTER TABLE "ExperimentTasks"
    ADD CONSTRAINT "CK_ExperimentTasks_AnswerValidationType"
    CHECK ("AnswerValidationType" IN ('NONE', 'MULTIPLE_CHOICE', 'NUMERIC_EXACT', 'NUMERIC_TOLERANCE', 'TEXT_NORMALIZED'));

-- 2. ExperimentResults: store participant submitted answer, server expected snapshot, and server StartedAt
ALTER TABLE "ExperimentResults"
    ADD COLUMN IF NOT EXISTS "SubmittedAnswer" varchar(500) NULL;

ALTER TABLE "ExperimentResults"
    ADD COLUMN IF NOT EXISTS "ExpectedAnswerSnapshot" varchar(255) NULL;

ALTER TABLE "ExperimentResults"
    ADD COLUMN IF NOT EXISTS "StartedAt" timestamptz NULL;

COMMIT;
