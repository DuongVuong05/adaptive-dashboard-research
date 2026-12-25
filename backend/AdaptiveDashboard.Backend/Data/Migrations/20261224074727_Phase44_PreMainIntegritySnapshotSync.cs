using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AdaptiveDashboard.Backend.Data.Migrations
{
    /// <summary>
    /// Phase 4.4 – Pre-Main Integrity, Reproducibility & Telemetry Patch — NO-OP MARKER MIGRATION.
    ///
    /// Purpose: keep ApplicationDbContextModelSnapshot in sync with OnModelCreating after adding
    /// DecisionEventHistory, RecommendationImpressionEvents, ExperimentSessions.(WeightsVersion,
    /// FrozenProfileSnapshotJson), and DashboardLayouts.(ExperimentSessionId, DashboardCondition).
    ///
    /// Actual DDL is managed OUTSIDE EF Core by raw SQL migration:
    ///   Data/SqlMigrations/007_Phase44_PreMainIntegrity_Up.sql   (additive, idempotent)
    ///   Data/SqlMigrations/007_Phase44_PreMainIntegrity_Down.sql (manual rollback)
    /// </summary>
    public partial class Phase44_PreMainIntegritySnapshotSync : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Intentionally empty — no-op marker. Schema is managed by raw SQL migration 007
            // under Data/SqlMigrations/.
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Intentionally empty — no-op marker. Reverting raw SQL schema is performed by
            // 007_Phase44_PreMainIntegrity_Down.sql, not by EF Core migrations.
        }
    }
}
