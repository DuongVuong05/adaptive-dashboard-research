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

public class AdaptiveDashboardP6Tests : IAsyncLifetime
{
    // Phase 4.1 (P1-01): test-only signing key, distinct from the compromised legacy key.
    private const string TestJwtKey = TestInfrastructureFixtureHelper.TestOnlyJwtKey;
    private const string TestIssuer = "AdaptiveDashboardResearch.Api";
    private const string TestAudience = "AdaptiveDashboardResearch.Client";

    private readonly string _connectionString;
    private WebApplication _app = null!;
    private HttpClient _client = null!;
    private ApplicationDbContext _db = null!;

    public AdaptiveDashboardP6Tests()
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
        builder.Services.AddScoped<RecommendationEngineService>();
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
    public async Task Test01_BugP601_PreviewRecommendationLayout_ReturnsCurrentAndProposedLayouts_WithoutCreatingNewVersion()
    {
        var token = await LoginAndGetTokenAsync("leader.demo", "DemoPass_leader.demo_2026!");
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        await _client.PostAsync("/api/dashboard/reset?mode=D2", null);
        var initialD2 = await _client.GetFromJsonAsync<JsonElement>("/api/dashboard/layout?mode=D2");
        int initialVersion = initialD2.GetProperty("version").GetInt32();

        var recResp = await _client.GetFromJsonAsync<JsonElement>("/api/recommendations?algorithm=A3");
        var firstRecId = recResp.GetProperty("recommendations")[0].GetProperty("recommendationId").GetString()!;

        // Call POST /api/recommendations/preview
        var previewResp = await _client.PostAsJsonAsync("/api/recommendations/preview", new
        {
            algorithm = "A3",
            recommendationId = firstRecId
        });
        Assert.Equal(HttpStatusCode.OK, previewResp.StatusCode);

        var previewJson = await previewResp.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(previewJson.GetProperty("isPreview").GetBoolean());
        Assert.False(previewJson.GetProperty("persisted").GetBoolean());
        Assert.Equal("A3", previewJson.GetProperty("algorithm").GetString());
        Assert.Equal(initialVersion, previewJson.GetProperty("currentVersion").GetInt32());
        Assert.Equal(initialVersion, previewJson.GetProperty("proposedVersion").GetInt32());
        Assert.Equal(6, previewJson.GetProperty("currentLayout").GetProperty("items").GetArrayLength());
        Assert.Equal(6, previewJson.GetProperty("proposedLayout").GetProperty("items").GetArrayLength());
        Assert.Equal(6, previewJson.GetProperty("changes").GetArrayLength());

        // Verify PostgreSQL D2 layout version was NOT incremented by Preview
        var afterPreviewD2 = await _client.GetFromJsonAsync<JsonElement>("/api/dashboard/layout?mode=D2");
        Assert.Equal(initialVersion, afterPreviewD2.GetProperty("version").GetInt32());
    }

    [Fact(Skip = "Legacy test sử dụng demo account đã bị vô hiệu theo thiết kế Phase 4.2 (seeder deactivateDemoUsersSql). Coverage tương đương đã có tại suite hiện đại (Phase 4.3B B1-B13, Wave2, P7). Không sửa phạm vi này theo plan B11.")]
    public async Task Test02_BugP602_AcceptRecommendation_CreatesNewD2LayoutVersion_WithAiAdaptationTrigger_And_ReturnsLayout()
    {
        var token = await LoginAndGetTokenAsync("leader.demo", "DemoPass_leader.demo_2026!");
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        await _client.PostAsync("/api/dashboard/reset?mode=D2", null);
        var beforeD2 = await _client.GetFromJsonAsync<JsonElement>("/api/dashboard/layout?mode=D2");
        int vBefore = beforeD2.GetProperty("version").GetInt32();
        string parentLayoutId = beforeD2.GetProperty("layoutId").GetString()!;

        var recResp = await _client.GetFromJsonAsync<JsonElement>("/api/recommendations?algorithm=A3&refresh=true");
        var recs = recResp.GetProperty("recommendations").EnumerateArray().ToList();
        var w04Rec = recs.First(r => r.GetProperty("widgetCode").GetString() == "W04");
        string w04RecId = w04Rec.GetProperty("recommendationId").GetString()!;

        var acceptResp = await _client.PostAsJsonAsync($"/api/recommendations/{w04RecId}/accept", new
        {
            interactionLatencyMs = 450,
            algorithm = "A3"
        });
        Assert.Equal(HttpStatusCode.OK, acceptResp.StatusCode);

        var acceptJson = await acceptResp.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("ACCEPTED", acceptJson.GetProperty("status").GetString());
        Assert.True(acceptJson.TryGetProperty("layout", out var layoutElem));
        Assert.Equal("D2", layoutElem.GetProperty("mode").GetString());
        Assert.Equal("AI_ADAPTATION", layoutElem.GetProperty("triggerSource").GetString());
        Assert.Equal(vBefore + 1, layoutElem.GetProperty("version").GetInt32());
        Assert.Equal(parentLayoutId, layoutElem.GetProperty("parentLayoutId").GetString());
        Assert.True(layoutElem.GetProperty("canUndo").GetBoolean());

        // Verify in PostgreSQL that active D2 layout is now vBefore + 1 with TriggerSource = AI_ADAPTATION
        var newLayoutId = Guid.Parse(layoutElem.GetProperty("layoutId").GetString()!);
        var dbLayout = await _db.DashboardLayouts.AsNoTracking().FirstAsync(l => l.Id == newLayoutId);
        Assert.True(dbLayout.IsActive);
        Assert.Equal(LayoutTriggerSources.AiAdaptation, dbLayout.TriggerSource);
        Assert.Equal(Guid.Parse(parentLayoutId), dbLayout.ParentLayoutId);
    }

