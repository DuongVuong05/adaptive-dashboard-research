-- =============================================================================
-- Migration: 007_Phase44_PreMainIntegrity_Up.sql
-- Phase:     Phase 4.4 – Pre-Main Integrity, Reproducibility & Telemetry Patch
--            Implements GVHD-approved QD-2 (PA-D) & QD-3 (Patch 6) schema contracts:
--              1. DecisionEventHistory (append-only ACCEPT/REJECT/UNDO log with
--                 global UNIQUE(EventId) + UNIQUE(RecommendationId, EventSequence)
--                 + ClientSemanticHash for PostgreSQL 23505 idempotency).
--              2. RecommendationImpressionEvents (10-field impression telemetry
--                 with global UNIQUE(EventId), VisibilityRatio [0..1],
--                 VisibleDurationMs >= 0, IsResearchEligible).
--              3. ExperimentSessions."WeightsVersion" (varchar(40) NOT NULL DEFAULT
--                 'QD2-W_BASE-v1.0') & "FrozenProfileSnapshotJson" (jsonb NULL).
--              4. DashboardLayouts."ExperimentSessionId" (uuid NULL FK) &
--                 "DashboardCondition" (varchar(20) NULL) for AI_ADAPTATION linkage.
-- Safety:    Additive-only, idempotent, single transaction. 100% backward
--            compatible with existing rows.
-- =============================================================================

BEGIN;

DO $$
BEGIN
    IF to_regclass('public."ExperimentSessions"') IS NULL
       OR to_regclass('public."Recommendations"') IS NULL
       OR to_regclass('public."DashboardLayouts"') IS NULL
       OR to_regclass('public."AspNetUsers"') IS NULL THEN
        RAISE EXCEPTION 'PRECONDITION FAILED: Base tables missing before Migration 007.';
    END IF;
END $$;

-- 1. ExperimentSessions: WeightsVersion + FrozenProfileSnapshotJson
ALTER TABLE "ExperimentSessions"
    ADD COLUMN IF NOT EXISTS "WeightsVersion" character varying(40) NOT NULL DEFAULT 'QD2-W_BASE-v1.0';

ALTER TABLE "ExperimentSessions"
    ADD COLUMN IF NOT EXISTS "FrozenProfileSnapshotJson" jsonb NULL;

