using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using AdaptiveDashboard.Backend.Data;
using AdaptiveDashboard.Backend.Entities;
using AdaptiveDashboard.Backend.Models;
using AdaptiveDashboard.Backend.Security;
using AdaptiveDashboard.Backend.Seeding;
using AdaptiveDashboard.Backend.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;

namespace AdaptiveDashboard.Tests;

public class RecommendationEngineP5Tests : IAsyncLifetime
{
    // Phase 4.1 (P1-01): test-only signing key, distinct from the compromised legacy key.
    private const string TestJwtKey = TestInfrastructureFixtureHelper.TestOnlyJwtKey;
    private const string TestIssuer = "AdaptiveDashboardResearch.Api";
    private const string TestAudience = "AdaptiveDashboardResearch.Client";

    private readonly string _connectionString;
    private WebApplication _app = null!;
    private HttpClient _client = null!;
    private ApplicationDbContext _db = null!;

    public RecommendationEngineP5Tests()
    {
        _connectionString = TestInfrastructureFixtureHelper.ResolveIsolatedTestConnectionStringOrThrow();
    }

    public async Task InitializeAsync()
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");

        builder.Configuration["Jwt:Key"] = TestJwtKey;
        builder.Configuration["Jwt:Issuer"] = TestIssuer;
        builder.Configuration["Jwt:Audience"] = TestAudience;
        builder.Configuration["Jwt:ExpireMinutes"] = "480";

        builder.Services.AddDbContext<ApplicationDbContext>(options =>
            options.UseNpgsql(_connectionString));

        builder.Services
            .AddIdentityCore<ApplicationUser>()
            .AddRoles<ApplicationRole>()
            .AddEntityFrameworkStores<ApplicationDbContext>();

        builder.Services.AddSingleton<ITokenRevocationService, InMemoryTokenRevocationService>();

