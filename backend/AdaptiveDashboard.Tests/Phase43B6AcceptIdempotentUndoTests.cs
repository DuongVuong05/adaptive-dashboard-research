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
/// Phase 4.3B – Batch B6 (ESC-06, ESC-12, B-12): Accept idempotent về layout + Undo accept/reject.
/// accept ×2 → chỉ 1 layout AI_ADAPTATION; undo sau accept → layout về parent + explicit hồi;
/// undo sau reject → explicit +1.5 trở lại; undo lặp → no-op; re-accept sau undo → layout mới.
/// Runs strictly against isolated test DB (adaptive_dashboard_test_isolated).
/// </summary>
public class Phase43B6AcceptIdempotentUndoTests : IAsyncLifetime
{
    private const string TestJwtKey = TestInfrastructureFixtureHelper.TestOnlyJwtKey;
    private const string TestIssuer = "AdaptiveDashboardResearch.Api";
    private const string TestAudience = "AdaptiveDashboardResearch.Client";

    private readonly string _isolatedConnectionString;
    private WebApplication? _app;
    private HttpClient? _client;
    private IServiceScope? _scope;
    private ApplicationDbContext? _db;

    public Phase43B6AcceptIdempotentUndoTests()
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
        var password = $"B6Undo!{suffix}9";

        var hasher = _scope!.ServiceProvider.GetRequiredService<IPasswordHasher<ApplicationUser>>();
        var user = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            UserName = userName,
            NormalizedUserName = userName.ToUpperInvariant(),
            Email = email,
            NormalizedEmail = email.ToUpperInvariant(),
            EmailConfirmed = true,
            FullName = $"B6 Test {roleCode} {suffix}",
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

    private async Task<string> GetFirstRecommendationIdAsync(string token)
    {
        var feedRes = await _client!.SendAsync(AuthRequest(
            HttpMethod.Get, "/api/recommendations?refresh=true", token));
        Assert.Equal(HttpStatusCode.OK, feedRes.StatusCode);
        var feedJson = await feedRes.Content.ReadFromJsonAsync<JsonElement>();
        return feedJson.GetProperty("recommendations")[0].GetProperty("recommendationId").GetString()!;
    }

    // =========================================================================
    // BATCH B6 (ESC-06 / ESC-12 / B-12): Accept idempotency + Undo
    // =========================================================================

    [Fact]
    public async Task B6_01_AcceptTwice_CreatesOnlyOneAdaptedLayout()
    {
        var (userId, token) = await CreateAndLoginTestUserAsync(
            DatabaseSeeder.StudentRoleId,
            RoleCodes.Student,
            "b6_01_stu");

        string recId = await GetFirstRecommendationIdAsync(token);

        var firstAccept = await _client!.SendAsync(AuthRequest(
            HttpMethod.Post, $"/api/recommendations/{recId}/accept", token, new { }));
        Assert.Equal(HttpStatusCode.OK, firstAccept.StatusCode);
        var firstJson = await firstAccept.Content.ReadFromJsonAsync<JsonElement>();
        int firstVersion = firstJson.GetProperty("layout").GetProperty("version").GetInt32();

        // Second accept MUST NOT create a new layout version
        var secondAccept = await _client!.SendAsync(AuthRequest(
            HttpMethod.Post, $"/api/recommendations/{recId}/accept", token, new { }));
        Assert.Equal(HttpStatusCode.OK, secondAccept.StatusCode);
        var secondJson = await secondAccept.Content.ReadFromJsonAsync<JsonElement>();
        int secondVersion = secondJson.GetProperty("layout").GetProperty("version").GetInt32();
        Assert.Equal(firstVersion, secondVersion);

        var adaptedCount = await _db!.DashboardLayouts.AsNoTracking()
            .CountAsync(l => l.UserId == userId && l.TriggerSource == LayoutTriggerSources.AiAdaptation);
        Assert.Equal(1, adaptedCount);

        var recRow = await _db.Recommendations.AsNoTracking().FirstAsync(r => r.Id == Guid.Parse(recId));
        Assert.Equal(RecommendationStatuses.Accepted, recRow.Status);
    }

