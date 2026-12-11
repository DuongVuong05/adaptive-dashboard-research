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
/// Phase 4.2B – Wave 1 Regression Tests (Batches A, B, F; ZERO database migrations).
/// Runs strictly against isolated test DB (adaptive_dashboard_test_isolated) with fail-closed validation.
/// </summary>
public class Phase42Wave1Tests : IAsyncLifetime
{
    private const string TestJwtKey = TestInfrastructureFixtureHelper.TestOnlyJwtKey;
    private const string TestIssuer = "AdaptiveDashboardResearch.Api";
    private const string TestAudience = "AdaptiveDashboardResearch.Client";

    private readonly string _isolatedConnectionString;
    private WebApplication? _app;
    private HttpClient? _client;
    private IServiceScope? _scope;
    private ApplicationDbContext? _db;

    public Phase42Wave1Tests()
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
        builder.Configuration["ExperimentSettings:EnforceControlledProtocol"] = "false";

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
            .AddApplicationPart(typeof(DashboardController).Assembly);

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
        var password = $"Wave1!{suffix}9";

        var hasher = _scope!.ServiceProvider.GetRequiredService<IPasswordHasher<ApplicationUser>>();
        var user = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            UserName = userName,
            NormalizedUserName = userName.ToUpperInvariant(),
            Email = email,
            NormalizedEmail = email.ToUpperInvariant(),
            EmailConfirmed = true,
            FullName = $"Wave1 Test {roleCode} {suffix}",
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
    // BATCH A: D0 / D1 / D2 Isolation (DEC-01)
    // =========================================================================

    [Fact]
    public async Task BatchA_01_D0AndD1Layouts_AreLockedImmutable_WithDistinctOrderingRules()
    {
        var (_, token) = await CreateAndLoginTestUserAsync(
            DatabaseSeeder.StudentRoleId,
            RoleCodes.Student,
            "w1_a01_stu");

        var d0Res = await _client!.SendAsync(AuthRequest(HttpMethod.Get, "/api/dashboard/layout?mode=D0", token));
        Assert.Equal(HttpStatusCode.OK, d0Res.StatusCode);
        var d0Json = await d0Res.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("D0", d0Json.GetProperty("mode").GetString());
        Assert.True(d0Json.GetProperty("isLocked").GetBoolean());
        Assert.False(d0Json.GetProperty("isDraggable").GetBoolean());
        Assert.False(d0Json.GetProperty("isResizable").GetBoolean());
        Assert.False(d0Json.GetProperty("canUndo").GetBoolean());

        var d0Codes = d0Json.GetProperty("items").EnumerateArray()
            .Select(x => x.GetProperty("widgetCode").GetString()!)
            .ToList();
        Assert.Equal(d0Codes.OrderBy(c => c, StringComparer.OrdinalIgnoreCase).ToList(), d0Codes);

        var d1Res = await _client!.SendAsync(AuthRequest(HttpMethod.Get, "/api/dashboard/layout?mode=D1", token));
        Assert.Equal(HttpStatusCode.OK, d1Res.StatusCode);
        var d1Json = await d1Res.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("D1", d1Json.GetProperty("mode").GetString());
        Assert.True(d1Json.GetProperty("isLocked").GetBoolean());
        Assert.False(d1Json.GetProperty("isDraggable").GetBoolean());
        Assert.False(d1Json.GetProperty("isResizable").GetBoolean());
        Assert.False(d1Json.GetProperty("canUndo").GetBoolean());

        var expectedD1Codes = await (from p in _db!.WidgetRolePermissions.AsNoTracking()
                                     join w in _db.Widgets.AsNoTracking() on p.WidgetId equals w.Id
                                     where p.RoleId == DatabaseSeeder.StudentRoleId && p.IsAllowed && w.Status == WidgetStatuses.Active
                                     orderby p.RolePriorityOrder, w.Code
                                     select w.Code)
                                    .ToListAsync();
        var d1Codes = d1Json.GetProperty("items").EnumerateArray()
            .Select(x => x.GetProperty("widgetCode").GetString()!)
            .ToList();
        Assert.Equal(expectedD1Codes, d1Codes);
    }

