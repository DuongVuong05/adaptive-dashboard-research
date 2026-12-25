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
/// Phase 4.3B – Batch B3 (ESC-02): Khóa thuật toán Preview/Accept theo phiên controlled.
/// Trong phiên IN_PROGRESS, participant (không phải researcher/coordinator) bị ép A3 —
/// tham số algorithm do client truyền không thể ghi đè, nhất quán với GET feed.
/// Runs strictly against isolated test DB (adaptive_dashboard_test_isolated) with
/// 100% PRODUCTION DEFAULT ExperimentSettings:EnforceControlledProtocol = true.
/// </summary>
public class Phase43B3AlgorithmLockTests : IAsyncLifetime
{
    private const string TestJwtKey = TestInfrastructureFixtureHelper.TestOnlyJwtKey;
    private const string TestIssuer = "AdaptiveDashboardResearch.Api";
    private const string TestAudience = "AdaptiveDashboardResearch.Client";

    private readonly string _isolatedConnectionString;
    private WebApplication? _app;
    private HttpClient? _client;
    private IServiceScope? _scope;
    private ApplicationDbContext? _db;

    public Phase43B3AlgorithmLockTests()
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
        var password = $"B3Lock!{suffix}9";

        var hasher = _scope!.ServiceProvider.GetRequiredService<IPasswordHasher<ApplicationUser>>();
        var user = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            UserName = userName,
            NormalizedUserName = userName.ToUpperInvariant(),
            Email = email,
            NormalizedEmail = email.ToUpperInvariant(),
            EmailConfirmed = true,
            FullName = $"B3 Test {roleCode} {suffix}",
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
    // BATCH B3 (ESC-02): Algorithm lock for Preview & Accept in controlled sessions
    // =========================================================================

    [Fact]
    public async Task B3_01_Preview_InControlledSession_ClientAlgorithmIgnored_PinnedA3()
    {
        var (userId, token) = await CreateAndLoginTestUserAsync(
            DatabaseSeeder.StudentRoleId,
            RoleCodes.Student,
            "b3_01_stu");

        // Phase 4.3 Pre-Pilot Patch (GAP-P1-04): Preview is strictly D2-only, so provision
        // a deterministic D2_OFF controlled session (AlgorithmVersion = A3-HYBRID_WEIGHTED).
        await ProvisionD2OffSessionAsync(userId, "B3C01");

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

        // Participant tries to preview with POPULARITY -> MUST be pinned to A3
        var previewRes = await _client!.SendAsync(AuthRequest(
            HttpMethod.Post, "/api/recommendations/preview", token, new { algorithm = "POPULARITY" }));
        Assert.Equal(HttpStatusCode.OK, previewRes.StatusCode);
        var previewJson = await previewRes.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("A3", previewJson.GetProperty("algorithm").GetString());

        // DB proof: every recommendation generated during the controlled session is A3
        var modelVersions = await _db!.Recommendations
            .AsNoTracking()
            .Where(r => r.UserId == userId)
            .Select(r => r.ModelVersion)
            .Distinct()
            .ToListAsync();

        Assert.NotEmpty(modelVersions);
        Assert.All(modelVersions, v => Assert.Equal("A3-HYBRID_WEIGHTED", v));
    }

