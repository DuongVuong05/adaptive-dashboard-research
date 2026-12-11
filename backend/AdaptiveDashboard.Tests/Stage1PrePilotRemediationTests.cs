using AdaptiveDashboard.Backend.Controllers;
using AdaptiveDashboard.Backend.Entities;
using AdaptiveDashboard.Backend.Models;
using AdaptiveDashboard.Backend.Seeding;
using AdaptiveDashboard.Backend.Services;

namespace AdaptiveDashboard.Tests;

/// <summary>
/// Stage 1 (Pre-Pilot Fix) deterministic verification tests covering:
/// - Phase 1.1: D0 (Widget.Code ASC) vs D1 (Canonical RolePriorityOrder ASC) strict separation for all 3 roles.
/// - Phase 1.5: Cold-start threshold, faithful A3 explanations, honest MatchPercentage (no 50% floor),
///              and Lecturer A vs Lecturer B divergent D2 ranking computed purely from behavioral signals.
/// - Phase 1.6: Experiment condition-to-layout-mode lock mapping and DwellTimeMs upper-bound sanitization.
/// </summary>
public class Stage1PrePilotRemediationTests
{
    [Theory]
    [InlineData("LEADERSHIP")]
    [InlineData("LECTURER")]
    [InlineData("STUDENT")]
    public void Phase11_SeededCanonicalPriorities_ProduceStrictlyDistinct_D0_And_D1_Orders(string roleCode)
    {
        var roleId = roleCode switch
        {
            "LEADERSHIP" => DatabaseSeeder.LeadershipRoleId,
            "LECTURER" => DatabaseSeeder.LecturerRoleId,
            "STUDENT" => DatabaseSeeder.StudentRoleId,
            _ => throw new ArgumentOutOfRangeException(nameof(roleCode))
        };

        var entries = DatabaseSeeder.CanonicalD1RolePriorityOrders
            .Where(kv => kv.Key.RoleId == roleId)
            .Select(kv => (
                Widget: new Widget { Id = Guid.NewGuid(), Code = kv.Key.WidgetCode, Name = kv.Key.WidgetCode },
                Permission: new WidgetRolePermission { RoleId = roleId, RolePriorityOrder = kv.Value }
            ))
            .ToList();

        Assert.NotEmpty(entries);

        var d0Order = DashboardController.OrderWidgetsForMode(entries, DashboardModes.D0Fixed)
            .Select(x => x.Widget.Code)
            .ToArray();

        var d1Order = DashboardController.OrderWidgetsForMode(entries, DashboardModes.D1RoleBased)
            .Select(x => x.Widget.Code)
            .ToArray();

        // D0 and D1 must contain the exact same RBAC widget set, in strictly different order
        Assert.Equal(d0Order.OrderBy(c => c), d1Order.OrderBy(c => c));
        Assert.False(
            d0Order.SequenceEqual(d1Order),
            $"Role {roleCode}: D0 ({string.Join(",", d0Order)}) must NOT equal D1 ({string.Join(",", d1Order)}).");
    }

    [Fact]
    public void Phase15_ColdStartUser_RequiresMinimumMeaningfulInteractionsOrExplicitFeedback()
    {
        var coldCandidates = new[]
        {
            BuildCandidate("W05", priority: 1, implicitScore: 0.1, explicitScore: null, meaningfulCount: 0, filterCount: 0),
            BuildCandidate("W06", priority: 2, implicitScore: 1.0, explicitScore: null, meaningfulCount: 1, filterCount: 0)
        };
        Assert.True(RecommendationEngineService.IsColdStartUser(coldCandidates));

        var warmByImplicit = new[]
        {
            BuildCandidate("W05", priority: 1, implicitScore: 2.0, explicitScore: null, meaningfulCount: 2, filterCount: 0)
        };
        Assert.False(RecommendationEngineService.IsColdStartUser(warmByImplicit));

        var warmByExplicit = new[]
        {
            BuildCandidate("W05", priority: 1, implicitScore: 0.0, explicitScore: 3.0, meaningfulCount: 0, filterCount: 0)
        };
        Assert.False(RecommendationEngineService.IsColdStartUser(warmByExplicit));
    }

    [Fact]
    public void Phase15_A3_ExplanationsAreFaithful_And_MatchPercentageHasNoArtificial50Floor()
    {
        var candidates = new[]
        {
            // Disliked widget with filters -> must NOT say "Ưu tiên cao", must cite negative feedback
            BuildCandidate("W07", priority: 6, implicitScore: 2.0, explicitScore: -3.0, meaningfulCount: 1, filterCount: 1),
            // Liked widget with 0 implicit interactions -> must cite direct positive feedback
            BuildCandidate("W06", priority: 5, implicitScore: 0.0, explicitScore: 3.0, meaningfulCount: 0, filterCount: 0),
            // Meaningful interaction with null explicit -> must NOT claim "và phản hồi cá nhân"
            BuildCandidate("W05", priority: 4, implicitScore: 3.0, explicitScore: null, meaningfulCount: 3, filterCount: 0)
        };

        var ranked = RecommendationEngineService.ComputeRankedWidgets(candidates, "A3", Guid.NewGuid(), DateTimeOffset.UtcNow);

        var disliked = ranked.Single(r => r.WidgetCode == "W07");
        Assert.Contains("Hạ mức ưu tiên", disliked.Reason);
        Assert.DoesNotContain("Ưu tiên cao", disliked.Reason);
        Assert.True(disliked.MatchPercentage < 50, $"Expected honest MatchPercentage < 50 for low score {disliked.Score}, got {disliked.MatchPercentage}.");

        var liked = ranked.Single(r => r.WidgetCode == "W06");
        Assert.Contains("phản hồi tích cực", liked.Reason);

        var implicitOnly = ranked.Single(r => r.WidgetCode == "W05");
        Assert.DoesNotContain("và phản hồi cá nhân", implicitOnly.Reason);
        Assert.Contains("trung tính", implicitOnly.Reason);
    }

