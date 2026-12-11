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

public class WidgetAndLayoutP3Tests : IAsyncLifetime
{
    // Phase 4.1 (P1-01): test-only signing key, distinct from the compromised legacy key.
    private const string TestJwtKey = TestInfrastructureFixtureHelper.TestOnlyJwtKey;
    private const string TestIssuer = "AdaptiveDashboardResearch.Api";
    private const string TestAudience = "AdaptiveDashboardResearch.Client";

    private readonly string _connectionString;
    private WebApplication _app = null!;
    private HttpClient _client = null!;
    private ApplicationDbContext _db = null!;

    public WidgetAndLayoutP3Tests()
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
    public async Task Test01_WidgetCatalogApi_ReturnsAll15Widgets_W01_To_W15_And_19Permissions()
    {
        var permCount = await _db.WidgetRolePermissions.AsNoTracking().CountAsync(p => p.IsAllowed);
        Assert.Equal(19, permCount);

        var token = await LoginAndGetTokenAsync("leader.demo", "DemoPass_leader.demo_2026!");
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var resp = await _client.GetAsync("/api/dashboard/widgets/catalog");
        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        var catalog = await resp.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(15, catalog.GetArrayLength());

        var codes = catalog.EnumerateArray().Select(w => w.GetProperty("code").GetString()!).ToList();
        for (int i = 1; i <= 15; i++)
        {
            Assert.Contains($"W{i:00}", codes);
        }

        // Verify metadata fields on each catalog item
        foreach (var w in catalog.EnumerateArray())
        {
            Assert.False(string.IsNullOrWhiteSpace(w.GetProperty("widgetId").GetString()));
            Assert.False(string.IsNullOrWhiteSpace(w.GetProperty("widgetCode").GetString()));
            Assert.False(string.IsNullOrWhiteSpace(w.GetProperty("widgetName").GetString()));
            Assert.True(w.GetProperty("defaultWidth").GetInt32() >= 3);
            Assert.True(w.GetProperty("defaultHeight").GetInt32() >= 2);
            Assert.True(w.GetProperty("minWidth").GetInt32() >= 3);
            Assert.True(w.GetProperty("minHeight").GetInt32() >= 2);
            Assert.True(w.GetProperty("isActive").GetBoolean());
            Assert.True(w.GetProperty("supportedRoles").GetArrayLength() >= 1);
        }
    }

    [Fact(Skip = "Legacy test sử dụng demo account đã bị vô hiệu theo thiết kế Phase 4.2 (seeder deactivateDemoUsersSql). Coverage tương đương đã có tại suite hiện đại (Phase 4.3B B1-B13, Wave2, P7). Không sửa phạm vi này theo plan B11.")]
    public async Task Test02_RoleFilteredWidgetsApi_ReturnsExactPermittedWidgetsPerRole()
    {
        // Leader: 6 widgets (W01, W02, W03, W04, W14, W15)
        var leaderToken = await LoginAndGetTokenAsync("leader.demo", "DemoPass_leader.demo_2026!");
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", leaderToken);
        var leaderResp = await _client.GetFromJsonAsync<JsonElement>("/api/dashboard/widgets");
        Assert.Equal(6, leaderResp.GetArrayLength());

        // Lecturer: 7 widgets (W05, W06, W07, W08, W09, W14, W15)
        var lecturerToken = await LoginAndGetTokenAsync("lecturer1.demo", "DemoPass_lecturer1.demo_2026!");
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", lecturerToken);
        var lecturerResp = await _client.GetFromJsonAsync<JsonElement>("/api/dashboard/widgets");
        Assert.Equal(7, lecturerResp.GetArrayLength());

        // Student: 6 widgets (W10, W11, W12, W13, W14, W15)
        var studentToken = await LoginAndGetTokenAsync("DTC245200671", "DemoPass_DTC245200671_2026!");
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", studentToken);
        var studentResp = await _client.GetFromJsonAsync<JsonElement>("/api/dashboard/widgets");
        Assert.Equal(6, studentResp.GetArrayLength());
    }

