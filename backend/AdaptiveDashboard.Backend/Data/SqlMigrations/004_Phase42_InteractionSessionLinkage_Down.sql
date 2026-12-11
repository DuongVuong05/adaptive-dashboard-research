-- =============================================================================
-- Rollback:  004_Phase42_InteractionSessionLinkage_Down.sql
-- Safety:    Non-destructive rollback — aborts if any UserInteractions or
--            Recommendations rows already carry ExperimentSessionId / ExperimentTaskId.
-- =============================================================================

BEGIN;

DO $$
DECLARE
    cnt_ui integer;
    cnt_rec integer;
BEGIN
    SELECT COUNT(*) INTO cnt_ui
    FROM "UserInteractions"
    WHERE "ExperimentSessionId" IS NOT NULL
       OR "ExperimentTaskId" IS NOT NULL;

    IF cnt_ui > 0 THEN
        RAISE EXCEPTION 'ABORT ROLLBACK: Found % UserInteractions linked to ExperimentSession/ExperimentTask.', cnt_ui;
    END IF;

    SELECT COUNT(*) INTO cnt_rec
    FROM "Recommendations"
    WHERE "ExperimentSessionId" IS NOT NULL;

    IF cnt_rec > 0 THEN
        RAISE EXCEPTION 'ABORT ROLLBACK: Found % Recommendations linked to ExperimentSession.', cnt_rec;
    END IF;
END $$;

DROP INDEX IF EXISTS "IX_Recommendations_ExperimentSessionId";
DROP INDEX IF EXISTS "IX_UserInteractions_ExperimentSession_Task";
DROP INDEX IF EXISTS "IX_UserInteractions_User_Session_ClientSeq_Unique";

ALTER TABLE "Recommendations"
    DROP CONSTRAINT IF EXISTS "FK_Recommendations_ExperimentSessions_ExperimentSessionId";
ALTER TABLE "UserInteractions"
    DROP CONSTRAINT IF EXISTS "FK_UserInteractions_ExperimentTasks_ExperimentTaskId";
ALTER TABLE "UserInteractions"
    DROP CONSTRAINT IF EXISTS "FK_UserInteractions_ExperimentSessions_ExperimentSessionId";

ALTER TABLE "Recommendations"
    DROP COLUMN IF EXISTS "ExperimentSessionId";
ALTER TABLE "UserInteractions"
    DROP COLUMN IF EXISTS "ExperimentTaskId",
    DROP COLUMN IF EXISTS "ExperimentSessionId";

COMMIT;
