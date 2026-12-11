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
/// Phase 4.3B – Batch B8 (ESC-08, ESC-11, M-4): tín hiệu ranking sạch + baseline D2 đồng nhất.
/// - POPULARITY không bị nhiễu meta-UI / LIKE / DISLIKE (ESC-08)
/// - Reject/Accept không cập nhật LastInteractedAt — semantics RECENCY (ESC-11)
/// - Baseline D2 mới không pin mandatory — đồng nhất D0/D1
/// Runs strictly against isolated test DB (adaptive_dashboard_test_isolated).
/// </summary>
public class Phase43B8RankingSignalTests : IAsyncLifetime
{
    private const string TestJwtKey = TestInfrastructureFixtureHelper.TestOnlyJwtKey;
    private const string TestIssuer = "AdaptiveDashboardResearch.Api";
    private const string TestAudience = "AdaptiveDashboardResearch.Client";

    private readonly string _isolatedConnectionString;
    private WebApplication? _app;
    private HttpClient? _client;
    private IServiceScope? _scope;
    private ApplicationDbContext? _db;

    public Phase43B8RankingSignalTests()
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
        var password = $"B8Rank!{suffix}9";

        var hasher = _scope!.ServiceProvider.GetRequiredService<IPasswordHasher<ApplicationUser>>();
        var user = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            UserName = userName,
            NormalizedUserName = userName.ToUpperInvariant(),
            Email = email,
            NormalizedEmail = email.ToUpperInvariant(),
            EmailConfirmed = true,
            FullName = $"B8 Test {roleCode} {suffix}",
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

    // =========================================================================
    // BATCH B8 (ESC-08 / ESC-11): clean ranking signals
    // =========================================================================

    private async Task<int> CountCleanRoleWideRowsAsync(Guid widgetId)
    {
        var rows = await _db!.UserInteractions
            .AsNoTracking()
            .Where(i => i.RoleId == DatabaseSeeder.StudentRoleId && i.WidgetId == widgetId)
            .Select(i => new { i.ActionType, i.Metadata })
            .ToListAsync();
        return rows.Count(i => i.ActionType != InteractionActionTypes.Like &&
                               i.ActionType != InteractionActionTypes.Dislike &&
                               !InteractionsController.IsMetaUiAction(i.Metadata));
    }

    [Fact]
    public async Task B8_01_Popularity_IgnoresMetaUi_And_LikeDislike()
    {
        var (_, token) = await CreateAndLoginTestUserAsync(
            DatabaseSeeder.StudentRoleId, RoleCodes.Student, "b8_01_stu");
        var (polluterUserId, _) = await CreateAndLoginTestUserAsync(
            DatabaseSeeder.StudentRoleId, RoleCodes.Student, "b8_01_stu2");

        // Pick a student widget
        var widget = await (from p in _db!.WidgetRolePermissions
                            join w in _db.Widgets on p.WidgetId equals w.Id
                            where p.RoleId == DatabaseSeeder.StudentRoleId && p.IsAllowed
                            orderby p.RolePriorityOrder
                            select w).FirstAsync();

        // Insert polluting events from a SECOND user (same role): meta-UI + LIKE/DISLIKE must not
        // move the role-wide popularity signal.
        var now = DateTimeOffset.UtcNow;
        for (int i = 0; i < 5; i++)
        {
            _db.UserInteractions.Add(new UserInteraction
            {
                Id = Guid.NewGuid(),
                UserId = polluterUserId, // real second user — role-wide signal, not the test user
                RoleId = DatabaseSeeder.StudentRoleId,
                WidgetId = widget.Id,
                ActionType = InteractionActionTypes.Click,
                DashboardMode = DashboardModes.D2RoleAndBehavior,
                Metadata = "{\"isMetaAction\":true}",
                IsResearchEligible = false,
                OccurredAt = now.AddSeconds(-10 - i),
                ReceivedAt = now.AddSeconds(-10 - i)
            });
        }
        for (int i = 0; i < 3; i++)
        {
            _db.UserInteractions.Add(new UserInteraction
            {
                Id = Guid.NewGuid(),
                UserId = polluterUserId,
                RoleId = DatabaseSeeder.StudentRoleId,
                WidgetId = widget.Id,
                ActionType = i % 2 == 0 ? InteractionActionTypes.Like : InteractionActionTypes.Dislike,
                DashboardMode = DashboardModes.D2RoleAndBehavior,
                Metadata = "{}",
                IsResearchEligible = false,
                OccurredAt = now.AddSeconds(-20 - i),
                ReceivedAt = now.AddSeconds(-20 - i)
            });
        }
        await _db.SaveChangesAsync();

        // G1 STEP 1 (test isolation): guarantee at least ONE clean role-wide interaction so the
        // POPULARITY reason always uses the numeric format — without this, a parallel-schedule
        // run with zero clean rows emits "Trạng thái khởi đầu (Cold Start 0 tương tác)…"
        // (RecommendationEngineService.cs:236) and the reason parser below fails on 'Cold'.
        _db.UserInteractions.Add(new UserInteraction
        {
            Id = Guid.NewGuid(),
            UserId = polluterUserId,
            RoleId = DatabaseSeeder.StudentRoleId,
            WidgetId = widget.Id,
            ActionType = InteractionActionTypes.Click,
            DashboardMode = DashboardModes.D2RoleAndBehavior,
            Metadata = "{}",
            IsResearchEligible = false,
            OccurredAt = now.AddSeconds(-30),
            ReceivedAt = now.AddSeconds(-30)
        });
        await _db.SaveChangesAsync();

        // Concurrency-proof interval assertion: clean count before and after the feed call
        // brackets the count the engine reported. If the engine counted our 8 excluded rows,
        // the reported count would exceed the upper bound (cleanAfter).
        int cleanBefore = await CountCleanRoleWideRowsAsync(widget.Id);

        var feedRes = await _client!.SendAsync(AuthRequest(
            HttpMethod.Get, "/api/recommendations?algorithm=POPULARITY&refresh=true", token));
        Assert.Equal(HttpStatusCode.OK, feedRes.StatusCode);
        var feedJson = await feedRes.Content.ReadFromJsonAsync<JsonElement>();
        var rec = feedJson.GetProperty("recommendations").EnumerateArray()
            .First(r => r.GetProperty("widgetCode").GetString() == widget.Code);
        string reason = rec.GetProperty("reason").GetString()!;

        int cleanAfter = await CountCleanRoleWideRowsAsync(widget.Id);

        // reason format: "Phổ biến cao trong vai trò (N lượt tương tác toàn hệ thống, ...)"
        int openParen = reason.IndexOf('(');
        int closeParen = reason.IndexOf(' ', openParen);
        int reportedCount = int.Parse(reason[(openParen + 1)..closeParen]);

        Assert.InRange(reportedCount, cleanBefore, cleanAfter);
    }