    [Fact(Skip = "Legacy test sử dụng demo account đã bị vô hiệu theo thiết kế Phase 4.2 (seeder deactivateDemoUsersSql). Coverage tương đương đã có tại suite hiện đại (Phase 4.3B B1-B13, Wave2, P7). Không sửa phạm vi này theo plan B11.")]
    public async Task Test03_Leader_DoesNotSeeLecturerOrStudentOnlyWidgets_And_CannotSaveThem()
    {
        var token = await LoginAndGetTokenAsync("leader.demo", "DemoPass_leader.demo_2026!");
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var widgets = await _client.GetFromJsonAsync<JsonElement>("/api/dashboard/widgets");
        var codes = widgets.EnumerateArray().Select(w => w.GetProperty("code").GetString()!).ToHashSet();

        Assert.DoesNotContain("W05", codes);
        Assert.DoesNotContain("W10", codes);

        // Attempting to save Lecturer widget W05 in Leader layout -> 403 Forbidden
        var saveResp = await _client.PutAsJsonAsync("/api/dashboard/layout", new
        {
            role = "LEADERSHIP",
            mode = "D1",
            items = new[]
            {
                new { widgetId = "W05", widgetCode = "W05", posX = 0, posY = 0, width = 6, height = 4, isPinned = false, isVisible = true, displayOrder = 1 }
            }
        });
        Assert.Equal(HttpStatusCode.Forbidden, saveResp.StatusCode);
    }

    [Fact(Skip = "Legacy test sử dụng demo account đã bị vô hiệu theo thiết kế Phase 4.2 (seeder deactivateDemoUsersSql). Coverage tương đương đã có tại suite hiện đại (Phase 4.3B B1-B13, Wave2, P7). Không sửa phạm vi này theo plan B11.")]
    public async Task Test04_Lecturer_DoesNotSeeLeaderOrStudentOnlyWidgets_And_CannotSaveThem()
    {
        var token = await LoginAndGetTokenAsync("lecturer1.demo", "DemoPass_lecturer1.demo_2026!");
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var widgets = await _client.GetFromJsonAsync<JsonElement>("/api/dashboard/widgets");
        var codes = widgets.EnumerateArray().Select(w => w.GetProperty("code").GetString()!).ToHashSet();

        Assert.DoesNotContain("W01", codes);
        Assert.DoesNotContain("W10", codes);

        var saveResp = await _client.PutAsJsonAsync("/api/dashboard/layout", new
        {
            role = "LECTURER",
            mode = "D1",
            items = new[]
            {
                new { widgetId = "W01", widgetCode = "W01", posX = 0, posY = 0, width = 6, height = 4, isPinned = false, isVisible = true, displayOrder = 1 }
            }
        });
        Assert.Equal(HttpStatusCode.Forbidden, saveResp.StatusCode);
    }

    [Fact(Skip = "Legacy test sử dụng demo account đã bị vô hiệu theo thiết kế Phase 4.2 (seeder deactivateDemoUsersSql). Coverage tương đương đã có tại suite hiện đại (Phase 4.3B B1-B13, Wave2, P7). Không sửa phạm vi này theo plan B11.")]
    public async Task Test05_Student_DoesNotSeeLeaderOrLecturerOnlyWidgets_And_CannotSaveThem()
    {
        var token = await LoginAndGetTokenAsync("DTC245200671", "DemoPass_DTC245200671_2026!");
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var widgets = await _client.GetFromJsonAsync<JsonElement>("/api/dashboard/widgets");
        var codes = widgets.EnumerateArray().Select(w => w.GetProperty("code").GetString()!).ToHashSet();

        Assert.DoesNotContain("W01", codes);
        Assert.DoesNotContain("W05", codes);

        var saveResp = await _client.PutAsJsonAsync("/api/dashboard/layout", new
        {
            role = "STUDENT",
            mode = "D1",
            items = new[]
            {
                new { widgetId = "W01", widgetCode = "W01", posX = 0, posY = 0, width = 6, height = 4, isPinned = false, isVisible = true, displayOrder = 1 }
            }
        });
        Assert.Equal(HttpStatusCode.Forbidden, saveResp.StatusCode);
    }