        builder.Services.AddAuthentication(options =>
        {
            options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
            options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
        })
        .AddJwtBearer(options =>
        {
            options.RequireHttpsMetadata = false;
            options.SaveToken = false;
            options.TokenValidationParameters = new TokenValidationParameters
            {
                ValidateIssuerSigningKey = true,
                IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(TestJwtKey)),
                ValidateIssuer = true,
                ValidIssuer = TestIssuer,
                ValidateAudience = true,
                ValidAudience = TestAudience,
                ValidateLifetime = true,
                ClockSkew = TimeSpan.Zero,
                NameClaimType = ClaimTypes.NameIdentifier,
                RoleClaimType = ClaimTypes.Role
            };
        });

        builder.Services.AddAuthorization();
        builder.Services.AddControllers()
            .AddApplicationPart(typeof(AdaptiveDashboard.Backend.Controllers.AuthController).Assembly);

        builder.Services.AddScoped<AdaptiveDashboardDomainService>();
        builder.Services.AddScoped<RecommendationEngineService>();
        builder.Services.AddScoped<IPasswordHasher<ApplicationUser>, PasswordHasher<ApplicationUser>>();
        builder.Services.AddSingleton<IEmailService, NoOpEmailService>();
        builder.Services.AddScoped<ExcelImportService>();
        builder.Services.AddScoped<UserExcelImportService>();

        _app = builder.Build();
        _app.UseAuthentication();
        _app.UseAuthorization();
        _app.MapControllers();

        await _app.StartAsync();

        var scope = _app.Services.CreateScope();
        _db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await AcademicP2Seeder.EnsureSchemaAndSeedAsync(_db);

        var server = _app.Services.GetRequiredService<IServer>();
        var address = server.Features.Get<IServerAddressesFeature>()!.Addresses.First();
        _client = new HttpClient { BaseAddress = new Uri(address) };
    }

    public async Task DisposeAsync()
    {
        _client?.Dispose();
        if (_app != null)
        {
            await _app.StopAsync();
            await _app.DisposeAsync();
        }
    }

    private async Task<string> LoginAndGetTokenAsync(string usernameOrEmail, string password)
    {
        var resp = await _client.PostAsJsonAsync("/api/auth/login", new { usernameOrEmail, password });
        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        var json = await resp.Content.ReadFromJsonAsync<JsonElement>();
        return json.GetProperty("token").GetString()!;
    }

    private static List<WidgetRankingCandidate> BuildSampleCandidates(DateTimeOffset now) => new()
    {
        new WidgetRankingCandidate(
            WidgetId: Guid.Parse("30000000-0000-0000-0000-000000000001"),
            WidgetCode: "W01",
            WidgetName: "Tổng số sinh viên",
            Category: "Analytics",
            RolePriorityOrder: 1,
            IsMandatoryForRole: true,
            RawImplicitScore: 2.0, // I = 0.2
            RawExplicitScore: null, // E = 0.5
            ViewCount: 2,
            MeaningfulInteractionCount: 1,
            FilterInteractionCount: 0,
            RoleGlobalInteractionCount: 5,
            LastInteractedAt: now.AddDays(-14)), // 2 half-lives ago -> decay = 0.25

        new WidgetRankingCandidate(
            WidgetId: Guid.Parse("30000000-0000-0000-0000-000000000004"),
            WidgetCode: "W04",
            WidgetName: "Thống kê theo khoa/lớp",
            Category: "Analytics",
            RolePriorityOrder: 4, // R = 1.0 - 3*0.15 = 0.55
            IsMandatoryForRole: false,
            RawImplicitScore: 10.0, // I = 1.0
            RawExplicitScore: 3.0, // E = 1.0 (LIKE)
            ViewCount: 5,
            MeaningfulInteractionCount: 6,
            FilterInteractionCount: 3,
            RoleGlobalInteractionCount: 25,
            LastInteractedAt: now) // Just interacted today -> decay = 1.0
    };

    [Fact]
    public void Test01_Algorithm_A0_RoleOnly_RanksStrictlyByRolePriorityOrder()
    {
        var now = DateTimeOffset.UtcNow;
        var candidates = BuildSampleCandidates(now);
        var ranked = RecommendationEngineService.ComputeRankedWidgets(candidates, "A0", Guid.NewGuid(), now);

        Assert.Equal(2, ranked.Count);
        Assert.Equal("W01", ranked[0].WidgetCode);
        Assert.Equal(1.0, ranked[0].Score, 4);
        Assert.Equal("W04", ranked[1].WidgetCode);
        Assert.Equal(0.55, ranked[1].Score, 4);
    }

    [Fact]
    public void Test02_Algorithm_A1_RolePlusImplicit_BoostsFrequentlyInteractedWidgets()
    {
        var now = DateTimeOffset.UtcNow;
        var candidates = BuildSampleCandidates(now);
        var ranked = RecommendationEngineService.ComputeRankedWidgets(candidates, "A1", Guid.NewGuid(), now);

        // W04: 0.5 * 0.55 + 0.5 * 1.0 = 0.775
        // W01: 0.5 * 1.0 + 0.5 * 0.2 = 0.600
        Assert.Equal("W04", ranked[0].WidgetCode);
        Assert.Equal(0.775, ranked[0].Score, 4);
        Assert.Equal("W01", ranked[1].WidgetCode);
        Assert.Equal(0.600, ranked[1].Score, 4);
    }

    [Fact]
    public void Test03_Algorithm_A2_RolePlusExplicit_ReflectsLikeAndDislikeFeedback()
    {
        var now = DateTimeOffset.UtcNow;
        var candidates = new List<WidgetRankingCandidate>
        {
            new(Guid.NewGuid(), "W01", "W1", "Analytics", 1, true, 0.0, -3.0, 0, 0, 0, 0, null), // R=1.0, E=0.0 -> 0.50
            new(Guid.NewGuid(), "W02", "W2", "Academic", 2, true, 0.0, 3.0, 0, 0, 0, 0, null)   // R=0.85, E=1.0 -> 0.925
        };

        var ranked = RecommendationEngineService.ComputeRankedWidgets(candidates, "A2", Guid.NewGuid(), now);
        Assert.Equal("W02", ranked[0].WidgetCode);
        Assert.Equal(0.925, ranked[0].Score, 4);
        Assert.Equal("W01", ranked[1].WidgetCode);
        Assert.Equal(0.50, ranked[1].Score, 4);
    }

    [Fact]
    public void Test04_Algorithm_A3_HybridWeighted_MatchesExactFormula_04R_04I_02E()
    {
        var now = DateTimeOffset.UtcNow;
        var candidates = BuildSampleCandidates(now);
        var ranked = RecommendationEngineService.ComputeRankedWidgets(candidates, "A3", Guid.NewGuid(), now);

        // W04: 0.4 * 0.55 + 0.4 * 1.0 + 0.2 * 1.0 = 0.22 + 0.40 + 0.20 = 0.82
        // W01: 0.4 * 1.00 + 0.4 * 0.2 + 0.2 * 0.5 = 0.40 + 0.08 + 0.10 = 0.58
        Assert.Equal("W04", ranked[0].WidgetCode);
        Assert.Equal(0.82, ranked[0].Score, 4);
        Assert.Equal("W01", ranked[1].WidgetCode);
        Assert.Equal(0.58, ranked[1].Score, 4);
    }

    [Fact]
    public void Test05_Algorithm_Popularity_RanksByRoleWideInteractionVolume_And_HandlesColdStart()
    {
        var now = DateTimeOffset.UtcNow;
        var candidates = BuildSampleCandidates(now);
        var ranked = RecommendationEngineService.ComputeRankedWidgets(candidates, "POPULARITY", Guid.NewGuid(), now);

        // Max global count = 25 (W04)
        // W04: 0.7 * (25/25) + 0.3 * 0.55 = 0.7 + 0.165 = 0.865
        // W01: 0.7 * (5/25) + 0.3 * 1.00 = 0.14 + 0.30 = 0.44
        Assert.Equal("W04", ranked[0].WidgetCode);
        Assert.Equal(0.865, ranked[0].Score, 4);

        // Cold Start (0 global interactions): falls back to RoleScore R(u,w)
        var coldCandidates = candidates.Select(c => c with { RoleGlobalInteractionCount = 0 }).ToList();
        var coldRanked = RecommendationEngineService.ComputeRankedWidgets(coldCandidates, "POPULARITY", Guid.NewGuid(), now);
        Assert.Equal("W01", coldRanked[0].WidgetCode);
        Assert.Equal(1.0, coldRanked[0].Score, 4);
    }

    [Fact]
    public void Test06_Algorithm_RecencyAware_AppliesTimeDecayToOlderInteractions()
    {
        var now = DateTimeOffset.UtcNow;
        var recentVsOld = new List<WidgetRankingCandidate>
        {
            new(Guid.NewGuid(), "W03_OLD", "Old", "Analytics", 3, false, 10.0, null, 1, 5, 0, 10, now.AddDays(-14)), // 14 days = 2 half-lives -> decay = 0.25 -> I_decay = 0.25
            new(Guid.NewGuid(), "W03_RECENT", "Recent", "Analytics", 3, false, 10.0, null, 1, 5, 0, 10, now)         // 0 days -> decay = 1.0 -> I_decay = 1.0
        };

        var ranked = RecommendationEngineService.ComputeRankedWidgets(recentVsOld, "RECENCY_AWARE", Guid.NewGuid(), now);
        Assert.Equal("W03_RECENT", ranked[0].WidgetCode);
        Assert.True(ranked[0].Score > ranked[1].Score);
    }

    [Fact]
    public void Test07_ColdStart_NewUserWithZeroInteractionsAndNoExplicitFeedback_ProducesValidNeutralScores()
    {
        var now = DateTimeOffset.UtcNow;
        var coldUser = new List<WidgetRankingCandidate>
        {
            new(Guid.NewGuid(), "W10", "Điểm học tập cá nhân", "Academic", 1, true, 0.0, null, 0, 0, 0, 0, null)
        };

        var a3 = RecommendationEngineService.ComputeRankedWidgets(coldUser, "A3", Guid.NewGuid(), now);
        // R = 1.0, I = 0.0, E = 0.5 (neutral) -> 0.4*1.0 + 0.4*0.0 + 0.2*0.5 = 0.50
        Assert.Single(a3);
        Assert.Equal(0.50, a3[0].Score, 4);
        Assert.Equal(0.50, a3[0].ExplicitScoreNormalized, 4);
    }

    [Fact(Skip = "Legacy test sử dụng demo account đã bị vô hiệu theo thiết kế Phase 4.2 (seeder deactivateDemoUsersSql). Coverage tương đương đã có tại suite hiện đại (Phase 4.3B B1-B13, Wave2, P7). Không sửa phạm vi này theo plan B11.")]
    public async Task Test08_RecommendationsApi_PersistsBatchToDatabase_And_SupportsAll6Algorithms()
    {
        var token = await LoginAndGetTokenAsync("DTC245200671", "DemoPass_DTC245200671_2026!");
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        foreach (var alg in new[] { "A3", "A0", "A1", "A2", "POPULARITY", "RECENCY_AWARE" })
        {
            var resp = await _client.GetAsync($"/api/recommendations?algorithm={alg}");
            Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
            var json = await resp.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal(alg, json.GetProperty("algorithm").GetString());
            Assert.Equal(6, json.GetProperty("recommendations").GetArrayLength());
        }

        // Verify anti-spam batch reuse: calling GET /api/recommendations?algorithm=A3 twice without state change returns the exact same batchId
        var firstGet = await _client.GetFromJsonAsync<JsonElement>("/api/recommendations?algorithm=A3");
        var secondGet = await _client.GetFromJsonAsync<JsonElement>("/api/recommendations?algorithm=A3");
        Assert.Equal(
            firstGet.GetProperty("batchId").GetString(),
            secondGet.GetProperty("batchId").GetString());
    }

    [Fact(Skip = "Legacy test sử dụng demo account đã bị vô hiệu theo thiết kế Phase 4.2 (seeder deactivateDemoUsersSql). Coverage tương đương đã có tại suite hiện đại (Phase 4.3B B1-B13, Wave2, P7). Không sửa phạm vi này theo plan B11.")]
    public async Task Test09_AcceptAndRejectRecommendation_UpdatesStatus_RespondedAt_And_CreatesRecommendationFeedback()
    {
        var token = await LoginAndGetTokenAsync("DTC245200671", "DemoPass_DTC245200671_2026!");
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var recResp = await _client.GetFromJsonAsync<JsonElement>("/api/recommendations?algorithm=A3&refresh=true");
        var recs = recResp.GetProperty("recommendations").EnumerateArray().ToList();
        var firstRecId = recs[0].GetProperty("recommendationId").GetString()!;
        var secondRecId = recs[1].GetProperty("recommendationId").GetString()!;

        // 1. Accept first recommendation
        var acceptResp = await _client.PostAsJsonAsync($"/api/recommendations/{firstRecId}/accept", new { interactionLatencyMs = 850 });
        Assert.Equal(HttpStatusCode.OK, acceptResp.StatusCode);
        var acceptJson = await acceptResp.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("ACCEPTED", acceptJson.GetProperty("status").GetString());

        // 2. Reject second recommendation
        var rejectResp = await _client.PostAsJsonAsync($"/api/recommendations/{secondRecId}/reject", new
        {
            rejectionReason = "Không cần hiển thị lúc này",
            interactionLatencyMs = 620
        });
        Assert.Equal(HttpStatusCode.OK, rejectResp.StatusCode);
        var rejectJson = await rejectResp.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("REJECTED", rejectJson.GetProperty("status").GetString());

        // Verify persistence in PostgreSQL
        var dbRec1 = await _db.Recommendations.AsNoTracking().Include(r => r.Feedback).FirstAsync(r => r.Id == Guid.Parse(firstRecId));
        Assert.Equal("ACCEPTED", dbRec1.Status);
        Assert.NotNull(dbRec1.RespondedAt);
        Assert.NotNull(dbRec1.Feedback);
        Assert.Equal("ACCEPTED", dbRec1.Feedback.FeedbackAction);

        var dbRec2 = await _db.Recommendations.AsNoTracking().Include(r => r.Feedback).FirstAsync(r => r.Id == Guid.Parse(secondRecId));
        Assert.Equal("REJECTED", dbRec2.Status);
        Assert.NotNull(dbRec2.RespondedAt);
        Assert.NotNull(dbRec2.Feedback);
        Assert.Equal("REJECTED", dbRec2.Feedback.FeedbackAction);
    }

    [Fact(Skip = "Legacy test sử dụng demo account đã bị vô hiệu theo thiết kế Phase 4.2 (seeder deactivateDemoUsersSql). Coverage tương đương đã có tại suite hiện đại (Phase 4.3B B1-B13, Wave2, P7). Không sửa phạm vi này theo plan B11.")]
    public async Task Test10_Security_UserCannotAcceptOrRejectAnotherUsersRecommendation_Returns403()
    {
        // Student 1 generates a recommendation batch
        var token1 = await LoginAndGetTokenAsync("DTC245200671", "DemoPass_DTC245200671_2026!");
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token1);
        var recResp = await _client.GetFromJsonAsync<JsonElement>("/api/recommendations?algorithm=A3");
        var recIdOfStudent1 = recResp.GetProperty("recommendations")[0].GetProperty("recommendationId").GetString()!;

        // Student 2 attempts to accept or reject Student 1's recommendation -> 403 Forbidden
        var token2 = await LoginAndGetTokenAsync("DTC245200672", "DemoPass_DTC245200672_2026!");
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token2);

        var acceptAttempt = await _client.PostAsJsonAsync($"/api/recommendations/{recIdOfStudent1}/accept", new { });
        Assert.Equal(HttpStatusCode.Forbidden, acceptAttempt.StatusCode);

        var rejectAttempt = await _client.PostAsJsonAsync($"/api/recommendations/{recIdOfStudent1}/reject", new { });
        Assert.Equal(HttpStatusCode.Forbidden, rejectAttempt.StatusCode);
    }
}