    [Fact]
    public async Task BatchA_02_SaveLayout_And_UndoLayout_RejectD0AndD1_AllowD2()
    {
        var (_, token) = await CreateAndLoginTestUserAsync(
            DatabaseSeeder.StudentRoleId,
            RoleCodes.Student,
            "w1_a02_stu");

        // Fetch D2 baseline items so we have valid mandatory widgets
        var d2Get = await _client!.SendAsync(AuthRequest(HttpMethod.Get, "/api/dashboard/layout?mode=D2", token));
        Assert.Equal(HttpStatusCode.OK, d2Get.StatusCode);
        var d2Json = await d2Get.Content.ReadFromJsonAsync<JsonElement>();
        Assert.False(d2Json.GetProperty("isLocked").GetBoolean());
        Assert.True(d2Json.GetProperty("isDraggable").GetBoolean());

        var itemsPayload = d2Json.GetProperty("items").EnumerateArray()
            .Select((item, idx) => new
            {
                widgetId = item.GetProperty("widgetId").GetString(),
                widgetCode = item.GetProperty("widgetCode").GetString(),
                posX = idx % 2 * 6,
                posY = (idx / 2) * 4,
                width = 6,
                height = 4,
                isPinned = false,
                isVisible = true,
                displayOrder = idx + 1
            }).ToList();

        // D0 SaveLayout -> 400 BadRequest
        var saveD0 = await _client!.SendAsync(AuthRequest(HttpMethod.Put, "/api/dashboard/layout", token, new
        {
            role = RoleCodes.Student,
            mode = "D0",
            items = itemsPayload
        }));
        Assert.Equal(HttpStatusCode.BadRequest, saveD0.StatusCode);

        // D1 SaveLayout -> 400 BadRequest (DEC-01)
        var saveD1 = await _client!.SendAsync(AuthRequest(HttpMethod.Put, "/api/dashboard/layout", token, new
        {
            role = RoleCodes.Student,
            mode = "D1",
            items = itemsPayload
        }));
        Assert.Equal(HttpStatusCode.BadRequest, saveD1.StatusCode);

        // D0 & D1 UndoLayout -> 400 BadRequest (DEC-01)
        var undoD0 = await _client!.SendAsync(AuthRequest(HttpMethod.Post, "/api/dashboard/layout/undo?mode=D0", token));
        Assert.Equal(HttpStatusCode.BadRequest, undoD0.StatusCode);

        var undoD1 = await _client!.SendAsync(AuthRequest(HttpMethod.Post, "/api/dashboard/layout/undo?mode=D1", token));
        Assert.Equal(HttpStatusCode.BadRequest, undoD1.StatusCode);

        // D2 SaveLayout -> 200 OK, followed by D2 UndoLayout -> 200 OK
        var saveD2 = await _client!.SendAsync(AuthRequest(HttpMethod.Put, "/api/dashboard/layout", token, new
        {
            role = RoleCodes.Student,
            mode = "D2",
            items = itemsPayload
        }));
        Assert.Equal(HttpStatusCode.OK, saveD2.StatusCode);
        var saveD2Json = await saveD2.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(saveD2Json.GetProperty("canUndo").GetBoolean());

        var undoD2 = await _client!.SendAsync(AuthRequest(HttpMethod.Post, "/api/dashboard/layout/undo?mode=D2", token));
        Assert.Equal(HttpStatusCode.OK, undoD2.StatusCode);
    }

