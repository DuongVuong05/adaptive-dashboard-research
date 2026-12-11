-- =============================================================================
-- MANUAL BOOTSTRAP REFERENCE SCRIPT: 000_Baseline_P2_P7_Security_Bootstrap.sql
-- Purpose: Consolidates legacy additive DDL previously embedded inside
--          AcademicP2Seeder.EnsureSchemaAndSeedAsync() for clean/fresh DB setup
--          (e.g., isolated test databases) AFTER EF Core InitialMigration.
--          Already reflects Group A composite unique index on ExperimentSurveyResponses.
-- Safety:  Run manually on fresh/isolated databases ONLY. NEVER auto-run at startup.
-- =============================================================================

BEGIN;

ALTER TABLE "Students" ADD COLUMN IF NOT EXISTS "DateOfBirth" character varying(20) NOT NULL DEFAULT '';
ALTER TABLE "Students" ADD COLUMN IF NOT EXISTS "Gender" character varying(20) NOT NULL DEFAULT 'Nam';

CREATE TABLE IF NOT EXISTS "TeachingSchedules" (
    "Id" uuid NOT NULL,
    "CourseId" uuid NOT NULL,
    "AcademicClassId" uuid NOT NULL,
    "LecturerUserId" uuid NOT NULL,
    "DayOfWeekCode" character varying(10) NOT NULL,
    "DayOrder" integer NOT NULL,
    "SessionPeriod" character varying(20) NOT NULL,
    "SessionTitle" character varying(200) NOT NULL,
    "StartTime" character varying(20) NOT NULL,
    "EndTime" character varying(20) NOT NULL,
    "Room" character varying(50) NOT NULL,
    "Semester" character varying(20) NOT NULL,
    CONSTRAINT "PK_TeachingSchedules" PRIMARY KEY ("Id"),
    CONSTRAINT "CK_TeachingSchedules_DayOfWeekCode" CHECK ("DayOfWeekCode" IN ('T2', 'T3', 'T4', 'T5', 'T6', 'T7', 'CN')),
    CONSTRAINT "CK_TeachingSchedules_DayOrder" CHECK ("DayOrder" BETWEEN 2 AND 8),
    CONSTRAINT "CK_TeachingSchedules_SessionPeriod" CHECK ("SessionPeriod" IN ('Sáng', 'Chiều', 'Tối')),
    CONSTRAINT "FK_TeachingSchedules_Courses_CourseId" FOREIGN KEY ("CourseId") REFERENCES "Courses" ("Id") ON DELETE CASCADE,
    CONSTRAINT "FK_TeachingSchedules_AcademicClasses_AcademicClassId" FOREIGN KEY ("AcademicClassId") REFERENCES "AcademicClasses" ("Id") ON DELETE CASCADE,
    CONSTRAINT "FK_TeachingSchedules_AspNetUsers_LecturerUserId" FOREIGN KEY ("LecturerUserId") REFERENCES "AspNetUsers" ("Id") ON DELETE RESTRICT
);

CREATE UNIQUE INDEX IF NOT EXISTS "IX_TeachingSchedules_Class_Slot"
    ON "TeachingSchedules" ("AcademicClassId", "DayOfWeekCode", "SessionPeriod", "Semester");
CREATE UNIQUE INDEX IF NOT EXISTS "IX_TeachingSchedules_Room_Slot"
    ON "TeachingSchedules" ("Room", "DayOfWeekCode", "SessionPeriod", "Semester");
CREATE UNIQUE INDEX IF NOT EXISTS "IX_TeachingSchedules_Lecturer_Slot"
    ON "TeachingSchedules" ("LecturerUserId", "DayOfWeekCode", "SessionPeriod", "Semester");

