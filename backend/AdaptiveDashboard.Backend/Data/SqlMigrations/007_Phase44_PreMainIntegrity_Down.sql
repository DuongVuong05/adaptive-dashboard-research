-- =============================================================================
-- Migration: 007_Phase44_PreMainIntegrity_Down.sql
-- Reverts 007_Phase44_PreMainIntegrity_Up.sql cleanly.
-- =============================================================================

BEGIN;

DROP TABLE IF EXISTS "RecommendationImpressionEvents";
DROP TABLE IF EXISTS "DecisionEventHistory";

DROP INDEX IF EXISTS "IX_DashboardLayouts_ExperimentSessionId";
ALTER TABLE "DashboardLayouts" DROP CONSTRAINT IF EXISTS "CK_DashboardLayouts_DashboardCondition";
ALTER TABLE "DashboardLayouts" DROP CONSTRAINT IF EXISTS "FK_DashboardLayouts_ExperimentSessions_ExperimentSessionId";
ALTER TABLE "DashboardLayouts" DROP COLUMN IF EXISTS "DashboardCondition";
ALTER TABLE "DashboardLayouts" DROP COLUMN IF EXISTS "ExperimentSessionId";

ALTER TABLE "ExperimentSessions" DROP COLUMN IF EXISTS "FrozenProfileSnapshotJson";
ALTER TABLE "ExperimentSessions" DROP COLUMN IF EXISTS "WeightsVersion";

COMMIT;