    [Fact]
    public async Task B3_02_Accept_InControlledSession_ClientAlgorithmIgnored_PinnedA3()
    {
        var (userId, token) = await CreateAndLoginTestUserAsync(
            DatabaseSeeder.StudentRoleId,
            RoleCodes.Student,
            "b3_02_stu");

        // Phase 4.3B (Batch B13): provision a controlled session at D2_OFF deterministically —
        // GET feed is D2-only (D-13b), so session-start rotation can no longer be relied on here.
        var sessionId = await ProvisionD2OffSessionAsync(userId, "B3C02");

        // Obtain a real recommendation inside the session (GET feed is already pinned to A3)
        var feedRes = await _client!.SendAsync(AuthRequest(HttpMethod.Get, "/api/recommendations?refresh=true", token));
        Assert.Equal(HttpStatusCode.OK, feedRes.StatusCode);
        var feedJson = await feedRes.Content.ReadFromJsonAsync<JsonElement>();
        string recId = feedJson.GetProperty("recommendations")[0].GetProperty("recommendationId").GetString()!;
        Assert.Equal("A3", feedJson.GetProperty("algorithm").GetString());

        // Participant tries to accept with POPULARITY -> MUST be pinned to A3
        var acceptRes = await _client!.SendAsync(AuthRequest(
            HttpMethod.Post, $"/api/recommendations/{recId}/accept", token, new { algorithm = "POPULARITY" }));
        Assert.Equal(HttpStatusCode.OK, acceptRes.StatusCode);
        var acceptJson = await acceptRes.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("A3", acceptJson.GetProperty("algorithm").GetString());

        // DB proof 1: recommendation stored with A3 model version
        var recRow = await _db!.Recommendations.AsNoTracking()
            .FirstAsync(r => r.Id == Guid.Parse(recId));
        Assert.Equal("A3-HYBRID_WEIGHTED", recRow.ModelVersion);

        // DB proof 2: the applied AI_ADAPTATION layout was computed with A3
        var adaptedLayout = await _db.DashboardLayouts
            .AsNoTracking()
            .Where(l => l.UserId == userId && l.TriggerSource == LayoutTriggerSources.AiAdaptation)
            .OrderByDescending(l => l.VersionNumber)
            .FirstAsync();

        Assert.Contains("(A3)", adaptedLayout.LayoutName);
        Assert.DoesNotContain("POPULARITY", adaptedLayout.LayoutName);
    }

    [Fact]
    public async Task B3_03_PreviewAndAccept_OutsideSession_KeepClientAlgorithm()
    {
        var (userId, token) = await CreateAndLoginTestUserAsync(
            DatabaseSeeder.StudentRoleId,
            RoleCodes.Student,
            "b3_03_stu");

        // No experiment session started -> current behavior must be fully preserved
        var previewRes = await _client!.SendAsync(AuthRequest(
            HttpMethod.Post, "/api/recommendations/preview", token, new { algorithm = "POPULARITY" }));
        Assert.Equal(HttpStatusCode.OK, previewRes.StatusCode);
        var previewJson = await previewRes.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("POPULARITY", previewJson.GetProperty("algorithm").GetString());

        var feedRes = await _client!.SendAsync(AuthRequest(
            HttpMethod.Get, "/api/recommendations?algorithm=POPULARITY&refresh=true", token));
        Assert.Equal(HttpStatusCode.OK, feedRes.StatusCode);
        var feedJson = await feedRes.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("POPULARITY", feedJson.GetProperty("algorithm").GetString());
        string recId = feedJson.GetProperty("recommendations")[0].GetProperty("recommendationId").GetString()!;

        var acceptRes = await _client!.SendAsync(AuthRequest(
            HttpMethod.Post, $"/api/recommendations/{recId}/accept", token, new { algorithm = "POPULARITY" }));
        Assert.Equal(HttpStatusCode.OK, acceptRes.StatusCode);
        var acceptJson = await acceptRes.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("POPULARITY", acceptJson.GetProperty("algorithm").GetString());

        var recRow = await _db!.Recommendations.AsNoTracking()
            .FirstAsync(r => r.Id == Guid.Parse(recId));
        Assert.Equal("POPULARITY-v1", recRow.ModelVersion);
    }