    [Fact]
    public async Task BatchA_03_SubmitFeedback_RejectsD0AndD1_AllowsD2()
    {
        var (_, token) = await CreateAndLoginTestUserAsync(
            DatabaseSeeder.StudentRoleId,
            RoleCodes.Student,
            "w1_a03_stu");

        var fbD0 = await _client!.SendAsync(AuthRequest(HttpMethod.Post, "/api/preferences/feedback", token, new
        {
            widgetCode = "W10",
            feedback = "LIKE",
            dashboardMode = "D0"
        }));
        Assert.Equal(HttpStatusCode.BadRequest, fbD0.StatusCode);

        var fbD1 = await _client!.SendAsync(AuthRequest(HttpMethod.Post, "/api/preferences/feedback", token, new
        {
            widgetCode = "W10",
            feedback = "LIKE",
            dashboardMode = "D1"
        }));
        Assert.Equal(HttpStatusCode.BadRequest, fbD1.StatusCode);

        var fbD2 = await _client!.SendAsync(AuthRequest(HttpMethod.Post, "/api/preferences/feedback", token, new
        {
            widgetCode = "W10",
            feedback = "LIKE",
            dashboardMode = "D2"
        }));
        Assert.Equal(HttpStatusCode.OK, fbD2.StatusCode);
    }

    // =========================================================================
    // BATCH B: A0–A3 Ranking Integration & Signal Hygiene
    // =========================================================================

