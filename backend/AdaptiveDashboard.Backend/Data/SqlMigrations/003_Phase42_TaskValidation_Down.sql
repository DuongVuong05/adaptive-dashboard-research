-- =============================================================================
-- Rollback:  003_Phase42_TaskValidation_Down.sql
-- Safety:    Non-destructive rollback — aborts if any SubmittedAnswer or
--            ExpectedAnswerSnapshot data has been recorded in ExperimentResults.
-- =============================================================================

BEGIN;

DO $$
DECLARE
    cnt_answers integer;
BEGIN
    SELECT COUNT(*) INTO cnt_answers
    FROM "ExperimentResults"
    WHERE "SubmittedAnswer" IS NOT NULL
       OR "ExpectedAnswerSnapshot" IS NOT NULL;

    IF cnt_answers > 0 THEN
        RAISE EXCEPTION 'ABORT ROLLBACK: Found % ExperimentResults containing SubmittedAnswer/ExpectedAnswerSnapshot.', cnt_answers;
    END IF;
END $$;

ALTER TABLE "ExperimentResults"
    DROP COLUMN IF EXISTS "StartedAt",
    DROP COLUMN IF EXISTS "ExpectedAnswerSnapshot",
    DROP COLUMN IF EXISTS "SubmittedAnswer";

ALTER TABLE "ExperimentTasks"
    DROP CONSTRAINT IF EXISTS "CK_ExperimentTasks_AnswerValidationType";

ALTER TABLE "ExperimentTasks"
    DROP COLUMN IF EXISTS "ConditionVariantsJson",
    DROP COLUMN IF EXISTS "ValidationEvaluatorKey",
    DROP COLUMN IF EXISTS "AnswerOptionsJson",
    DROP COLUMN IF EXISTS "AnswerTolerance",
    DROP COLUMN IF EXISTS "CorrectAnswer",
    DROP COLUMN IF EXISTS "AnswerValidationType";

COMMIT;
