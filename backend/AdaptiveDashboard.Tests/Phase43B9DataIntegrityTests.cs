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
/// Phase 4.3B – Batch B9 (ESC-09 / ESC-10): data-integrity metrics + text fix.
/// - GetMetrics stats (json) chỉ đếm dữ liệu có ExperimentSessionId — không trộn dữ liệu
///   ngoài thực nghiệm kể cả khi không truyền ?phase=.
/// - Message complete-session conflict phản ánh đúng ConditionOrder (3 vs 4 điều kiện).
/// (Phần clear activeExperimentTaskId khi cancel là hành vi FE — xác minh bằng typecheck/build,
///  E2E thuộc Batch G/B11.)
/// Runs strictly against isolated test DB (adaptive_dashboard_test_isolated).
/// </summary>
public class Phase43B9DataIntegrityTests : IAsyncLifetime
{
    private const string TestJwtKey = TestInfrastructureFixtureHelper.TestOnlyJwtKey;
    private const string TestIssuer = "AdaptiveDashboardResearch.Api";
    private const string TestAudience = "AdaptiveDashboardResearch.Client";

    private readonly string _isolatedConnectionString;
    private WebApplication? _app;
    private HttpClient? _client;
    private IServiceScope? _scope;
    private ApplicationDbContext? _db;

    public Phase43B9DataIntegrityTests()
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
        var password = $"B9Data!{suffix}9";

        var hasher = _scope!.ServiceProvider.GetRequiredService<IPasswordHasher<ApplicationUser>>();
        var user = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            UserName = userName,
            NormalizedUserName = userName.ToUpperInvariant(),
            Email = email,
            NormalizedEmail = email.ToUpperInvariant(),
            EmailConfirmed = true,
            FullName = $"B9 Test {roleCode} {suffix}",
            AccountStatus = AccountStatuses.Active,
            SecurityStamp = Guid.NewGuid().ToString(),
            ConcurrencyStamp = Guid.NewGuid().ToString(),
            CreatedAt = DateTimeOffset.UtcNow,
            UpdatedAt = DateTimeOffset.UtcNow,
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

    // =========================================================================
    // BATCH B9 (ESC-09 / ESC-10): data-integrity metrics + text fix
    // =========================================================================

    [Fact]
    public async Task B9_01_GetMetricsWithoutPhase_CountsOnlySessionLinkedData()
    {
        var (_, leaderToken) = await CreateAndLoginTestUserAsync(
            DatabaseSeeder.LeadershipRoleId, RoleCodes.Leadership, "b9_01_lead");
        var (stuUserId, _) = await CreateAndLoginTestUserAsync(
            DatabaseSeeder.StudentRoleId, RoleCodes.Student, "b9_01_stu");

        // Insert an out-of-experiment interaction (ExperimentSessionId == null) as a marker —
        // it MUST NOT be counted in any stats.
        var now = DateTimeOffset.UtcNow;
        var widget = await _db!.Widgets.AsNoTracking().FirstAsync(w => w.Code == "W01");
        _db.UserInteractions.Add(new UserInteraction
        {
            Id = Guid.NewGuid(),
            UserId = stuUserId,
            RoleId = DatabaseSeeder.StudentRoleId,
            WidgetId = widget.Id,
            ActionType = InteractionActionTypes.Click,
            DashboardMode = DashboardModes.D2RoleAndBehavior,
            Metadata = "{}",
            IsResearchEligible = false,
            ExperimentSessionId = null,
            ExperimentTaskId = null,
            OccurredAt = now,
            ReceivedAt = now
        });
        await _db.SaveChangesAsync();

        // Concurrency-proof interval assertion: the stats (a snapshot at request time) must lie
        // within [countBefore, countAfter] of SESSION-LINKED rows only. If out-of-experiment rows
        // were mixed in, the reported total would exceed countAfter (our marker always exists).
        int interBefore = await _db.UserInteractions.AsNoTracking()
            .CountAsync(i => i.ExperimentSessionId != null);
        int recBefore = await _db.Recommendations.AsNoTracking()
            .CountAsync(r => r.ExperimentSessionId != null);

        // Request all session cohorts explicitly so this test continues verifying that NULL-session rows
        // (ExperimentSessionId == null) are strictly excluded even when all session cohorts are included.
        var metricsRes = await _client!.SendAsync(AuthRequest(
            HttpMethod.Get, "/api/experiments/metrics?format=json&includeIncomplete=true&includeAborted=true&includeAdmin=true&includeDemo=true", leaderToken));
        Assert.Equal(HttpStatusCode.OK, metricsRes.StatusCode);
        var metricsJson = await metricsRes.Content.ReadFromJsonAsync<JsonElement>();

        int interAfter = await _db.UserInteractions.AsNoTracking()
            .CountAsync(i => i.ExperimentSessionId != null);
        int recAfter = await _db.Recommendations.AsNoTracking()
            .CountAsync(r => r.ExperimentSessionId != null);

        var recStats = metricsJson.GetProperty("summary").GetProperty("recommendationStats");
        var interStats = metricsJson.GetProperty("summary").GetProperty("interactionStats");

        int totalRaw = interStats.GetProperty("totalRawEvents").GetInt32();
        int totalBehavioral = interStats.GetProperty("totalEvents").GetInt32();
        int totalMeta = interStats.GetProperty("metaEventsCount").GetInt32();
        Assert.Equal(totalRaw, totalBehavioral + totalMeta);
        Assert.InRange(totalRaw, interBefore, interAfter);
        Assert.InRange(recStats.GetProperty("totalRecommendations").GetInt32(), recBefore, recAfter);
    }

    [Fact]
    public async Task B9_02_CompleteSessionConflictMessage_UsesActualConditionOrder()
    {
        var (userId, token) = await CreateAndLoginTestUserAsync(
            DatabaseSeeder.StudentRoleId, RoleCodes.Student, "b9_02_stu");

        // Provision a 4-condition controlled session with nothing completed yet
        var db = _db!;
        var now = DateTimeOffset.UtcNow;
        var participantCode = $"B9C02-{Guid.NewGuid():N}"[..24];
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
            CurrentCondition = "D0",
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

        // Complete-session conflict must describe the ACTUAL 4-condition order
        var completeRes = await _client!.SendAsync(AuthRequest(
            HttpMethod.Post, $"/api/experiments/sessions/{session.Id}/complete", token, new { }));
        Assert.Equal(HttpStatusCode.Conflict, completeRes.StatusCode);
        var completeJson = await completeRes.Content.ReadFromJsonAsync<JsonElement>();
        string message = completeJson.GetProperty("message").GetString()!;

        Assert.Contains("4 điều kiện", message);
        Assert.Contains("D2_OFF", message);
        Assert.DoesNotContain("3 điều kiện D0, D1, D2", message);
    }
}
