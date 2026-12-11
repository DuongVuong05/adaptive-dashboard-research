-- =============================================================================
-- MANUAL SQL MIGRATION: 000_Phase1_Phase2_PrerequisiteSchema_Up.sql
-- Purpose: Transactional manual migration consolidating Phase 1 & Phase 2
--          prerequisite schema updates moved OUT of AcademicP2Seeder.cs:
--          1. Expand CK_Recommendations_ModelName to allow 'RecencyAwareRanking'
--             while retaining all historical model names for read compatibility.
--          2. Add ExperimentSessions."ExperimentPhase" ('PILOT'|'MAIN', default 'MAIN')
--             and ExperimentSessions."ShowExplanations" (boolean, default true).
-- Safety:  Additive only. Does NOT drop tables, delete rows, or mutate historical values.
--          DO NOT auto-execute on application startup. Run manually after pg_dump backup.
-- =============================================================================

BEGIN;

-- Precondition 1: Verify target tables exist
DO $$
BEGIN
    IF to_regclass('public."Recommendations"') IS NULL THEN
        RAISE EXCEPTION 'PRECONDITION FAILED: Table "Recommendations" does not exist.';
    END IF;
    IF to_regclass('public."ExperimentSessions"') IS NULL THEN
        RAISE EXCEPTION 'PRECONDITION FAILED: Table "ExperimentSessions" does not exist.';
    END IF;
END $$;

-- Precondition 2: Ensure existing Recommendations."ModelName" values are within allowed set
DO $$
DECLARE
    v_invalid_models integer;
BEGIN
    SELECT COUNT(*) INTO v_invalid_models
    FROM "Recommendations"
    WHERE "ModelName" NOT IN (
        'PopularityBased', 'RoleBased', 'HybridWeightedRanking',
        'RecencyAwareRanking', 'GRU4Rec', 'SASRec', 'RoleAwareSASRec'
    );

    IF v_invalid_models > 0 THEN
        RAISE EXCEPTION 'PRECONDITION FAILED: Found % Recommendations row(s) with unrecognized ModelName.', v_invalid_models;
    END IF;
END $$;

-- 1. Phase 1: Expand CK_Recommendations_ModelName (retains legacy values)
ALTER TABLE "Recommendations"
    DROP CONSTRAINT IF EXISTS "CK_Recommendations_ModelName";

ALTER TABLE "Recommendations"
    ADD CONSTRAINT "CK_Recommendations_ModelName"
    CHECK ("ModelName" IN (
        'PopularityBased',
        'RoleBased',
        'HybridWeightedRanking',
        'RecencyAwareRanking',
        'GRU4Rec',
        'SASRec',
        'RoleAwareSASRec'
    ));

-- 2. Phase 2: Add ExperimentPhase ('PILOT'|'MAIN') and ShowExplanations (RQ4/H4)
ALTER TABLE "ExperimentSessions"
    ADD COLUMN IF NOT EXISTS "ExperimentPhase" character varying(20) NOT NULL DEFAULT 'MAIN';

ALTER TABLE "ExperimentSessions"
    ADD COLUMN IF NOT EXISTS "ShowExplanations" boolean NOT NULL DEFAULT true;

-- Precondition 3: Verify existing ExperimentPhase values are valid before constraint
DO $$
DECLARE
    v_invalid_phases integer;
BEGIN
    SELECT COUNT(*) INTO v_invalid_phases
    FROM "ExperimentSessions"
    WHERE "ExperimentPhase" IS NULL OR "ExperimentPhase" NOT IN ('PILOT', 'MAIN');

    IF v_invalid_phases > 0 THEN
        RAISE EXCEPTION 'PRECONDITION FAILED: Found % ExperimentSessions row(s) with invalid ExperimentPhase.', v_invalid_phases;
    END IF;
END $$;

ALTER TABLE "ExperimentSessions"
    DROP CONSTRAINT IF EXISTS "CK_ExperimentSessions_ExperimentPhase";

ALTER TABLE "ExperimentSessions"
    ADD CONSTRAINT "CK_ExperimentSessions_ExperimentPhase"
    CHECK ("ExperimentPhase" IN ('PILOT', 'MAIN'));

COMMIT;