    [Fact(Skip = "Legacy test sử dụng demo account đã bị vô hiệu theo thiết kế Phase 4.2 (seeder deactivateDemoUsersSql). Coverage tương đương đã có tại suite hiện đại (Phase 4.3B B1-B13, Wave2, P7). Không sửa phạm vi này theo plan B11.")]
    public async Task Test06_D0_FixedDashboard_ReturnsLockedBaselineLayout_And_RejectsModification()
    {
        var token = await LoginAndGetTokenAsync("DTC245200671", "DemoPass_DTC245200671_2026!");
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var d0Resp = await _client.GetFromJsonAsync<JsonElement>("/api/dashboard/layout?mode=D0");
        Assert.Equal("D0", d0Resp.GetProperty("mode").GetString());
        Assert.True(d0Resp.GetProperty("isLocked").GetBoolean());
        Assert.False(d0Resp.GetProperty("isDraggable").GetBoolean());
        Assert.False(d0Resp.GetProperty("isResizable").GetBoolean());
        Assert.Equal(6, d0Resp.GetProperty("items").GetArrayLength());

        var saveD0Resp = await _client.PutAsJsonAsync("/api/dashboard/layout", new
        {
            role = "STUDENT",
            mode = "D0",
            items = new[]
            {
                new { widgetId = "W10", widgetCode = "W10", posX = 6, posY = 6, width = 6, height = 4, isPinned = false, isVisible = true, displayOrder = 1 }
            }
        });
        Assert.Equal(HttpStatusCode.BadRequest, saveD0Resp.StatusCode);
    }

    [Fact(Skip = "Legacy test sử dụng demo account đã bị vô hiệu theo thiết kế Phase 4.2 (seeder deactivateDemoUsersSql). Coverage tương đương đã có tại suite hiện đại (Phase 4.3B B1-B13, Wave2, P7). Không sửa phạm vi này theo plan B11.")]
    public async Task Test07_D1_RoleBasedDashboard_ReturnsDistinctRoleSpecificLayouts()
    {
        // Leader D1 starts with W01
        var leaderToken = await LoginAndGetTokenAsync("leader.demo", "DemoPass_leader.demo_2026!");
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", leaderToken);
        await _client.PostAsync("/api/dashboard/reset?mode=D1", null);
        var leaderD1 = await _client.GetFromJsonAsync<JsonElement>("/api/dashboard/layout?mode=D1");
        Assert.Equal("W01", leaderD1.GetProperty("items")[0].GetProperty("widgetCode").GetString());

        // Lecturer D1 starts with W05
        var lecturerToken = await LoginAndGetTokenAsync("lecturer1.demo", "DemoPass_lecturer1.demo_2026!");
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", lecturerToken);
        await _client.PostAsync("/api/dashboard/reset?mode=D1", null);
        var lecturerD1 = await _client.GetFromJsonAsync<JsonElement>("/api/dashboard/layout?mode=D1");
        Assert.Equal("W05", lecturerD1.GetProperty("items")[0].GetProperty("widgetCode").GetString());

        // Student D1 starts with W10
        var studentToken = await LoginAndGetTokenAsync("DTC245200671", "DemoPass_DTC245200671_2026!");
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", studentToken);
        await _client.PostAsync("/api/dashboard/reset?mode=D1", null);
        var studentD1 = await _client.GetFromJsonAsync<JsonElement>("/api/dashboard/layout?mode=D1");
        Assert.Equal("W10", studentD1.GetProperty("items")[0].GetProperty("widgetCode").GetString());
    }

