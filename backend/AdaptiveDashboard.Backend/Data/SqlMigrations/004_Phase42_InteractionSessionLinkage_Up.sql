-- =============================================================================
-- Migration: 004_Phase42_InteractionSessionLinkage_Up.sql
-- Phase:     Phase 4.2B – Wave 2 (Batch E: UserInteractions.ExperimentSessionId/TaskId,
--            Recommendations.ExperimentSessionId, PostgreSQL Partial Unique Index)
-- Safety:    Additive-only, idempotent, single transaction. NEVER auto-run on app startup.
-- Target:    Apply ONLY after pg_dump backup and explicit verification of target database.
-- =============================================================================

BEGIN;

DO $$
DECLARE
    dup_groups integer;
BEGIN
    IF to_regclass('"UserInteractions"') IS NULL THEN
        RAISE EXCEPTION 'PRECONDITION FAILED: Table "UserInteractions" does not exist.';
    END IF;
    IF to_regclass('"Recommendations"') IS NULL THEN
        RAISE EXCEPTION 'PRECONDITION FAILED: Table "Recommendations" does not exist.';
    END IF;
    IF to_regclass('"ExperimentSessions"') IS NULL THEN
        RAISE EXCEPTION 'PRECONDITION FAILED: Table "ExperimentSessions" does not exist.';
    END IF;
    IF to_regclass('"ExperimentTasks"') IS NULL THEN
        RAISE EXCEPTION 'PRECONDITION FAILED: Table "ExperimentTasks" does not exist.';
    END IF;

    SELECT COUNT(*) INTO dup_groups
    FROM (
        SELECT "UserId", "SessionId", "ClientSequence"
        FROM "UserInteractions"
        WHERE "ClientSequence" IS NOT NULL
        GROUP BY "UserId", "SessionId", "ClientSequence"
        HAVING COUNT(*) > 1
    ) t;

    IF dup_groups > 0 THEN
        RAISE EXCEPTION 'PRECONDITION FAILED: Found % duplicate (UserId, SessionId, ClientSequence) groups in UserInteractions.', dup_groups;
    END IF;
END $$;

-- 1. UserInteractions: add nullable FK columns to ExperimentSessions & ExperimentTasks
ALTER TABLE "UserInteractions"
    ADD COLUMN IF NOT EXISTS "ExperimentSessionId" uuid NULL;

ALTER TABLE "UserInteractions"
    ADD COLUMN IF NOT EXISTS "ExperimentTaskId" uuid NULL;

ALTER TABLE "UserInteractions"
    DROP CONSTRAINT IF EXISTS "FK_UserInteractions_ExperimentSessions_ExperimentSessionId";
ALTER TABLE "UserInteractions"
    ADD CONSTRAINT "FK_UserInteractions_ExperimentSessions_ExperimentSessionId"
    FOREIGN KEY ("ExperimentSessionId") REFERENCES "ExperimentSessions" ("Id") ON DELETE SET NULL;

ALTER TABLE "UserInteractions"
    DROP CONSTRAINT IF EXISTS "FK_UserInteractions_ExperimentTasks_ExperimentTaskId";
ALTER TABLE "UserInteractions"
    ADD CONSTRAINT "FK_UserInteractions_ExperimentTasks_ExperimentTaskId"
    FOREIGN KEY ("ExperimentTaskId") REFERENCES "ExperimentTasks" ("Id") ON DELETE SET NULL;

-- 2. Recommendations: add nullable FK column to ExperimentSessions for exact M10 phase isolation
ALTER TABLE "Recommendations"
    ADD COLUMN IF NOT EXISTS "ExperimentSessionId" uuid NULL;

ALTER TABLE "Recommendations"
    DROP CONSTRAINT IF EXISTS "FK_Recommendations_ExperimentSessions_ExperimentSessionId";
ALTER TABLE "Recommendations"
    ADD CONSTRAINT "FK_Recommendations_ExperimentSessions_ExperimentSessionId"
    FOREIGN KEY ("ExperimentSessionId") REFERENCES "ExperimentSessions" ("Id") ON DELETE SET NULL;

-- 3. PostgreSQL Partial Unique Index for atomic ClientSequence deduplication + session/task analytics indexes
CREATE UNIQUE INDEX IF NOT EXISTS "IX_UserInteractions_User_Session_ClientSeq_Unique"
    ON "UserInteractions" ("UserId", "SessionId", "ClientSequence")
    WHERE "ClientSequence" IS NOT NULL;

CREATE INDEX IF NOT EXISTS "IX_UserInteractions_ExperimentSession_Task"
    ON "UserInteractions" ("ExperimentSessionId", "ExperimentTaskId", "OccurredAt")
    WHERE "ExperimentSessionId" IS NOT NULL;

CREATE INDEX IF NOT EXISTS "IX_Recommendations_ExperimentSessionId"
    ON "Recommendations" ("ExperimentSessionId")
    WHERE "ExperimentSessionId" IS NOT NULL;

COMMIT;