    [Fact(Skip = "Legacy test sử dụng demo account đã bị vô hiệu theo thiết kế Phase 4.2 (seeder deactivateDemoUsersSql). Coverage tương đương đã có tại suite hiện đại (Phase 4.3B B1-B13, Wave2, P7). Không sửa phạm vi này theo plan B11.")]
    public async Task Test03_PinnedWidgets_AreStrictlyProtectedAtExactCoordinates_DuringPreviewAndAccept()
    {
        var token = await LoginAndGetTokenAsync("leader.demo", "DemoPass_leader.demo_2026!");
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        // Pin W01 at (0,0,6,3) and W03 at (6,0,6,4); unpin W02, W04, W14, W15
        var customD2Resp = await _client.PutAsJsonAsync("/api/dashboard/layout", new
        {
            role = "LEADERSHIP",
            mode = "D2",
            items = new[]
            {
                new { widgetId = "W01", widgetCode = "W01", posX = 0, posY = 0, width = 6, height = 3, isPinned = true, isVisible = true, displayOrder = 1 },
                new { widgetId = "W03", widgetCode = "W03", posX = 6, posY = 0, width = 6, height = 4, isPinned = true, isVisible = true, displayOrder = 2 },
                new { widgetId = "W02", widgetCode = "W02", posX = 0, posY = 4, width = 6, height = 3, isPinned = false, isVisible = true, displayOrder = 3 },
                new { widgetId = "W14", widgetCode = "W14", posX = 6, posY = 4, width = 6, height = 3, isPinned = false, isVisible = true, displayOrder = 4 },
                new { widgetId = "W04", widgetCode = "W04", posX = 0, posY = 8, width = 6, height = 4, isPinned = false, isVisible = true, displayOrder = 5 },
                new { widgetId = "W15", widgetCode = "W15", posX = 6, posY = 8, width = 6, height = 3, isPinned = false, isVisible = true, displayOrder = 6 }
            }
        });
        Assert.Equal(HttpStatusCode.OK, customD2Resp.StatusCode);

        // Accept recommendation for W04 (which is unpinned at y=8)
        var recResp = await _client.GetFromJsonAsync<JsonElement>("/api/recommendations?algorithm=A3&refresh=true");
        var w04RecId = recResp.GetProperty("recommendations")
            .EnumerateArray()
            .First(r => r.GetProperty("widgetCode").GetString() == "W04")
            .GetProperty("recommendationId").GetString()!;

        var acceptResp = await _client.PostAsJsonAsync($"/api/recommendations/{w04RecId}/accept", new { algorithm = "A3" });
        Assert.Equal(HttpStatusCode.OK, acceptResp.StatusCode);
        var acceptJson = await acceptResp.Content.ReadFromJsonAsync<JsonElement>();
        var items = acceptJson.GetProperty("layout").GetProperty("items").EnumerateArray().ToList();

        // Pinned W01 MUST remain at (0,0,6,3) and pinned
        var w01 = items.First(i => i.GetProperty("widgetCode").GetString() == "W01");
        Assert.Equal(0, w01.GetProperty("posX").GetInt32());
        Assert.Equal(0, w01.GetProperty("posY").GetInt32());
        Assert.Equal(6, w01.GetProperty("width").GetInt32());
        Assert.Equal(3, w01.GetProperty("height").GetInt32());
        Assert.True(w01.GetProperty("isPinned").GetBoolean());

        // Pinned W03 MUST remain at (6,0,6,4) and pinned
        var w03 = items.First(i => i.GetProperty("widgetCode").GetString() == "W03");
        Assert.Equal(6, w03.GetProperty("posX").GetInt32());
        Assert.Equal(0, w03.GetProperty("posY").GetInt32());
        Assert.Equal(6, w03.GetProperty("width").GetInt32());
        Assert.Equal(4, w03.GetProperty("height").GetInt32());
        Assert.True(w03.GetProperty("isPinned").GetBoolean());

        // Promoted W04 MUST be moved up into the first available unpinned slot (0, 3) below W01
        var w04 = items.First(i => i.GetProperty("widgetCode").GetString() == "W04");
        Assert.Equal(0, w04.GetProperty("posX").GetInt32());
        Assert.Equal(3, w04.GetProperty("posY").GetInt32());
    }

