using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AdaptiveDashboard.Backend.Data.Migrations
{
    /// <summary>
    /// Phase 4.3B.1 (PA-A) — NO-OP MARKER MIGRATION (intentional empty Up/Down).
    ///
    /// Purpose: synchronize ApplicationDbContextModelSnapshot with OnModelCreating so that
    /// future `dotnet ef migrations add` commands no longer diff the 17 object groups that
    /// are managed OUTSIDE EF Core by the raw SQL migrations under Data/SqlMigrations/:
    ///
    ///   000_Phase1_Phase2_PrerequisiteSchema_Up.sql
    ///      - CK_Recommendations_ModelName expanded to 7 model names (RecencyAwareRanking)
    ///      - ExperimentSessions.ExperimentPhase / ShowExplanations (+ check constraints)
    ///   000_Baseline_P2_P7_Security_Bootstrap.sql
    ///      - Tables: TeachingSchedules (3 unique slot indexes), Notifications,
    ///        LoginOtpChallenges, AccountInvitations, PasswordResetTokens
    ///      - AspNetUsers: AccountStatus / IsDemoAccount / InvitedAt / ActivatedAt
    ///      - RecommendationFeedbacks: SessionId / UsefulnessScore / TrustScore / Comment /
    ///        EvaluatedAt + checks (FeedbackAction 5 values incl. EVALUATED, score ranges)
    ///      - ExperimentSessions: NasaTlxScore / TrustScore (+ checks)
    ///      - ExperimentSurveyResponses table (+ unique (SessionId, EvaluatedCondition))
    ///      - Students: DateOfBirth / Gender
    ///   001_GroupA_MultiConditionSurveys_Up.sql
    ///      - Unique composite index IX_ExperimentSurveyResponses_Session_Condition
    ///   002_Phase42_ExperimentControl_Up.sql
    ///      - ExperimentSessions: ConditionOrder widened to varchar(50), AlgorithmVersion,
    ///        D2Stage, IsProfileFrozen, ProfileFrozenAt, D2ExplanationOrder
    ///      - CK_ExperimentSessions_CurrentCondition / CK_ExperimentResults_Condition /
    ///        CK_ExperimentSurveyResponses_EvaluatedCondition expanded to 5 values
    ///        (D0, D1, D2, D2_OFF, D2_ON); CK_ExperimentResults_SeqIndex 1..4
    ///   003_Phase42_TaskValidation_Up.sql
    ///      - ExperimentTasks: AnswerValidationType (+ check 5 values), CorrectAnswer,
    ///        AnswerTolerance, AnswerOptionsJson, ValidationEvaluatorKey, ConditionVariantsJson
    ///      - ExperimentResults: SubmittedAnswer / ExpectedAnswerSnapshot / StartedAt
    ///   004_Phase42_InteractionSessionLinkage_Up.sql
    ///      - UserInteractions.ExperimentSessionId / ExperimentTaskId (+ partial indexes,
    ///        FK ON DELETE SET NULL); Recommendations.ExperimentSessionId (+ partial index,
    ///        FK ON DELETE SET NULL); partial unique index
    ///        IX_UserInteractions_User_Session_ClientSeq_Unique
    ///
    /// The raw SQL migrations remain the single source of truth for the database schema.
    /// This migration MUST NEVER be applied as DDL — Up()/Down() are intentionally empty:
    ///   - Existing databases already have the full schema via raw SQL 000..004.
    ///   - Fresh databases must be provisioned per docs/research/phase-4.3-experiment-
    ///     implementation/DATABASE-PROVISIONING.md (EF initial + raw SQL 000..004), NOT via
    ///     `Migrate()`/`--migrate-and-seed` alone.
    /// If applied, it only records a row in __EFMigrationsHistory — zero DDL, zero data change.
    /// </summary>
    public partial class Phase43B1_SnapshotSync : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Intentionally empty — no-op marker. Schema is managed by raw SQL migrations
            // under Data/SqlMigrations/ (000..004). See class-level documentation.
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Intentionally empty — no-op marker. Reverting raw SQL schema is performed by
            // the *_Down.sql scripts, not by EF Core migrations. See class-level documentation.
        }
    }
}
