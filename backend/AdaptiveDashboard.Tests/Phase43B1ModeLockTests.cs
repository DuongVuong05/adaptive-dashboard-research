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
/// Phase 4.3B – Batch B1 (ESC-01, ESC-10 phần mode, M-7): participant không thể tự đổi điều
/// kiện trong phiên controlled — StartTask ép session.CurrentCondition, giá trị client khác → 409;
/// ngoại lệ researcher/coordinator (ADMIN/LEADERSHIP) giữ quyền override có chủ đích.
/// (Phần gate UI frontend được kiểm bằng typecheck/build; E2E trình duyệt thuộc Batch G/B11.)
/// Runs strictly against isolated test DB (adaptive_dashboard_test_isolated) with
/// 100% PRODUCTION DEFAULT ExperimentSettings:EnforceControlledProtocol = true.
/// </summary>
public class Phase43B1ModeLockTests : IAsyncLifetime
{
    private const string TestJwtKey = TestInfrastructureFixtureHelper.TestOnlyJwtKey;
    private const string TestIssuer = "AdaptiveDashboardResearch.Api";
    private const string TestAudience = "AdaptiveDashboardResearch.Client";

    private readonly string _isolatedConnectionString;
    private WebApplication? _app;
    private HttpClient? _client;
    private IServiceScope? _scope;
    private ApplicationDbContext? _db;

    public Phase43B1ModeLockTests()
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
        // Phase 4.3B (Batch B2): this suite tests mode locking — remove the LEARNING gate wait
        // so the D2 walk can freeze immediately (B2's own tests cover the gate).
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
        var password = $"B1Lock!{suffix}9";

        var hasher = _scope!.ServiceProvider.GetRequiredService<IPasswordHasher<ApplicationUser>>();
        var user = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            UserName = userName,
            NormalizedUserName = userName.ToUpperInvariant(),
            Email = email,
            NormalizedEmail = email.ToUpperInvariant(),
            EmailConfirmed = true,
            FullName = $"B1 Test {roleCode} {suffix}",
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

    private static object BuildSurveyPayload(string condition) => new
    {
        evaluatedCondition = condition,
        sus = new { q1 = 4, q2 = 2, q3 = 4, q4 = 2, q5 = 4, q6 = 2, q7 = 4, q8 = 2, q9 = 4, q10 = 2 },
        nasaTlx = new { mentalDemand = 30, physicalDemand = 20, temporalDemand = 25, performance = 20, effort = 30, frustration = 15 },
        trust = new { q1 = 4, q2 = 4, q3 = 5, q4 = 4, q5 = 4 },
        generalComment = $"B1 test survey for {condition}"
    };

    // =========================================================================
    // BATCH B1 (ESC-01 / M-7): StartTask condition enforcement + coordinator override
    // =========================================================================