    [Fact]
    public void Phase15_LecturerA_And_LecturerB_ReceiveDivergent_D2_Rankings_FromBehavior()
    {
        // Lecturer A interacts heavily with W05 (Assignment Progress) and W06 (Submission Rate)
        var lecturerACandidates = new[]
        {
            BuildCandidate("W08", priority: 1, implicitScore: 0.0, explicitScore: null, meaningfulCount: 0, filterCount: 0),
            BuildCandidate("W05", priority: 4, implicitScore: 8.0, explicitScore: 3.0, meaningfulCount: 5, filterCount: 3),
            BuildCandidate("W06", priority: 5, implicitScore: 7.0, explicitScore: null, meaningfulCount: 4, filterCount: 2),
            BuildCandidate("W07", priority: 6, implicitScore: 0.0, explicitScore: null, meaningfulCount: 0, filterCount: 0)
        };

        // Lecturer B interacts heavily with W07 (Grade Distribution) and W08 (At-Risk Students)
        var lecturerBCandidates = new[]
        {
            BuildCandidate("W08", priority: 1, implicitScore: 8.0, explicitScore: 3.0, meaningfulCount: 5, filterCount: 2),
            BuildCandidate("W05", priority: 4, implicitScore: 0.0, explicitScore: null, meaningfulCount: 0, filterCount: 0),
            BuildCandidate("W06", priority: 5, implicitScore: 0.0, explicitScore: null, meaningfulCount: 0, filterCount: 0),
            BuildCandidate("W07", priority: 6, implicitScore: 9.0, explicitScore: 3.0, meaningfulCount: 6, filterCount: 3)
        };

        var rankedA = RecommendationEngineService.ComputeRankedWidgets(lecturerACandidates, "A3", Guid.NewGuid(), DateTimeOffset.UtcNow);
        var rankedB = RecommendationEngineService.ComputeRankedWidgets(lecturerBCandidates, "A3", Guid.NewGuid(), DateTimeOffset.UtcNow);

        Assert.Equal("W05", rankedA[0].WidgetCode);
        Assert.Equal("W08", rankedB[0].WidgetCode);
        Assert.False(rankedA.Select(r => r.WidgetCode).SequenceEqual(rankedB.Select(r => r.WidgetCode)));
    }

    [Fact]
    public void Phase16_ExperimentConditionLockMapping_And_DwellTimeSanitization()
    {
        Assert.Equal(DashboardModes.D0Fixed, DashboardController.MapConditionToLayoutMode(ExperimentConditions.D0));
        Assert.Equal(DashboardModes.D1RoleBased, DashboardController.MapConditionToLayoutMode(ExperimentConditions.D1));
        Assert.Equal(DashboardModes.D2RoleAndBehavior, DashboardController.MapConditionToLayoutMode(ExperimentConditions.D2));
        Assert.Equal(DashboardModes.D2RoleAndBehavior, DashboardController.MapConditionToLayoutMode(ExperimentConditions.D2Off));
        Assert.Equal(DashboardModes.D2RoleAndBehavior, DashboardController.MapConditionToLayoutMode(ExperimentConditions.D2On));

        Assert.Null(InteractionsController.SanitizeDwellTimeMs(null));
        Assert.Equal(0, InteractionsController.SanitizeDwellTimeMs(-50));
        Assert.Equal(12_500, InteractionsController.SanitizeDwellTimeMs(12_500));
        Assert.Equal(InteractionsController.MaxDwellTimeMs, InteractionsController.SanitizeDwellTimeMs(3_600_000));
    }

    private static WidgetRankingCandidate BuildCandidate(
        string code,
        int priority,
        double implicitScore,
        double? explicitScore,
        int meaningfulCount,
        int filterCount)
    {
        return new WidgetRankingCandidate(
            WidgetId: Guid.NewGuid(),
            WidgetCode: code,
            WidgetName: $"Widget {code}",
            Category: "Academic",
            RolePriorityOrder: priority,
            IsMandatoryForRole: priority == 1,
            RawImplicitScore: implicitScore,
            RawExplicitScore: explicitScore,
            ViewCount: meaningfulCount,
            MeaningfulInteractionCount: meaningfulCount,
            FilterInteractionCount: filterCount,
            RoleGlobalInteractionCount: 0,
            LastInteractedAt: DateTimeOffset.UtcNow);
    }
}