    private string CreateJwtForUser(Guid userId, string roleCode, string userName)
    {
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(TestJwtKey));
        var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);
        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, userId.ToString()),
            new Claim(ClaimTypes.Name, userName),
            new Claim(ClaimTypes.Role, roleCode),
            new Claim("role", roleCode)
        };
        var token = new System.IdentityModel.Tokens.Jwt.JwtSecurityToken(
            issuer: TestIssuer,
            audience: TestAudience,
            claims: claims,
            expires: DateTime.UtcNow.AddHours(2),
            signingCredentials: creds);
        return new System.IdentityModel.Tokens.Jwt.JwtSecurityTokenHandler().WriteToken(token);
    }

    [Fact]
    public async Task BatchB_01_MetaUiActions_AreLogged_ButDoNotMutateImplicitScore()
    {
        var (userId, token) = await CreateAndLoginTestUserAsync(
            DatabaseSeeder.StudentRoleId,
            RoleCodes.Student,
            "w1_b01_stu");

        var w10 = await _db!.Widgets.AsNoTracking().FirstAsync(w => w.Code == "W10");
        var sessionGuid = Guid.NewGuid().ToString();
        var occurredAt = DateTimeOffset.UtcNow.ToString("o");

        // 1. Send meta-UI events (Reject, Preview, P7.1 Evaluation, Batch Accept) targeting W10
        var rejectRes = await _client!.SendAsync(AuthRequest(HttpMethod.Post, "/api/interactions", token, new
        {
            sessionId = sessionGuid,
            actionType = "CLICK",
            widgetCode = "W10",
            dashboardMode = "D2",
            clientSequence = 1,
            occurredAt,
            metadata = new { action = "REJECT_RECOMMENDATION", isMetaAction = true }
        }));
        Assert.Equal(HttpStatusCode.OK, rejectRes.StatusCode);

        var previewRes = await _client!.SendAsync(AuthRequest(HttpMethod.Post, "/api/interactions", token, new
        {
            sessionId = sessionGuid,
            actionType = "VIEW",
            widgetCode = "W10",
            dashboardMode = "D2",
            clientSequence = 2,
            occurredAt,
            dwellTimeMs = 5000,
            metadata = new { action = "PREVIEW_RECOMMENDATION_LAYOUT" }
        }));
        Assert.Equal(HttpStatusCode.OK, previewRes.StatusCode);

        var evalRes = await _client!.SendAsync(AuthRequest(HttpMethod.Post, "/api/interactions", token, new
        {
            sessionId = sessionGuid,
            actionType = "CLICK",
            widgetCode = "W10",
            dashboardMode = "D2",
            clientSequence = 3,
            occurredAt,
            metadata = new { action = "EVALUATE_EXPLANATION_P71", isMetaAction = true }
        }));
        Assert.Equal(HttpStatusCode.OK, evalRes.StatusCode);

        var batchRes = await _client!.SendAsync(AuthRequest(HttpMethod.Post, "/api/interactions/batch", token, new
        {
            sessionId = sessionGuid,
            events = new[]
            {
                new
                {
                    sessionId = sessionGuid,
                    actionType = "CLICK",
                    widgetCode = "W10",
                    dashboardMode = "D2",
                    clientSequence = 4,
                    occurredAt,
                    metadata = new { action = "ACCEPT_RECOMMENDATION_D2", isMetaAction = true }
                }
            }
        }));
        Assert.Equal(HttpStatusCode.OK, batchRes.StatusCode);

        // Verify all 4 audit interactions were persisted in UserInteractions
        var loggedCount = await _db.UserInteractions.AsNoTracking()
            .CountAsync(i => i.UserId == userId && i.WidgetId == w10.Id);
        Assert.Equal(4, loggedCount);

        // Verify ImplicitScore was NOT polluted (no preference row created by meta actions)
        var prefAfterMeta = await _db.UserPreferences.AsNoTracking()
            .FirstOrDefaultAsync(p => p.UserId == userId && p.RoleId == DatabaseSeeder.StudentRoleId && p.WidgetId == w10.Id);
        Assert.Null(prefAfterMeta);

        // 2. Now send a genuine widget CLICK -> MUST increment ImplicitScore by +1.0
        var genuineClick = await _client!.SendAsync(AuthRequest(HttpMethod.Post, "/api/interactions", token, new
        {
            sessionId = sessionGuid,
            actionType = "CLICK",
            widgetCode = "W10",
            dashboardMode = "D2",
            clientSequence = 5,
            occurredAt,
            metadata = new { source = "WIDGET_CONTENT" }
        }));
        Assert.Equal(HttpStatusCode.OK, genuineClick.StatusCode);

        var prefAfterGenuine = await _db.UserPreferences.AsNoTracking()
            .FirstOrDefaultAsync(p => p.UserId == userId && p.RoleId == DatabaseSeeder.StudentRoleId && p.WidgetId == w10.Id);
        Assert.NotNull(prefAfterGenuine);
        Assert.Equal(1.0, prefAfterGenuine!.ImplicitScore, precision: 4);
        Assert.Equal(1, prefAfterGenuine.MeaningfulInteractionCount);
    }

    [Fact]
    public void BatchB_02_RecencyAware_NullTimestampNeutral_And_A0ToA3FormulasPreserved()
    {
        var nowUtc = new DateTimeOffset(2026, 6, 1, 12, 0, 0, TimeSpan.Zero);
        var w1 = Guid.NewGuid();
        var w2 = Guid.NewGuid();

        var candidates = new List<WidgetRankingCandidate>
        {
            // Priority #1 (R = 1.0): RawImplicit = 10.0 (I = 1.0), RawExplicit = 3.0 (E = 1.0), LastInteractedAt = null
            new(w1, "W10", "Điểm học tập cá nhân", "ACADEMIC", 1, true, 10.0, 3.0, 2, 5, 1, 20, null),
            // Priority #2 (R = 0.0): RawImplicit = 10.0 (I = 1.0), RawExplicit = -3.0 (E = 0.0), LastInteractedAt = 7 days ago (half-life -> 0.5)
            new(w2, "W11", "Bài tập sắp đến hạn", "ACADEMIC", 2, false, 10.0, -3.0, 1, 3, 0, 10, nowUtc.AddDays(-7))
        };

        var batchId = Guid.NewGuid();

        // Priority #1 -> R = 1.0; Priority #2 -> R = 0.85 (ComputeRoleScore: 1.0 - (order - 1) * 0.15)
        // A0: Role only (R)
        var a0 = RecommendationEngineService.ComputeRankedWidgets(candidates, "A0", batchId, nowUtc);
        Assert.Equal(1.0, a0.First(x => x.WidgetId == w1).Score, precision: 4);
        Assert.Equal(0.85, a0.First(x => x.WidgetId == w2).Score, precision: 4);

        // A1: 0.5R + 0.5I -> w2 = 0.5*0.85 + 0.5*1.0 = 0.925
        var a1 = RecommendationEngineService.ComputeRankedWidgets(candidates, "A1", batchId, nowUtc);
        Assert.Equal(1.0, a1.First(x => x.WidgetId == w1).Score, precision: 4);
        Assert.Equal(0.925, a1.First(x => x.WidgetId == w2).Score, precision: 4);

        // A2: 0.5R + 0.5E -> w2 = 0.5*0.85 + 0.5*0.0 = 0.425
        var a2 = RecommendationEngineService.ComputeRankedWidgets(candidates, "A2", batchId, nowUtc);
        Assert.Equal(1.0, a2.First(x => x.WidgetId == w1).Score, precision: 4);
        Assert.Equal(0.425, a2.First(x => x.WidgetId == w2).Score, precision: 4);

        // A3: exact 0.4R + 0.4I + 0.2E -> w2 = 0.4*0.85 + 0.4*1.0 + 0.2*0.0 = 0.74
        var a3 = RecommendationEngineService.ComputeRankedWidgets(candidates, "A3", batchId, nowUtc);
        Assert.Equal(1.0, a3.First(x => x.WidgetId == w1).Score, precision: 4);
        Assert.Equal(0.74, a3.First(x => x.WidgetId == w2).Score, precision: 4);

        // RECENCY_AWARE:
        // w1 has LastInteractedAt == null -> neutral decayFactor = 1.0 -> 0.4*1.0 + 0.4*(1.0*1.0) + 0.2*1.0 = 1.0
        // w2 has LastInteractedAt == 7 days ago -> half-life decayFactor = 0.5 -> 0.4*0.85 + 0.4*(1.0*0.5) + 0.2*0.0 = 0.54
        var recency = RecommendationEngineService.ComputeRankedWidgets(candidates, "RECENCY_AWARE", batchId, nowUtc);
        Assert.Equal(1.0, recency.First(x => x.WidgetId == w1).Score, precision: 4);
        Assert.Equal(0.54, recency.First(x => x.WidgetId == w2).Score, precision: 4);

        // POPULARITY: 0.7*(count/max) + 0.3*R -> w2 = 0.7*(10/20) + 0.3*0.85 = 0.605
        var pop = RecommendationEngineService.ComputeRankedWidgets(candidates, "POPULARITY", batchId, nowUtc);
        Assert.Equal(1.0, pop.First(x => x.WidgetId == w1).Score, precision: 4);
        Assert.Equal(0.605, pop.First(x => x.WidgetId == w2).Score, precision: 4);
    }

    [Fact]
    public async Task BatchB_03_AdminGetRecommendations_AndHistory_UseLeadershipEffectiveRole()
    {
        var db = _db!;
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var userName = $"w1_b03_adm_{suffix}";
        var hasher = _scope!.ServiceProvider.GetRequiredService<IPasswordHasher<ApplicationUser>>();
        var adminUser = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            UserName = userName,
            NormalizedUserName = userName.ToUpperInvariant(),
            Email = $"{userName}@test.local",
            NormalizedEmail = $"{userName}@test.local".ToUpperInvariant(),
            EmailConfirmed = true,
            FullName = $"Wave1 Test Admin {suffix}",
            AccountStatus = AccountStatuses.Active,
            SecurityStamp = Guid.NewGuid().ToString(),
            ConcurrencyStamp = Guid.NewGuid().ToString(),
            CreatedAt = DateTimeOffset.UtcNow,
            UpdatedAt = DateTimeOffset.UtcNow,
            ActiveRoleId = null
        };
        adminUser.PasswordHash = hasher.HashPassword(adminUser, $"Adm!{suffix}9");
        db.Users.Add(adminUser);
        await db.SaveChangesAsync();

        db.UserRoles.Add(new ApplicationUserRole
        {
            UserId = adminUser.Id,
            RoleId = DatabaseSeeder.AdminRoleId,
            AssignedAt = DateTimeOffset.UtcNow
        });
        await db.SaveChangesAsync();

        adminUser.ActiveRoleId = DatabaseSeeder.AdminRoleId;
        await db.SaveChangesAsync();

        var adminToken = CreateJwtForUser(adminUser.Id, RoleCodes.Admin, userName);

        var recRes = await _client!.SendAsync(
            AuthRequest(HttpMethod.Get, "/api/recommendations?algorithm=A3&refresh=true", adminToken));
        Assert.Equal(HttpStatusCode.OK, recRes.StatusCode);
        var recJson = await recRes.Content.ReadFromJsonAsync<JsonElement>();
        var recs = recJson.GetProperty("recommendations").EnumerateArray().ToList();
        Assert.NotEmpty(recs);
        Assert.Contains(recs, r => r.GetProperty("widgetCode").GetString() == "W01");

        var histRes = await _client!.SendAsync(
            AuthRequest(HttpMethod.Get, "/api/recommendations/history?limit=10", adminToken));
        Assert.Equal(HttpStatusCode.OK, histRes.StatusCode);
        var histJson = await histRes.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(histJson.GetProperty("totalCount").GetInt32() > 0);
    }

    // =========================================================================
    // BATCH F: D2 Explanation / No Explanation Backend Enforcement (Zero Migration)
    // =========================================================================

    [Fact]
    public async Task BatchF_01_ShowExplanationsOff_MasksReasonInApi_PreservesIdenticalRanking_AndBlocksP71Feedback()
    {
        var (_, token) = await CreateAndLoginTestUserAsync(
            DatabaseSeeder.StudentRoleId,
            RoleCodes.Student,
            "w1_f01_stu");

        // 1. Capture baseline A3 ranking BEFORE starting ShowExplanations=false session
        var baselineRecRes = await _client!.SendAsync(
            AuthRequest(HttpMethod.Get, "/api/recommendations?algorithm=A3&refresh=true", token));
        Assert.Equal(HttpStatusCode.OK, baselineRecRes.StatusCode);
        var baselineJson = await baselineRecRes.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(baselineJson.GetProperty("showExplanations").GetBoolean());
        var baselineRanking = baselineJson.GetProperty("recommendations").EnumerateArray()
            .Select(r => (Code: r.GetProperty("widgetCode").GetString()!, Score: r.GetProperty("score").GetDouble()))
            .ToList();
        Assert.NotEmpty(baselineRanking);

        // 2. Start IN_PROGRESS experiment session with ShowExplanations = false
        var startRes = await _client!.SendAsync(AuthRequest(HttpMethod.Post, "/api/experiments/sessions", token, new
        {
            conditionOrder = "D0->D1->D2",
            initialCondition = "D2",
            experimentPhase = "PILOT",
            showExplanations = false
        }));
        Assert.Equal(HttpStatusCode.OK, startRes.StatusCode);
        var startJson = await startRes.Content.ReadFromJsonAsync<JsonElement>();
        var sessionId = startJson.GetProperty("sessionId").GetString()!;

        // 3. GET /api/recommendations must preserve identical A3 ranking & DB scores, while redacting
        // reason, score, component scores, and matchPercentage in the API response when ShowExplanations=false (GAP-P1-05)
        var maskedRecRes = await _client!.SendAsync(
            AuthRequest(HttpMethod.Get, "/api/recommendations?algorithm=A3&refresh=true", token));
        Assert.Equal(HttpStatusCode.OK, maskedRecRes.StatusCode);
        var maskedJson = await maskedRecRes.Content.ReadFromJsonAsync<JsonElement>();
        Assert.False(maskedJson.GetProperty("showExplanations").GetBoolean());

        var maskedRecs = maskedJson.GetProperty("recommendations").EnumerateArray().ToList();
        Assert.Equal(baselineRanking.Count, maskedRecs.Count);
        var maskedIds = maskedRecs.Select(r => Guid.Parse(r.GetProperty("recommendationId").GetString()!)).ToList();
        var storedScores = await _db!.Recommendations.AsNoTracking()
            .Where(r => maskedIds.Contains(r.Id))
            .ToDictionaryAsync(r => r.Id, r => r.Score);
        for (int i = 0; i < baselineRanking.Count; i++)
        {
            Assert.Equal(baselineRanking[i].Code, maskedRecs[i].GetProperty("widgetCode").GetString());
            Assert.Equal(JsonValueKind.Null, maskedRecs[i].GetProperty("score").ValueKind);
            Assert.Equal(JsonValueKind.Null, maskedRecs[i].GetProperty("matchPercentage").ValueKind);
            Assert.Equal(JsonValueKind.Null, maskedRecs[i].GetProperty("reason").ValueKind);
            Assert.Equal(baselineRanking[i].Score, storedScores[maskedIds[i]], precision: 4);
        }

        // 4. GET /api/recommendations/history must also mask reason = null while ShowExplanations=false session is active
        var histRes = await _client!.SendAsync(
            AuthRequest(HttpMethod.Get, "/api/recommendations/history?limit=5", token));
        Assert.Equal(HttpStatusCode.OK, histRes.StatusCode);
        var histJson = await histRes.Content.ReadFromJsonAsync<JsonElement>();
        foreach (var item in histJson.GetProperty("items").EnumerateArray())
        {
            Assert.Equal(JsonValueKind.Null, item.GetProperty("reason").ValueKind);
        }

        // 5. POST /api/recommendation-feedbacks (P7.1) MUST be rejected with 409 Conflict (both implicit & explicit sessionId)
        var recId = maskedRecs[0].GetProperty("recommendationId").GetString()!;

        var p71Implicit = await _client!.SendAsync(AuthRequest(HttpMethod.Post, "/api/recommendation-feedbacks", token, new
        {
            recommendationId = recId,
            usefulnessScore = 4,
            trustScore = 4,
            comment = "Should be blocked when ShowExplanations=false"
        }));
        Assert.Equal(HttpStatusCode.Conflict, p71Implicit.StatusCode);

        var p71Explicit = await _client!.SendAsync(AuthRequest(HttpMethod.Post, "/api/recommendation-feedbacks", token, new
        {
            recommendationId = recId,
            sessionId,
            usefulnessScore = 5,
            trustScore = 5,
            comment = "Should also be blocked with explicit sessionId"
        }));
        Assert.Equal(HttpStatusCode.Conflict, p71Explicit.StatusCode);
    }

    [Fact]
    public async Task BatchF_02_ShowExplanationsOn_ReturnsFullReason_AndAllowsP71Feedback()
    {
        var (_, token) = await CreateAndLoginTestUserAsync(
            DatabaseSeeder.StudentRoleId,
            RoleCodes.Student,
            "w1_f02_stu");

        // Start IN_PROGRESS session with ShowExplanations = true
        var startRes = await _client!.SendAsync(AuthRequest(HttpMethod.Post, "/api/experiments/sessions", token, new
        {
            conditionOrder = "D2->D0->D1",
            initialCondition = "D2",
            experimentPhase = "PILOT",
            showExplanations = true
        }));
        Assert.Equal(HttpStatusCode.OK, startRes.StatusCode);
        var startJson = await startRes.Content.ReadFromJsonAsync<JsonElement>();
        var sessionId = startJson.GetProperty("sessionId").GetString()!;

        var recRes = await _client!.SendAsync(
            AuthRequest(HttpMethod.Get, "/api/recommendations?algorithm=A3&refresh=true", token));
        Assert.Equal(HttpStatusCode.OK, recRes.StatusCode);
        var recJson = await recRes.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(recJson.GetProperty("showExplanations").GetBoolean());

        var recs = recJson.GetProperty("recommendations").EnumerateArray().ToList();
        Assert.NotEmpty(recs);
        foreach (var item in recs)
        {
            Assert.Equal(JsonValueKind.String, item.GetProperty("reason").ValueKind);
            Assert.False(string.IsNullOrWhiteSpace(item.GetProperty("reason").GetString()));
        }

        var recId = recs[0].GetProperty("recommendationId").GetString()!;
        var p71Res = await _client!.SendAsync(AuthRequest(HttpMethod.Post, "/api/recommendation-feedbacks", token, new
        {
            recommendationId = recId,
            sessionId,
            usefulnessScore = 5,
            trustScore = 4,
            comment = "Explanation visible and clear"
        }));
        Assert.Equal(HttpStatusCode.OK, p71Res.StatusCode);
    }
}