CREATE TABLE IF NOT EXISTS "Notifications" (
    "Id" uuid NOT NULL,
    "Title" character varying(200) NOT NULL,
    "Content" character varying(1000) NOT NULL,
    "Category" character varying(30) NOT NULL,
    "TargetRole" character varying(30) NOT NULL,
    "TargetClassCode" character varying(30) NULL,
    "CreatedAt" timestamp with time zone NOT NULL,
    CONSTRAINT "PK_Notifications" PRIMARY KEY ("Id")
);

ALTER TABLE "RecommendationFeedbacks" ADD COLUMN IF NOT EXISTS "SessionId" uuid NULL;
ALTER TABLE "RecommendationFeedbacks" ADD COLUMN IF NOT EXISTS "UsefulnessScore" integer NULL;
ALTER TABLE "RecommendationFeedbacks" ADD COLUMN IF NOT EXISTS "TrustScore" integer NULL;
ALTER TABLE "RecommendationFeedbacks" ADD COLUMN IF NOT EXISTS "Comment" character varying(500) NULL;
ALTER TABLE "RecommendationFeedbacks" ADD COLUMN IF NOT EXISTS "EvaluatedAt" timestamp with time zone NULL;

ALTER TABLE "RecommendationFeedbacks" DROP CONSTRAINT IF EXISTS "CK_RecommendationFeedbacks_FeedbackAction";
ALTER TABLE "RecommendationFeedbacks" ADD CONSTRAINT "CK_RecommendationFeedbacks_FeedbackAction"
    CHECK ("FeedbackAction" IN ('ACCEPTED', 'REJECTED', 'IGNORED', 'UNDO', 'EVALUATED'));
ALTER TABLE "RecommendationFeedbacks" DROP CONSTRAINT IF EXISTS "CK_RecommendationFeedbacks_UsefulnessScore";
ALTER TABLE "RecommendationFeedbacks" ADD CONSTRAINT "CK_RecommendationFeedbacks_UsefulnessScore"
    CHECK ("UsefulnessScore" IS NULL OR ("UsefulnessScore" BETWEEN 1 AND 5));
ALTER TABLE "RecommendationFeedbacks" DROP CONSTRAINT IF EXISTS "CK_RecommendationFeedbacks_TrustScore";
ALTER TABLE "RecommendationFeedbacks" ADD CONSTRAINT "CK_RecommendationFeedbacks_TrustScore"
    CHECK ("TrustScore" IS NULL OR ("TrustScore" BETWEEN 1 AND 5));
CREATE INDEX IF NOT EXISTS "IX_RecommendationFeedbacks_SessionId" ON "RecommendationFeedbacks" ("SessionId");

ALTER TABLE "ExperimentSessions" ADD COLUMN IF NOT EXISTS "NasaTlxScore" double precision NULL;
ALTER TABLE "ExperimentSessions" ADD COLUMN IF NOT EXISTS "TrustScore" double precision NULL;
ALTER TABLE "ExperimentSessions" DROP CONSTRAINT IF EXISTS "CK_ExperimentSessions_NasaTlxScore";
ALTER TABLE "ExperimentSessions" ADD CONSTRAINT "CK_ExperimentSessions_NasaTlxScore"
    CHECK ("NasaTlxScore" IS NULL OR ("NasaTlxScore" BETWEEN 0.0 AND 100.0));
ALTER TABLE "ExperimentSessions" DROP CONSTRAINT IF EXISTS "CK_ExperimentSessions_TrustScore";
ALTER TABLE "ExperimentSessions" ADD CONSTRAINT "CK_ExperimentSessions_TrustScore"
    CHECK ("TrustScore" IS NULL OR ("TrustScore" BETWEEN 1.0 AND 5.0));

