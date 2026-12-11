-- =============================================================================
-- Migration: 006_Phase43_TelemetryCondition_Down.sql
-- Phase:     Phase 4.3 – Pre-Pilot Telemetry & Freeze Integrity Patch — ROLLBACK.
--            Drops the 2 partial indexes, 4 CHECK constraints, and 4 nullable
--            DashboardCondition columns introduced by 006_Phase43_TelemetryCondition_Up.sql.
-- Safety:    NEVER run automatically during application image rollback (old
--            images are 100% compatible with the 4 nullable columns). Run ONLY
--            manually on isolated Test DB or after explicit approval + backup.
-- =============================================================================

BEGIN;

DROP INDEX IF EXISTS "IX_Recommendations_Session_Condition";
DROP INDEX IF EXISTS "IX_WidgetFeedbacks_SessionId";

ALTER TABLE "Recommendations"
    DROP CONSTRAINT IF EXISTS "CK_Recommendations_DashboardCondition",
    DROP COLUMN IF EXISTS "DashboardCondition";

ALTER TABLE "RecommendationFeedbacks"
    DROP CONSTRAINT IF EXISTS "CK_RecommendationFeedbacks_DashboardCondition",
    DROP COLUMN IF EXISTS "DashboardCondition";

ALTER TABLE "UserInteractions"
    DROP CONSTRAINT IF EXISTS "CK_UserInteractions_DashboardCondition",
    DROP COLUMN IF EXISTS "DashboardCondition";

ALTER TABLE "WidgetFeedbacks"
    DROP CONSTRAINT IF EXISTS "CK_WidgetFeedbacks_DashboardCondition",
    DROP COLUMN IF EXISTS "DashboardCondition";

COMMIT;
