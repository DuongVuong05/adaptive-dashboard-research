using AdaptiveDashboard.Backend.Controllers;
using AdaptiveDashboard.Backend.Entities;
using AdaptiveDashboard.Backend.Models;

namespace AdaptiveDashboard.Tests;

/// <summary>
/// Pure, DB-free unit tests verifying approved Phase 2 changes:
/// - D0 (Fixed catalog Widget.Code ASC) vs D1 (RolePriorityOrder ASC) layout ordering separation.
/// - RQ4/H4 ShowExplanations flag and Pilot/Main ExperimentPhase defaults on ExperimentSession.
/// - M5 PreferenceScore first-insert/update mathematical consistency.
/// - M10 CSV escaping safety for research exports.
/// </summary>
public class Phase2UnitTests
{
    [Fact]
    public void Phase2_D0_OrdersStrictlyByWidgetCodeAsc_DistinctFrom_D1_RolePriorityOrder()
    {
        var items = new List<(Widget Widget, WidgetRolePermission Permission)>
        {
            (new Widget { Id = Guid.NewGuid(), Code = "W15", Name = "Công việc ưu tiên" }, new WidgetRolePermission { RolePriorityOrder = 1 }),
            (new Widget { Id = Guid.NewGuid(), Code = "W05", Name = "Tiến độ bài tập" }, new WidgetRolePermission { RolePriorityOrder = 3 }),
            (new Widget { Id = Guid.NewGuid(), Code = "W08", Name = "Sinh viên có nguy cơ" }, new WidgetRolePermission { RolePriorityOrder = 2 })
        };

        var d0Ordered = DashboardController.OrderWidgetsForMode(items, DashboardModes.D0Fixed);
        var d1Ordered = DashboardController.OrderWidgetsForMode(items, DashboardModes.D1RoleBased);

        // D0 ignores RolePriorityOrder and follows fixed catalog Widget.Code ASC
        Assert.Equal(["W05", "W08", "W15"], d0Ordered.Select(x => x.Widget.Code).ToArray());

        // D1 follows RolePriorityOrder ASC (1 -> 2 -> 3)
        Assert.Equal(["W15", "W08", "W05"], d1Ordered.Select(x => x.Widget.Code).ToArray());
    }

    [Fact]
    public void Phase2_ExperimentSession_Defaults_Support_RQ4_ShowExplanations_And_MainPhase()
    {
        var session = new ExperimentSession();

        Assert.True(session.ShowExplanations);
        Assert.Equal(ExperimentPhases.Main, session.ExperimentPhase);
        Assert.Contains(ExperimentPhases.Pilot, ExperimentPhases.All);
        Assert.Contains(ExperimentPhases.Main, ExperimentPhases.All);
    }

    [Fact]
    public void Phase2_M5_ComputeCombinedPreferenceScore_MatchesNeutralColdStartAndWeightedFormula()
    {
        // Cold start (implicit=0, explicit=null -> 0.5*0 + 0.5*0.5 = 0.25)
        Assert.Equal(0.25, InteractionsController.ComputeCombinedPreferenceScore(0.0, null), 4);

        // First CLICK (+1.0 implicit, explicit=null -> 0.5*(1/10) + 0.5*0.5 = 0.05 + 0.25 = 0.30)
        Assert.Equal(0.30, InteractionsController.ComputeCombinedPreferenceScore(1.0, null), 4);

        // Saturated implicit (+10.0) + LIKE (+3.0 -> normalized 1.0) -> 0.5*1.0 + 0.5*1.0 = 1.0
        Assert.Equal(1.00, InteractionsController.ComputeCombinedPreferenceScore(10.0, 3.0), 4);

        // Saturated implicit (+10.0) + DISLIKE (-3.0 -> normalized 0.0) -> 0.5*1.0 + 0.5*0.0 = 0.5
        Assert.Equal(0.50, InteractionsController.ComputeCombinedPreferenceScore(10.0, -3.0), 4);
    }

    [Fact]
    public void Phase2_M10_EscapeCsv_ProperlyEscapesCommasQuotesAndNewlines()
    {
        Assert.Equal(string.Empty, ExperimentsController.EscapeCsv(null));
        Assert.Equal("SUBJ_01", ExperimentsController.EscapeCsv("SUBJ_01"));
        Assert.Equal("\"Rất hữu ích, dễ hiểu\"", ExperimentsController.EscapeCsv("Rất hữu ích, dễ hiểu"));
        Assert.Equal("\"Ghi chú \"\"quan trọng\"\"\"", ExperimentsController.EscapeCsv("Ghi chú \"quan trọng\""));
        Assert.Equal("\"Dòng 1\nDòng 2\"", ExperimentsController.EscapeCsv("Dòng 1\nDòng 2"));
    }
}
