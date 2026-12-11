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
/// Phase 4.3B – Batch B7 (ESC-07, ESC-14): metrics server-side cho SubmitResult.
/// DurationMs/InteractionCount/RecommendationAcceptedCount/IsCompleted do server tính từ dữ liệu thật;
/// submit không có server StartedAt → 409; nộp task của vai trò khác → 404 (ESC-14).
/// Runs strictly against isolated test DB (adaptive_dashboard_test_isolated).
/// </summary>
public class Phase43B7ServerMetricsTests : IAsyncLifetime
{
    private const string TestJwtKey = TestInfrastructureFixtureHelper.TestOnlyJwtKey;
    private const string TestIssuer = "AdaptiveDashboardResearch.Api";
    private const string TestAudience = "AdaptiveDashboardResearch.Client";

    private readonly string _isolatedConnectionString;
    private WebApplication? _app;
    private HttpClient? _client;
    private IServiceScope? _scope;
    private ApplicationDbContext? _db;

    public Phase43B7ServerMetricsTests()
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
        // Phase 4.3B (Batch B2): this suite tests server metrics — remove the LEARNING gate wait
        // so the D2 flow can freeze immediately (B2's own tests cover the gate).
        builder.Configuration["ExperimentSettings:MinLearningSeconds"] = "0";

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
        var password = $"B7Metr!{suffix}9";

        var hasher = _scope!.ServiceProvider.GetRequiredService<IPasswordHasher<ApplicationUser>>();
        var user = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            UserName = userName,
            NormalizedUserName = userName.ToUpperInvariant(),
            Email = email,
            NormalizedEmail = email.ToUpperInvariant(),
            EmailConfirmed = true,
            FullName = $"B7 Test {roleCode} {suffix}",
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
    // BATCH B7 (ESC-07 / ESC-14): server-side metrics for SubmitResult
    // =========================================================================

    [Fact]
    public async Task B7_01_SubmitWithoutStartTask_Returns409()
    {
        var (_, token) = await CreateAndLoginTestUserAsync(
            DatabaseSeeder.StudentRoleId,
            RoleCodes.Student,
            "b7_01_stu");

        var startRes = await _client!.SendAsync(AuthRequest(HttpMethod.Post, "/api/experiments/sessions", token, new { }));
        Assert.Equal(HttpStatusCode.OK, startRes.StatusCode);
        var startJson = await startRes.Content.ReadFromJsonAsync<JsonElement>();
        string sessionId = startJson.GetProperty("sessionId").GetString()!;
        string firstCond = startJson.GetProperty("assignedMode").GetString()!;

        if (ExperimentControlService.IsD2Condition(firstCond))
        {
            var freezeRes = await _client!.SendAsync(AuthRequest(
                HttpMethod.Post, $"/api/experiments/sessions/{sessionId}/d2-stage/freeze", token));
            Assert.Equal(HttpStatusCode.OK, freezeRes.StatusCode);
        }

        // Submit WITHOUT calling StartTask -> 409 (server StartedAt missing, no client fallback)
        var submitRes = await _client!.SendAsync(AuthRequest(HttpMethod.Post, "/api/experiments/results", token, new
        {
            sessionId,
            taskCode = "STU-T1",
            dashboardCondition = firstCond,
            durationMs = 99999,
            clickCount = 5,
            isCompleted = true,
            submittedAnswer = "IT004"
        }));
        Assert.Equal(HttpStatusCode.Conflict, submitRes.StatusCode);
    }

