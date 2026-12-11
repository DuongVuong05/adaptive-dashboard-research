using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AdaptiveDashboard.Backend.Data.Migrations
{
    /// <summary>
    /// Phase 4.3B.2 (Batch B2) — NO-OP MARKER MIGRATION (intentional empty Up/Down).
    ///
    /// Purpose: keep ApplicationDbContextModelSnapshot in sync with OnModelCreating after the
    /// Phase 4.3B B2 schema addition: ExperimentSessions."D2LearningStartedAt" (nullable
    /// timestamptz) — the server timestamp when a session enters its first D2 condition
    /// (start of the D2 LEARNING phase clock, ESC-04 / M-5).
    ///
    /// The actual DDL is managed OUTSIDE EF Core by the raw SQL migration:
    ///   Data/SqlMigrations/005_Phase43_D2Learning_Up.sql   (additive, idempotent)
    ///   Data/SqlMigrations/005_Phase43_D2Learning_Down.sql (rollback)
    ///
    /// Raw SQL remains the single source of truth for the database schema. This migration
    /// MUST NEVER be applied as DDL — Up()/Down() are intentionally empty:
    ///   - Databases provisioned per DATABASE-PROVISIONING.md apply 005 via psql.
    ///   - If applied, it only records a row in __EFMigrationsHistory — zero DDL.
    /// </summary>
    public partial class Phase43B2_D2LearningSnapshotSync : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Intentionally empty — no-op marker. Schema is managed by raw SQL migration 005
            // under Data/SqlMigrations/. See class-level documentation.
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Intentionally empty — no-op marker. Reverting raw SQL schema is performed by
            // 005_Phase43_D2Learning_Down.sql, not by EF Core migrations.
        }
    }
}
