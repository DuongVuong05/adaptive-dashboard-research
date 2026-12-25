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
/// Phase 4.3B – Batch B13 (ESC-15 / ESC-16), theo quyết định KHuyến nghị trong plan:
/// D-13a (i): mỗi participant tối đa 1 session IN_PROGRESS — session kép → 409.
/// D-13b (i): GET /api/recommendations bị chặn ở tầng backend khi session controlled đang ở
///            D0/D1 (trả empty + flag recommendationsBlockedByExperiment); ngoại lệ
///            researcher/coordinator (ADMIN/LEADERSHIP) giữ nguyên.
/// Runs strictly against isolated test DB (adaptive_dashboard_test_isolated).
/// </summary>
public class Phase43B13SessionGuardTests : IAsyncLifetime
{
    private const string TestJwtKey = TestInfrastructureFixtureHelper.TestOnlyJwtKey;
    private const string TestIssuer = "AdaptiveDashboardResearch.Api";
    private const string TestAudience = "AdaptiveDashboardResearch.Client";

    private readonly string _isolatedConnectionString;
    private WebApplication? _app;
    private HttpClient? _client;
    private IServiceScope? _scope;
    private ApplicationDbContext? _db;

    public Phase43B13SessionGuardTests()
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
        var password = $"B13Grd!{suffix}9";

        var hasher = _scope!.ServiceProvider.GetRequiredService<IPasswordHasher<ApplicationUser>>();
        var user = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            UserName = userName,
            NormalizedUserName = userName.ToUpperInvariant(),
            Email = email,
            NormalizedEmail = email.ToUpperInvariant(),
            EmailConfirmed = true,
            FullName = $"B13 Test {roleCode} {suffix}",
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