-- 2. DashboardLayouts: ExperimentSessionId + DashboardCondition (Source Contract #3 / FIX-18)
ALTER TABLE "DashboardLayouts"
    ADD COLUMN IF NOT EXISTS "ExperimentSessionId" uuid NULL;

ALTER TABLE "DashboardLayouts"
    ADD COLUMN IF NOT EXISTS "DashboardCondition" character varying(20) NULL;

DO $$
BEGIN
    IF NOT EXISTS (
        SELECT 1 FROM pg_constraint
         WHERE conname = 'FK_DashboardLayouts_ExperimentSessions_ExperimentSessionId'
           AND conrelid = 'public."DashboardLayouts"'::regclass
    ) THEN
        ALTER TABLE "DashboardLayouts"
            ADD CONSTRAINT "FK_DashboardLayouts_ExperimentSessions_ExperimentSessionId"
            FOREIGN KEY ("ExperimentSessionId")
            REFERENCES "ExperimentSessions" ("Id")
            ON DELETE SET NULL;
    END IF;

    IF NOT EXISTS (
        SELECT 1 FROM pg_constraint
         WHERE conname = 'CK_DashboardLayouts_DashboardCondition'
           AND conrelid = 'public."DashboardLayouts"'::regclass
    ) THEN
        ALTER TABLE "DashboardLayouts"
            ADD CONSTRAINT "CK_DashboardLayouts_DashboardCondition"
            CHECK ("DashboardCondition" IS NULL OR "DashboardCondition" IN ('D0', 'D1', 'D2', 'D2_OFF', 'D2_ON'));
    END IF;
END $$;

CREATE INDEX IF NOT EXISTS "IX_DashboardLayouts_ExperimentSessionId"
    ON "DashboardLayouts" ("ExperimentSessionId")
    WHERE "ExperimentSessionId" IS NOT NULL;

-- 3. DecisionEventHistory (append-only authoritative decision log, QD-3 FIX-08/09/11/20)
CREATE TABLE IF NOT EXISTS "DecisionEventHistory" (
    "Id" uuid NOT NULL,
    "EventId" uuid NOT NULL,
    "ExperimentSessionId" uuid NULL,
    "DashboardCondition" character varying(20) NULL,
    "CanonicalBatchId" uuid NOT NULL,
    "RecommendationId" uuid NOT NULL,
    "WidgetCode" character varying(50) NOT NULL,
    "EventType" character varying(20) NOT NULL,
    "EventSequence" integer NOT NULL,
    "ActorUserId" uuid NOT NULL,
    "ClientSemanticHash" character varying(64) NOT NULL,
    "CreatedAtUtc" timestamp with time zone NOT NULL DEFAULT now(),
    CONSTRAINT "PK_DecisionEventHistory" PRIMARY KEY ("Id"),
    CONSTRAINT "UQ_DecisionEventHistory_EventId" UNIQUE ("EventId"),
    CONSTRAINT "UQ_DecisionEventHistory_Rec_Seq" UNIQUE ("RecommendationId", "EventSequence"),
    CONSTRAINT "CK_DecisionEventHistory_EventType" CHECK ("EventType" IN ('ACCEPT', 'REJECT', 'UNDO')),
    CONSTRAINT "CK_DecisionEventHistory_EventSequence" CHECK ("EventSequence" > 0),
    CONSTRAINT "CK_DecisionEventHistory_DashboardCondition"
        CHECK ("DashboardCondition" IS NULL OR "DashboardCondition" IN ('D0', 'D1', 'D2', 'D2_OFF', 'D2_ON')),
    CONSTRAINT "FK_DecisionEventHistory_Recommendations_RecommendationId"
        FOREIGN KEY ("RecommendationId") REFERENCES "Recommendations" ("Id") ON DELETE CASCADE,
    CONSTRAINT "FK_DecisionEventHistory_ExperimentSessions_ExperimentSessionId"
        FOREIGN KEY ("ExperimentSessionId") REFERENCES "ExperimentSessions" ("Id") ON DELETE SET NULL,
    CONSTRAINT "FK_DecisionEventHistory_AspNetUsers_ActorUserId"
        FOREIGN KEY ("ActorUserId") REFERENCES "AspNetUsers" ("Id") ON DELETE RESTRICT
);

CREATE UNIQUE INDEX IF NOT EXISTS "UQ_DecisionEventHistory_Session_Cond_Rec_Seq"
    ON "DecisionEventHistory" ("ExperimentSessionId", "DashboardCondition", "RecommendationId", "EventSequence")
    WHERE "ExperimentSessionId" IS NOT NULL AND "DashboardCondition" IS NOT NULL;

CREATE INDEX IF NOT EXISTS "IX_DecisionEventHistory_Session_Cond_Batch"
    ON "DecisionEventHistory" ("ExperimentSessionId", "DashboardCondition", "CanonicalBatchId")
    WHERE "ExperimentSessionId" IS NOT NULL;

-- 4. RecommendationImpressionEvents (QD-3 FIX-04/05/06/15)
CREATE TABLE IF NOT EXISTS "RecommendationImpressionEvents" (
    "Id" uuid NOT NULL,
    "EventId" uuid NOT NULL,
    "ExperimentSessionId" uuid NOT NULL,
    "DashboardCondition" character varying(20) NOT NULL,
    "CanonicalBatchId" uuid NOT NULL,
    "RecommendationId" uuid NOT NULL,
    "WidgetCode" character varying(50) NOT NULL,
    "Rank" integer NOT NULL,
    "VisibilityRatio" double precision NOT NULL,
    "VisibleDurationMs" integer NOT NULL,
    "IsResearchEligible" boolean NOT NULL DEFAULT true,
    "OccurredAtUtc" timestamp with time zone NOT NULL,
    "ReceivedAtUtc" timestamp with time zone NOT NULL DEFAULT now(),
    "UserId" uuid NOT NULL,
    CONSTRAINT "PK_RecommendationImpressionEvents" PRIMARY KEY ("Id"),
    CONSTRAINT "UQ_RecommendationImpressionEvents_EventId" UNIQUE ("EventId"),
    CONSTRAINT "CK_RecImpressions_DashboardCondition" CHECK ("DashboardCondition" IN ('D2_OFF', 'D2_ON')),
    CONSTRAINT "CK_RecImpressions_Rank" CHECK ("Rank" > 0),
    CONSTRAINT "CK_RecImpressions_VisibilityRatio" CHECK ("VisibilityRatio" >= 0.0 AND "VisibilityRatio" <= 1.0),
    CONSTRAINT "CK_RecImpressions_VisibleDurationMs" CHECK ("VisibleDurationMs" >= 0),
    CONSTRAINT "FK_RecImpressions_ExperimentSessions_ExperimentSessionId"
        FOREIGN KEY ("ExperimentSessionId") REFERENCES "ExperimentSessions" ("Id") ON DELETE CASCADE,
    CONSTRAINT "FK_RecImpressions_Recommendations_RecommendationId"
        FOREIGN KEY ("RecommendationId") REFERENCES "Recommendations" ("Id") ON DELETE CASCADE,
    CONSTRAINT "FK_RecImpressions_AspNetUsers_UserId"
        FOREIGN KEY ("UserId") REFERENCES "AspNetUsers" ("Id") ON DELETE RESTRICT
);

CREATE INDEX IF NOT EXISTS "IX_RecImpressions_Session_Cond_Batch_Rec"
    ON "RecommendationImpressionEvents" ("ExperimentSessionId", "DashboardCondition", "CanonicalBatchId", "RecommendationId");

COMMIT;