    [Fact(Skip = "Legacy test sử dụng demo account đã bị vô hiệu theo thiết kế Phase 4.2 (seeder deactivateDemoUsersSql). Coverage tương đương đã có tại suite hiện đại (Phase 4.3B B1-B13, Wave2, P7). Không sửa phạm vi này theo plan B11.")]
    public async Task Test08_DragAndDrop_UpdatesWidgetPositionX_And_PositionY()
    {
        var token = await LoginAndGetTokenAsync("DTC245200671", "DemoPass_DTC245200671_2026!");
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        await _client.PostAsync("/api/dashboard/reset?mode=D1", null);

        // Swap W10 to (posX=6, posY=4) and W11 to (posX=0, posY=0)
        var saveResp = await _client.PutAsJsonAsync("/api/dashboard/layout", new
        {
            role = "STUDENT",
            mode = "D1",
            items = new[]
            {
                new { widgetId = "W11", widgetCode = "W11", posX = 0, posY = 0, width = 6, height = 4, isPinned = true, isVisible = true, displayOrder = 1 },
                new { widgetId = "W10", widgetCode = "W10", posX = 6, posY = 4, width = 6, height = 4, isPinned = true, isVisible = true, displayOrder = 2 },
                new { widgetId = "W12", widgetCode = "W12", posX = 0, posY = 8, width = 6, height = 4, isPinned = false, isVisible = true, displayOrder = 3 },
                new { widgetId = "W13", widgetCode = "W13", posX = 6, posY = 8, width = 6, height = 4, isPinned = true, isVisible = true, displayOrder = 4 },
                new { widgetId = "W14", widgetCode = "W14", posX = 0, posY = 12, width = 6, height = 3, isPinned = true, isVisible = true, displayOrder = 5 },
                new { widgetId = "W15", widgetCode = "W15", posX = 6, posY = 12, width = 6, height = 3, isPinned = false, isVisible = true, displayOrder = 6 }
            }
        });
        Assert.Equal(HttpStatusCode.OK, saveResp.StatusCode);

        var loaded = await _client.GetFromJsonAsync<JsonElement>("/api/dashboard/layout?mode=D1");
        var w10 = loaded.GetProperty("items").EnumerateArray().First(x => x.GetProperty("widgetCode").GetString() == "W10");
        Assert.Equal(6, w10.GetProperty("posX").GetInt32());
        Assert.Equal(4, w10.GetProperty("posY").GetInt32());
    }

    [Fact(Skip = "Legacy test sử dụng demo account đã bị vô hiệu theo thiết kế Phase 4.2 (seeder deactivateDemoUsersSql). Coverage tương đương đã có tại suite hiện đại (Phase 4.3B B1-B13, Wave2, P7). Không sửa phạm vi này theo plan B11.")]
    public async Task Test09_Resize_UpdatesWidgetWidth_And_Height()
    {
        var token = await LoginAndGetTokenAsync("DTC245200671", "DemoPass_DTC245200671_2026!");
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var saveResp = await _client.PutAsJsonAsync("/api/dashboard/layout", new
        {
            role = "STUDENT",
            mode = "D1",
            items = new[]
            {
                new { widgetId = "W10", widgetCode = "W10", posX = 0, posY = 0, width = 9, height = 6, isPinned = true, isVisible = true, displayOrder = 1 },
                new { widgetId = "W11", widgetCode = "W11", posX = 0, posY = 6, width = 6, height = 4, isPinned = true, isVisible = true, displayOrder = 2 },
                new { widgetId = "W12", widgetCode = "W12", posX = 6, posY = 6, width = 6, height = 4, isPinned = false, isVisible = true, displayOrder = 3 },
                new { widgetId = "W13", widgetCode = "W13", posX = 0, posY = 10, width = 6, height = 4, isPinned = true, isVisible = true, displayOrder = 4 },
                new { widgetId = "W14", widgetCode = "W14", posX = 6, posY = 10, width = 6, height = 3, isPinned = true, isVisible = true, displayOrder = 5 },
                new { widgetId = "W15", widgetCode = "W15", posX = 0, posY = 14, width = 6, height = 3, isPinned = false, isVisible = true, displayOrder = 6 }
            }
        });
        Assert.Equal(HttpStatusCode.OK, saveResp.StatusCode);

        var loaded = await _client.GetFromJsonAsync<JsonElement>("/api/dashboard/layout?mode=D1");
        var w10 = loaded.GetProperty("items").EnumerateArray().First(x => x.GetProperty("widgetCode").GetString() == "W10");
        Assert.Equal(9, w10.GetProperty("width").GetInt32());
        Assert.Equal(6, w10.GetProperty("height").GetInt32());
    }