    [Fact]
    public async Task B8_02_Reject_DoesNotUpdateLastInteractedAt()
    {
        var (userId, token) = await CreateAndLoginTestUserAsync(
            DatabaseSeeder.StudentRoleId, RoleCodes.Student, "b8_02_stu");

        // Get a recommendation and its widget
        var feedRes = await _client!.SendAsync(AuthRequest(
            HttpMethod.Get, "/api/recommendations?refresh=true", token));
        Assert.Equal(HttpStatusCode.OK, feedRes.StatusCode);
        var feedJson = await feedRes.Content.ReadFromJsonAsync<JsonElement>();
        string recId = feedJson.GetProperty("recommendations")[0].GetProperty("recommendationId").GetString()!;
        string widgetCode = feedJson.GetProperty("recommendations")[0].GetProperty("widgetCode").GetString()!;

        // Create genuine interaction so the preference has a LastInteractedAt timestamp
        var interRes = await _client!.SendAsync(AuthRequest(HttpMethod.Post, "/api/interactions", token, new
        {
            sessionId = Guid.NewGuid().ToString(),
            actionType = "CLICK",
            widgetCode,
            dashboardMode = "D2",
            clientSequence = 1,
            occurredAt = DateTimeOffset.UtcNow.ToString("o")
        }));
        Assert.Equal(HttpStatusCode.OK, interRes.StatusCode);

        var widget = await _db!.Widgets.AsNoTracking().FirstAsync(w => w.Code == widgetCode);
        var prefBefore = await _db.UserPreferences.AsNoTracking().FirstAsync(
            p => p.UserId == userId && p.RoleId == DatabaseSeeder.StudentRoleId && p.WidgetId == widget.Id);
        Assert.NotNull(prefBefore.LastInteractedAt);
        var lastInteractedBefore = prefBefore.LastInteractedAt!.Value;

        // Reject the recommendation: ExplicitScore changes, LastInteractedAt MUST NOT
        var rejectRes = await _client!.SendAsync(AuthRequest(
            HttpMethod.Post, $"/api/recommendations/{recId}/reject", token, new { }));
        Assert.Equal(HttpStatusCode.OK, rejectRes.StatusCode);

        var prefAfter = await _db.UserPreferences.AsNoTracking().FirstAsync(
            p => p.UserId == userId && p.RoleId == DatabaseSeeder.StudentRoleId && p.WidgetId == widget.Id);
        Assert.Equal(-1.5, prefAfter.ExplicitScore!.Value, precision: 6);
        Assert.Equal(lastInteractedBefore, prefAfter.LastInteractedAt!.Value);
    }

    [Fact]
    public async Task B8_03_D2Baseline_DoesNotPinMandatoryWidgets()
    {
        var (userId, token) = await CreateAndLoginTestUserAsync(
            DatabaseSeeder.StudentRoleId, RoleCodes.Student, "b8_03_stu");

        // Fresh user: first D2 layout fetch creates the baseline
        var layoutRes = await _client!.SendAsync(AuthRequest(
            HttpMethod.Get, "/api/dashboard/layout?mode=D2", token));
        Assert.Equal(HttpStatusCode.OK, layoutRes.StatusCode);

        var baseline = await _db!.DashboardLayouts
            .Include(l => l.Items)
            .Where(l => l.UserId == userId &&
                        l.RoleId == DatabaseSeeder.StudentRoleId &&
                        l.DashboardMode == DashboardModes.D2RoleAndBehavior &&
                        l.TriggerSource == LayoutTriggerSources.RoleTemplate)
            .OrderByDescending(l => l.VersionNumber)
            .FirstAsync();

        Assert.NotEmpty(baseline.Items);
        Assert.All(baseline.Items, i => Assert.False(i.IsPinned));
    }
}
