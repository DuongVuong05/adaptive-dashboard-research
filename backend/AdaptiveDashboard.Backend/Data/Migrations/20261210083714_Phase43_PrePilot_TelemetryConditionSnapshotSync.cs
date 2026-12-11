using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AdaptiveDashboard.Backend.Data.Migrations
{
    /// <summary>
    /// Phase 4.3 – Pre-Pilot Patch (Option 1) — NO-OP MARKER MIGRATION (intentional empty Up/Down).
    ///
    /// Purpose: keep ApplicationDbContextModelSnapshot in sync with OnModelCreating after adding
    /// nullable DashboardCondition (varchar(20) NULL) + domain CHECK constraints + partial indexes
    /// on Recommendations, RecommendationFeedbacks, UserInteractions, and WidgetFeedbacks.
    ///
    /// Actual DDL is managed OUTSIDE EF Core by raw SQL migration:
    ///   Data/SqlMigrations/006_Phase43_TelemetryCondition_Up.sql   (additive, idempotent)
    ///   Data/SqlMigrations/006_Phase43_TelemetryCondition_Down.sql (manual rollback)
    /// </summary>
    public partial class Phase43_PrePilot_TelemetryConditionSnapshotSync : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Intentionally empty — no-op marker. Schema is managed by raw SQL migration 006
            // under Data/SqlMigrations/.
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Intentionally empty — no-op marker. Reverting raw SQL schema is performed by
            // 006_Phase43_TelemetryCondition_Down.sql, not by EF Core migrations.
        }
    }
}