    [Fact(Skip = "Legacy test sử dụng demo account đã bị vô hiệu theo thiết kế Phase 4.2 (seeder deactivateDemoUsersSql). Coverage tương đương đã có tại suite hiện đại (Phase 4.3B B1-B13, Wave2, P7). Không sửa phạm vi này theo plan B11.")]
    public async Task Test10_SaveLayout_IncrementsVersion_And_EnablesUndo()
    {
        var token = await LoginAndGetTokenAsync("leader.demo", "DemoPass_leader.demo_2026!");
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var initial = await _client.GetFromJsonAsync<JsonElement>("/api/dashboard/layout?mode=D1");
        var v1 = initial.GetProperty("version").GetInt32();

        var saveResp = await _client.PutAsJsonAsync("/api/dashboard/layout", new
        {
            role = "LEADERSHIP",
            mode = "D1",
            items = new[]
            {
                new { widgetId = "W01", widgetCode = "W01", posX = 0, posY = 0, width = 6, height = 3, isPinned = true, isVisible = true, displayOrder = 1 },
                new { widgetId = "W02", widgetCode = "W02", posX = 6, posY = 0, width = 6, height = 3, isPinned = true, isVisible = true, displayOrder = 2 },
                new { widgetId = "W03", widgetCode = "W03", posX = 0, posY = 3, width = 6, height = 4, isPinned = false, isVisible = true, displayOrder = 3 },
                new { widgetId = "W04", widgetCode = "W04", posX = 6, posY = 3, width = 6, height = 4, isPinned = false, isVisible = true, displayOrder = 4 },
                new { widgetId = "W14", widgetCode = "W14", posX = 0, posY = 7, width = 6, height = 3, isPinned = true, isVisible = true, displayOrder = 5 },
                new { widgetId = "W15", widgetCode = "W15", posX = 6, posY = 7, width = 6, height = 3, isPinned = false, isVisible = true, displayOrder = 6 }
            }
        });
        Assert.Equal(HttpStatusCode.OK, saveResp.StatusCode);
        var saveJson = await saveResp.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(saveJson.GetProperty("version").GetInt32() > v1);
        Assert.True(saveJson.GetProperty("canUndo").GetBoolean());
    }

    [Fact(Skip = "Legacy test sử dụng demo account đã bị vô hiệu theo thiết kế Phase 4.2 (seeder deactivateDemoUsersSql). Coverage tương đương đã có tại suite hiện đại (Phase 4.3B B1-B13, Wave2, P7). Không sửa phạm vi này theo plan B11.")]
    public async Task Test11_RestoreLayout_AcrossReLogin_PreservesSavedCoordinates()
    {
        var token1 = await LoginAndGetTokenAsync("DTC245200671", "DemoPass_DTC245200671_2026!");
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token1);

        await _client.PutAsJsonAsync("/api/dashboard/layout", new
        {
            role = "STUDENT",
            mode = "D1",
            items = new[]
            {
                new { widgetId = "W10", widgetCode = "W10", posX = 4, posY = 2, width = 8, height = 5, isPinned = true, isVisible = true, displayOrder = 1 },
                new { widgetId = "W11", widgetCode = "W11", posX = 0, posY = 7, width = 6, height = 4, isPinned = true, isVisible = true, displayOrder = 2 },
                new { widgetId = "W12", widgetCode = "W12", posX = 6, posY = 7, width = 6, height = 4, isPinned = false, isVisible = true, displayOrder = 3 },
                new { widgetId = "W13", widgetCode = "W13", posX = 0, posY = 11, width = 6, height = 4, isPinned = true, isVisible = true, displayOrder = 4 },
                new { widgetId = "W14", widgetCode = "W14", posX = 6, posY = 11, width = 6, height = 3, isPinned = true, isVisible = true, displayOrder = 5 },
                new { widgetId = "W15", widgetCode = "W15", posX = 0, posY = 15, width = 6, height = 3, isPinned = false, isVisible = true, displayOrder = 6 }
            }
        });