    [Fact]
    public async Task B1_01_Participant_StartTask_MismatchedCondition409_SameConditionOk()
    {
        var (_, token) = await CreateAndLoginTestUserAsync(
            DatabaseSeeder.StudentRoleId,
            RoleCodes.Student,
            "b1_01_stu");

        // Start controlled session (server-assigned 4-condition order)
        var startRes = await _client!.SendAsync(AuthRequest(HttpMethod.Post, "/api/experiments/sessions", token, new { }));
        Assert.Equal(HttpStatusCode.OK, startRes.StatusCode);
        var startJson = await startRes.Content.ReadFromJsonAsync<JsonElement>();
        string sessionId = startJson.GetProperty("sessionId").GetString()!;
        string condOrder = startJson.GetProperty("conditionOrder").GetString()!;
        Assert.True(ExperimentControlService.TryParseConditionSequence(condOrder, out var sequence, out var isFour, out _));
        Assert.True(isFour);

        var tasksRes = await _client!.SendAsync(AuthRequest(HttpMethod.Get, "/api/experiments/tasks", token));
        Assert.Equal(HttpStatusCode.OK, tasksRes.StatusCode);
        var tasksJson = await tasksRes.Content.ReadFromJsonAsync<JsonElement>();
        var taskCodes = tasksJson.EnumerateArray().Select(t => t.GetProperty("taskCode").GetString()!).ToList();
        Assert.NotEmpty(taskCodes);

        // Complete condition 0 fully (freeze first if it is a D2 condition), then advance to condition 1
        var cond0 = sequence[0];
        if (ExperimentControlService.IsD2Condition(cond0))
        {
            var freezeRes = await _client!.SendAsync(AuthRequest(
                HttpMethod.Post, $"/api/experiments/sessions/{sessionId}/d2-stage/freeze", token));
            Assert.Equal(HttpStatusCode.OK, freezeRes.StatusCode);
        }

        // Phase 4.3B (Batch B7): StartTask first — server-side StartedAt is required for submit
        foreach (var tc in taskCodes)
        {
            var startTaskRes = await _client!.SendAsync(AuthRequest(
                HttpMethod.Post, $"/api/experiments/sessions/{sessionId}/tasks/{tc}/start", token,
                new { dashboardCondition = cond0 }));
            Assert.Equal(HttpStatusCode.OK, startTaskRes.StatusCode);
        }

        foreach (var tc in taskCodes)
        {
            var taskRes = await _client!.SendAsync(AuthRequest(HttpMethod.Post, "/api/experiments/results", token, new
            {
                sessionId,
                taskCode = tc,
                dashboardCondition = cond0,
                durationMs = 5000,
                clickCount = 3,
                isCompleted = true,
                submittedAnswer = "IT004"
            }));
            Assert.Equal(HttpStatusCode.OK, taskRes.StatusCode);
        }

        var surveyRes = await _client!.SendAsync(AuthRequest(
            HttpMethod.Post, $"/api/experiments/sessions/{sessionId}/survey", token, BuildSurveyPayload(cond0)));
        Assert.Equal(HttpStatusCode.OK, surveyRes.StatusCode);

        var advRes = await _client!.SendAsync(AuthRequest(
            HttpMethod.Post, $"/api/experiments/sessions/{sessionId}/advance-condition", token));
        Assert.Equal(HttpStatusCode.OK, advRes.StatusCode);
        var advJson = await advRes.Content.ReadFromJsonAsync<JsonElement>();
        string currentCondition = advJson.GetProperty("currentCondition").GetString()!;
        Assert.Equal(sequence[1], currentCondition);

        // 1. Trying to StartTask with the PREVIOUS condition (sequence[0]) MUST return 409
        var mismatchRes = await _client!.SendAsync(AuthRequest(
            HttpMethod.Post, $"/api/experiments/sessions/{sessionId}/tasks/{taskCodes[0]}/start", token,
            new { dashboardCondition = sequence[0] }));
        Assert.Equal(HttpStatusCode.Conflict, mismatchRes.StatusCode);

        // 2. StartTask WITHOUT client condition MUST use the session's CurrentCondition (server truth)
        var noCondRes = await _client!.SendAsync(AuthRequest(
            HttpMethod.Post, $"/api/experiments/sessions/{sessionId}/tasks/{taskCodes[0]}/start", token,
            new { }));
        Assert.Equal(HttpStatusCode.OK, noCondRes.StatusCode);
        var noCondJson = await noCondRes.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(currentCondition, noCondJson.GetProperty("dashboardCondition").GetString());

        // 3. StartTask WITH the matching CurrentCondition MUST succeed
        var matchRes = await _client!.SendAsync(AuthRequest(
            HttpMethod.Post, $"/api/experiments/sessions/{sessionId}/tasks/{taskCodes[1]}/start", token,
            new { dashboardCondition = currentCondition }));
        Assert.Equal(HttpStatusCode.OK, matchRes.StatusCode);
        var matchJson = await matchRes.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(currentCondition, matchJson.GetProperty("dashboardCondition").GetString());
    }

    [Fact]
    public async Task B1_02_Coordinator_StartTask_OverrideStillAllowed()
    {
        var (_, token) = await CreateAndLoginTestUserAsync(
            DatabaseSeeder.LeadershipRoleId,
            RoleCodes.Leadership,
            "b1_02_lead");

        // Coordinator starts a session with deliberate override (client-config path)
        var startRes = await _client!.SendAsync(AuthRequest(HttpMethod.Post, "/api/experiments/sessions", token, new
        {
            allowCoordinatorOverride = true,
            conditionOrder = "D0->D1->D2",
            initialCondition = "D0",
            experimentPhase = "PILOT"
        }));
        Assert.Equal(HttpStatusCode.OK, startRes.StatusCode);
        var startJson = await startRes.Content.ReadFromJsonAsync<JsonElement>();
        string sessionId = startJson.GetProperty("sessionId").GetString()!;

        // Coordinator may deliberately start a task at another condition of the order (D1 while at D0)
        var overrideRes = await _client!.SendAsync(AuthRequest(
            HttpMethod.Post, $"/api/experiments/sessions/{sessionId}/tasks/LEA-T1/start", token,
            new { dashboardCondition = "D1" }));
        Assert.Equal(HttpStatusCode.OK, overrideRes.StatusCode);
        var overrideJson = await overrideRes.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("D1", overrideJson.GetProperty("dashboardCondition").GetString());
    }
}
