using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using AdaptiveDashboard.Backend.Controllers;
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

/// <summary>
/// Phase 4.3B – Batch B5 (ESC-05): session linkage hoàn chỉnh —
/// recommendation sinh/đọc trong phiên đều gắn ExperimentSessionId (kể cả reuse batch),
/// feedback do Accept tạo được gắn SessionId, GetMetrics?phase= không thiếu dữ liệu phiên.
/// Runs strictly against isolated test DB (adaptive_dashboard_test_isolated) with
/// 100% PRODUCTION DEFAULT ExperimentSettings:EnforceControlledProtocol = true.
/// </summary>
public class Phase43B5SessionLinkageTests : IAsyncLifetime
{
    private const string TestJwtKey = TestInfrastructureFixtureHelper.TestOnlyJwtKey;
    private const string TestIssuer = "AdaptiveDashboardResearch.Api";
    private const string TestAudience = "AdaptiveDashboardResearch.Client";

    private readonly string _isolatedConnectionString;
    private WebApplication? _app;
    private HttpClient? _client;
    private IServiceScope? _scope;
    private ApplicationDbContext? _db;

    public Phase43B5SessionLinkageTests()
    {
        _isolatedConnectionString = TestInfrastructureFixtureHelper.ResolveIsolatedTestConnectionStringOrThrow();
    }

    public async Task InitializeAsync()
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");

        builder.Configuration["Jwt:Key"] = TestJwtKey;
        builder.Configuration["Jwt:Issuer"] = TestIssuer;
        builder.Configuration["Jwt:Audience"] = TestAudience;
        builder.Configuration["Jwt:ExpireMinutes"] = "480";
        // Production default: EnforceControlledProtocol = true (not overridden to false!)
        builder.Configuration["ExperimentSettings:ActivePhase"] = "PILOT";