    private async Task<Guid> ProvisionSessionAsync(Guid userId, Guid roleId, string prefix, string currentCondition)
    {
        var db = _db!;
        var now = DateTimeOffset.UtcNow;

        // ExperimentSubjectMappings has a UNIQUE index on UserId — reuse the existing mapping.
        var existingMapping = await db.ExperimentSubjectMappings.AsNoTracking()
            .FirstOrDefaultAsync(m => m.UserId == userId);
        var participantCode = existingMapping?.ParticipantCode ?? $"{prefix}-{Guid.NewGuid():N}"[..24];

        if (existingMapping == null)
        {
            db.ExperimentSubjectMappings.Add(new ExperimentSubjectMapping
            {
                Id = Guid.NewGuid(),
                UserId = userId,
                ParticipantCode = participantCode,
                ConsentVerified = true,
                CreatedAt = now
            });
            await db.SaveChangesAsync();
        }

        var session = new ExperimentSession
        {
            Id = Guid.NewGuid(),
            ParticipantCode = participantCode,
            RoleId = roleId,
            ConditionOrder = "D0->D1->D2_OFF->D2_ON",
            CurrentCondition = currentCondition,
            ExperimentPhase = ExperimentPhases.Pilot,
            ShowExplanations = true,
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
    // BATCH B13 (ESC-15 / ESC-16): session kép + guard recommendations theo điều kiện
    // =========================================================================

    [Fact]
    public async Task B13_01_DoubleInProgressSession_Returns409()
    {
        var (_, token) = await CreateAndLoginTestUserAsync(
            DatabaseSeeder.StudentRoleId, RoleCodes.Student, "b13_01_stu");

        var firstRes = await _client!.SendAsync(AuthRequest(HttpMethod.Post, "/api/experiments/sessions", token, new { }));
        Assert.Equal(HttpStatusCode.OK, firstRes.StatusCode);

        // Second session while the first is IN_PROGRESS -> 409 (D-13a, phương án (i))
        var secondRes = await _client!.SendAsync(AuthRequest(HttpMethod.Post, "/api/experiments/sessions", token, new { }));
        Assert.Equal(HttpStatusCode.Conflict, secondRes.StatusCode);
        var secondJson = await secondRes.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Contains("IN_PROGRESS", secondJson.GetProperty("message").GetString()!);
    }

    [Fact]
    public async Task B13_02_AfterCompletedSession_NewSessionAllowed()
    {
        var (userId, token) = await CreateAndLoginTestUserAsync(
            DatabaseSeeder.StudentRoleId, RoleCodes.Student, "b13_02_stu");

        var firstRes = await _client!.SendAsync(AuthRequest(HttpMethod.Post, "/api/experiments/sessions", token, new { }));
        Assert.Equal(HttpStatusCode.OK, firstRes.StatusCode);

        // Complete the old session (test vehicle: direct DB flip — completion protocol is B11 scope)
        var sessionId = Guid.Parse((await firstRes.Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("sessionId").GetString()!);
        var sessionRow = await _db!.ExperimentSessions.FirstAsync(s => s.Id == sessionId);
        sessionRow.Status = ExperimentSessionStatuses.Completed;
        sessionRow.CompletedAt = DateTimeOffset.UtcNow;
        await _db.SaveChangesAsync();

        // New session is now allowed
        var secondRes = await _client!.SendAsync(AuthRequest(HttpMethod.Post, "/api/experiments/sessions", token, new { }));
        Assert.Equal(HttpStatusCode.OK, secondRes.StatusCode);
    }

    [Fact]
    public async Task B13_03_FeedBlockedAtD0_EmptyWithFlag_ThenAvailableAtD2Off()
    {
        var (userId, token) = await CreateAndLoginTestUserAsync(
            DatabaseSeeder.StudentRoleId, RoleCodes.Student, "b13_03_stu");
        var sessionId = await ProvisionSessionAsync(userId, DatabaseSeeder.StudentRoleId, "B13C03", "D0");

        // At D0: feed is blocked server-side (D-13b, phương án (i) — empty + flag, FE không vỡ)
        var blockedRes = await _client!.SendAsync(AuthRequest(
            HttpMethod.Get, "/api/recommendations?refresh=true", token));
        Assert.Equal(HttpStatusCode.OK, blockedRes.StatusCode);
        var blockedJson = await blockedRes.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(blockedJson.GetProperty("recommendationsBlockedByExperiment").GetBoolean());
        Assert.Empty(blockedJson.GetProperty("recommendations").EnumerateArray().ToList());
        Assert.Equal("D0", blockedJson.GetProperty("currentCondition").GetString());

        // Move the session to D2_OFF: feed becomes available again
        var sessionRow = await _db!.ExperimentSessions.FirstAsync(s => s.Id == sessionId);
        sessionRow.CurrentCondition = ExperimentConditions.D2Off;
        sessionRow.ShowExplanations = false;
        await _db.SaveChangesAsync();

        var openRes = await _client!.SendAsync(AuthRequest(
            HttpMethod.Get, "/api/recommendations?refresh=true", token));
        Assert.Equal(HttpStatusCode.OK, openRes.StatusCode);
        var openJson = await openRes.Content.ReadFromJsonAsync<JsonElement>();
        Assert.False(openJson.TryGetProperty("recommendationsBlockedByExperiment", out _));
        Assert.NotEmpty(openJson.GetProperty("recommendations").EnumerateArray().ToList());
    }

    [Fact]
    public async Task B13_04_LeadershipAtD0_FeedNotBlocked()
    {
        // Phase 4.4 (B5 / F3-08): Only ADMIN is exempt from D0 feed block
        // (LEADERSHIP participants are now blocked at D0 — verified in V3_09).
        var adminUserId = Guid.NewGuid();
        var adminTag = Guid.NewGuid().ToString("N")[..8];
        var adminUser = new ApplicationUser
        {
            Id = adminUserId,
            UserName = $"b13_04_admin_{adminTag}",
            NormalizedUserName = $"B13_04_ADMIN_{adminTag}".ToUpperInvariant(),
            Email = $"b13_04_admin_{adminTag}@test.local",
            NormalizedEmail = $"B13_04_ADMIN_{adminTag}@TEST.LOCAL",
            EmailConfirmed = true,
            FullName = $"B13 Admin {adminTag}",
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
        await ProvisionSessionAsync(userId, DatabaseSeeder.AdminRoleId, "B13C04", "D0");

        // researcher/coordinator exception: LEADERSHIP at D0 still gets the full feed
        var feedRes = await _client!.SendAsync(AuthRequest(
            HttpMethod.Get, "/api/recommendations?refresh=true", token));
        Assert.Equal(HttpStatusCode.OK, feedRes.StatusCode);
        var feedJson = await feedRes.Content.ReadFromJsonAsync<JsonElement>();
        Assert.False(feedJson.TryGetProperty("recommendationsBlockedByExperiment", out _));
        Assert.NotEmpty(feedJson.GetProperty("recommendations").EnumerateArray().ToList());
    }

    [Fact]
    public async Task B13_05_AbortSession_AllowsNewSession()
    {
        var (_, token) = await CreateAndLoginTestUserAsync(
            DatabaseSeeder.StudentRoleId, RoleCodes.Student, "b13_05_stu");

        var firstRes = await _client!.SendAsync(AuthRequest(HttpMethod.Post, "/api/experiments/sessions", token, new { }));
        Assert.Equal(HttpStatusCode.OK, firstRes.StatusCode);
        var sessionId = (await firstRes.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("sessionId").GetString()!;

        // Abort the session -> ABORTED
        var abortRes = await _client!.SendAsync(AuthRequest(
            HttpMethod.Post, $"/api/experiments/sessions/{sessionId}/abort", token));
        Assert.Equal(HttpStatusCode.OK, abortRes.StatusCode);
        var abortJson = await abortRes.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("ABORTED", abortJson.GetProperty("sessionStatus").GetString());

        // A new session is now allowed (D-13a no longer blocks)
        var secondRes = await _client!.SendAsync(AuthRequest(HttpMethod.Post, "/api/experiments/sessions", token, new { }));
        Assert.Equal(HttpStatusCode.OK, secondRes.StatusCode);
    }

    [Fact]
    public async Task B13_06_AbortCompletedSession_Returns409_And_AbortIsIdempotent()
    {
        var (userId, token) = await CreateAndLoginTestUserAsync(
            DatabaseSeeder.StudentRoleId, RoleCodes.Student, "b13_06_stu");

        // COMPLETED session cannot be aborted
        var completedSessionId = await ProvisionSessionAsync(userId, DatabaseSeeder.StudentRoleId, "B13C06A", "D0");
        var completedRow = await _db!.ExperimentSessions.FirstAsync(s => s.Id == completedSessionId);
        completedRow.Status = ExperimentSessionStatuses.Completed;
        await _db.SaveChangesAsync();

        var abortCompleted = await _client!.SendAsync(AuthRequest(
            HttpMethod.Post, $"/api/experiments/sessions/{completedSessionId}/abort", token));
        Assert.Equal(HttpStatusCode.Conflict, abortCompleted.StatusCode);

        // IN_PROGRESS session: abort is idempotent
        var inProgressSessionId = await ProvisionSessionAsync(userId, DatabaseSeeder.StudentRoleId, "B13C06B", "D1");
        var abort1 = await _client!.SendAsync(AuthRequest(
            HttpMethod.Post, $"/api/experiments/sessions/{inProgressSessionId}/abort", token));
        Assert.Equal(HttpStatusCode.OK, abort1.StatusCode);
        var abort2 = await _client!.SendAsync(AuthRequest(
            HttpMethod.Post, $"/api/experiments/sessions/{inProgressSessionId}/abort", token));
        Assert.Equal(HttpStatusCode.OK, abort2.StatusCode);
        var abort2Json = await abort2.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("ABORTED", abort2Json.GetProperty("sessionStatus").GetString());
    }
}
