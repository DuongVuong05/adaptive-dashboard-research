-- =============================================================================
-- MANUAL SQL ROLLBACK: 001_GroupA_MultiConditionSurveys_Down.sql
-- Purpose: Safely rolls back 001_GroupA_MultiConditionSurveys_Up.sql from
--          composite (ExperimentSessionId, EvaluatedCondition) back to legacy
--          1-to-1 unique index on (ExperimentSessionId).
-- Safety:  STRICT DATA PROTECTION — Refuses rollback with RAISE EXCEPTION if
--          any ExperimentSession already has > 1 survey response.
--          NEVER deletes survey records to force a 1-to-1 rollback.
-- =============================================================================

BEGIN;

-- Mandatory Safety Guard: Abort if any session already holds multiple condition surveys
DO $$
DECLARE
    v_multi_sessions integer;
BEGIN
    SELECT COUNT(*) INTO v_multi_sessions
    FROM (
        SELECT "ExperimentSessionId"
        FROM "ExperimentSurveyResponses"
        GROUP BY "ExperimentSessionId"
        HAVING COUNT(*) > 1
    ) multi;

    IF v_multi_sessions > 0 THEN
        RAISE EXCEPTION 'ABORT ROLLBACK: Found % ExperimentSession(s) containing multiple survey responses (D0/D1/D2). Rollback refused to prevent data loss. Restore from your pre-migration pg_dump backup if full downgrade is required.', v_multi_sessions;
    END IF;
END $$;

-- 1. Drop composite unique index
DROP INDEX IF EXISTS "IX_ExperimentSurveyResponses_Session_Condition";

-- 2. Drop EvaluatedCondition check constraint added in UP
ALTER TABLE "ExperimentSurveyResponses"
    DROP CONSTRAINT IF EXISTS "CK_ExperimentSurveyResponses_EvaluatedCondition";

-- 3. Restore legacy 1-to-1 unique index on ExperimentSessionId
CREATE UNIQUE INDEX IF NOT EXISTS "IX_ExperimentSurveyResponses_ExperimentSessionId"
    ON "ExperimentSurveyResponses" ("ExperimentSessionId");

COMMIT;
