-- =============================================================================
-- Migration: 005_Phase43_D2Learning_Up.sql
-- Phase:     Phase 4.3B – Batch B2 (ESC-04 / M-5): D2 Learning Phase
--            Adds ExperimentSessions."D2LearningStartedAt" — the server timestamp when a
--            session enters its first D2 condition (start of the LEARNING phase clock).
-- Safety:    Additive-only, idempotent, single transaction. NEVER auto-run on app startup.
-- Target:    Apply ONLY after pg_dump backup and explicit verification of target database.
--            Test DB first, live DB only after approval + backup (ROT-01 pattern).
-- =============================================================================

BEGIN;

DO $$
BEGIN
    IF to_regclass('"ExperimentSessions"') IS NULL THEN
        RAISE EXCEPTION 'PRECONDITION FAILED: Table "ExperimentSessions" does not exist.';
    END IF;
END $$;

ALTER TABLE "ExperimentSessions"
    ADD COLUMN IF NOT EXISTS "D2LearningStartedAt" timestamptz NULL;

COMMIT;