CREATE TABLE IF NOT EXISTS "ExperimentSurveyResponses" (
    "Id" uuid NOT NULL,
    "ExperimentSessionId" uuid NOT NULL,
    "UserId" uuid NOT NULL,
    "ParticipantCode" character varying(50) NOT NULL,
    "EvaluatedCondition" character varying(10) NOT NULL,
    "Sus1" integer NOT NULL,
    "Sus2" integer NOT NULL,
    "Sus3" integer NOT NULL,
    "Sus4" integer NOT NULL,
    "Sus5" integer NOT NULL,
    "Sus6" integer NOT NULL,
    "Sus7" integer NOT NULL,
    "Sus8" integer NOT NULL,
    "Sus9" integer NOT NULL,
    "Sus10" integer NOT NULL,
    "SusScore" double precision NOT NULL,
    "NasaMentalDemand" integer NOT NULL,
    "NasaPhysicalDemand" integer NOT NULL,
    "NasaTemporalDemand" integer NOT NULL,
    "NasaPerformance" integer NOT NULL,
    "NasaEffort" integer NOT NULL,
    "NasaFrustration" integer NOT NULL,
    "NasaScoringMethod" character varying(50) NOT NULL DEFAULT 'RAW_NASA_TLX_MEAN_0_100',
    "NasaTlxScore" double precision NOT NULL,
    "Trust1" integer NOT NULL,
    "Trust2" integer NOT NULL,
    "Trust3" integer NOT NULL,
    "Trust4" integer NOT NULL,
    "Trust5" integer NOT NULL,
    "TrustScore" double precision NOT NULL,
    "RawAnswersJson" jsonb NOT NULL DEFAULT '{}'::jsonb,
    "GeneralComment" character varying(1000) NULL,
    "SubmittedAt" timestamp with time zone NOT NULL,
    CONSTRAINT "PK_ExperimentSurveyResponses" PRIMARY KEY ("Id"),
    CONSTRAINT "CK_ExperimentSurveyResponses_EvaluatedCondition" CHECK ("EvaluatedCondition" IN ('D0', 'D1', 'D2')),
    CONSTRAINT "CK_ExperimentSurveyResponses_SusScore" CHECK ("SusScore" BETWEEN 0.0 AND 100.0),
    CONSTRAINT "CK_ExperimentSurveyResponses_NasaTlxScore" CHECK ("NasaTlxScore" BETWEEN 0.0 AND 100.0),
    CONSTRAINT "CK_ExperimentSurveyResponses_TrustScore" CHECK ("TrustScore" BETWEEN 1.0 AND 5.0),
    CONSTRAINT "FK_ExperimentSurveyResponses_ExperimentSessions_ExperimentSessionId" FOREIGN KEY ("ExperimentSessionId") REFERENCES "ExperimentSessions" ("Id") ON DELETE CASCADE,
    CONSTRAINT "FK_ExperimentSurveyResponses_AspNetUsers_UserId" FOREIGN KEY ("UserId") REFERENCES "AspNetUsers" ("Id") ON DELETE RESTRICT
);

CREATE UNIQUE INDEX IF NOT EXISTS "IX_ExperimentSurveyResponses_Session_Condition"
    ON "ExperimentSurveyResponses" ("ExperimentSessionId", "EvaluatedCondition");
CREATE INDEX IF NOT EXISTS "IX_ExperimentSurveyResponses_UserId_SubmittedAt"
    ON "ExperimentSurveyResponses" ("UserId", "SubmittedAt");

ALTER TABLE "AspNetUsers" ADD COLUMN IF NOT EXISTS "AccountStatus" character varying(32) NOT NULL DEFAULT 'ACTIVE';
ALTER TABLE "AspNetUsers" ADD COLUMN IF NOT EXISTS "IsDemoAccount" boolean NOT NULL DEFAULT false;
ALTER TABLE "AspNetUsers" ADD COLUMN IF NOT EXISTS "InvitedAt" timestamp with time zone NULL;
ALTER TABLE "AspNetUsers" ADD COLUMN IF NOT EXISTS "ActivatedAt" timestamp with time zone NULL;