    [Fact(Skip = "Legacy test sử dụng demo account đã bị vô hiệu theo thiết kế Phase 4.2 (seeder deactivateDemoUsersSql). Coverage tương đương đã có tại suite hiện đại (Phase 4.3B B1-B13, Wave2, P7). Không sửa phạm vi này theo plan B11.")]
    public async Task Test04_BugP604_MandatoryWidgets_CannotBeHidden_Or_OmittedFromSaveLayout()
    {
        var token = await LoginAndGetTokenAsync("leader.demo", "DemoPass_leader.demo_2026!");
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        // 1. Attempting to hide mandatory widget W01 (isVisible = false) -> 400 BadRequest
        var hideMandatoryResp = await _client.PutAsJsonAsync("/api/dashboard/layout", new
        {
            role = "LEADERSHIP",
            mode = "D2",
            items = new[]
            {
                new { widgetId = "W01", widgetCode = "W01", posX = 0, posY = 0, width = 6, height = 3, isPinned = true, isVisible = false, displayOrder = 1 },
                new { widgetId = "W02", widgetCode = "W02", posX = 6, posY = 0, width = 6, height = 3, isPinned = true, isVisible = true, displayOrder = 2 },
                new { widgetId = "W14", widgetCode = "W14", posX = 0, posY = 3, width = 6, height = 3, isPinned = true, isVisible = true, displayOrder = 3 }
            }
        });
        Assert.Equal(HttpStatusCode.BadRequest, hideMandatoryResp.StatusCode);

        // 2. Attempting to omit mandatory widget W02 from items array -> 400 BadRequest
        var omitMandatoryResp = await _client.PutAsJsonAsync("/api/dashboard/layout", new
        {
            role = "LEADERSHIP",
            mode = "D2",
            items = new[]
            {
                new { widgetId = "W01", widgetCode = "W01", posX = 0, posY = 0, width = 6, height = 3, isPinned = true, isVisible = true, displayOrder = 1 },
                new { widgetId = "W14", widgetCode = "W14", posX = 6, posY = 0, width = 6, height = 3, isPinned = true, isVisible = true, displayOrder = 2 }
            }
        });
        Assert.Equal(HttpStatusCode.BadRequest, omitMandatoryResp.StatusCode);
    }

    [Fact(Skip = "Legacy test sử dụng demo account đã bị vô hiệu theo thiết kế Phase 4.2 (seeder deactivateDemoUsersSql). Coverage tương đương đã có tại suite hiện đại (Phase 4.3B B1-B13, Wave2, P7). Không sửa phạm vi này theo plan B11.")]
    public async Task Test05_BugP604_UndoLayout_RestoresParentVersion_And_ReturnsAccurateIsMandatoryFromRolePermissions()
    {
        var token = await LoginAndGetTokenAsync("leader.demo", "DemoPass_leader.demo_2026!");
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        // Save layout v(N) where mandatory W01 is UNPINNED (isPinned=false) and non-mandatory W03 is PINNED (isPinned=true)
        var saveV1Resp = await _client.PutAsJsonAsync("/api/dashboard/layout", new
        {
            role = "LEADERSHIP",
            mode = "D2",
            items = new[]
            {
                new { widgetId = "W01", widgetCode = "W01", posX = 0, posY = 0, width = 6, height = 3, isPinned = false, isVisible = true, displayOrder = 1 },
                new { widgetId = "W02", widgetCode = "W02", posX = 6, posY = 0, width = 6, height = 3, isPinned = true, isVisible = true, displayOrder = 2 },
                new { widgetId = "W03", widgetCode = "W03", posX = 0, posY = 3, width = 6, height = 4, isPinned = true, isVisible = true, displayOrder = 3 },
                new { widgetId = "W04", widgetCode = "W04", posX = 6, posY = 3, width = 6, height = 4, isPinned = false, isVisible = true, displayOrder = 4 },
                new { widgetId = "W14", widgetCode = "W14", posX = 0, posY = 7, width = 6, height = 3, isPinned = true, isVisible = true, displayOrder = 5 },
                new { widgetId = "W15", widgetCode = "W15", posX = 6, posY = 7, width = 6, height = 3, isPinned = false, isVisible = true, displayOrder = 6 }
            }
        });
        Assert.Equal(HttpStatusCode.OK, saveV1Resp.StatusCode);
        var v1Json = await saveV1Resp.Content.ReadFromJsonAsync<JsonElement>();
        int targetParentVersion = v1Json.GetProperty("version").GetInt32();

        // Trigger AI Adaptation via AcceptRecommendation to create v(N+1)
        var recResp = await _client.GetFromJsonAsync<JsonElement>("/api/recommendations?algorithm=A3");
        var recId = recResp.GetProperty("recommendations")[0].GetProperty("recommendationId").GetString()!;
        var acceptResp = await _client.PostAsJsonAsync($"/api/recommendations/{recId}/accept", new { algorithm = "A3" });
        Assert.Equal(HttpStatusCode.OK, acceptResp.StatusCode);

        // Undo back to v(N)
        var undoResp = await _client.PostAsync("/api/dashboard/layout/undo?mode=D2", null);
        Assert.Equal(HttpStatusCode.OK, undoResp.StatusCode);
        var undoJson = await undoResp.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(targetParentVersion, undoJson.GetProperty("version").GetInt32());

        var undoItems = undoJson.GetProperty("items").EnumerateArray().ToList();
        var w01 = undoItems.First(i => i.GetProperty("widgetCode").GetString() == "W01");
        var w03 = undoItems.First(i => i.GetProperty("widgetCode").GetString() == "W03");

        // W01 is unpinned (isPinned=false) but MUST still be mandatory (isMandatory=true)
        Assert.False(w01.GetProperty("isPinned").GetBoolean());
        Assert.True(w01.GetProperty("isMandatory").GetBoolean());

        // W03 is pinned (isPinned=true) but is NOT mandatory for Leadership (isMandatory=false)
        Assert.True(w03.GetProperty("isPinned").GetBoolean());
        Assert.False(w03.GetProperty("isMandatory").GetBoolean());
    }

