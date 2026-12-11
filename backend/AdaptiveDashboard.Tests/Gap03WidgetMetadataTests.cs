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
/// Phase 3.8D – GAP-03 Regression Tests (W12 / W13 / W15 Widget Metadata Consistency).
/// Covers D1 (exact approved metadata), D2 (seeder idempotency & non-drift),
/// D3 (API catalog, widgets, UndoLayout consistency), and D4 (W01-W15 uniqueness & RBAC preservation).
/// </summary>
public class Gap03WidgetMetadataTests : IAsyncLifetime
{
    private const string TestJwtKey = TestInfrastructureFixtureHelper.TestOnlyJwtKey;
    private const string TestIssuer = "AdaptiveDashboardResearch.Api";
    private const string TestAudience = "AdaptiveDashboardResearch.Client";

    private const string ExpectedW12Title = "Tiến độ học tập cá nhân";
    private const string ExpectedW12Desc = "Tiến độ tích lũy tín chỉ, tiến độ chuẩn đầu ra và đồ thị GPA qua các kỳ.";
    private const string ExpectedW13Title = "Lịch học";
    private const string ExpectedW13Desc = "Thời khóa biểu các lớp học phần, phòng học và thông báo đổi lịch trong ngày.";
    private const string ExpectedW15Title = "Công việc ưu tiên";
    private const string ExpectedW15Desc = "Danh sách tác vụ cần xử lý ngay theo vai trò (duyệt điểm, nộp bài, xem lịch).";

    private readonly string? _isolatedConnectionString;
    private WebApplication? _app;
    private HttpClient? _client;
    private IServiceScope? _scope;
    private ApplicationDbContext? _db;

    public Gap03WidgetMetadataTests()
    {
        var conn = Environment.GetEnvironmentVariable("ADAPTIVE_DASHBOARD_TEST_DB_CONNECTION")
                   ?? Environment.GetEnvironmentVariable("ADAPTIVE_DASHBOARD_ISOLATED_TEST_DB_CONNECTION");
        if (TestInfrastructureFixtureHelper.TryValidateTestConnectionString(conn, out var validated, out _))
        {
            _isolatedConnectionString = validated;
        }
    }