        // Re-login with fresh token
        var token2 = await LoginAndGetTokenAsync("DTC245200671", "DemoPass_DTC245200671_2026!");
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token2);

        var restored = await _client.GetFromJsonAsync<JsonElement>("/api/dashboard/layout?mode=D1");
        var w10 = restored.GetProperty("items").EnumerateArray().First(x => x.GetProperty("widgetCode").GetString() == "W10");
        Assert.Equal(4, w10.GetProperty("posX").GetInt32());
        Assert.Equal(2, w10.GetProperty("posY").GetInt32());
        Assert.Equal(8, w10.GetProperty("width").GetInt32());
        Assert.Equal(5, w10.GetProperty("height").GetInt32());
    }

    [Fact(Skip = "Legacy test sử dụng demo account đã bị vô hiệu theo thiết kế Phase 4.2 (seeder deactivateDemoUsersSql). Coverage tương đương đã có tại suite hiện đại (Phase 4.3B B1-B13, Wave2, P7). Không sửa phạm vi này theo plan B11.")]
    public async Task Test12_D0_Baseline_IsNeverAlteredBy_D1_Changes()
    {
        var token = await LoginAndGetTokenAsync("DTC245200671", "DemoPass_DTC245200671_2026!");
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var d0 = await _client.GetFromJsonAsync<JsonElement>("/api/dashboard/layout?mode=D0");
        var w10 = d0.GetProperty("items").EnumerateArray().First(x => x.GetProperty("widgetCode").GetString() == "W10");
        Assert.Equal(0, w10.GetProperty("posX").GetInt32());
        Assert.Equal(0, w10.GetProperty("posY").GetInt32());
        Assert.Equal(6, w10.GetProperty("width").GetInt32());
        Assert.Equal(4, w10.GetProperty("height").GetInt32());
    }

    [Fact(Skip = "Legacy test sử dụng demo account đã bị vô hiệu theo thiết kế Phase 4.2 (seeder deactivateDemoUsersSql). Coverage tương đương đã có tại suite hiện đại (Phase 4.3B B1-B13, Wave2, P7). Không sửa phạm vi này theo plan B11.")]
    public async Task Test13_TwoUsers_WithSameRole_DoNotOverwriteEachOthersLayouts()
    {
        // User 1: DTC245200671 sets W10 width = 8
        var token1 = await LoginAndGetTokenAsync("DTC245200671", "DemoPass_DTC245200671_2026!");
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token1);
        await _client.PutAsJsonAsync("/api/dashboard/layout", new
        {
            role = "STUDENT",
            mode = "D1",
            items = new[]
            {
                new { widgetId = "W10", widgetCode = "W10", posX = 0, posY = 0, width = 8, height = 4, isPinned = true, isVisible = true, displayOrder = 1 },
                new { widgetId = "W11", widgetCode = "W11", posX = 0, posY = 4, width = 6, height = 4, isPinned = true, isVisible = true, displayOrder = 2 },
                new { widgetId = "W12", widgetCode = "W12", posX = 6, posY = 4, width = 6, height = 4, isPinned = false, isVisible = true, displayOrder = 3 },
                new { widgetId = "W13", widgetCode = "W13", posX = 0, posY = 8, width = 6, height = 4, isPinned = true, isVisible = true, displayOrder = 4 },
                new { widgetId = "W14", widgetCode = "W14", posX = 6, posY = 8, width = 6, height = 3, isPinned = true, isVisible = true, displayOrder = 5 },
                new { widgetId = "W15", widgetCode = "W15", posX = 0, posY = 12, width = 6, height = 3, isPinned = false, isVisible = true, displayOrder = 6 }
            }
        });

        // User 2: DTC245200672 sets W10 width = 12
        var token2 = await LoginAndGetTokenAsync("DTC245200672", "DemoPass_DTC245200672_2026!");
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token2);
        await _client.PutAsJsonAsync("/api/dashboard/layout", new
        {
            role = "STUDENT",
            mode = "D1",
            items = new[]
            {
                new { widgetId = "W10", widgetCode = "W10", posX = 0, posY = 0, width = 12, height = 4, isPinned = true, isVisible = true, displayOrder = 1 },
                new { widgetId = "W11", widgetCode = "W11", posX = 0, posY = 4, width = 6, height = 4, isPinned = true, isVisible = true, displayOrder = 2 },
                new { widgetId = "W12", widgetCode = "W12", posX = 6, posY = 4, width = 6, height = 4, isPinned = false, isVisible = true, displayOrder = 3 },
                new { widgetId = "W13", widgetCode = "W13", posX = 0, posY = 8, width = 6, height = 4, isPinned = true, isVisible = true, displayOrder = 4 },
                new { widgetId = "W14", widgetCode = "W14", posX = 6, posY = 8, width = 6, height = 3, isPinned = true, isVisible = true, displayOrder = 5 },
                new { widgetId = "W15", widgetCode = "W15", posX = 0, posY = 12, width = 6, height = 3, isPinned = false, isVisible = true, displayOrder = 6 }
            }
        });

        // Verify User 1 still has width = 8
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token1);
        var layout1 = await _client.GetFromJsonAsync<JsonElement>("/api/dashboard/layout?mode=D1");
        var u1W10 = layout1.GetProperty("items").EnumerateArray().First(x => x.GetProperty("widgetCode").GetString() == "W10");
        Assert.Equal(8, u1W10.GetProperty("width").GetInt32());
    }

    [Fact(Skip = "Legacy test sử dụng demo account đã bị vô hiệu theo thiết kế Phase 4.2 (seeder deactivateDemoUsersSql). Coverage tương đương đã có tại suite hiện đại (Phase 4.3B B1-B13, Wave2, P7). Không sửa phạm vi này theo plan B11.")]
    public async Task Test14_P4_Integration_MOVE_And_RESIZE_Events_AreRecordedInPostgreSQL()
    {
        var token = await LoginAndGetTokenAsync("DTC245200671", "DemoPass_DTC245200671_2026!");
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var sessionId = Guid.NewGuid().ToString();

        var moveResp = await _client.PostAsJsonAsync("/api/interactions/events", new
        {
            widgetCode = "W10",
            actionType = "MOVE",
            sessionId,
            clientSequence = 1,
            occurredAt = DateTimeOffset.UtcNow.ToString("o"),
            dashboardMode = "D1",
            metadata = new { from = new { x = 0, y = 0 }, to = new { x = 6, y = 0 } }
        });
        Assert.Equal(HttpStatusCode.OK, moveResp.StatusCode);

        var resizeResp = await _client.PostAsJsonAsync("/api/interactions/events", new
        {
            widgetCode = "W10",
            actionType = "RESIZE",
            sessionId,
            clientSequence = 2,
            occurredAt = DateTimeOffset.UtcNow.ToString("o"),
            dashboardMode = "D1",
            metadata = new { from = new { w = 6, h = 4 }, to = new { w = 8, h = 5 } }
        });
        Assert.Equal(HttpStatusCode.OK, resizeResp.StatusCode);

        var history = await _client.GetFromJsonAsync<JsonElement>("/api/interactions/history?limit=5");
        var actions = history.EnumerateArray().Select(e => e.GetProperty("actionType").GetString()!).ToList();
        Assert.Contains("MOVE", actions);
        Assert.Contains("RESIZE", actions);
    }

    [Fact(Skip = "Legacy test sử dụng demo account đã bị vô hiệu theo thiết kế Phase 4.2 (seeder deactivateDemoUsersSql). Coverage tương đương đã có tại suite hiện đại (Phase 4.3B B1-B13, Wave2, P7). Không sửa phạm vi này theo plan B11.")]
    public async Task Test15_P6_Compatibility_UndoLayout_RestoresParentVersion_And_RecommendationsWork()
    {
        var token = await LoginAndGetTokenAsync("DTC245200671", "DemoPass_DTC245200671_2026!");
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var beforeSave = await _client.GetFromJsonAsync<JsonElement>("/api/dashboard/layout?mode=D1");
        var parentVersion = beforeSave.GetProperty("version").GetInt32();

        var saveResp = await _client.PutAsJsonAsync("/api/dashboard/layout", new
        {
            role = "STUDENT",
            mode = "D1",
            items = new[]
            {
                new { widgetId = "W10", widgetCode = "W10", posX = 0, posY = 0, width = 10, height = 5, isPinned = true, isVisible = true, displayOrder = 1 },
                new { widgetId = "W11", widgetCode = "W11", posX = 0, posY = 5, width = 6, height = 4, isPinned = true, isVisible = true, displayOrder = 2 },
                new { widgetId = "W12", widgetCode = "W12", posX = 6, posY = 5, width = 6, height = 4, isPinned = false, isVisible = true, displayOrder = 3 },
                new { widgetId = "W13", widgetCode = "W13", posX = 0, posY = 9, width = 6, height = 4, isPinned = true, isVisible = true, displayOrder = 4 },
                new { widgetId = "W14", widgetCode = "W14", posX = 6, posY = 9, width = 6, height = 3, isPinned = true, isVisible = true, displayOrder = 5 },
                new { widgetId = "W15", widgetCode = "W15", posX = 0, posY = 13, width = 6, height = 3, isPinned = false, isVisible = true, displayOrder = 6 }
            }
        });
        Assert.Equal(HttpStatusCode.OK, saveResp.StatusCode);

        var undoResp = await _client.PostAsync("/api/dashboard/layout/undo?mode=D1", null);
        Assert.Equal(HttpStatusCode.OK, undoResp.StatusCode);
        var undoJson = await undoResp.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(parentVersion, undoJson.GetProperty("version").GetInt32());

        // Also verify P6 Recommendations API works
        var recResp = await _client.GetAsync("/api/recommendations");
        Assert.Equal(HttpStatusCode.OK, recResp.StatusCode);
    }

    [Fact(Skip = "Legacy test sử dụng demo account đã bị vô hiệu theo thiết kế Phase 4.2 (seeder deactivateDemoUsersSql). Coverage tương đương đã có tại suite hiện đại (Phase 4.3B B1-B13, Wave2, P7). Không sửa phạm vi này theo plan B11.")]
    public async Task Test16_Hotfix_BugP301_ModeValidation_AcceptsValidModes_And_RejectsInvalidOrEmptyModesWith400()
    {
        var token = await LoginAndGetTokenAsync("DTC245200671", "DemoPass_DTC245200671_2026!");
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        // 1. Valid modes D0, D1, D2 (and lowercase d0, d1, d2) -> 200 OK
        var resD0 = await _client.GetAsync("/api/dashboard/layout?mode=D0");
        Assert.Equal(HttpStatusCode.OK, resD0.StatusCode);

        var resD1 = await _client.GetAsync("/api/dashboard/layout?mode=D1");
        Assert.Equal(HttpStatusCode.OK, resD1.StatusCode);

        var resD2 = await _client.GetAsync("/api/dashboard/layout?mode=D2");
        Assert.Equal(HttpStatusCode.OK, resD2.StatusCode);

        var resLowerD1 = await _client.GetAsync("/api/dashboard/layout?mode=d1");
        Assert.Equal(HttpStatusCode.OK, resLowerD1.StatusCode);

        // 2. Omitted mode query parameter on GET -> defaults to D1 per contract (200 OK)
        var resOmitted = await _client.GetAsync("/api/dashboard/layout");
        Assert.Equal(HttpStatusCode.OK, resOmitted.StatusCode);
        var omittedJson = await resOmitted.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("D1", omittedJson.GetProperty("mode").GetString());

        // 3. Invalid mode=ABC -> 400 BadRequest (never silently falls back to D0 or D1)
        var resInvalid = await _client.GetAsync("/api/dashboard/layout?mode=ABC");
        Assert.Equal(HttpStatusCode.BadRequest, resInvalid.StatusCode);

        // 4. Empty mode= -> 400 BadRequest
        var resEmpty = await _client.GetAsync("/api/dashboard/layout?mode=");
        Assert.Equal(HttpStatusCode.BadRequest, resEmpty.StatusCode);

        // 5. PUT /api/dashboard/layout with invalid or empty mode -> 400 BadRequest
        var putInvalidResp = await _client.PutAsJsonAsync("/api/dashboard/layout", new
        {
            role = "STUDENT",
            mode = "ABC",
            items = Array.Empty<object>()
        });
        Assert.Equal(HttpStatusCode.BadRequest, putInvalidResp.StatusCode);

        var putEmptyResp = await _client.PutAsJsonAsync("/api/dashboard/layout", new
        {
            role = "STUDENT",
            mode = "",
            items = Array.Empty<object>()
        });
        Assert.Equal(HttpStatusCode.BadRequest, putEmptyResp.StatusCode);
    }
}
