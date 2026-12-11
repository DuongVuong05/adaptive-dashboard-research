using System.Reflection;
using AdaptiveDashboard.Backend.Controllers;
using AdaptiveDashboard.Backend.Entities;
using AdaptiveDashboard.Backend.Models;
using AdaptiveDashboard.Backend.Services;
using Microsoft.AspNetCore.Authorization;

namespace AdaptiveDashboard.Tests;

/// <summary>
/// Pure, DB-free unit tests verifying Phase 1 requirements:
/// - Task 1: Canonical algorithm naming (RecencyAwareRanking vs HybridWeightedRanking), removal of fake SASRec aliases,
///           preserved A0-A3 & Recency-aware mathematical formulas, safe entity defaults.
/// - Task 2: Student RBAC authorization policy contracts on student list vs own profile endpoints.
/// - Task 3: Canonical W01-W15 widget catalog titles matching Ke_hoach_NCKH_Adaptive_Dashboard.md (Table II.2).
/// </summary>
public class Phase1UnitTests
{
    private static List<WidgetRankingCandidate> BuildTestCandidates(DateTimeOffset now) =>
    [
        new WidgetRankingCandidate(
            WidgetId: Guid.Parse("30000000-0000-0000-0000-000000000001"),
            WidgetCode: "W01",
            WidgetName: "Tổng số sinh viên",
            Category: "Analytics",
            RolePriorityOrder: 1,      // R = 1.00
            IsMandatoryForRole: true,
            RawImplicitScore: 2.0,     // I = 0.20
            RawExplicitScore: null,    // E = 0.50 (neutral cold-start)
            ViewCount: 2,
            MeaningfulInteractionCount: 1,
            FilterInteractionCount: 0,
            RoleGlobalInteractionCount: 5,
            LastInteractedAt: now.AddDays(-14)), // 2 half-lives -> decay = 0.25

        new WidgetRankingCandidate(
            WidgetId: Guid.Parse("30000000-0000-0000-0000-000000000004"),
            WidgetCode: "W04",
            WidgetName: "Thống kê theo khoa/lớp",
            Category: "Analytics",
            RolePriorityOrder: 4,      // R = 1.00 - 3*0.15 = 0.55
            IsMandatoryForRole: false,
            RawImplicitScore: 10.0,    // I = 1.00
            RawExplicitScore: 3.0,     // E = 1.00
            ViewCount: 5,
            MeaningfulInteractionCount: 6,
            FilterInteractionCount: 3,
            RoleGlobalInteractionCount: 25,
            LastInteractedAt: now)     // 0 days -> decay = 1.00
    ];

    [Theory]
    [InlineData("RECENCY_AWARE")]
    [InlineData("RECENCY")]
    [InlineData("RECENCY_AWARE_RANKING")]
    [InlineData("RECENCYAWARERANKING")]
    [InlineData("recency_aware")]
    public void Task1_RecencyAwareAliases_MapToCanonicalRecencyAwareRanking(string input)
    {
        var ok = RecommendationEngineService.TryNormalizeAlgorithm(
            input, out var canonicalCode, out var dbModelName, out var dbModelVersion);

        Assert.True(ok);
        Assert.Equal("RECENCY_AWARE", canonicalCode);
        Assert.Equal(RecommendationModels.RecencyAwareRanking, dbModelName);
        Assert.Equal("RecencyAwareRanking", dbModelName);
        Assert.Equal("RECENCY_AWARE-v1", dbModelVersion);
    }

    [Theory]
    [InlineData("SASREC")]
    [InlineData("ROLE_AWARE_SASREC")]
    [InlineData("ROLEAWARESASREC")]
    [InlineData("GRU4REC")]
    [InlineData("sasrec")]
    public void Task1_FakeSasRecAliases_AreRejectedInAlgorithmSelection(string fakeAlias)
    {
        var ok = RecommendationEngineService.TryNormalizeAlgorithm(
            fakeAlias, out var canonicalCode, out var dbModelName, out var dbModelVersion);

        Assert.False(ok);
        Assert.Equal(string.Empty, canonicalCode);
        Assert.Equal(string.Empty, dbModelName);
        Assert.Equal(string.Empty, dbModelVersion);
    }

