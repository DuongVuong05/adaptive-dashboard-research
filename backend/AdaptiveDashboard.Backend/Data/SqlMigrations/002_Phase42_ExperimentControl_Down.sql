-- =============================================================================
-- Rollback:  002_Phase42_ExperimentControl_Down.sql
-- Safety:    Non-destructive rollback — aborts if any newly written Phase 4.2 Wave 2
--            controlled-protocol data (D2_OFF/D2_ON, seq 4, frozen profile) exists.
-- =============================================================================

BEGIN;

DO $$
DECLARE
    cnt_sessions integer;
    cnt_results integer;
    cnt_surveys integer;
BEGIN
    SELECT COUNT(*) INTO cnt_sessions
    FROM "ExperimentSessions"
    WHERE "CurrentCondition" IN ('D2_OFF', 'D2_ON')
       OR length("ConditionOrder") > 30
       OR "IsProfileFrozen" = true
       OR "D2ExplanationOrder" IS NOT NULL;

    IF cnt_sessions > 0 THEN
        RAISE EXCEPTION 'ABORT ROLLBACK: Found % ExperimentSessions using Batch C columns/conditions.', cnt_sessions;
    END IF;

    SELECT COUNT(*) INTO cnt_results
    FROM "ExperimentResults"
    WHERE "DashboardCondition" IN ('D2_OFF', 'D2_ON')
       OR "ConditionSequenceIndex" > 3;

    IF cnt_results > 0 THEN
        RAISE EXCEPTION 'ABORT ROLLBACK: Found % ExperimentResults using D2_OFF/D2_ON or ConditionSequenceIndex > 3.', cnt_results;
    END IF;

    SELECT COUNT(*) INTO cnt_surveys
    FROM "ExperimentSurveyResponses"
    WHERE "EvaluatedCondition" IN ('D2_OFF', 'D2_ON');

    IF cnt_surveys > 0 THEN
        RAISE EXCEPTION 'ABORT ROLLBACK: Found % ExperimentSurveyResponses using D2_OFF/D2_ON.', cnt_surveys;
    END IF;
END $$;

ALTER TABLE "ExperimentSurveyResponses"
    DROP CONSTRAINT IF EXISTS "CK_ExperimentSurveyResponses_EvaluatedCondition";
ALTER TABLE "ExperimentSurveyResponses"
    ADD CONSTRAINT "CK_ExperimentSurveyResponses_EvaluatedCondition"
    CHECK ("EvaluatedCondition" IN ('D0', 'D1', 'D2'));

ALTER TABLE "ExperimentResults"
    DROP CONSTRAINT IF EXISTS "CK_ExperimentResults_SeqIndex";
ALTER TABLE "ExperimentResults"
    ADD CONSTRAINT "CK_ExperimentResults_SeqIndex"
    CHECK ("ConditionSequenceIndex" BETWEEN 1 AND 3);

ALTER TABLE "ExperimentResults"
    DROP CONSTRAINT IF EXISTS "CK_ExperimentResults_Condition";
ALTER TABLE "ExperimentResults"
    ADD CONSTRAINT "CK_ExperimentResults_Condition"
    CHECK ("DashboardCondition" IN ('D0', 'D1', 'D2'));

ALTER TABLE "ExperimentSessions"
    DROP CONSTRAINT IF EXISTS "CK_ExperimentSessions_D2ExplanationOrder";
ALTER TABLE "ExperimentSessions"
    DROP CONSTRAINT IF EXISTS "CK_ExperimentSessions_D2Stage";
ALTER TABLE "ExperimentSessions"
    DROP CONSTRAINT IF EXISTS "CK_ExperimentSessions_CurrentCondition";
ALTER TABLE "ExperimentSessions"
    ADD CONSTRAINT "CK_ExperimentSessions_CurrentCondition"
    CHECK ("CurrentCondition" IN ('D0', 'D1', 'D2'));

ALTER TABLE "ExperimentSessions"
    DROP COLUMN IF EXISTS "D2ExplanationOrder",
    DROP COLUMN IF EXISTS "ProfileFrozenAt",
    DROP COLUMN IF EXISTS "IsProfileFrozen",
    DROP COLUMN IF EXISTS "D2Stage",
    DROP COLUMN IF EXISTS "AlgorithmVersion";

ALTER TABLE "ExperimentSessions"
    ALTER COLUMN "ConditionOrder" TYPE varchar(30);

COMMIT;