        builder.Services.AddDbContext<ApplicationDbContext>(options =>
            options.UseNpgsql(_isolatedConnectionString));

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
            options.Events = TestInfrastructureFixtureHelper.CreateProductionParityJwtEvents();
        });

        builder.Services.AddAuthorization();
        builder.Services.AddControllers()
            .AddApplicationPart(typeof(ExperimentsController).Assembly);

        builder.Services.AddScoped<AdaptiveDashboardDomainService>();
        builder.Services.AddScoped<RecommendationEngineService>();
        builder.Services.AddScoped<IPasswordHasher<ApplicationUser>, PasswordHasher<ApplicationUser>>();
        builder.Services.AddSingleton<IEmailService, NoOpEmailService>();

        _app = builder.Build();
        _app.UseAuthentication();
        _app.UseAuthorization();
        _app.MapControllers();
        await _app.StartAsync();

        var address = _app.Services.GetRequiredService<IServer>()
            .Features.Get<IServerAddressesFeature>()!.Addresses.First();
        _client = new HttpClient { BaseAddress = new Uri(address) };
        _scope = _app.Services.CreateScope();
        _db = _scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
    }

    public async Task DisposeAsync()
    {
        _client?.Dispose();
        _scope?.Dispose();
        if (_app != null)
        {
            await _app.StopAsync();
            await _app.DisposeAsync();
        }
    }

    private async Task<(Guid UserId, string Token)> CreateAndLoginTestUserAsync(Guid roleId, string roleCode, string prefix)
    {
        var db = _db!;
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var userName = $"{prefix}_{suffix}";
        var email = $"{userName.ToLowerInvariant()}@test.local";
        var password = $"B5Link!{suffix}9";

        var hasher = _scope!.ServiceProvider.GetRequiredService<IPasswordHasher<ApplicationUser>>();
        var user = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            UserName = userName,
            NormalizedUserName = userName.ToUpperInvariant(),
            Email = email,
            NormalizedEmail = email.ToUpperInvariant(),
            EmailConfirmed = true,
            FullName = $"B5 Test {roleCode} {suffix}",
            AccountStatus = AccountStatuses.Active,
            SecurityStamp = Guid.NewGuid().ToString(),
            ConcurrencyStamp = Guid.NewGuid().ToString(),
            CreatedAt = DateTimeOffset.UtcNow,
            UpdatedAt = DateTimeOffset.UtcNow,
            ResearchConsent = true,
            ResearchConsentAt = DateTimeOffset.UtcNow,
            ActiveRoleId = null
        };
        user.PasswordHash = hasher.HashPassword(user, password);

        db.Users.Add(user);
        await db.SaveChangesAsync();

        db.UserRoles.Add(new ApplicationUserRole
        {
            UserId = user.Id,
            RoleId = roleId,
            AssignedAt = DateTimeOffset.UtcNow
        });
        await db.SaveChangesAsync();

        user.ActiveRoleId = roleId;
        await db.SaveChangesAsync();

        var loginResp = await _client!.PostAsJsonAsync("/api/auth/login", new
        {
            usernameOrEmail = userName,
            password
        });
        Assert.Equal(HttpStatusCode.OK, loginResp.StatusCode);
        var loginJson = await loginResp.Content.ReadFromJsonAsync<JsonElement>();
        var token = loginJson.TryGetProperty("token", out var tProp)
            ? tProp.GetString()!
            : loginJson.GetProperty("accessToken").GetString()!;
        return (user.Id, token);
    }

    private static HttpRequestMessage AuthRequest(HttpMethod method, string url, string token, object? body = null)
    {
        var req = new HttpRequestMessage(method, url);
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        if (body != null)
        {
            req.Content = JsonContent.Create(body);
        }
        return req;
    }

    /// <summary>
    /// Phase 4.3B (Batch B13): provision a controlled IN_PROGRESS session at D2_OFF directly —
    /// deterministic (independent of the 12-block rotation) and GET-feed-visible (D2-only feed).
    /// </summary>
    private async Task<Guid> ProvisionD2OffSessionAsync(Guid userId, string prefix)
    {
        var db = _db!;
        var now = DateTimeOffset.UtcNow;
        var participantCode = $"{prefix}-{Guid.NewGuid():N}"[..24];

        db.ExperimentSubjectMappings.Add(new ExperimentSubjectMapping
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            ParticipantCode = participantCode,
            ConsentVerified = true,
            CreatedAt = now
        });
        await db.SaveChangesAsync();

        var session = new ExperimentSession
        {
            Id = Guid.NewGuid(),
            ParticipantCode = participantCode,
            RoleId = DatabaseSeeder.StudentRoleId,
            ConditionOrder = "D0->D1->D2_OFF->D2_ON",
            CurrentCondition = ExperimentConditions.D2Off,
            ExperimentPhase = ExperimentPhases.Pilot,
            ShowExplanations = false,
            ModelEvaluated = RecommendationModels.HybridWeightedRanking,
            AlgorithmVersion = "A3-HYBRID_WEIGHTED",
            D2Stage = ExperimentD2Stages.Learning,
            D2ExplanationOrder = D2ExplanationOrders.OffFirst,
            Status = ExperimentSessionStatuses.InProgress,
            StartedAt = now
        };
        db.ExperimentSessions.Add(session);
        await db.SaveChangesAsync();
        return session.Id;
    }

    // =========================================================================
    // BATCH B5 (ESC-05): Session linkage for recommendations & feedbacks
    // =========================================================================

    [Fact]
    public async Task B5_01_PreviewInSession_CreatesRecommendationsLinkedToSession()
    {
        var (userId, token) = await CreateAndLoginTestUserAsync(
            DatabaseSeeder.StudentRoleId,
            RoleCodes.Student,
            "b5_01_stu");

        // Phase 4.3 Pre-Pilot Patch (GAP-P1-04): Preview is strictly D2-only, so provision
        // a deterministic D2_OFF controlled session.
        Guid sessionId = await ProvisionD2OffSessionAsync(userId, "B5C01");

        // Phase 1.5 Cold-Start Rule: seed >= 2 meaningful interactions so the engine
        // may generate a batch for the preview (fresh users stay on the D1 baseline).
        var seedWidgetCode = await (from p in _db!.WidgetRolePermissions
                                    join w in _db.Widgets on p.WidgetId equals w.Id
                                    where p.RoleId == DatabaseSeeder.StudentRoleId && p.IsAllowed && w.Status == WidgetStatuses.Active
                                    orderby p.RolePriorityOrder
                                    select w.Code).FirstAsync();
        for (int seq = 1; seq <= 2; seq++)
        {
            var seedRes = await _client!.SendAsync(AuthRequest(HttpMethod.Post, "/api/interactions", token, new
            {
                widgetCode = seedWidgetCode,
                actionType = "CLICK",
                sessionId = Guid.NewGuid().ToString(),
                clientSequence = seq,
                dashboardMode = "D2",
                occurredAt = DateTimeOffset.UtcNow.ToString("o")
            }));
            Assert.Equal(HttpStatusCode.OK, seedRes.StatusCode);
        }

        var previewRes = await _client!.SendAsync(AuthRequest(
            HttpMethod.Post, "/api/recommendations/preview", token, new { }));
        Assert.Equal(HttpStatusCode.OK, previewRes.StatusCode);

        var rows = await _db!.Recommendations.AsNoTracking()
            .Where(r => r.UserId == userId)
            .ToListAsync();
        Assert.NotEmpty(rows);
        Assert.All(rows, r => Assert.Equal(sessionId, r.ExperimentSessionId));
    }

    [Fact]
    public async Task B5_02_BatchReuse_BackfillsSessionLinkage_WhenReadInsideSession()
    {
        var (userId, token) = await CreateAndLoginTestUserAsync(
            DatabaseSeeder.StudentRoleId,
            RoleCodes.Student,
            "b5_02_stu");

        // 1. Generate a batch OUTSIDE any session -> rows must start unlinked (NULL = ngoài phase)
        var outsideRes = await _client!.SendAsync(AuthRequest(
            HttpMethod.Get, "/api/recommendations?refresh=true", token));
        Assert.Equal(HttpStatusCode.OK, outsideRes.StatusCode);

        var outsideRows = await _db!.Recommendations.AsNoTracking()
            .Where(r => r.UserId == userId)
            .ToListAsync();
        Assert.NotEmpty(outsideRows);
        Assert.All(outsideRows, r => Assert.Null(r.ExperimentSessionId));

        // 2. Controlled session at D2_OFF (B13: feed is D2-only — provision deterministically)
        // and read the SAME batch (no refresh, no new signals)
        Guid sessionId = await ProvisionD2OffSessionAsync(userId, "B5C02");

        var insideRes = await _client!.SendAsync(AuthRequest(
            HttpMethod.Get, "/api/recommendations", token));
        Assert.Equal(HttpStatusCode.OK, insideRes.StatusCode);

        // 3. Reused batch must have been backfilled with the active session id
        var linkedRows = await _db.Recommendations.AsNoTracking()
            .Where(r => r.UserId == userId)
            .ToListAsync();
        Assert.NotEmpty(linkedRows);
        Assert.All(linkedRows, r => Assert.Equal(sessionId, r.ExperimentSessionId));
    }

    [Fact]
    public async Task B5_03_AcceptFeedback_LinkedToActiveSession()
    {
        var (userId, token) = await CreateAndLoginTestUserAsync(
            DatabaseSeeder.StudentRoleId,
            RoleCodes.Student,
            "b5_03_stu");

        // Controlled session at D2_OFF (B13: feed is D2-only — provision deterministically)
        Guid sessionId = await ProvisionD2OffSessionAsync(userId, "B5C03");

        var feedRes = await _client!.SendAsync(AuthRequest(
            HttpMethod.Get, "/api/recommendations?refresh=true", token));
        Assert.Equal(HttpStatusCode.OK, feedRes.StatusCode);
        var feedJson = await feedRes.Content.ReadFromJsonAsync<JsonElement>();
        string recId = feedJson.GetProperty("recommendations")[0].GetProperty("recommendationId").GetString()!;

        var acceptRes = await _client!.SendAsync(AuthRequest(
            HttpMethod.Post, $"/api/recommendations/{recId}/accept", token, new { }));
        Assert.Equal(HttpStatusCode.OK, acceptRes.StatusCode);

        var feedback = await _db!.RecommendationFeedbacks.AsNoTracking()
            .FirstAsync(f => f.RecommendationId == Guid.Parse(recId));
        Assert.Equal(RecommendationFeedbackActions.Accepted, feedback.FeedbackAction);
        Assert.Equal(sessionId, feedback.SessionId);
    }

    [Fact]
    public async Task B5_04_GetMetricsPhasePilot_CountsSessionRecommendations()
    {
        var (userId, token) = await CreateAndLoginTestUserAsync(
            DatabaseSeeder.StudentRoleId,
            RoleCodes.Student,
            "b5_04_stu");

        // Controlled session at D2_OFF (B13: feed is D2-only — provision deterministically)
        await ProvisionD2OffSessionAsync(userId, "B5C04");

        // Generate a session-linked batch inside the session
        var feedRes = await _client!.SendAsync(AuthRequest(
            HttpMethod.Get, "/api/recommendations?refresh=true", token));
        Assert.Equal(HttpStatusCode.OK, feedRes.StatusCode);
        var feedJson = await feedRes.Content.ReadFromJsonAsync<JsonElement>();
        Assert.NotEmpty(feedJson.GetProperty("recommendations").EnumerateArray().ToList());

        // Metrics is LEADERSHIP/ADMIN-only — use a researcher account to read global stats
        var (_, leaderToken) = await CreateAndLoginTestUserAsync(
            DatabaseSeeder.LeadershipRoleId,
            RoleCodes.Leadership,
            "b5_04_lead");

        // Metrics with ?phase=PILOT&includeIncomplete=true must count the IN_PROGRESS session-linked recommendations
        var metricsRes = await _client!.SendAsync(AuthRequest(
            HttpMethod.Get, "/api/experiments/metrics?format=json&phase=PILOT&includeIncomplete=true", leaderToken));
        Assert.Equal(HttpStatusCode.OK, metricsRes.StatusCode);
        var metricsJson = await metricsRes.Content.ReadFromJsonAsync<JsonElement>();
        var recStats = metricsJson.GetProperty("summary").GetProperty("recommendationStats");
        Assert.True(recStats.GetProperty("totalRecommendations").GetInt32() > 0);

        var a3Group = recStats.GetProperty("byAlgorithm").EnumerateArray()
            .FirstOrDefault(g => g.GetProperty("algorithmVersion").GetString() == "A3-HYBRID_WEIGHTED");
        Assert.NotEqual(JsonValueKind.Undefined, a3Group.ValueKind);
        Assert.True(a3Group.GetProperty("totalCount").GetInt32() > 0);
    }
}