    [Fact]
    public void Task1_AblationA0_To_A3_PreserveExactFormulasAndModelNames()
    {
        var now = DateTimeOffset.UtcNow;
        var candidates = BuildTestCandidates(now);

        // A0: Role only -> S = R
        var a0 = RecommendationEngineService.ComputeRankedWidgets(candidates, "A0", Guid.NewGuid(), now);
        Assert.Equal("RoleBased", a0[0].ModelName);
        Assert.Equal("A0-ROLE_ONLY", a0[0].ModelVersion);
        Assert.Equal("W01", a0[0].WidgetCode);
        Assert.Equal(1.0, a0[0].Score, 4);
        Assert.Equal(0.55, a0[1].Score, 4);

        // A1: Role + Implicit -> 0.5*R + 0.5*I
        var a1 = RecommendationEngineService.ComputeRankedWidgets(candidates, "A1", Guid.NewGuid(), now);
        Assert.Equal("HybridWeightedRanking", a1[0].ModelName);
        Assert.Equal("A1-ROLE_IMPLICIT", a1[0].ModelVersion);
        Assert.Equal("W04", a1[0].WidgetCode);
        Assert.Equal(0.775, a1[0].Score, 4);
        Assert.Equal(0.600, a1[1].Score, 4);

        // A2: Role + Explicit -> 0.5*R + 0.5*E
        var a2 = RecommendationEngineService.ComputeRankedWidgets(candidates, "A2", Guid.NewGuid(), now);
        Assert.Equal("HybridWeightedRanking", a2[0].ModelName);
        Assert.Equal("A2-ROLE_EXPLICIT", a2[0].ModelVersion);
        // W04: 0.5*0.55 + 0.5*1.0 = 0.775; W01: 0.5*1.0 + 0.5*0.5 = 0.750
        Assert.Equal("W04", a2[0].WidgetCode);
        Assert.Equal(0.775, a2[0].Score, 4);
        Assert.Equal(0.750, a2[1].Score, 4);

        // A3: Hybrid Weighted -> 0.4*R + 0.4*I + 0.2*E (must NOT change)
        var a3 = RecommendationEngineService.ComputeRankedWidgets(candidates, "A3", Guid.NewGuid(), now);
        Assert.Equal("HybridWeightedRanking", a3[0].ModelName);
        Assert.Equal("A3-HYBRID_WEIGHTED", a3[0].ModelVersion);
        // W04: 0.4*0.55 + 0.4*1.0 + 0.2*1.0 = 0.82
        // W01: 0.4*1.00 + 0.4*0.2 + 0.2*0.5 = 0.58
        Assert.Equal("W04", a3[0].WidgetCode);
        Assert.Equal(0.82, a3[0].Score, 4);
        Assert.Equal("W01", a3[1].WidgetCode);
        Assert.Equal(0.58, a3[1].Score, 4);
    }

    [Fact]
    public void Task1_RecencyAwareRanking_PreservesExact7DayHalfLifeFormula_And_ModelName()
    {
        var now = DateTimeOffset.UtcNow;
        var candidates = new List<WidgetRankingCandidate>
        {
            new(Guid.NewGuid(), "W_DAY0", "Day 0", "Analytics", 2, false, 10.0, null, 1, 5, 0, 10, now),
            new(Guid.NewGuid(), "W_DAY7", "Day 7", "Analytics", 2, false, 10.0, null, 1, 5, 0, 10, now.AddDays(-7)),
            new(Guid.NewGuid(), "W_DAY14", "Day 14", "Analytics", 2, false, 10.0, null, 1, 5, 0, 10, now.AddDays(-14))
        };

        var ranked = RecommendationEngineService.ComputeRankedWidgets(candidates, "RECENCY_AWARE", Guid.NewGuid(), now);

        Assert.All(ranked, item =>
        {
            Assert.Equal("RecencyAwareRanking", item.ModelName);
            Assert.Equal("RECENCY_AWARE-v1", item.ModelVersion);
            Assert.Equal("RECENCY_AWARE", item.AlgorithmCode);
        });

        // R = 0.85, I = 1.0, E = 0.5:
        // Day 0:  0.4*0.85 + 0.4*(1.0*1.00) + 0.2*0.5 = 0.34 + 0.40 + 0.10 = 0.84
        // Day 7:  0.4*0.85 + 0.4*(1.0*0.50) + 0.2*0.5 = 0.34 + 0.20 + 0.10 = 0.64
        // Day 14: 0.4*0.85 + 0.4*(1.0*0.25) + 0.2*0.5 = 0.34 + 0.10 + 0.10 = 0.54
        Assert.Equal("W_DAY0", ranked[0].WidgetCode);
        Assert.Equal(0.84, ranked[0].Score, 4);
        Assert.Equal("W_DAY7", ranked[1].WidgetCode);
        Assert.Equal(0.64, ranked[1].Score, 4);
        Assert.Equal("W_DAY14", ranked[2].WidgetCode);
        Assert.Equal(0.54, ranked[2].Score, 4);
    }

