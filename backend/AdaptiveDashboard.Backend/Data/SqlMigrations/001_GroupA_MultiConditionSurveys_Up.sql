-- =============================================================================
-- MANUAL SQL MIGRATION: 001_GroupA_MultiConditionSurveys_Up.sql
-- Purpose: Upgrade ExperimentSurveyResponses from 1-to-1 per ExperimentSession
--          to 1-to-N per (ExperimentSessionId, EvaluatedCondition) so a single
--          within-subject session can store separate surveys for D0, D1, and D2.
-- Safety:  100% non-destructive on existing survey rows.
--          Wrapped in a single transaction with strict precondition guards.
--          Run manually ONLY AFTER taking a pg_dump backup and running 000_Preflight_*.
-- =============================================================================

BEGIN;

-- Precondition 1: Verify target table exists
DO $$
BEGIN
    IF to_regclass('public."ExperimentSurveyResponses"') IS NULL THEN
        RAISE EXCEPTION 'PRECONDITION FAILED: Table "ExperimentSurveyResponses" does not exist.';
    END IF;
END $$;

-- Precondition 2: Verify zero invalid or NULL EvaluatedCondition values exist
DO $$
DECLARE
    v_invalid_conds integer;
BEGIN
    SELECT COUNT(*) INTO v_invalid_conds
    FROM "ExperimentSurveyResponses"
    WHERE "EvaluatedCondition" IS NULL
       OR "EvaluatedCondition" NOT IN ('D0', 'D1', 'D2');

    IF v_invalid_conds > 0 THEN
        RAISE EXCEPTION 'PRECONDITION FAILED: Found % row(s) in "ExperimentSurveyResponses" with invalid EvaluatedCondition (expected D0, D1, or D2). Fix manually before migrating.', v_invalid_conds;
    END IF;
END $$;

-- Precondition 3: Verify zero duplicate (ExperimentSessionId, EvaluatedCondition) pairs exist
DO $$
DECLARE
    v_dup_pairs integer;
BEGIN
    SELECT COUNT(*) INTO v_dup_pairs
    FROM (
        SELECT "ExperimentSessionId", "EvaluatedCondition"
        FROM "ExperimentSurveyResponses"
        GROUP BY "ExperimentSessionId", "EvaluatedCondition"
        HAVING COUNT(*) > 1
    ) dup;

    IF v_dup_pairs > 0 THEN
        RAISE EXCEPTION 'PRECONDITION FAILED: Found % duplicate (ExperimentSessionId, EvaluatedCondition) pair(s) in "ExperimentSurveyResponses". Resolve manually before creating unique index.', v_dup_pairs;
    END IF;
END $$;

-- 1. Enforce valid condition domain ('D0', 'D1', 'D2') on ExperimentSurveyResponses
ALTER TABLE "ExperimentSurveyResponses"
    DROP CONSTRAINT IF EXISTS "CK_ExperimentSurveyResponses_EvaluatedCondition";

ALTER TABLE "ExperimentSurveyResponses"
    ADD CONSTRAINT "CK_ExperimentSurveyResponses_EvaluatedCondition"
    CHECK ("EvaluatedCondition" IN ('D0', 'D1', 'D2'));

-- 2. Drop legacy 1-to-1 unique index on ExperimentSessionId alone
DROP INDEX IF EXISTS "IX_ExperimentSurveyResponses_ExperimentSessionId";

-- 3. Create composite unique index on (ExperimentSessionId, EvaluatedCondition)
CREATE UNIQUE INDEX IF NOT EXISTS "IX_ExperimentSurveyResponses_Session_Condition"
    ON "ExperimentSurveyResponses" ("ExperimentSessionId", "EvaluatedCondition");

COMMIT;