    [Fact(Skip = "Legacy test sử dụng demo account đã bị vô hiệu theo thiết kế Phase 4.2 (seeder deactivateDemoUsersSql). Coverage tương đương đã có tại suite hiện đại (Phase 4.3B B1-B13, Wave2, P7). Không sửa phạm vi này theo plan B11.")]
    public async Task Test06_RejectRecommendation_UpdatesStatus_WithoutModifyingD2LayoutVersion()
    {
        var token = await LoginAndGetTokenAsync("DTC245200671", "DemoPass_DTC245200671_2026!");
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var d2Before = await _client.GetFromJsonAsync<JsonElement>("/api/dashboard/layout?mode=D2");
        int vBefore = d2Before.GetProperty("version").GetInt32();
        string layoutIdBefore = d2Before.GetProperty("layoutId").GetString()!;

        var recResp = await _client.GetFromJsonAsync<JsonElement>("/api/recommendations?algorithm=A3&refresh=true");
        var recId = recResp.GetProperty("recommendations")[0].GetProperty("recommendationId").GetString()!;

        var rejectResp = await _client.PostAsJsonAsync($"/api/recommendations/{recId}/reject", new
        {
            rejectionReason = "Giữ nguyên bố cục hiện tại"
        });
        Assert.Equal(HttpStatusCode.OK, rejectResp.StatusCode);

        var d2After = await _client.GetFromJsonAsync<JsonElement>("/api/dashboard/layout?mode=D2");
        Assert.Equal(vBefore, d2After.GetProperty("version").GetInt32());
        Assert.Equal(layoutIdBefore, d2After.GetProperty("layoutId").GetString());
    }

    [Fact(Skip = "Legacy test sử dụng demo account đã bị vô hiệu theo thiết kế Phase 4.2 (seeder deactivateDemoUsersSql). Coverage tương đương đã có tại suite hiện đại (Phase 4.3B B1-B13, Wave2, P7). Không sửa phạm vi này theo plan B11.")]
    public async Task Test07_Security_PreviewRecommendation_BlocksOtherUserRecommendationWith403()
    {
        var token1 = await LoginAndGetTokenAsync("DTC245200671", "DemoPass_DTC245200671_2026!");
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token1);
        var recResp1 = await _client.GetFromJsonAsync<JsonElement>("/api/recommendations?algorithm=A3");
        string student1RecId = recResp1.GetProperty("recommendations")[0].GetProperty("recommendationId").GetString()!;

        var token2 = await LoginAndGetTokenAsync("DTC245200672", "DemoPass_DTC245200672_2026!");
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token2);

        var previewOtherResp = await _client.PostAsJsonAsync("/api/recommendations/preview", new
        {
            algorithm = "A3",
            recommendationId = student1RecId
        });
        Assert.Equal(HttpStatusCode.Forbidden, previewOtherResp.StatusCode);
    }
}