    public async Task InitializeAsync()
    {
        if (string.IsNullOrWhiteSpace(_isolatedConnectionString))
        {
            return;
        }

        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");

        builder.Configuration["Jwt:Key"] = TestJwtKey;
        builder.Configuration["Jwt:Issuer"] = TestIssuer;
        builder.Configuration["Jwt:Audience"] = TestAudience;
        builder.Configuration["Jwt:ExpireMinutes"] = "480";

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
        builder.Services.AddScoped<ExcelImportService>();
        builder.Services.AddScoped<UserExcelImportService>();
        builder.Services.AddSingleton<IEmailService, NoOpEmailService>();

        _app = builder.Build();
        _app.UseAuthentication();
        _app.UseAuthorization();
        _app.MapControllers();

        await _app.StartAsync();

        _scope = _app.Services.CreateScope();
        _db = _scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        TestInfrastructureFixtureHelper.AssertTargetingIsolatedTestDatabase(_db);
        await AcademicP2Seeder.EnsureSchemaAndSeedAsync(_db);
        await TestInfrastructureFixtureHelper.EnsureIndependentTestAccountsAndFixturesAsync(
            _db,
            _scope.ServiceProvider.GetRequiredService<IPasswordHasher<ApplicationUser>>());

        var server = _app.Services.GetRequiredService<IServer>();
        var address = server.Features.Get<IServerAddressesFeature>()!.Addresses.First();
        _client = new HttpClient { BaseAddress = new Uri(address) };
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

    [IsolatedTestDbFact]
    public async Task Gap03_D1_D2_SeederProducesExactMetadata_AndIsIdempotent_WithoutAffectingOtherWidgets()
    {
        TestInfrastructureFixtureHelper.AssertTargetingIsolatedTestDatabase(_db!);

        var beforeOtherWidgets = await _db!.Widgets
            .AsNoTracking()
            .Where(w => w.Code != "W12" && w.Code != "W13" && w.Code != "W15")
            .OrderBy(w => w.Code)
            .Select(w => new { w.Id, w.Code, w.Name, w.Description })
            .ToListAsync();

        // Run AcademicP2Seeder a second time to verify strict idempotency (no drift)
        await AcademicP2Seeder.EnsureSchemaAndSeedAsync(_db!);

        var allWidgets = await _db!.Widgets
            .AsNoTracking()
            .Where(w => w.Status == WidgetStatuses.Active)
            .OrderBy(w => w.Code)
            .ToListAsync();

        // D4: All 15 widgets W01-W15 exist with zero duplicate codes
        Assert.Equal(15, allWidgets.Count);
        Assert.Equal(15, allWidgets.Select(w => w.Code).Distinct(StringComparer.OrdinalIgnoreCase).Count());

        var w12 = Assert.Single(allWidgets, w => w.Code == "W12");
        var w13 = Assert.Single(allWidgets, w => w.Code == "W13");
        var w15 = Assert.Single(allWidgets, w => w.Code == "W15");

        // D1: Exact approved Title & Description
        Assert.Equal(ExpectedW12Title, w12.Name);
        Assert.Equal(ExpectedW12Desc, w12.Description);
        Assert.Equal(ExpectedW13Title, w13.Name);
        Assert.Equal(ExpectedW13Desc, w13.Description);
        Assert.Equal(ExpectedW15Title, w15.Name);
        Assert.Equal(ExpectedW15Desc, w15.Description);

        // D2: W01-W11 and W14 remain completely unchanged
        var afterOtherWidgets = allWidgets
            .Where(w => w.Code != "W12" && w.Code != "W13" && w.Code != "W15")
            .OrderBy(w => w.Code)
            .Select(w => new { w.Id, w.Code, w.Name, w.Description })
            .ToList();

        Assert.Equal(beforeOtherWidgets.Count, afterOtherWidgets.Count);
        for (int i = 0; i < beforeOtherWidgets.Count; i++)
        {
            Assert.Equal(beforeOtherWidgets[i].Id, afterOtherWidgets[i].Id);
            Assert.Equal(beforeOtherWidgets[i].Code, afterOtherWidgets[i].Code);
            Assert.Equal(beforeOtherWidgets[i].Name, afterOtherWidgets[i].Name);
            Assert.Equal(beforeOtherWidgets[i].Description, afterOtherWidgets[i].Description);
        }
    }

    [IsolatedTestDbFact]
    public async Task Gap03_D3_D4_CatalogWidgetsAndUndoLayout_ReturnConsistentCanonicalMetadata_AndPreserveRbac()
    {
        var student = await _db!.Students.AsNoTracking().Include(s => s.User).FirstAsync(s => s.StudentCode == TestInfrastructureFixtureHelper.TestStudent1UserName);
        var studentToken = CreateJwtForUser(student.UserId, RoleCodes.Student, student.User.UserName!);

        using var catalogReq = new HttpRequestMessage(HttpMethod.Get, "/api/dashboard/widgets/catalog");
        catalogReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", studentToken);
        var catalogResp = await _client!.SendAsync(catalogReq);
        Assert.Equal(HttpStatusCode.OK, catalogResp.StatusCode);

        using var catalogDoc = JsonDocument.Parse(await catalogResp.Content.ReadAsStringAsync());
        var catalogItems = catalogDoc.RootElement.EnumerateArray().ToList();
        Assert.Equal(15, catalogItems.Count);
        AssertWidgetMeta(catalogItems, "W12", ExpectedW12Title, ExpectedW12Desc);
        AssertWidgetMeta(catalogItems, "W13", ExpectedW13Title, ExpectedW13Desc);
        AssertWidgetMeta(catalogItems, "W15", ExpectedW15Title, ExpectedW15Desc);

        using var widgetsReq = new HttpRequestMessage(HttpMethod.Get, "/api/dashboard/widgets");
        widgetsReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", studentToken);
        var widgetsResp = await _client!.SendAsync(widgetsReq);
        Assert.Equal(HttpStatusCode.OK, widgetsResp.StatusCode);

        using var widgetsDoc = JsonDocument.Parse(await widgetsResp.Content.ReadAsStringAsync());
        var studentWidgets = widgetsDoc.RootElement.EnumerateArray().ToList();
        var studentCodes = studentWidgets.Select(e => e.GetProperty("code").GetString()!).OrderBy(c => c).ToList();
        Assert.Equal(new[] { "W10", "W11", "W12", "W13", "W14", "W15" }, studentCodes);
        AssertWidgetMeta(studentWidgets, "W12", ExpectedW12Title, ExpectedW12Desc);
        AssertWidgetMeta(studentWidgets, "W13", ExpectedW13Title, ExpectedW13Desc);
        AssertWidgetMeta(studentWidgets, "W15", ExpectedW15Title, ExpectedW15Desc);

        // Save a D2 layout version and Undo it to verify UndoLayout returns exact Title & Description
        using var getLayoutReq = new HttpRequestMessage(HttpMethod.Get, "/api/dashboard/layout?mode=D2");
        getLayoutReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", studentToken);
        var getLayoutResp = await _client!.SendAsync(getLayoutReq);
        Assert.Equal(HttpStatusCode.OK, getLayoutResp.StatusCode);
        using var layoutDoc = JsonDocument.Parse(await getLayoutResp.Content.ReadAsStringAsync());
        var currentItems = layoutDoc.RootElement.GetProperty("items").EnumerateArray().Select((it, idx) => new
        {
            widgetId = it.GetProperty("widgetId").GetString(),
            widgetCode = it.GetProperty("widgetCode").GetString(),
            posX = it.GetProperty("posX").GetInt32(),
            posY = it.GetProperty("posY").GetInt32(),
            width = it.GetProperty("width").GetInt32(),
            height = it.GetProperty("height").GetInt32(),
            isPinned = it.GetProperty("isPinned").GetBoolean(),
            isVisible = it.GetProperty("isVisible").GetBoolean(),
            displayOrder = idx + 1
        }).ToList();

        using var saveReq = new HttpRequestMessage(HttpMethod.Put, "/api/dashboard/layout");
        saveReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", studentToken);
        saveReq.Content = JsonContent.Create(new { role = "STUDENT", mode = "D2", items = currentItems });
        var saveResp = await _client!.SendAsync(saveReq);
        Assert.Equal(HttpStatusCode.OK, saveResp.StatusCode);

        using var undoReq = new HttpRequestMessage(HttpMethod.Post, "/api/dashboard/layout/undo?mode=D2");
        undoReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", studentToken);
        var undoResp = await _client!.SendAsync(undoReq);
        Assert.Equal(HttpStatusCode.OK, undoResp.StatusCode);

        using var undoDoc = JsonDocument.Parse(await undoResp.Content.ReadAsStringAsync());
        var undoItems = undoDoc.RootElement.GetProperty("items").EnumerateArray().ToList();
        AssertUndoWidgetMeta(undoItems, "W12", ExpectedW12Title, ExpectedW12Desc);
        AssertUndoWidgetMeta(undoItems, "W13", ExpectedW13Title, ExpectedW13Desc);
        AssertUndoWidgetMeta(undoItems, "W15", ExpectedW15Title, ExpectedW15Desc);
    }

    private static void AssertWidgetMeta(List<JsonElement> items, string code, string expectedTitle, string expectedDesc)
    {
        var item = Assert.Single(items, e => e.GetProperty("code").GetString() == code);
        Assert.Equal(expectedTitle, item.GetProperty("title").GetString());
        Assert.Equal(expectedTitle, item.GetProperty("widgetName").GetString());
        Assert.Equal(expectedDesc, item.GetProperty("description").GetString());
    }

    private static void AssertUndoWidgetMeta(List<JsonElement> items, string code, string expectedTitle, string expectedDesc)
    {
        var item = Assert.Single(items, e => e.GetProperty("widgetCode").GetString() == code);
        Assert.Equal(expectedTitle, item.GetProperty("title").GetString());
        Assert.Equal(expectedDesc, item.GetProperty("description").GetString());
    }
}