    [Fact]
    public async Task B7_02_ServerComputedMetrics_InteractionCount_And_AcceptedCount()
    {
        var (userId, token) = await CreateAndLoginTestUserAsync(
            DatabaseSeeder.StudentRoleId,
            RoleCodes.Student,
            "b7_02_stu");

        // Controlled session at D2_OFF (B13: feed is D2-only — provision deterministically)
        Guid sessionGuid = await ProvisionD2OffSessionAsync(userId, "B7C02");
        string sessionId = sessionGuid.ToString();
        string firstCond = ExperimentConditions.D2Off;

        // Freeze required before task submission at D2 (host sets MinLearningSeconds=0)
        var freezeRes = await _client!.SendAsync(AuthRequest(
            HttpMethod.Post, $"/api/experiments/sessions/{sessionId}/d2-stage/freeze", token));
        Assert.Equal(HttpStatusCode.OK, freezeRes.StatusCode);

        // Accept one recommendation inside the session (B5 links the feedback to the session)
        var feedRes = await _client!.SendAsync(AuthRequest(
            HttpMethod.Get, "/api/recommendations?refresh=true", token));
        Assert.Equal(HttpStatusCode.OK, feedRes.StatusCode);
        var feedJson = await feedRes.Content.ReadFromJsonAsync<JsonElement>();
        string recId = feedJson.GetProperty("recommendations")[0].GetProperty("recommendationId").GetString()!;
        var acceptRes = await _client!.SendAsync(AuthRequest(
            HttpMethod.Post, $"/api/recommendations/{recId}/accept", token, new { }));
        Assert.Equal(HttpStatusCode.OK, acceptRes.StatusCode);

        var stuTask = await _db!.ExperimentTasks.AsNoTracking()
            .FirstAsync(t => t.TaskCode == "STU-T1" && t.RoleId == DatabaseSeeder.StudentRoleId);

        // StartTask -> server records StartedAt
        var startTaskRes = await _client!.SendAsync(AuthRequest(
            HttpMethod.Post, $"/api/experiments/sessions/{sessionId}/tasks/STU-T1/start", token,
            new { dashboardCondition = firstCond }));
        Assert.Equal(HttpStatusCode.OK, startTaskRes.StatusCode);

        // Seed 2 real interactions linked to the session + task (after StartedAt)
        for (int seq = 1; seq <= 2; seq++)
        {
            var interRes = await _client!.SendAsync(AuthRequest(HttpMethod.Post, "/api/interactions", token, new
            {
                sessionId = Guid.NewGuid().ToString(),
                actionType = "CLICK",
                widgetCode = "W11",
                dashboardMode = "D2",
                clientSequence = seq,
                experimentTaskId = stuTask.Id.ToString(),
                occurredAt = DateTimeOffset.UtcNow.ToString("o")
            }));
            Assert.Equal(HttpStatusCode.OK, interRes.StatusCode);
        }

        // Submit with FORGED client metrics -> server must ignore them and compute real values
        var submitRes = await _client!.SendAsync(AuthRequest(HttpMethod.Post, "/api/experiments/results", token, new
        {
            sessionId,
            taskCode = "STU-T1",
            dashboardCondition = firstCond,
            durationMs = 1,
            clickCount = 99,
            recommendationAcceptedCount = 77,
            isCompleted = false,
            isSuccessful = true,
            submittedAnswer = "IT004"
        }));
        Assert.Equal(HttpStatusCode.OK, submitRes.StatusCode);

        var stored = await _db.ExperimentResults.AsNoTracking().FirstAsync(r =>
            r.ExperimentSessionId == sessionGuid &&
            r.ExperimentTaskId == stuTask.Id &&
            r.DashboardCondition == firstCond);

        Assert.Equal(2, stored.InteractionCount);               // server counted real events
        Assert.Equal(1, stored.RecommendationAcceptedCount);    // server counted session accepts
        Assert.True(stored.IsCompleted);                        // submit action = completed
        Assert.True(stored.DurationMs >= 0);
        Assert.Equal(99, stored.ClickCount);                    // ClickCount kept as client telemetry only
    }

    [Fact]
    public async Task B7_03_SubmitTaskOfAnotherRole_Returns404()
    {
        var (_, token) = await CreateAndLoginTestUserAsync(
            DatabaseSeeder.StudentRoleId,
            RoleCodes.Student,
            "b7_03_stu");

        var startRes = await _client!.SendAsync(AuthRequest(HttpMethod.Post, "/api/experiments/sessions", token, new { }));
        Assert.Equal(HttpStatusCode.OK, startRes.StatusCode);
        var startJson = await startRes.Content.ReadFromJsonAsync<JsonElement>();
        string sessionId = startJson.GetProperty("sessionId").GetString()!;
        string firstCond = startJson.GetProperty("assignedMode").GetString()!;

        // ESC-14: submitting a LEADERSHIP task from a STUDENT session MUST return 404
        var submitRes = await _client!.SendAsync(AuthRequest(HttpMethod.Post, "/api/experiments/results", token, new
        {
            sessionId,
            taskCode = "LEA-T1",
            dashboardCondition = firstCond,
            durationMs = 5000,
            isCompleted = true,
            submittedAnswer = "12"
        }));
        Assert.Equal(HttpStatusCode.NotFound, submitRes.StatusCode);
    }
}
