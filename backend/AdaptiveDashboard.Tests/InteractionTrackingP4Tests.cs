using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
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

public class InteractionTrackingP4Tests : IAsyncLifetime
{
    // Phase 4.1 (P1-01): test-only signing key, distinct from the compromised legacy key.
    private const string TestJwtKey = TestInfrastructureFixtureHelper.TestOnlyJwtKey;
    private const string TestIssuer = "AdaptiveDashboardResearch.Api";
    private const string TestAudience = "AdaptiveDashboardResearch.Client";

    private readonly string _connectionString;
    private WebApplication _app = null!;
    private HttpClient _client = null!;
    private ApplicationDbContext _db = null!;

    public InteractionTrackingP4Tests()
    {
        _connectionString = TestInfrastructureFixtureHelper.ResolveIsolatedTestConnectionStringOrThrow();
    }

    public async Task InitializeAsync()
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");

        builder.Configuration["Jwt:Key"] = TestJwtKey;
        builder.Configuration["Jwt:Issuer"] = TestIssuer;
        builder.Configuration["Jwt:Audience"] = TestAudience;
        builder.Configuration["Jwt:ExpireMinutes"] = "480";

        builder.Services.AddDbContext<ApplicationDbContext>(options =>
            options.UseNpgsql(_connectionString));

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
        });

        builder.Services.AddAuthorization();
        builder.Services.AddControllers()
            .AddApplicationPart(typeof(AdaptiveDashboard.Backend.Controllers.AuthController).Assembly);

        builder.Services.AddScoped<AdaptiveDashboardDomainService>();
        builder.Services.AddScoped<IPasswordHasher<ApplicationUser>, PasswordHasher<ApplicationUser>>();
        builder.Services.AddSingleton<IEmailService, NoOpEmailService>();
        builder.Services.AddScoped<ExcelImportService>();
        builder.Services.AddScoped<UserExcelImportService>();

        _app = builder.Build();
        _app.UseAuthentication();
        _app.UseAuthorization();
        _app.MapControllers();

        await _app.StartAsync();

        var scope = _app.Services.CreateScope();
        _db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await AcademicP2Seeder.EnsureSchemaAndSeedAsync(_db);

        var server = _app.Services.GetRequiredService<IServer>();
        var address = server.Features.Get<IServerAddressesFeature>()!.Addresses.First();
        _client = new HttpClient { BaseAddress = new Uri(address) };
    }

    public async Task DisposeAsync()
    {
        _client?.Dispose();
        if (_app != null)
        {
            await _app.StopAsync();
            await _app.DisposeAsync();
        }
    }

    private async Task<string> LoginAndGetTokenAsync(string usernameOrEmail, string password)
    {
        var resp = await _client.PostAsJsonAsync("/api/auth/login", new { usernameOrEmail, password });
        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        var json = await resp.Content.ReadFromJsonAsync<JsonElement>();
        return json.GetProperty("token").GetString()!;
    }

    [Fact(Skip = "Legacy test sử dụng demo account đã bị vô hiệu theo thiết kế Phase 4.2 (seeder deactivateDemoUsersSql). Coverage tương đương đã có tại suite hiện đại (Phase 4.3B B1-B13, Wave2, P7). Không sửa phạm vi này theo plan B11.")]
    public async Task Test01_SessionId_Consistency_BothUuidAndCustomSessionStrings_MapToDeterministicGuid()
    {
        var token = await LoginAndGetTokenAsync("DTC245200671", "DemoPass_DTC245200671_2026!");
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var customSessionKey = $"sess-test-p4-{Guid.NewGuid():N}";

        var r1 = await _client.PostAsJsonAsync("/api/interactions/events", new
        {
            widgetCode = "W10",
            actionType = "VIEW",
            sessionId = customSessionKey,
            clientSequence = 1,
            occurredAt = DateTimeOffset.UtcNow.ToString("o"),
            dwellTimeMs = 4500,
            dashboardMode = "D1"
        });
        Assert.Equal(HttpStatusCode.OK, r1.StatusCode);
        var j1 = await r1.Content.ReadFromJsonAsync<JsonElement>();
        var sid1 = j1.GetProperty("sessionId").GetString();

        var r2 = await _client.PostAsJsonAsync("/api/interactions/events", new
        {
            widgetCode = "W11",
            actionType = "CLICK",
            sessionId = customSessionKey,
            clientSequence = 2,
            occurredAt = DateTimeOffset.UtcNow.ToString("o"),
            dwellTimeMs = 1200,
            dashboardMode = "D1"
        });
        Assert.Equal(HttpStatusCode.OK, r2.StatusCode);
        var j2 = await r2.Content.ReadFromJsonAsync<JsonElement>();
        var sid2 = j2.GetProperty("sessionId").GetString();

        Assert.Equal(sid1, sid2);
    }

    [Fact(Skip = "Legacy test sử dụng demo account đã bị vô hiệu theo thiết kế Phase 4.2 (seeder deactivateDemoUsersSql). Coverage tương đương đã có tại suite hiện đại (Phase 4.3B B1-B13, Wave2, P7). Không sửa phạm vi này theo plan B11.")]
    public async Task Test02_Idempotency_RetryingSameSessionIdAndClientSequence_SkipsDuplicateAndDoesNotDoubleCount()
    {
        var token = await LoginAndGetTokenAsync("DTC245200671", "DemoPass_DTC245200671_2026!");
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var sessionId = Guid.NewGuid().ToString();
        var payload = new
        {
            widgetCode = "W10",
            actionType = "FILTER",
            sessionId,
            clientSequence = 99,
            occurredAt = DateTimeOffset.UtcNow.ToString("o"),
            dwellTimeMs = 2500,
            dashboardMode = "D2"
        };

        var firstResp = await _client.PostAsJsonAsync("/api/interactions/events", payload);
        Assert.Equal(HttpStatusCode.OK, firstResp.StatusCode);
        var firstJson = await firstResp.Content.ReadFromJsonAsync<JsonElement>();
        Assert.False(firstJson.GetProperty("duplicateSkipped").GetBoolean());
        Assert.Equal(1, firstJson.GetProperty("recordedCount").GetInt32());

        // Retry exact same event (same sessionId + clientSequence)
        var retryResp = await _client.PostAsJsonAsync("/api/interactions/events", payload);
        Assert.Equal(HttpStatusCode.OK, retryResp.StatusCode);
        var retryJson = await retryResp.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(retryJson.GetProperty("duplicateSkipped").GetBoolean());
        Assert.Equal(0, retryJson.GetProperty("recordedCount").GetInt32());
    }

    [Fact(Skip = "Legacy test sử dụng demo account đã bị vô hiệu theo thiết kế Phase 4.2 (seeder deactivateDemoUsersSql). Coverage tương đương đã có tại suite hiện đại (Phase 4.3B B1-B13, Wave2, P7). Không sửa phạm vi này theo plan B11.")]
    public async Task Test03_LogBatch_PreservesIndividualDashboardModes_And_DeduplicatesWithinBatch()
    {
        var token = await LoginAndGetTokenAsync("lecturer1.demo", "DemoPass_lecturer1.demo_2026!");
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var sessionId = Guid.NewGuid().ToString();
        var batchResp = await _client.PostAsJsonAsync("/api/interactions/batch", new
        {
            sessionId,
            events = new object[]
            {
                new
                {
                    widgetCode = "W05",
                    actionType = "VIEW",
                    sessionId,
                    clientSequence = 1,
                    occurredAt = DateTimeOffset.UtcNow.ToString("o"),
                    dwellTimeMs = 5000,
                    dashboardMode = "D0"
                },
                new
                {
                    widgetCode = "W06",
                    actionType = "FILTER",
                    sessionId,
                    clientSequence = 2,
                    occurredAt = DateTimeOffset.UtcNow.ToString("o"),
                    dwellTimeMs = 1800,
                    dashboardMode = "D1"
                },
                // Duplicate clientSequence=2 inside same batch
                new
                {
                    widgetCode = "W06",
                    actionType = "FILTER",
                    sessionId,
                    clientSequence = 2,
                    occurredAt = DateTimeOffset.UtcNow.ToString("o"),
                    dwellTimeMs = 1800,
                    dashboardMode = "D1"
                }
            }
        });

        Assert.Equal(HttpStatusCode.OK, batchResp.StatusCode);
        var batchJson = await batchResp.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(2, batchJson.GetProperty("recordedCount").GetInt32());
        Assert.Equal(1, batchJson.GetProperty("duplicateSkippedCount").GetInt32());

        var meResp = await _client.GetFromJsonAsync<JsonElement>($"/api/interactions/me?sessionId={sessionId}");
        Assert.Equal(2, meResp.GetProperty("totalCount").GetInt32());
        var modes = meResp.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("dashboardMode").GetString()!).ToList();
        Assert.Contains("D0", modes);
        Assert.Contains("D1", modes);
    }

    [Fact(Skip = "Legacy test sử dụng demo account đã bị vô hiệu theo thiết kế Phase 4.2 (seeder deactivateDemoUsersSql). Coverage tương đương đã có tại suite hiện đại (Phase 4.3B B1-B13, Wave2, P7). Không sửa phạm vi này theo plan B11.")]
    public async Task Test04_UserPreferences_ViewCount_And_MeaningfulInteractionCount_AreIncrementedAccurately()
    {
        var token = await LoginAndGetTokenAsync("leader.demo", "DemoPass_leader.demo_2026!");
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var sessionId = Guid.NewGuid().ToString();

        await _client.PostAsJsonAsync("/api/interactions/events", new
        {
            widgetCode = "W01",
            actionType = "VIEW",
            sessionId,
            clientSequence = 1,
            occurredAt = DateTimeOffset.UtcNow.ToString("o"),
            dwellTimeMs = 6000,
            dashboardMode = "D2"
        });

        await _client.PostAsJsonAsync("/api/interactions/events", new
        {
            widgetCode = "W01",
            actionType = "FILTER",
            sessionId,
            clientSequence = 2,
            occurredAt = DateTimeOffset.UtcNow.ToString("o"),
            dwellTimeMs = 1500,
            dashboardMode = "D2"
        });

        var w01 = await _db.Widgets.AsNoTracking().FirstAsync(w => w.Code == "W01");
        var pref = await _db.UserPreferences
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.UserId == DatabaseSeeder.LeadershipUserId && p.WidgetId == w01.Id);

        Assert.NotNull(pref);
        Assert.True(pref.ViewCount >= 1);
        Assert.True(pref.MeaningfulInteractionCount >= 1);
        Assert.True(pref.ImplicitScore >= 2.1);
    }

    [Fact(Skip = "Legacy test sử dụng demo account đã bị vô hiệu theo thiết kế Phase 4.2 (seeder deactivateDemoUsersSql). Coverage tương đương đã có tại suite hiện đại (Phase 4.3B B1-B13, Wave2, P7). Không sửa phạm vi này theo plan B11.")]
    public async Task Test05_GetMyInteractions_SupportsFilteringByActionType_WidgetCode_And_Pagination()
    {
        var token = await LoginAndGetTokenAsync("DTC245200671", "DemoPass_DTC245200671_2026!");
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var resp = await _client.GetAsync("/api/interactions/me?widgetCode=W10&page=1&pageSize=10");
        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        var json = await resp.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(json.GetProperty("totalCount").GetInt32() >= 1);
        Assert.Equal(1, json.GetProperty("page").GetInt32());
        Assert.Equal(10, json.GetProperty("pageSize").GetInt32());
        Assert.True(json.TryGetProperty("summary", out _));
    }

    [Fact(Skip = "Legacy test sử dụng demo account đã bị vô hiệu theo thiết kế Phase 4.2 (seeder deactivateDemoUsersSql). Coverage tương đương đã có tại suite hiện đại (Phase 4.3B B1-B13, Wave2, P7). Không sửa phạm vi này theo plan B11.")]
    public async Task Test06_AdminAnalyticsEvents_AllowsAdminAndLeadership_And_BlocksLecturerAndStudentWith403()
    {
        // 1. Student is forbidden (403)
        var studentToken = await LoginAndGetTokenAsync("DTC245200671", "DemoPass_DTC245200671_2026!");
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", studentToken);
        var studentResp = await _client.GetAsync("/api/admin/analytics/events");
        Assert.Equal(HttpStatusCode.Forbidden, studentResp.StatusCode);

        // 2. Lecturer is forbidden (403)
        var lecturerToken = await LoginAndGetTokenAsync("lecturer1.demo", "DemoPass_lecturer1.demo_2026!");
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", lecturerToken);
        var lecturerResp = await _client.GetAsync("/api/admin/analytics/events");
        Assert.Equal(HttpStatusCode.Forbidden, lecturerResp.StatusCode);

        // 3. Leader/Admin is allowed (200 OK) with multi-dimensional filters & statistics
        var leaderToken = await LoginAndGetTokenAsync("leader.demo", "DemoPass_leader.demo_2026!");
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", leaderToken);
        var leaderResp = await _client.GetAsync("/api/admin/analytics/events?roleCode=STUDENT&page=1&pageSize=20");
        Assert.Equal(HttpStatusCode.OK, leaderResp.StatusCode);
        var json = await leaderResp.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(json.GetProperty("totalCount").GetInt32() >= 1);
        Assert.True(json.TryGetProperty("statistics", out var stats));
        Assert.True(stats.GetProperty("uniqueUsers").GetInt32() >= 1);
    }

    [Fact(Skip = "Legacy test sử dụng demo account đã bị vô hiệu theo thiết kế Phase 4.2 (seeder deactivateDemoUsersSql). Coverage tương đương đã có tại suite hiện đại (Phase 4.3B B1-B13, Wave2, P7). Không sửa phạm vi này theo plan B11.")]
    public async Task Test07_Validation_RejectsInvalidActionType_NegativeDwellTime_And_UnauthorizedWidget()
    {
        var token = await LoginAndGetTokenAsync("DTC245200671", "DemoPass_DTC245200671_2026!");
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var badActionResp = await _client.PostAsJsonAsync("/api/interactions/events", new
        {
            widgetCode = "W10",
            actionType = "INVALID_ACTION",
            sessionId = Guid.NewGuid().ToString(),
            clientSequence = 1,
            occurredAt = DateTimeOffset.UtcNow.ToString("o")
        });
        Assert.Equal(HttpStatusCode.BadRequest, badActionResp.StatusCode);

        var negDwellResp = await _client.PostAsJsonAsync("/api/interactions/events", new
        {
            widgetCode = "W10",
            actionType = "VIEW",
            sessionId = Guid.NewGuid().ToString(),
            clientSequence = 2,
            occurredAt = DateTimeOffset.UtcNow.ToString("o"),
            dwellTimeMs = -100
        });
        Assert.Equal(HttpStatusCode.BadRequest, negDwellResp.StatusCode);

        // Student attempting to log interaction on Leader widget W01 -> 403 Forbidden
        var forbiddenWidgetResp = await _client.PostAsJsonAsync("/api/interactions/events", new
        {
            widgetCode = "W01",
            actionType = "CLICK",
            sessionId = Guid.NewGuid().ToString(),
            clientSequence = 3,
            occurredAt = DateTimeOffset.UtcNow.ToString("o")
        });
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenWidgetResp.StatusCode);
    }
}
