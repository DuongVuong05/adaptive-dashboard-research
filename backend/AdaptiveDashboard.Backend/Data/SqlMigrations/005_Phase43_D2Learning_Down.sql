-- =============================================================================
-- Migration: 005_Phase43_D2Learning_Down.sql
-- Phase:     Phase 4.3B – Batch B2 (ESC-04 / M-5) — ROLLBACK script.
--            Drops ExperimentSessions."D2LearningStartedAt".
-- Safety:    Run manually ONLY when rolling back Phase 4.3B B2, after pg_dump backup.
-- =============================================================================

BEGIN;

ALTER TABLE "ExperimentSessions"
    DROP COLUMN IF EXISTS "D2LearningStartedAt";

COMMIT;
