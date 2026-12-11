-- =============================================================================
-- MANUAL SQL ROLLBACK: 000_Phase1_Phase2_PrerequisiteSchema_Down.sql
-- Purpose: Safely rolls back 000_Phase1_Phase2_PrerequisiteSchema_Up.sql.
-- Safety:  Refuses to revert CK_Recommendations_ModelName if any row already uses
--          'RecencyAwareRanking', and refuses to drop ExperimentPhase/ShowExplanations
--          if non-default research data ('PILOT' or ShowExplanations=false) exists.
-- =============================================================================

BEGIN;

-- Safety Guard 1: Do not break existing RecencyAwareRanking rows
DO $$
DECLARE
    v_recency_rows integer;
BEGIN
    SELECT COUNT(*) INTO v_recency_rows
    FROM "Recommendations"
    WHERE "ModelName" = 'RecencyAwareRanking';

    IF v_recency_rows > 0 THEN
        RAISE EXCEPTION 'ABORT ROLLBACK: Found % row(s) in "Recommendations" with ModelName = ''RecencyAwareRanking''. Restore from pg_dump backup if full rollback is required.', v_recency_rows;
    END IF;
END $$;

-- Safety Guard 2: Do not discard PILOT or ShowExplanations=false session metadata
DO $$
DECLARE
    v_custom_sessions integer;
BEGIN
    IF EXISTS (
        SELECT 1 FROM information_schema.columns
        WHERE table_schema = 'public' AND table_name = 'ExperimentSessions' AND column_name = 'ExperimentPhase'
    ) AND EXISTS (
        SELECT 1 FROM information_schema.columns
        WHERE table_schema = 'public' AND table_name = 'ExperimentSessions' AND column_name = 'ShowExplanations'
    ) THEN
        SELECT COUNT(*) INTO v_custom_sessions
        FROM "ExperimentSessions"
        WHERE "ExperimentPhase" <> 'MAIN' OR "ShowExplanations" = false;

        IF v_custom_sessions > 0 THEN
            RAISE EXCEPTION 'ABORT ROLLBACK: Found % ExperimentSessions row(s) with non-default ExperimentPhase or ShowExplanations. Restore from pg_dump backup instead of dropping columns.', v_custom_sessions;
        END IF;
    END IF;
END $$;

ALTER TABLE "ExperimentSessions"
    DROP CONSTRAINT IF EXISTS "CK_ExperimentSessions_ExperimentPhase";

ALTER TABLE "ExperimentSessions"
    DROP COLUMN IF EXISTS "ShowExplanations";

ALTER TABLE "ExperimentSessions"
    DROP COLUMN IF EXISTS "ExperimentPhase";

ALTER TABLE "Recommendations"
    DROP CONSTRAINT IF EXISTS "CK_Recommendations_ModelName";

ALTER TABLE "Recommendations"
    ADD CONSTRAINT "CK_Recommendations_ModelName"
    CHECK ("ModelName" IN (
        'PopularityBased',
        'RoleBased',
        'HybridWeightedRanking',
        'GRU4Rec',
        'SASRec',
        'RoleAwareSASRec'
    ));

COMMIT;