    [Fact]
    public async Task B3_04_LeadershipCoordinator_NoPin_EvenWithActiveSession()
    {
        // Phase 4.4 (B5 / F3-08): Only ADMIN is exempt from controlled-session algorithm pin
        // (LEADERSHIP participants are now locked to A3 — verified in V3_09).
        var adminUserId = Guid.NewGuid();
        var adminTag = Guid.NewGuid().ToString("N")[..8];
        var adminUser = new ApplicationUser
        {
            Id = adminUserId,
            UserName = $"b3_04_admin_{adminTag}",
            NormalizedUserName = $"B3_04_ADMIN_{adminTag}".ToUpperInvariant(),
            Email = $"b3_04_admin_{adminTag}@test.local",
            NormalizedEmail = $"B3_04_ADMIN_{adminTag}@TEST.LOCAL",
            EmailConfirmed = true,
            FullName = $"B3 Admin {adminTag}",
            AccountStatus = AccountStatuses.Active,
            ResearchConsent = true,
            ResearchConsentAt = DateTimeOffset.UtcNow,
            ActiveRoleId = null
        };
        _db!.Users.Add(adminUser);
        await _db.SaveChangesAsync();
        _db.UserRoles.Add(new ApplicationUserRole { UserId = adminUserId, RoleId = DatabaseSeeder.AdminRoleId, AssignedAt = DateTimeOffset.UtcNow });
        await _db.SaveChangesAsync();
        adminUser.ActiveRoleId = DatabaseSeeder.AdminRoleId;
        await _db.SaveChangesAsync();

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(TestJwtKey));
        var jwt = new System.IdentityModel.Tokens.Jwt.JwtSecurityToken(
            issuer: TestIssuer,
            audience: TestAudience,
            claims: new[]
            {
                new System.Security.Claims.Claim(System.Security.Claims.ClaimTypes.NameIdentifier, adminUserId.ToString()),
                new System.Security.Claims.Claim(System.Security.Claims.ClaimTypes.Name, adminUser.UserName!),
                new System.Security.Claims.Claim(System.Security.Claims.ClaimTypes.Role, RoleCodes.Admin),
                new System.Security.Claims.Claim("role_id", DatabaseSeeder.AdminRoleId.ToString())
            },
            expires: DateTime.UtcNow.AddHours(1),
            signingCredentials: new SigningCredentials(key, SecurityAlgorithms.HmacSha256));
        var userId = adminUserId;
        var token = new System.IdentityModel.Tokens.Jwt.JwtSecurityTokenHandler().WriteToken(jwt);

        // Coordinator (LEADERSHIP) starts a session with explicit override (allowed by design)
        var startRes = await _client!.SendAsync(AuthRequest(HttpMethod.Post, "/api/experiments/sessions", token, new
        {
            allowCoordinatorOverride = true,
            conditionOrder = "D0->D1->D2",
            initialCondition = "D0",
            experimentPhase = "PILOT"
        }));
        Assert.Equal(HttpStatusCode.OK, startRes.StatusCode);

        // Sanity: session is really IN_PROGRESS for this user
        Assert.True(await _db!.ExperimentSessions.AsNoTracking()
            .AnyAsync(s => s.ParticipantCode == _db.ExperimentSubjectMappings
                .Where(m => m.UserId == userId).Select(m => m.ParticipantCode).First()
                && s.Status == ExperimentSessionStatuses.InProgress));

        // researcher/coordinator exception: algorithm choice stays free despite active session
        var feedRes = await _client!.SendAsync(AuthRequest(
            HttpMethod.Get, "/api/recommendations?algorithm=A0&refresh=true", token));
        Assert.Equal(HttpStatusCode.OK, feedRes.StatusCode);
        var feedJson = await feedRes.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("A0", feedJson.GetProperty("algorithm").GetString());

        var previewRes = await _client!.SendAsync(AuthRequest(
            HttpMethod.Post, "/api/recommendations/preview", token, new { algorithm = "POPULARITY" }));
        Assert.Equal(HttpStatusCode.OK, previewRes.StatusCode);
        var previewJson = await previewRes.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("POPULARITY", previewJson.GetProperty("algorithm").GetString());
    }
}
