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

/// <summary>
/// Custom Fact attribute ensuring integration tests NEVER execute against the live database.
/// Runs only when ADAPTIVE_DASHBOARD_ISOLATED_TEST_DB_CONNECTION is explicitly configured to a non-live database.
/// </summary>
public sealed class IsolatedTestDbFactAttribute : FactAttribute
{
    public IsolatedTestDbFactAttribute()
    {
        var conn = Environment.GetEnvironmentVariable("ADAPTIVE_DASHBOARD_TEST_DB_CONNECTION")
                   ?? Environment.GetEnvironmentVariable("ADAPTIVE_DASHBOARD_ISOLATED_TEST_DB_CONNECTION");
        if (!TestInfrastructureFixtureHelper.TryValidateTestConnectionString(conn, out _, out var errorReason))
        {
            Skip = errorReason;
        }
    }
}

/// <summary>
/// Phase 1 Task 2 Mandatory RBAC & Data-Scope Integration Tests.
/// Verifies BOTH HTTP status codes AND JSON response payload isolation across STUDENT, LECTURER, and LEADERSHIP roles.
/// </summary>
public class Phase1RbacDataScopeTests : IAsyncLifetime
{
    private const string TestJwtKey = TestInfrastructureFixtureHelper.TestOnlyJwtKey;
    private const string TestIssuer = "AdaptiveDashboardResearch.Api";
    private const string TestAudience = "AdaptiveDashboardResearch.Client";

    private readonly string? _isolatedConnectionString;
    private WebApplication? _app;
    private HttpClient? _client;
    private ApplicationDbContext? _db;

    public Phase1RbacDataScopeTests()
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
            .AddApplicationPart(typeof(AdaptiveDashboard.Backend.Controllers.DashboardController).Assembly);

        builder.Services.AddScoped<AdaptiveDashboardDomainService>();
        builder.Services.AddScoped<RecommendationEngineService>();
        builder.Services.AddScoped<IPasswordHasher<ApplicationUser>, PasswordHasher<ApplicationUser>>();
        builder.Services.AddScoped<ExcelImportService>();
        builder.Services.AddScoped<UserExcelImportService>();

        _app = builder.Build();
        _app.UseAuthentication();
        _app.UseAuthorization();
        _app.MapControllers();

        await _app.StartAsync();

        var scope = _app.Services.CreateScope();
        _db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        TestInfrastructureFixtureHelper.AssertTargetingIsolatedTestDatabase(_db);
        await AcademicP2Seeder.EnsureSchemaAndSeedAsync(_db);
        await TestInfrastructureFixtureHelper.EnsureIndependentTestAccountsAndFixturesAsync(
            _db,
            scope.ServiceProvider.GetRequiredService<IPasswordHasher<ApplicationUser>>());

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
    public async Task Scenario01_Student_OverviewWithoutClassCode_ReturnsOnlyPersonalData()
    {
        var student = await _db!.Students.AsNoTracking().Include(s => s.User).FirstAsync(s => s.StudentCode == TestInfrastructureFixtureHelper.TestStudent1UserName);
        _client!.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", CreateJwtForUser(student.UserId, RoleCodes.Student, student.User.UserName!));

        var resp = await _client.GetAsync("/api/dashboard/overview");
        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);

        var json = await resp.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(1, json.GetProperty("kpis").GetProperty("totalStudents").GetInt32());

        var topStudents = json.GetProperty("topStudents").EnumerateArray().ToList();
        Assert.Single(topStudents);
        Assert.Equal(TestInfrastructureFixtureHelper.TestStudent1UserName, topStudents[0].GetProperty("studentCode").GetString());