    [Fact]
    public async Task B6_02_UndoAfterAccept_RestoresParentLayout_AndExplicitScore()
    {
        var (userId, token) = await CreateAndLoginTestUserAsync(
            DatabaseSeeder.StudentRoleId,
            RoleCodes.Student,
            "b6_02_stu");

        string recId = await GetFirstRecommendationIdAsync(token);
        Guid recGuid = Guid.Parse(recId);
        var recRow = await _db!.Recommendations.AsNoTracking().FirstAsync(r => r.Id == recGuid);
        Guid widgetId = recRow.WidgetId;

        var acceptRes = await _client!.SendAsync(AuthRequest(
            HttpMethod.Post, $"/api/recommendations/{recId}/accept", token, new { }));
        Assert.Equal(HttpStatusCode.OK, acceptRes.StatusCode);

        // Explicit feedback applied once: +1.5 on a fresh user
        var prefAfterAccept = await _db.UserPreferences.AsNoTracking().FirstAsync(
            p => p.UserId == userId && p.RoleId == DatabaseSeeder.StudentRoleId && p.WidgetId == widgetId);
        Assert.Equal(1.5, prefAfterAccept.ExplicitScore!.Value, precision: 6);

        var adapted = await _db.DashboardLayouts.AsNoTracking()
            .Where(l => l.UserId == userId && l.TriggerSource == LayoutTriggerSources.AiAdaptation && l.IsActive)
            .OrderByDescending(l => l.VersionNumber)
            .FirstAsync();
        Assert.NotNull(adapted.ParentLayoutId);

        // Undo: layout rolls back to parent, explicit returns to 0
        var undoRes = await _client!.SendAsync(AuthRequest(
            HttpMethod.Post, $"/api/recommendations/{recId}/undo", token));
        Assert.Equal(HttpStatusCode.OK, undoRes.StatusCode);
        var undoJson = await undoRes.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(undoJson.GetProperty("undone").GetBoolean());

        var adaptedAfterUndo = await _db.DashboardLayouts.AsNoTracking().FirstAsync(l => l.Id == adapted.Id);
        Assert.False(adaptedAfterUndo.IsActive);
        var parentAfterUndo = await _db.DashboardLayouts.AsNoTracking()
            .FirstAsync(l => l.Id == adapted.ParentLayoutId!.Value);
        Assert.True(parentAfterUndo.IsActive);

        var prefAfterUndo = await _db.UserPreferences.AsNoTracking().FirstAsync(
            p => p.UserId == userId && p.RoleId == DatabaseSeeder.StudentRoleId && p.WidgetId == widgetId);
        Assert.Equal(0.0, prefAfterUndo.ExplicitScore!.Value, precision: 6);

        var feedbackAfterUndo = await _db.RecommendationFeedbacks.AsNoTracking()
            .FirstAsync(f => f.RecommendationId == recGuid);
        Assert.Equal(RecommendationFeedbackActions.Undo, feedbackAfterUndo.FeedbackAction);

        var recAfterUndo = await _db.Recommendations.AsNoTracking().FirstAsync(r => r.Id == recGuid);
        Assert.Equal(RecommendationStatuses.Pending, recAfterUndo.Status);

        // Repeated undo is a no-op (explicit stays 0)
        var undoAgain = await _client!.SendAsync(AuthRequest(
            HttpMethod.Post, $"/api/recommendations/{recId}/undo", token));
        Assert.Equal(HttpStatusCode.OK, undoAgain.StatusCode);
        var undoAgainJson = await undoAgain.Content.ReadFromJsonAsync<JsonElement>();
        Assert.False(undoAgainJson.GetProperty("undone").GetBoolean());

        var prefAfterDoubleUndo = await _db.UserPreferences.AsNoTracking().FirstAsync(
            p => p.UserId == userId && p.RoleId == DatabaseSeeder.StudentRoleId && p.WidgetId == widgetId);
        Assert.Equal(0.0, prefAfterDoubleUndo.ExplicitScore!.Value, precision: 6);
    }

