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
/// Phase 4.3B – Batch B2 (ESC-04 / M-5): D2 LEARNING phase gate.
/// Freeze chỉ được phép khi: (1) điều kiện hiện hành là D2, (2) D2Stage == LEARNING,
/// (3) đã qua MinLearningSeconds (mặc định 180) kể từ khi vào D2.
/// Host giữ nguyên mặc định production (180s); test dùng DB provisioning trực tiếp + backdate
/// D2LearningStartedAt để kiểm chứng deterministic, không chờ 3 phút thật.
/// Runs strictly against isolated test DB (adaptive_dashboard_test_isolated).
/// </summary>
public class Phase43B2D2LearningTests : IAsyncLifetime
{
    private const string TestJwtKey = TestInfrastructureFixtureHelper.TestOnlyJwtKey;
    private const string TestIssuer = "AdaptiveDashboardResearch.Api";
    private const string TestAudience = "AdaptiveDashboardResearch.Client";

    private readonly string _isolatedConnectionString;
    private WebApplication? _app;
    private HttpClient? _client;
    private IServiceScope? _scope;
    private ApplicationDbContext? _db;

    public Phase43B2D2LearningTests()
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
        // INTENTIONAL: keep the production-default MinLearningSeconds (180) — this suite tests
        // the LEARNING gate itself.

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
        var password = $"B2Learn!{suffix}9";

        var hasher = _scope!.ServiceProvider.GetRequiredService<IPasswordHasher<ApplicationUser>>();
        var user = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            UserName = userName,
            NormalizedUserName = userName.ToUpperInvariant(),
            Email = email,
            NormalizedEmail = email.ToUpperInvariant(),
            EmailConfirmed = true,
            FullName = $"B2 Test {roleCode} {suffix}",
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

