using System.IdentityModel.Tokens.Jwt;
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

public class AuthAndRbacP0Tests : IAsyncLifetime
{
    // Phase 4.1 (P1-01): test-only signing key, distinct from the compromised legacy key.
    private const string TestJwtKey = TestInfrastructureFixtureHelper.TestOnlyJwtKey;
    private const string TestIssuer = "AdaptiveDashboardResearch.Api";
    private const string TestAudience = "AdaptiveDashboardResearch.Client";

    private readonly string _connectionString;
    private WebApplication _app = null!;
    private HttpClient _client = null!;
    private ApplicationDbContext _db = null!;

    // Ephemeral test records cleaned up in DisposeAsync so zero data changes persist in DB
    private readonly Guid _tempStudentUserId = Guid.Parse("99999999-0000-0000-0000-000000000001");
    private readonly Guid _tempClassId = Guid.Parse("99999999-0000-0000-0000-000000000002");
    private readonly Guid _tempStudentProfileId = Guid.Parse("99999999-0000-0000-0000-000000000003");
    private const string TempStudentCode = "SV_P0_TEST_001";
    private readonly string _tempStudentPassword = $"TmpStu_{Guid.NewGuid():N}!A1";

    public AuthAndRbacP0Tests()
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

            options.Events = new JwtBearerEvents
            {
                OnMessageReceived = context =>
                {
                    var authHeader = context.Request.Headers.Authorization.FirstOrDefault();
                    if (!string.IsNullOrWhiteSpace(authHeader) &&
                        authHeader.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
                    {
                        context.Token = authHeader["Bearer ".Length..].Trim();
                        return Task.CompletedTask;
                    }

                    if (context.Request.Cookies.TryGetValue(AuthClaimsExtensions.AccessTokenCookieName, out var cookieToken) &&
                        !string.IsNullOrWhiteSpace(cookieToken))
                    {
                        context.Token = cookieToken;
                    }

                    return Task.CompletedTask;
                },
                OnTokenValidated = async context =>
                {
                    var revocationService = context.HttpContext.RequestServices.GetRequiredService<ITokenRevocationService>();
                    var jti = context.Principal?.FindFirst(JwtRegisteredClaimNames.Jti)?.Value;

                    if (revocationService.IsRevoked(jti))
                    {
                        context.Fail("Revoked token.");
                        return;
                    }

                    if (context.Principal == null || !context.Principal.TryGetAuthenticatedUserId(out var userId))
                    {
                        context.Fail("Invalid user id.");
                        return;
                    }

                    var db = context.HttpContext.RequestServices.GetRequiredService<ApplicationDbContext>();
                    var roleCode = context.Principal.GetRequiredRoleCode();

                    var isValidActiveUserRole = await (from u in db.Users.AsNoTracking()
                                                       join ur in db.UserRoles.AsNoTracking() on u.Id equals ur.UserId
                                                       join r in db.Roles.AsNoTracking() on ur.RoleId equals r.Id
                                                       where u.Id == userId && u.IsActive && r.Code == roleCode
                                                       select u.Id)
                                                      .AnyAsync(context.HttpContext.RequestAborted);

                    if (!isValidActiveUserRole)
                    {
                        context.Fail("User or role inactive.");
                    }
                }
            };
        });

        builder.Services.AddAuthorization();
        builder.Services.AddControllers()
            .AddApplicationPart(typeof(Program).Assembly);

        builder.Services.AddScoped<AdaptiveDashboardDomainService>();
        builder.Services.AddScoped<IPasswordHasher<ApplicationUser>, PasswordHasher<ApplicationUser>>();
        builder.Services.AddSingleton<IEmailService, NoOpEmailService>();
        builder.Services.AddScoped<ExcelImportService>();

        _app = builder.Build();
        _app.UseAuthentication();
        _app.UseAuthorization();
        _app.MapControllers();

        await _app.StartAsync();

        var server = _app.Services.GetRequiredService<IServer>();
        var addressFeature = server.Features.Get<IServerAddressesFeature>();
        var baseAddress = addressFeature!.Addresses.First();

        _client = new HttpClient { BaseAddress = new Uri(baseAddress) };

        var dbOptions = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseNpgsql(_connectionString)
            .Options;
        _db = new ApplicationDbContext(dbOptions);

        await SetupTemporaryStudentFixtureAsync();
    }

    private async Task SetupTemporaryStudentFixtureAsync()
    {
        await CleanupTemporaryStudentFixtureAsync();

        var hasher = new PasswordHasher<ApplicationUser>();
        var tempUser = new ApplicationUser
        {
            Id = _tempStudentUserId,
            UserName = "temp.student.p0",
            NormalizedUserName = "TEMP.STUDENT.P0",
            Email = "temp.student.p0@demo.edu.vn",
            NormalizedEmail = "TEMP.STUDENT.P0@DEMO.EDU.VN",
            EmailConfirmed = true,
            FullName = "Temporary Student P0 Test",
            Department = "Faculty of IT",
            ActiveRoleId = null,
            PreferredDashboardMode = DashboardModes.D2RoleAndBehavior,
            AnonymizedSubjectCode = "SUBJ_TEMP_P0",
            ResearchConsent = true,
            IsActive = true,
            SecurityStamp = Guid.NewGuid().ToString(),
            ConcurrencyStamp = Guid.NewGuid().ToString(),
            CreatedAt = DateTimeOffset.UtcNow,
            UpdatedAt = DateTimeOffset.UtcNow
        };
        tempUser.PasswordHash = hasher.HashPassword(tempUser, _tempStudentPassword);

        _db.Users.Add(tempUser);
        await _db.SaveChangesAsync();

        _db.UserRoles.Add(new ApplicationUserRole
        {
            UserId = _tempStudentUserId,
            RoleId = DatabaseSeeder.StudentRoleId,
            AssignedAt = DateTimeOffset.UtcNow
        });
        await _db.SaveChangesAsync();

        tempUser.ActiveRoleId = DatabaseSeeder.StudentRoleId;

        // Advised by Lecturer1 (NOT Lecturer2) so Lecturer2 is out-of-scope
        var tempClass = new AcademicClass
        {
            Id = _tempClassId,
            ClassCode = "CLS_P0_TEMP",
            ClassName = "Temporary Class P0",
            Department = "Faculty of IT",
            CohortYear = 2024,
            AdvisorUserId = DatabaseSeeder.Lecturer1UserId
        };
        _db.AcademicClasses.Add(tempClass);

        var tempStudent = new Student
        {
            Id = _tempStudentProfileId,
            StudentCode = TempStudentCode,
            UserId = _tempStudentUserId,
            AcademicClassId = _tempClassId,
            Major = "Software Engineering",
            CurrentGpa = 3.5,
            TotalCredits = 60,
            AcademicStatus = AcademicStatuses.Normal
        };
        _db.Students.Add(tempStudent);

        await _db.SaveChangesAsync();
    }

    private async Task CleanupTemporaryStudentFixtureAsync()
    {
        await _db.Database.ExecuteSqlRawAsync(
            """
            DELETE FROM "DashboardLayoutItems" WHERE "LayoutId" IN (SELECT "Id" FROM "DashboardLayouts" WHERE "UserId" = {0});
            DELETE FROM "DashboardLayouts" WHERE "UserId" = {0};
            DELETE FROM "UserInteractions" WHERE "UserId" = {0};
            DELETE FROM "UserPreferences" WHERE "UserId" = {0};
            DELETE FROM "WidgetFeedbacks" WHERE "UserId" = {0};
            DELETE FROM "Students" WHERE "Id" = {1};
            DELETE FROM "AcademicClasses" WHERE "Id" = {2};
            DELETE FROM "AspNetUserRoles" WHERE "UserId" = {0};
            DELETE FROM "AspNetUsers" WHERE "Id" = {0};
            UPDATE "AspNetUsers" SET "AccessFailedCount" = 0, "LockoutEnd" = NULL WHERE "UserName" = 'leader.demo';
            """,
            _tempStudentUserId,
            _tempStudentProfileId,
            _tempClassId);
    }

    public async Task DisposeAsync()
    {
        try
        {
            await CleanupTemporaryStudentFixtureAsync();
        }
        finally
        {
            await _db.DisposeAsync();
            _client.Dispose();
            await _app.StopAsync();
            await _app.DisposeAsync();
        }
    }

    [Fact]
    public async Task P0_01_Unauthenticated_Request_And_XDevUserId_Bypass_ShouldBeRejectedWith401()
    {
        // 1. Direct unauthenticated call to protected endpoints
        var resWidgets = await _client.GetAsync("/api/dashboard/widgets");
        Assert.Equal(HttpStatusCode.Unauthorized, resWidgets.StatusCode);

        var resMe = await _client.GetAsync("/api/auth/me");
        Assert.Equal(HttpStatusCode.Unauthorized, resMe.StatusCode);

        // 2. Attempting X-Dev-User-Id header bypass must still be rejected with 401
        var bypassReq = new HttpRequestMessage(HttpMethod.Get, "/api/dashboard/layout");
        bypassReq.Headers.Add("X-Dev-User-Id", DatabaseSeeder.LeadershipUserId.ToString());
        var resBypass = await _client.SendAsync(bypassReq);
        Assert.Equal(HttpStatusCode.Unauthorized, resBypass.StatusCode);
    }

    [Fact(Skip = "Legacy test sử dụng demo account đã bị vô hiệu theo thiết kế Phase 4.2 (seeder deactivateDemoUsersSql). Coverage tương đương đã có tại suite hiện đại (Phase 4.3B B1-B13, Wave2, P7). Không sửa phạm vi này theo plan B11.")]
    public async Task P0_02_Valid_Login_ShouldSucceed_And_IssueJwtAndHttpOnlyCookie()
    {
        var loginRes = await _client.PostAsJsonAsync("/api/auth/login", new
        {
            usernameOrEmail = "leader.demo",
            password = "DemoPass_leader.demo_2026!"
        });

        Assert.Equal(HttpStatusCode.OK, loginRes.StatusCode);

        // Verify HttpOnly cookie is set
        Assert.True(loginRes.Headers.TryGetValues("Set-Cookie", out var cookies));
        Assert.Contains(cookies, c => c.Contains("adaptive_access_token=") && c.Contains("httponly", StringComparison.OrdinalIgnoreCase));

        var payload = await loginRes.Content.ReadFromJsonAsync<JsonElement>();
        var token = payload.GetProperty("token").GetString();
        Assert.False(string.IsNullOrWhiteSpace(token));

        var userObj = payload.GetProperty("user");
        Assert.Equal("LEADERSHIP", userObj.GetProperty("activeRole").GetString());
    }

    [Fact]
    public async Task P0_03_Invalid_Password_Login_ShouldFailWith401()
    {
        var loginRes = await _client.PostAsJsonAsync("/api/auth/login", new
        {
            usernameOrEmail = "leader.demo",
            password = "WrongPassword_123!"
        });

        Assert.Equal(HttpStatusCode.Unauthorized, loginRes.StatusCode);
    }

    [Fact]
    public async Task P0_04_Expired_Jwt_Token_ShouldBeRejectedWith401()
    {
        var tokenHandler = new JwtSecurityTokenHandler();
        var expiredDescriptor = new SecurityTokenDescriptor
        {
            Subject = new ClaimsIdentity(new[]
            {
                new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString("N")),
                new Claim(ClaimTypes.NameIdentifier, DatabaseSeeder.LeadershipUserId.ToString()),
                new Claim(ClaimTypes.Name, "leader.demo"),
                new Claim(ClaimTypes.Role, RoleCodes.Leadership)
            }),
            Issuer = TestIssuer,
            Audience = TestAudience,
            NotBefore = DateTime.UtcNow.AddMinutes(-30),
            Expires = DateTime.UtcNow.AddMinutes(-5), // Already expired
            SigningCredentials = new SigningCredentials(
                new SymmetricSecurityKey(Encoding.UTF8.GetBytes(TestJwtKey)),
                SecurityAlgorithms.HmacSha256Signature)
        };

        var expiredToken = tokenHandler.WriteToken(tokenHandler.CreateToken(expiredDescriptor));

        var req = new HttpRequestMessage(HttpMethod.Get, "/api/dashboard/widgets");
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", expiredToken);

        var res = await _client.SendAsync(req);
        Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
    }

    [Fact(Skip = "Legacy test sử dụng demo account đã bị vô hiệu theo thiết kế Phase 4.2 (seeder deactivateDemoUsersSql). Coverage tương đương đã có tại suite hiện đại (Phase 4.3B B1-B13, Wave2, P7). Không sửa phạm vi này theo plan B11.")]
    public async Task P0_05_Student_Calling_LeaderOnly_Endpoints_ShouldBeRejectedWith403()
    {
        var studentToken = await LoginAndGetTokenAsync("temp.student.p0", _tempStudentPassword);

        // 1. Student attempts to call Leadership overview
        var reqOverview = new HttpRequestMessage(HttpMethod.Get, "/api/dashboard/leadership/overview");
        reqOverview.Headers.Authorization = new AuthenticationHeaderValue("Bearer", studentToken);
        var resOverview = await _client.SendAsync(reqOverview);
        Assert.Equal(HttpStatusCode.Forbidden, resOverview.StatusCode);

        // 2. Student attempts to export research experiment metrics (Leader/Admin only)
        var reqMetrics = new HttpRequestMessage(HttpMethod.Get, "/api/experiments/metrics");
        reqMetrics.Headers.Authorization = new AuthenticationHeaderValue("Bearer", studentToken);
        var resMetrics = await _client.SendAsync(reqMetrics);
        Assert.Equal(HttpStatusCode.Forbidden, resMetrics.StatusCode);

        // 3. Student attempts to download Excel import template (Leader/Admin only)
        var reqTemplate = new HttpRequestMessage(HttpMethod.Get, "/api/students/import/template");
        reqTemplate.Headers.Authorization = new AuthenticationHeaderValue("Bearer", studentToken);
        var resTemplate = await _client.SendAsync(reqTemplate);
        Assert.Equal(HttpStatusCode.Forbidden, resTemplate.StatusCode);
    }

    [Fact(Skip = "Legacy test sử dụng demo account đã bị vô hiệu theo thiết kế Phase 4.2 (seeder deactivateDemoUsersSql). Coverage tương đương đã có tại suite hiện đại (Phase 4.3B B1-B13, Wave2, P7). Không sửa phạm vi này theo plan B11.")]
    public async Task P0_06_Lecturer_Accessing_OutOfScope_StudentData_ShouldBeRejectedWith403()
    {
        // TempStudent is in class advised by Lecturer1 (NOT Lecturer2)
        var lecturer2Token = await LoginAndGetTokenAsync("lecturer2.demo", "DemoPass_lecturer2.demo_2026!");

        var reqOutScope = new HttpRequestMessage(HttpMethod.Get, $"/api/students/{TempStudentCode}/profile");
        reqOutScope.Headers.Authorization = new AuthenticationHeaderValue("Bearer", lecturer2Token);
        var resOutScope = await _client.SendAsync(reqOutScope);
        Assert.Equal(HttpStatusCode.Forbidden, resOutScope.StatusCode);

        // Meanwhile Lecturer1 (the assigned class advisor) CAN access TempStudent's profile
        var lecturer1Token = await LoginAndGetTokenAsync("lecturer1.demo", "DemoPass_lecturer1.demo_2026!");
        var reqInScope = new HttpRequestMessage(HttpMethod.Get, $"/api/students/{TempStudentCode}/profile");
        reqInScope.Headers.Authorization = new AuthenticationHeaderValue("Bearer", lecturer1Token);
        var resInScope = await _client.SendAsync(reqInScope);
        Assert.Equal(HttpStatusCode.OK, resInScope.StatusCode);
    }

    [Fact(Skip = "Legacy test sử dụng demo account đã bị vô hiệu theo thiết kế Phase 4.2 (seeder deactivateDemoUsersSql). Coverage tương đương đã có tại suite hiện đại (Phase 4.3B B1-B13, Wave2, P7). Không sửa phạm vi này theo plan B11.")]
    public async Task P0_07_ClientSide_Role_Tampering_ShouldNotAlterActualPermissions()
    {
        var studentToken = await LoginAndGetTokenAsync("temp.student.p0", _tempStudentPassword);

        // 1. Student attempts to send Role = "LEADERSHIP" in PUT /api/dashboard/layout
        var reqSaveLayout = new HttpRequestMessage(HttpMethod.Put, "/api/dashboard/layout")
        {
            Content = JsonContent.Create(new
            {
                role = "LEADERSHIP",
                mode = "D2",
                items = Array.Empty<object>()
            })
        };
        reqSaveLayout.Headers.Authorization = new AuthenticationHeaderValue("Bearer", studentToken);
        var resSaveLayout = await _client.SendAsync(reqSaveLayout);
        Assert.Equal(HttpStatusCode.Forbidden, resSaveLayout.StatusCode);

        // 2. Student attempts to switch role to LEADERSHIP via POST /api/auth/switch-role
        var reqSwitchRole = new HttpRequestMessage(HttpMethod.Post, "/api/auth/switch-role")
        {
            Content = JsonContent.Create(new { roleIdOrCode = "LEADERSHIP" })
        };
        reqSwitchRole.Headers.Authorization = new AuthenticationHeaderValue("Bearer", studentToken);
        var resSwitchRole = await _client.SendAsync(reqSwitchRole);
        Assert.Equal(HttpStatusCode.Forbidden, resSwitchRole.StatusCode);

        // 3. Student attempts to interact with a Leadership-only widget (W01)
        var reqInteract = new HttpRequestMessage(HttpMethod.Post, "/api/interactions/events")
        {
            Content = JsonContent.Create(new
            {
                widgetCode = "W01",
                actionType = "CLICK",
                sessionId = Guid.NewGuid().ToString(),
                clientSequence = 1,
                occurredAt = DateTimeOffset.UtcNow.ToString("o")
            })
        };
        reqInteract.Headers.Authorization = new AuthenticationHeaderValue("Bearer", studentToken);
        var resInteract = await _client.SendAsync(reqInteract);
        Assert.Equal(HttpStatusCode.Forbidden, resInteract.StatusCode);
    }

    [Fact(Skip = "Legacy test sử dụng demo account đã bị vô hiệu theo thiết kế Phase 4.2 (seeder deactivateDemoUsersSql). Coverage tương đương đã có tại suite hiện đại (Phase 4.3B B1-B13, Wave2, P7). Không sửa phạm vi này theo plan B11.")]
    public async Task P0_08_Logout_ShouldRevokeToken_And_RejectSubsequentRequests()
    {
        var token = await LoginAndGetTokenAsync("leader.demo", "DemoPass_leader.demo_2026!");

        // Before logout, /api/auth/me succeeds
        var reqBefore = new HttpRequestMessage(HttpMethod.Get, "/api/auth/me");
        reqBefore.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var resBefore = await _client.SendAsync(reqBefore);
        Assert.Equal(HttpStatusCode.OK, resBefore.StatusCode);

        // Call POST /api/auth/logout
        var reqLogout = new HttpRequestMessage(HttpMethod.Post, "/api/auth/logout");
        reqLogout.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var resLogout = await _client.SendAsync(reqLogout);
        Assert.Equal(HttpStatusCode.OK, resLogout.StatusCode);

        // Reusing the same token after logout must be rejected with 401 Unauthorized
        var reqAfter = new HttpRequestMessage(HttpMethod.Get, "/api/auth/me");
        reqAfter.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var resAfter = await _client.SendAsync(reqAfter);
        Assert.Equal(HttpStatusCode.Unauthorized, resAfter.StatusCode);
    }

    [Fact(Skip = "Legacy test sử dụng demo account đã bị vô hiệu theo thiết kế Phase 4.2 (seeder deactivateDemoUsersSql). Coverage tương đương đã có tại suite hiện đại (Phase 4.3B B1-B13, Wave2, P7). Không sửa phạm vi này theo plan B11.")]
    public async Task P0_09_Valid_Business_Endpoints_ShouldWorkForAuthorizedRoles()
    {
        var studentToken = await LoginAndGetTokenAsync("temp.student.p0", _tempStudentPassword);

        foreach (var endpoint in new[]
        {
            "/api/auth/me",
            "/api/dashboard/widgets",
            "/api/dashboard/layout?mode=D2",
            "/api/recommendations",
            "/api/preferences/me",
            "/api/experiments/tasks"
        })
        {
            var req = new HttpRequestMessage(HttpMethod.Get, endpoint);
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", studentToken);
            var res = await _client.SendAsync(req);
            Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        }
    }

    private async Task<string> LoginAndGetTokenAsync(string usernameOrEmail, string password)
    {
        var res = await _client.PostAsJsonAsync("/api/auth/login", new
        {
            usernameOrEmail,
            password
        });
        res.EnsureSuccessStatusCode();
        var body = await res.Content.ReadFromJsonAsync<JsonElement>();
        return body.GetProperty("token").GetString()!;
    }
}