CREATE TABLE IF NOT EXISTS "LoginOtpChallenges" (
    "Id" uuid NOT NULL,
    "UserId" uuid NOT NULL,
    "OtpHashed" character varying(128) NOT NULL,
    "ChallengeToken" character varying(64) NOT NULL,
    "Purpose" character varying(32) NOT NULL DEFAULT 'ADMIN_LOGIN',
    "ExpiresAt" timestamp with time zone NOT NULL,
    "AttemptsCount" integer NOT NULL DEFAULT 0,
    "IsUsed" boolean NOT NULL DEFAULT false,
    "UsedAt" timestamp with time zone NULL,
    "LastResentAt" timestamp with time zone NULL,
    "ResendCount" integer NOT NULL DEFAULT 0,
    "CreatedAt" timestamp with time zone NOT NULL,
    CONSTRAINT "PK_LoginOtpChallenges" PRIMARY KEY ("Id"),
    CONSTRAINT "FK_LoginOtpChallenges_AspNetUsers_UserId" FOREIGN KEY ("UserId") REFERENCES "AspNetUsers" ("Id") ON DELETE CASCADE
);
CREATE UNIQUE INDEX IF NOT EXISTS "IX_LoginOtpChallenges_ChallengeToken" ON "LoginOtpChallenges" ("ChallengeToken");
CREATE INDEX IF NOT EXISTS "IX_LoginOtpChallenges_UserId_ExpiresAt" ON "LoginOtpChallenges" ("UserId", "ExpiresAt", "IsUsed");

CREATE TABLE IF NOT EXISTS "AccountInvitations" (
    "Id" uuid NOT NULL,
    "UserId" uuid NOT NULL,
    "TokenHash" character varying(128) NOT NULL,
    "InvitedByUserId" uuid NULL,
    "ExpiresAt" timestamp with time zone NOT NULL,
    "IsAccepted" boolean NOT NULL DEFAULT false,
    "AcceptedAt" timestamp with time zone NULL,
    "IsRevoked" boolean NOT NULL DEFAULT false,
    "RevokedAt" timestamp with time zone NULL,
    "CreatedAt" timestamp with time zone NOT NULL,
    CONSTRAINT "PK_AccountInvitations" PRIMARY KEY ("Id"),
    CONSTRAINT "FK_AccountInvitations_AspNetUsers_UserId" FOREIGN KEY ("UserId") REFERENCES "AspNetUsers" ("Id") ON DELETE CASCADE,
    CONSTRAINT "FK_AccountInvitations_AspNetUsers_InvitedByUserId" FOREIGN KEY ("InvitedByUserId") REFERENCES "AspNetUsers" ("Id") ON DELETE SET NULL
);
CREATE UNIQUE INDEX IF NOT EXISTS "IX_AccountInvitations_TokenHash" ON "AccountInvitations" ("TokenHash");
CREATE INDEX IF NOT EXISTS "IX_AccountInvitations_UserId_IsAccepted_IsRevoked" ON "AccountInvitations" ("UserId", "IsAccepted", "IsRevoked");

CREATE TABLE IF NOT EXISTS "PasswordResetTokens" (
    "Id" uuid NOT NULL,
    "UserId" uuid NOT NULL,
    "TokenHash" character varying(128) NOT NULL,
    "ExpiresAt" timestamp with time zone NOT NULL,
    "IsUsed" boolean NOT NULL DEFAULT false,
    "UsedAt" timestamp with time zone NULL,
    "CreatedAt" timestamp with time zone NOT NULL,
    CONSTRAINT "PK_PasswordResetTokens" PRIMARY KEY ("Id"),
    CONSTRAINT "FK_PasswordResetTokens_AspNetUsers_UserId" FOREIGN KEY ("UserId") REFERENCES "AspNetUsers" ("Id") ON DELETE CASCADE
);
CREATE UNIQUE INDEX IF NOT EXISTS "IX_PasswordResetTokens_TokenHash" ON "PasswordResetTokens" ("TokenHash");

COMMIT;