    private async Task<Guid> ProvisionSessionAsync(
        Guid userId,
        string prefix,
        string conditionOrder,
        string currentCondition,
        DateTimeOffset? d2LearningStartedAt = null)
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
            ConditionOrder = conditionOrder,
            CurrentCondition = currentCondition,
            ExperimentPhase = ExperimentPhases.Pilot,
            ShowExplanations = true,
            ModelEvaluated = RecommendationModels.HybridWeightedRanking,
            AlgorithmVersion = "A3-HYBRID_WEIGHTED",
            D2Stage = ExperimentD2Stages.Learning,
            D2LearningStartedAt = d2LearningStartedAt,
            D2ExplanationOrder = D2ExplanationOrders.OffFirst,
            Status = ExperimentSessionStatuses.InProgress,
            StartedAt = now
        };
        db.ExperimentSessions.Add(session);
        await db.SaveChangesAsync();
        return session.Id;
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

    private static object BuildSurveyPayload(string condition) => new
    {
        evaluatedCondition = condition,
        sus = new { q1 = 4, q2 = 2, q3 = 4, q4 = 2, q5 = 4, q6 = 2, q7 = 4, q8 = 2, q9 = 4, q10 = 2 },
        nasaTlx = new { mentalDemand = 30, physicalDemand = 20, temporalDemand = 25, performance = 20, effort = 30, frustration = 15 },
        trust = new { q1 = 4, q2 = 4, q3 = 5, q4 = 4, q5 = 4 },
        generalComment = $"B2 test survey for {condition}"
    };

    // =========================================================================
    // BATCH B2 (ESC-04 / M-5): D2 LEARNING phase gate
    // =========================================================================

    [Fact]
    public async Task B2_01_FreezeAtNonD2Condition_Returns409()
    {
        var (userId, token) = await CreateAndLoginTestUserAsync(
            DatabaseSeeder.StudentRoleId, RoleCodes.Student, "b2_01_stu");
        var sessionId = await ProvisionSessionAsync(
            userId, "B2C01", "D1->D2_OFF->D2_ON->D0", "D1");

        var freezeRes = await _client!.SendAsync(AuthRequest(
            HttpMethod.Post, $"/api/experiments/sessions/{sessionId}/d2-stage/freeze", token));
        Assert.Equal(HttpStatusCode.Conflict, freezeRes.StatusCode);

        var session = await _db!.ExperimentSessions.AsNoTracking().FirstAsync(s => s.Id == sessionId);
        Assert.Equal(ExperimentD2Stages.Learning, session.D2Stage);
        Assert.False(session.IsProfileFrozen);
    }

    [Fact]
    public async Task B2_02_FreezeBeforeMinLearningSeconds_Returns409()
    {
        var (userId, token) = await CreateAndLoginTestUserAsync(
            DatabaseSeeder.StudentRoleId, RoleCodes.Student, "b2_02_stu");
        var sessionId = await ProvisionSessionAsync(
            userId, "B2C02", "D1->D2_OFF->D2_ON->D0", "D2_OFF",
            d2LearningStartedAt: DateTimeOffset.UtcNow); // learning clock just started

        var freezeRes = await _client!.SendAsync(AuthRequest(
            HttpMethod.Post, $"/api/experiments/sessions/{sessionId}/d2-stage/freeze", token));
        Assert.Equal(HttpStatusCode.Conflict, freezeRes.StatusCode);
        var freezeJson = await freezeRes.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(freezeJson.GetProperty("remainingSeconds").GetInt32() > 0);

        var session = await _db!.ExperimentSessions.AsNoTracking().FirstAsync(s => s.Id == sessionId);
        Assert.Equal(ExperimentD2Stages.Learning, session.D2Stage);
        Assert.False(session.IsProfileFrozen);
    }

    [Fact]
    public async Task B2_03_FreezeAfterMinLearningSeconds_Succeeds_ThenDoubleFreeze409()
    {
        var (userId, token) = await CreateAndLoginTestUserAsync(
            DatabaseSeeder.StudentRoleId, RoleCodes.Student, "b2_03_stu");
        var sessionId = await ProvisionSessionAsync(
            userId, "B2C03", "D1->D2_OFF->D2_ON->D0", "D2_OFF",
            d2LearningStartedAt: DateTimeOffset.UtcNow.AddSeconds(-200)); // learning clock already elapsed

        var freezeRes = await _client!.SendAsync(AuthRequest(
            HttpMethod.Post, $"/api/experiments/sessions/{sessionId}/d2-stage/freeze", token));
        Assert.Equal(HttpStatusCode.OK, freezeRes.StatusCode);
        var freezeJson = await freezeRes.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("EVALUATION", freezeJson.GetProperty("d2Stage").GetString());
        Assert.True(freezeJson.GetProperty("isProfileFrozen").GetBoolean());

        var session = await _db!.ExperimentSessions.AsNoTracking().FirstAsync(s => s.Id == sessionId);
        Assert.True(session.IsProfileFrozen);
        Assert.Equal(ExperimentD2Stages.Evaluation, session.D2Stage);
        Assert.NotNull(session.ProfileFrozenAt);

        // Second freeze is a no-op 409 (already EVALUATION)
        var doubleFreeze = await _client!.SendAsync(AuthRequest(
            HttpMethod.Post, $"/api/experiments/sessions/{sessionId}/d2-stage/freeze", token));
        Assert.Equal(HttpStatusCode.Conflict, doubleFreeze.StatusCode);
    }

    [Fact]
    public async Task B2_04_AdvanceIntoFirstD2_SetsLearningStage_AndClock()
    {
        var (userId, token) = await CreateAndLoginTestUserAsync(
            DatabaseSeeder.StudentRoleId, RoleCodes.Student, "b2_04_stu");
        var sessionId = await ProvisionSessionAsync(
            userId, "B2C04", "D1->D2_OFF->D2_ON->D0", "D1");

        var tasksRes = await _client!.SendAsync(AuthRequest(HttpMethod.Get, "/api/experiments/tasks", token));
        Assert.Equal(HttpStatusCode.OK, tasksRes.StatusCode);
        var tasksJson = await tasksRes.Content.ReadFromJsonAsync<JsonElement>();
        var taskCodes = tasksJson.EnumerateArray().Select(t => t.GetProperty("taskCode").GetString()!).ToList();
        Assert.NotEmpty(taskCodes);

        // Complete all D1 tasks + survey so the session can advance
        foreach (var tc in taskCodes)
        {
            var startTaskRes = await _client!.SendAsync(AuthRequest(
                HttpMethod.Post, $"/api/experiments/sessions/{sessionId}/tasks/{tc}/start", token,
                new { dashboardCondition = "D1" }));
            Assert.Equal(HttpStatusCode.OK, startTaskRes.StatusCode);

            var taskRes = await _client!.SendAsync(AuthRequest(HttpMethod.Post, "/api/experiments/results", token, new
            {
                sessionId = sessionId.ToString(),
                taskCode = tc,
                dashboardCondition = "D1",
                durationMs = 5000,
                clickCount = 3,
                isCompleted = true,
                submittedAnswer = "IT004"
            }));
            Assert.Equal(HttpStatusCode.OK, taskRes.StatusCode);
        }

        var surveyRes = await _client!.SendAsync(AuthRequest(
            HttpMethod.Post, $"/api/experiments/sessions/{sessionId}/survey", token, BuildSurveyPayload("D1")));
        Assert.Equal(HttpStatusCode.OK, surveyRes.StatusCode);

        var advRes = await _client!.SendAsync(AuthRequest(
            HttpMethod.Post, $"/api/experiments/sessions/{sessionId}/advance-condition", token));
        Assert.Equal(HttpStatusCode.OK, advRes.StatusCode);
        var advJson = await advRes.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("D2_OFF", advJson.GetProperty("currentCondition").GetString());

        var session = await _db!.ExperimentSessions.AsNoTracking().FirstAsync(s => s.Id == sessionId);
        Assert.Equal("D2_OFF", session.CurrentCondition);
        Assert.Equal(ExperimentD2Stages.Learning, session.D2Stage);
        Assert.False(session.IsProfileFrozen);
        // LEARNING clock started when entering the first D2 condition
        Assert.NotNull(session.D2LearningStartedAt);
        Assert.True(session.D2LearningStartedAt <= DateTimeOffset.UtcNow);
    }

    // =========================================================================
    // LEGACY SESSION COMPATIBILITY (Phase 4.3B — pre-migration-005 NULL clock)
    // =========================================================================

    [Fact]
    public async Task B2_05_LegacyNullTimestamp_FirstFreeze_PersistsClockAndReturns409_WithoutEarlyFreeze()
    {
        var (userId, token) = await CreateAndLoginTestUserAsync(
            DatabaseSeeder.StudentRoleId, RoleCodes.Student, "b2_05_stu");
        // Mirrors legacy IN_PROGRESS rows created before migration 005: D0->D1->D2 at D2, LEARNING, NULL clock.
        var sessionId = await ProvisionSessionAsync(
            userId, "B2C05", "D0->D1->D2", "D2", d2LearningStartedAt: null);

        var beforeUtc = DateTimeOffset.UtcNow;
        var firstFreezeRes = await _client!.SendAsync(AuthRequest(
            HttpMethod.Post, $"/api/experiments/sessions/{sessionId}/d2-stage/freeze", token));
        var afterUtc = DateTimeOffset.UtcNow;

        Assert.Equal(HttpStatusCode.Conflict, firstFreezeRes.StatusCode);
        var firstJson = await firstFreezeRes.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(ExperimentD2Stages.Learning, firstJson.GetProperty("d2Stage").GetString());
        Assert.Equal(180, firstJson.GetProperty("minLearningSeconds").GetInt32());
        Assert.True(firstJson.GetProperty("remainingSeconds").GetInt32() > 0);

        var afterFirst = await _db!.ExperimentSessions.AsNoTracking().FirstAsync(s => s.Id == sessionId);
        Assert.NotNull(afterFirst.D2LearningStartedAt);
        Assert.InRange(afterFirst.D2LearningStartedAt!.Value, beforeUtc.AddSeconds(-1), afterUtc.AddSeconds(1));
        Assert.Equal(ExperimentD2Stages.Learning, afterFirst.D2Stage);
        Assert.False(afterFirst.IsProfileFrozen);
        Assert.Null(afterFirst.ProfileFrozenAt);

        // Survey status must now expose the persisted learning clock for the UI countdown.
        var statusRes = await _client.SendAsync(AuthRequest(
            HttpMethod.Get, "/api/experiments/sessions/me/survey-status", token));
        Assert.Equal(HttpStatusCode.OK, statusRes.StatusCode);
        var statusJson = await statusRes.Content.ReadFromJsonAsync<JsonElement>();
        var exposedClockStr = statusJson.GetProperty("d2LearningStartedAt").GetString();
        Assert.False(string.IsNullOrWhiteSpace(exposedClockStr));
        Assert.Equal(afterFirst.D2LearningStartedAt.Value, DateTimeOffset.Parse(exposedClockStr!));

        // Second freeze attempt before 180s still returns 409 and MUST NOT overwrite the persisted timestamp.
        await Task.Delay(50);
        var secondFreezeRes = await _client.SendAsync(AuthRequest(
            HttpMethod.Post, $"/api/experiments/sessions/{sessionId}/d2-stage/freeze", token));
        Assert.Equal(HttpStatusCode.Conflict, secondFreezeRes.StatusCode);

        var afterSecond = await _db.ExperimentSessions.AsNoTracking().FirstAsync(s => s.Id == sessionId);
        Assert.Equal(afterFirst.D2LearningStartedAt, afterSecond.D2LearningStartedAt);
        Assert.Equal(ExperimentD2Stages.Learning, afterSecond.D2Stage);
        Assert.False(afterSecond.IsProfileFrozen);
    }

    [Fact]
    public async Task B2_06_LegacyNullTimestamp_CanFreezeAfterMinLearningSecondsElapsed()
    {
        var (userId, token) = await CreateAndLoginTestUserAsync(
            DatabaseSeeder.StudentRoleId, RoleCodes.Student, "b2_06_stu");
        var sessionId = await ProvisionSessionAsync(
            userId, "B2C06", "D0->D1->D2", "D2", d2LearningStartedAt: null);

        // Step 1: First freeze attempt initializes and persists D2LearningStartedAt, returning 409.
        var firstFreezeRes = await _client!.SendAsync(AuthRequest(
            HttpMethod.Post, $"/api/experiments/sessions/{sessionId}/d2-stage/freeze", token));
        Assert.Equal(HttpStatusCode.Conflict, firstFreezeRes.StatusCode);

        var initialized = await _db!.ExperimentSessions.AsNoTracking().FirstAsync(s => s.Id == sessionId);
        Assert.NotNull(initialized.D2LearningStartedAt);
        Assert.False(initialized.IsProfileFrozen);

        // Step 2: Deterministically simulate 200s elapsed since the persisted initial timestamp.
        var backdatedClock = initialized.D2LearningStartedAt!.Value.AddSeconds(-200);
        await _db.ExperimentSessions
            .Where(s => s.Id == sessionId)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.D2LearningStartedAt, backdatedClock));

        // Step 3: Next freeze attempt succeeds and keeps D2LearningStartedAt intact.
        var freezeRes = await _client.SendAsync(AuthRequest(
            HttpMethod.Post, $"/api/experiments/sessions/{sessionId}/d2-stage/freeze", token));
        Assert.Equal(HttpStatusCode.OK, freezeRes.StatusCode);
        var freezeJson = await freezeRes.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(ExperimentD2Stages.Evaluation, freezeJson.GetProperty("d2Stage").GetString());
        Assert.True(freezeJson.GetProperty("isProfileFrozen").GetBoolean());

        var frozen = await _db.ExperimentSessions.AsNoTracking().FirstAsync(s => s.Id == sessionId);
        Assert.Equal(ExperimentD2Stages.Evaluation, frozen.D2Stage);
        Assert.True(frozen.IsProfileFrozen);
        Assert.NotNull(frozen.ProfileFrozenAt);
        Assert.Equal(backdatedClock, frozen.D2LearningStartedAt);
    }

    [Fact]
    public async Task B2_07_NewSessionWithExistingTimestamp_NotOverwrittenOnEarlyOrSuccessfulFreeze()
    {
        var (userId, token) = await CreateAndLoginTestUserAsync(
            DatabaseSeeder.StudentRoleId, RoleCodes.Student, "b2_07_stu");
        // Whole-second timestamp avoids sub-microsecond truncation differences with PostgreSQL timestamptz.
        var nowWholeSec = DateTimeOffset.FromUnixTimeSeconds(DateTimeOffset.UtcNow.ToUnixTimeSeconds());
        var originalClock = nowWholeSec.AddSeconds(-45);

        var sessionId = await ProvisionSessionAsync(
            userId, "B2C07", "D1->D2_OFF->D2_ON->D0", "D2_OFF", d2LearningStartedAt: originalClock);

        // Early freeze attempt (~45s elapsed < 180s) -> 409, original timestamp untouched.
        var earlyRes = await _client!.SendAsync(AuthRequest(
            HttpMethod.Post, $"/api/experiments/sessions/{sessionId}/d2-stage/freeze", token));
        Assert.Equal(HttpStatusCode.Conflict, earlyRes.StatusCode);
        var earlyJson = await earlyRes.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(earlyJson.GetProperty("elapsedSeconds").GetInt32() >= 40);
        Assert.InRange(earlyJson.GetProperty("remainingSeconds").GetInt32(), 1, 140);

        var afterEarly = await _db!.ExperimentSessions.AsNoTracking().FirstAsync(s => s.Id == sessionId);
        Assert.Equal(originalClock, afterEarly.D2LearningStartedAt);
        Assert.Equal(ExperimentD2Stages.Learning, afterEarly.D2Stage);
        Assert.False(afterEarly.IsProfileFrozen);

        // After >= 180s elapsed -> 200 OK, timestamp still untouched.
        var elapsedClock = nowWholeSec.AddSeconds(-210);
        await _db.ExperimentSessions
            .Where(s => s.Id == sessionId)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.D2LearningStartedAt, elapsedClock));

        var okRes = await _client.SendAsync(AuthRequest(
            HttpMethod.Post, $"/api/experiments/sessions/{sessionId}/d2-stage/freeze", token));
        Assert.Equal(HttpStatusCode.OK, okRes.StatusCode);

        var afterFreeze = await _db.ExperimentSessions.AsNoTracking().FirstAsync(s => s.Id == sessionId);
        Assert.Equal(elapsedClock, afterFreeze.D2LearningStartedAt);
        Assert.Equal(ExperimentD2Stages.Evaluation, afterFreeze.D2Stage);
        Assert.True(afterFreeze.IsProfileFrozen);
    }

    [Fact]
    public async Task B2_08_LegacyNullTimestamp_ConcurrentFreezeRequests_ConsistentSingleTimestampAndNoBypass()
    {
        var (userId, token) = await CreateAndLoginTestUserAsync(
            DatabaseSeeder.StudentRoleId, RoleCodes.Student, "b2_08_stu");
        var sessionId = await ProvisionSessionAsync(
            userId, "B2C08", "D0->D1->D2", "D2", d2LearningStartedAt: null);

        var beforeUtc = DateTimeOffset.UtcNow;
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        async Task<HttpResponseMessage> FireFreezeAsync()
        {
            await gate.Task;
            return await _client!.SendAsync(AuthRequest(
                HttpMethod.Post, $"/api/experiments/sessions/{sessionId}/d2-stage/freeze", token));
        }

        var t1 = Task.Run(FireFreezeAsync);
        var t2 = Task.Run(FireFreezeAsync);
        gate.SetResult();

        var responses = await Task.WhenAll(t1, t2);
        var afterUtc = DateTimeOffset.UtcNow;

        // Both concurrent requests must return 409 (serialized via SELECT ... FOR UPDATE, zero bypass/500).
        Assert.All(responses, r => Assert.Equal(HttpStatusCode.Conflict, r.StatusCode));
        foreach (var r in responses)
        {
            var body = await r.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal(ExperimentD2Stages.Learning, body.GetProperty("d2Stage").GetString());
            Assert.True(body.GetProperty("remainingSeconds").GetInt32() > 0);
        }

        var afterConcurrent = await _db!.ExperimentSessions.AsNoTracking().FirstAsync(s => s.Id == sessionId);
        Assert.NotNull(afterConcurrent.D2LearningStartedAt);
        Assert.InRange(afterConcurrent.D2LearningStartedAt!.Value, beforeUtc.AddSeconds(-1), afterUtc.AddSeconds(1));
        Assert.Equal(ExperimentD2Stages.Learning, afterConcurrent.D2Stage);
        Assert.False(afterConcurrent.IsProfileFrozen);
        Assert.Null(afterConcurrent.ProfileFrozenAt);

        // Follow-up request must still observe the exact same single persisted timestamp.
        var thirdRes = await _client!.SendAsync(AuthRequest(
            HttpMethod.Post, $"/api/experiments/sessions/{sessionId}/d2-stage/freeze", token));
        Assert.Equal(HttpStatusCode.Conflict, thirdRes.StatusCode);
        var afterThird = await _db.ExperimentSessions.AsNoTracking().FirstAsync(s => s.Id == sessionId);
        Assert.Equal(afterConcurrent.D2LearningStartedAt, afterThird.D2LearningStartedAt);

        // Also verify concurrent freeze AFTER >= 180s elapsed: exactly one 200 OK and one 409 Conflict.
        var backdatedClock = afterConcurrent.D2LearningStartedAt.Value.AddSeconds(-200);
        await _db.ExperimentSessions
            .Where(s => s.Id == sessionId)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.D2LearningStartedAt, backdatedClock));

        var gate2 = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        async Task<HttpResponseMessage> FireReadyFreezeAsync()
        {
            await gate2.Task;
            return await _client.SendAsync(AuthRequest(
                HttpMethod.Post, $"/api/experiments/sessions/{sessionId}/d2-stage/freeze", token));
        }

        var f1 = Task.Run(FireReadyFreezeAsync);
        var f2 = Task.Run(FireReadyFreezeAsync);
        gate2.SetResult();

        var readyResponses = await Task.WhenAll(f1, f2);
        Assert.Equal(1, readyResponses.Count(r => r.StatusCode == HttpStatusCode.OK));
        Assert.Equal(1, readyResponses.Count(r => r.StatusCode == HttpStatusCode.Conflict));

        var finalSession = await _db.ExperimentSessions.AsNoTracking().FirstAsync(s => s.Id == sessionId);
        Assert.Equal(ExperimentD2Stages.Evaluation, finalSession.D2Stage);
        Assert.True(finalSession.IsProfileFrozen);
        Assert.NotNull(finalSession.ProfileFrozenAt);
        Assert.Equal(backdatedClock, finalSession.D2LearningStartedAt);
    }
}