    [Fact]
    public async Task B6_03_UndoAfterReject_RestoresExplicitScore()
    {
        var (userId, token) = await CreateAndLoginTestUserAsync(
            DatabaseSeeder.StudentRoleId,
            RoleCodes.Student,
            "b6_03_stu");

        string recId = await GetFirstRecommendationIdAsync(token);
        Guid recGuid = Guid.Parse(recId);
        var recRow = await _db!.Recommendations.AsNoTracking().FirstAsync(r => r.Id == recGuid);
        Guid widgetId = recRow.WidgetId;

        var rejectRes = await _client!.SendAsync(AuthRequest(
            HttpMethod.Post, $"/api/recommendations/{recId}/reject", token, new { }));
        Assert.Equal(HttpStatusCode.OK, rejectRes.StatusCode);

        var prefAfterReject = await _db.UserPreferences.AsNoTracking().FirstAsync(
            p => p.UserId == userId && p.RoleId == DatabaseSeeder.StudentRoleId && p.WidgetId == widgetId);
        Assert.Equal(-1.5, prefAfterReject.ExplicitScore!.Value, precision: 6);

        var undoRes = await _client!.SendAsync(AuthRequest(
            HttpMethod.Post, $"/api/recommendations/{recId}/undo", token));
        Assert.Equal(HttpStatusCode.OK, undoRes.StatusCode);
        var undoJson = await undoRes.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(undoJson.GetProperty("undone").GetBoolean());

        var prefAfterUndo = await _db.UserPreferences.AsNoTracking().FirstAsync(
            p => p.UserId == userId && p.RoleId == DatabaseSeeder.StudentRoleId && p.WidgetId == widgetId);
        Assert.Equal(0.0, prefAfterUndo.ExplicitScore!.Value, precision: 6);

        var feedbackAfterUndo = await _db.RecommendationFeedbacks.AsNoTracking()
            .FirstAsync(f => f.RecommendationId == recGuid);
        Assert.Equal(RecommendationFeedbackActions.Undo, feedbackAfterUndo.FeedbackAction);
    }

    [Fact]
    public async Task B6_04_ReAcceptAfterUndo_CreatesFreshLayout_AndReappliesExplicit()
    {
        var (userId, token) = await CreateAndLoginTestUserAsync(
            DatabaseSeeder.StudentRoleId,
            RoleCodes.Student,
            "b6_04_stu");

        string recId = await GetFirstRecommendationIdAsync(token);
        Guid recGuid = Guid.Parse(recId);
        var recRow = await _db!.Recommendations.AsNoTracking().FirstAsync(r => r.Id == recGuid);
        Guid widgetId = recRow.WidgetId;

        // accept → undo → accept again
        var accept1 = await _client!.SendAsync(AuthRequest(
            HttpMethod.Post, $"/api/recommendations/{recId}/accept", token, new { }));
        Assert.Equal(HttpStatusCode.OK, accept1.StatusCode);
        var undo = await _client!.SendAsync(AuthRequest(
            HttpMethod.Post, $"/api/recommendations/{recId}/undo", token));
        Assert.Equal(HttpStatusCode.OK, undo.StatusCode);
        var accept2 = await _client!.SendAsync(AuthRequest(
            HttpMethod.Post, $"/api/recommendations/{recId}/accept", token, new { }));
        Assert.Equal(HttpStatusCode.OK, accept2.StatusCode);

        // A fresh adapted layout was created (2 in total: the rolled-back one + the new active one)
        var adaptedCount = await _db.DashboardLayouts.AsNoTracking()
            .CountAsync(l => l.UserId == userId && l.TriggerSource == LayoutTriggerSources.AiAdaptation);
        Assert.Equal(2, adaptedCount);

        var activeAdapted = await _db.DashboardLayouts.AsNoTracking()
            .Where(l => l.UserId == userId && l.TriggerSource == LayoutTriggerSources.AiAdaptation && l.IsActive)
            .ToListAsync();
        Assert.Single(activeAdapted);

        // Explicit feedback re-applied exactly once after re-accept
        var pref = await _db.UserPreferences.AsNoTracking().FirstAsync(
            p => p.UserId == userId && p.RoleId == DatabaseSeeder.StudentRoleId && p.WidgetId == widgetId);
        Assert.Equal(1.5, pref.ExplicitScore!.Value, precision: 6);
    }
}