        foreach (var followUp in json.GetProperty("followUpStudents").EnumerateArray())
        {
            Assert.Equal(TestInfrastructureFixtureHelper.TestStudent1UserName, followUp.GetProperty("studentCode").GetString());
        }
    }

    [IsolatedTestDbFact]
    public async Task Scenario02_Student_StatisticsWithoutClassCode_ReturnsOnlyPersonalData()
    {
        var student = await _db!.Students.AsNoTracking().Include(s => s.User).FirstAsync(s => s.StudentCode == TestInfrastructureFixtureHelper.TestStudent1UserName);
        _client!.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", CreateJwtForUser(student.UserId, RoleCodes.Student, student.User.UserName!));

        var resp = await _client.GetAsync("/api/dashboard/statistics");
        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);

        var json = await resp.Content.ReadFromJsonAsync<JsonElement>();
        var ranking = json.GetProperty("studentRanking").EnumerateArray().ToList();
        Assert.Single(ranking);
        Assert.Equal(TestInfrastructureFixtureHelper.TestStudent1UserName, ranking[0].GetProperty("studentCode").GetString());

        // Student has 5 personal enrollments, NOT 30 class enrollments
        Assert.Equal(5, json.GetProperty("totalEnrollments").GetInt32());
    }

    [IsolatedTestDbFact]
    public async Task Scenario03_Student_PassingForeignClassCode_IsRejectedWith403()
    {
        var student = await _db!.Students.AsNoTracking().Include(s => s.User).FirstAsync(s => s.StudentCode == TestInfrastructureFixtureHelper.TestStudent1UserName);
        _client!.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", CreateJwtForUser(student.UserId, RoleCodes.Student, student.User.UserName!));

        Assert.Equal(HttpStatusCode.Forbidden, (await _client.GetAsync("/api/dashboard/overview?classCode=KTPMK23A")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.GetAsync("/api/dashboard/statistics?classCode=KTPMK23A")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.GetAsync("/api/dashboard/grades?classCode=KTPMK23A")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.GetAsync("/api/dashboard/assignments?classCode=KTPMK23A")).StatusCode);
    }

    [IsolatedTestDbFact]
    public async Task Scenario04_Student_AttemptingToViewOtherStudentProfileOrGrades_IsRejectedWith403()
    {
        var student = await _db!.Students.AsNoTracking().Include(s => s.User).FirstAsync(s => s.StudentCode == TestInfrastructureFixtureHelper.TestStudent1UserName);
        _client!.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", CreateJwtForUser(student.UserId, RoleCodes.Student, student.User.UserName!));

        Assert.Equal(HttpStatusCode.Forbidden, (await _client.GetAsync($"/api/students/{TestInfrastructureFixtureHelper.TestStudent2UserName}/profile")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.GetAsync($"/api/dashboard/grades?studentCode={TestInfrastructureFixtureHelper.TestStudent2UserName}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.GetAsync($"/api/grades?studentCode={TestInfrastructureFixtureHelper.TestStudent2UserName}")).StatusCode);
    }

    [IsolatedTestDbFact]
    public async Task Scenario05_Student_CallingSystemWideStudentListApi_IsRejectedWith403()
    {
        var student = await _db!.Students.AsNoTracking().Include(s => s.User).FirstAsync(s => s.StudentCode == TestInfrastructureFixtureHelper.TestStudent1UserName);
        _client!.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", CreateJwtForUser(student.UserId, RoleCodes.Student, student.User.UserName!));

        var resp = await _client.GetAsync("/api/students");
        Assert.Equal(HttpStatusCode.Forbidden, resp.StatusCode);
    }

    [IsolatedTestDbFact]
    public async Task Scenario06_Lecturer_ViewingAssignedClass_SucceedsWithScopedData()
    {
        _client!.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", CreateJwtForUser(TestInfrastructureFixtureHelper.TestLecturer1UserId, RoleCodes.Lecturer, TestInfrastructureFixtureHelper.TestLecturer1UserName));

        var resp = await _client.GetAsync($"/api/dashboard/overview?classCode={TestInfrastructureFixtureHelper.TestAssignedClassCode}");
        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        var json = await resp.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(3, json.GetProperty("kpis").GetProperty("totalStudents").GetInt32());
    }

    [IsolatedTestDbFact]
    public async Task Scenario07_Lecturer_ViewingUnassignedClass_IsRejectedWith403()
    {
        _client!.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", CreateJwtForUser(TestInfrastructureFixtureHelper.TestLecturer2UserId, RoleCodes.Lecturer, TestInfrastructureFixtureHelper.TestLecturer2UserName));

        Assert.Equal(HttpStatusCode.Forbidden, (await _client.GetAsync("/api/dashboard/overview?classCode=KTPMK23A")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.GetAsync("/api/dashboard/statistics?classCode=KTPMK23A")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.GetAsync("/api/students?classCode=KTPMK23A")).StatusCode);
    }

    [IsolatedTestDbFact]
    public async Task Scenario08_Leadership_ViewingAggregatedStatistics_Succeeds()
    {
        _client!.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", CreateJwtForUser(TestInfrastructureFixtureHelper.TestLeadershipUserId, RoleCodes.Leadership, TestInfrastructureFixtureHelper.TestLeadershipUserName));

        var expectedCnttStudents = await _db!.Students.AsNoTracking()
            .CountAsync(s => s.AcademicClass.ClassCode == "CNTTK23M");
        var expectedCnttEnrollments = await _db.Enrollments.AsNoTracking()
            .CountAsync(e => e.Student.AcademicClass.ClassCode == "CNTTK23M");

        // Must include original 6 + 3 W08 synthetic at-risk students (DEC-03 / Batch D)
        Assert.True(expectedCnttStudents >= 9);
        Assert.True(expectedCnttEnrollments >= 45);

        var ovResp = await _client.GetAsync("/api/dashboard/overview?classCode=CNTTK23M");
        Assert.Equal(HttpStatusCode.OK, ovResp.StatusCode);
        var ovJson = await ovResp.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(expectedCnttStudents, ovJson.GetProperty("kpis").GetProperty("totalStudents").GetInt32());

        var statResp = await _client.GetAsync("/api/dashboard/statistics?classCode=CNTTK23M");
        Assert.Equal(HttpStatusCode.OK, statResp.StatusCode);
        var statJson = await statResp.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(expectedCnttEnrollments, statJson.GetProperty("totalEnrollments").GetInt32());
    }
}