    [Fact]
    public void Task1_EntityDefaults_PointToHybridWeightedRanking_NotRoleAwareSasRec()
    {
        var session = new ExperimentSession();
        var recommendation = new Recommendation();

        Assert.Equal(RecommendationModels.HybridWeightedRanking, session.ModelEvaluated);
        Assert.Equal(RecommendationModels.HybridWeightedRanking, recommendation.ModelName);
        Assert.NotEqual(RecommendationModels.RoleAwareSasRec, session.ModelEvaluated);
        Assert.NotEqual(RecommendationModels.RoleAwareSasRec, recommendation.ModelName);
    }

    [Fact]
    public void Task1_RecommendationModels_ActiveSetExcludesSasRec_WhileAllPreservesLegacyCompatibility()
    {
        Assert.Contains(RecommendationModels.PopularityBased, RecommendationModels.Active);
        Assert.Contains(RecommendationModels.RoleBased, RecommendationModels.Active);
        Assert.Contains(RecommendationModels.HybridWeightedRanking, RecommendationModels.Active);
        Assert.Contains(RecommendationModels.RecencyAwareRanking, RecommendationModels.Active);
        Assert.DoesNotContain(RecommendationModels.RoleAwareSasRec, RecommendationModels.Active);
        Assert.DoesNotContain(RecommendationModels.SasRec, RecommendationModels.Active);

        // Historical DB compatibility preserved in All
        Assert.Contains(RecommendationModels.RoleAwareSasRec, RecommendationModels.All);
        Assert.Contains(RecommendationModels.RecencyAwareRanking, RecommendationModels.All);
    }

    [Fact]
    public void Task2_SystemWideStudentsListEndpoint_BlocksStudentRoleAtAuthorizeAttribute()
    {
        var method = typeof(StudentImportController).GetMethod(nameof(StudentImportController.GetStudents));
        Assert.NotNull(method);

        var authAttr = method.GetCustomAttribute<AuthorizeAttribute>();
        Assert.NotNull(authAttr);
        Assert.NotNull(authAttr.Roles);

        var allowedRoles = authAttr.Roles
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        Assert.DoesNotContain(RoleCodes.Student, allowedRoles);
        Assert.Contains(RoleCodes.Lecturer, allowedRoles);
        Assert.Contains(RoleCodes.Leadership, allowedRoles);
        Assert.Contains(RoleCodes.Admin, allowedRoles);
    }

    [Fact]
    public void Task3_DashboardController_StandardWidgetTitles_MatchesMasterPlanTableII2()
    {
        var field = typeof(DashboardController).GetField(
            "StandardWidgetTitles",
            BindingFlags.NonPublic | BindingFlags.Static);
        Assert.NotNull(field);

        var titles = Assert.IsType<Dictionary<string, string>>(field.GetValue(null));
        Assert.Equal(15, titles.Count);

        var expected = new Dictionary<string, string>
        {
            ["W01"] = "Tổng số sinh viên",
            ["W02"] = "Tỷ lệ hoàn thành học phần",
            ["W03"] = "Xu hướng kết quả học tập",
            ["W04"] = "Thống kê theo khoa/lớp",
            ["W05"] = "Tiến độ bài tập",
            ["W06"] = "Tỷ lệ nộp bài",
            ["W07"] = "Phân bố điểm lớp",
            ["W08"] = "Sinh viên có nguy cơ",
            ["W09"] = "Lịch giảng dạy",
            ["W10"] = "Điểm học tập cá nhân",
            ["W11"] = "Bài tập sắp đến hạn",
            ["W12"] = "Tiến độ học tập cá nhân",
            ["W13"] = "Lịch học",
            ["W14"] = "Thông báo",
            ["W15"] = "Công việc ưu tiên"
        };

        foreach (var (code, expectedTitle) in expected)
        {
            Assert.True(titles.ContainsKey(code), $"Missing widget code {code}");
            Assert.Equal(expectedTitle, titles[code]);
        }
    }
}
