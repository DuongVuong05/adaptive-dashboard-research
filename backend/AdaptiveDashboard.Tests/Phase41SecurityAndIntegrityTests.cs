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
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.Tokens;

namespace AdaptiveDashboard.Tests;

/// <summary>
/// Phase 4.1 – Security & Data Integrity Remediation Regression Tests.
/// Covers: P1-01 (JWT), P1-02 (Admin Bootstrap), P1-03 (OTP/Reset no-log),
/// P1-06 (Student Schedule IDOR fail-closed), P1-10 (Test DB fail-closed allowlist),
/// and P1-13 (Preference Signal Integrity: no LIKE/DISLIKE double-count, idempotent Accept/Reject).
/// </summary>
public class Phase41SecurityAndIntegrityTests : IAsyncLifetime
{
    private const string TestJwtKey = TestInfrastructureFixtureHelper.TestOnlyJwtKey;
    private const string TestIssuer = "AdaptiveDashboardResearch.Api";
    private const string TestAudience = "AdaptiveDashboardResearch.Client";

    private readonly string? _isolatedConnectionString;
    private WebApplication? _app;
    private HttpClient? _client;
    private IServiceScope? _scope;
    private ApplicationDbContext? _db;

    public Phase41SecurityAndIntegrityTests()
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
            .AddApplicationPart(typeof(SchedulesController).Assembly);

        builder.Services.AddScoped<AdaptiveDashboardDomainService>();
        builder.Services.AddScoped<RecommendationEngineService>();
        builder.Services.AddScoped<IPasswordHasher<ApplicationUser>, PasswordHasher<ApplicationUser>>();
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

    // -------------------------------------------------------------------------
    // P1-01: JWT Signing Key Fail-Fast & Compromised Key Rejection
    // -------------------------------------------------------------------------
    [Fact]
    public void P1_01_JwtSigningKeyResolver_RejectsMissingShortAndCompromisedKeys_AcceptsStrongKey()
    {
        var prevAdaptive = Environment.GetEnvironmentVariable("ADAPTIVE_JWT_KEY");
        var prevSecret = Environment.GetEnvironmentVariable("JWT_SECRET");
        try
        {
            Environment.SetEnvironmentVariable("ADAPTIVE_JWT_KEY", null);
            Environment.SetEnvironmentVariable("JWT_SECRET", null);

            var emptyCfg = new ConfigurationBuilder().Build();
            Assert.Throws<InvalidOperationException>(() => JwtSigningKeyResolver.ResolveSigningKey(emptyCfg));

            var shortCfg = new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?> { ["Jwt:Key"] = "too-short-key" })
                .Build();
            Assert.Throws<InvalidOperationException>(() => JwtSigningKeyResolver.ResolveSigningKey(shortCfg));

            var leakedCfg = new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Jwt:Key"] = JwtSigningKeyResolver.CompromisedSigningKeys[0]
                })
                .Build();
            Assert.Throws<InvalidOperationException>(() => JwtSigningKeyResolver.ResolveSigningKey(leakedCfg));

            var strongKey = "FreshlyRotated_Phase41_StrongKey_WithMoreThan32Bytes_Entropy_2026!";
            var validCfg = new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?> { ["Jwt:Key"] = strongKey })
                .Build();
            Assert.Equal(strongKey, JwtSigningKeyResolver.ResolveSigningKey(validCfg));
        }
        finally
        {
            Environment.SetEnvironmentVariable("ADAPTIVE_JWT_KEY", prevAdaptive);
            Environment.SetEnvironmentVariable("JWT_SECRET", prevSecret);
        }
    }

    // -------------------------------------------------------------------------
    // P1-02: Admin Bootstrap Rejects Compromised/Weak Passwords & Never Overwrites
    // -------------------------------------------------------------------------
    [Fact]
    public void P1_02_AdminBootstrap_RejectsCompromisedAndWeakPasswords_WithoutLeakingValue()
    {
        var leaked = AdminBootstrapService.CompromisedAdminPasswords[0];
        var exLeaked = Assert.Throws<InvalidOperationException>(
            () => AdminBootstrapService.ValidateAdminPasswordPolicy(leaked));
        Assert.DoesNotContain(leaked, exLeaked.Message);

        var weak = "weakpass";
        var exWeak = Assert.Throws<InvalidOperationException>(
            () => AdminBootstrapService.ValidateAdminPasswordPolicy(weak));
        Assert.DoesNotContain(weak, exWeak.Message);

        // Valid strong password passes without throwing
        AdminBootstrapService.ValidateAdminPasswordPolicy("Strong_Rotated_Admin_Pass_99!");
    }

    // -------------------------------------------------------------------------
    // P1-03: OTP & Password Reset Never Logged When SMTP Unconfigured
    // -------------------------------------------------------------------------
    [Fact]
    public async Task P1_03_SmtpEmailService_NeverLogsOtpOrResetToken_WhenSmtpMissing()
    {
        var prevHost = Environment.GetEnvironmentVariable("SMTP_HOST");
        var prevUser = Environment.GetEnvironmentVariable("SMTP_USERNAME");
        var prevPass = Environment.GetEnvironmentVariable("SMTP_PASSWORD");
        var prevCatcher = Environment.GetEnvironmentVariable("DEV_MAIL_CATCHER_DIR");
        try
        {
            Environment.SetEnvironmentVariable("SMTP_HOST", null);
            Environment.SetEnvironmentVariable("SMTP_USERNAME", null);
            Environment.SetEnvironmentVariable("SMTP_PASSWORD", null);
            Environment.SetEnvironmentVariable("DEV_MAIL_CATCHER_DIR", null);

            var logger = new CapturingLogger<SmtpEmailService>();
            var cfg = new ConfigurationBuilder().Build();
            var svc = new SmtpEmailService(cfg, logger);

            const string secretOtp = "847291";
            const string secretToken = "tok_super_secret_reset_9876543210abcdef";
            const string secretResetUrl = "https://example.test/reset?token=" + secretToken;

            var otpSent = await svc.SendAdminLoginOtpAsync("admin@test.local", "Admin", secretOtp, 5);
            var resetSent = await svc.SendPasswordResetAsync("user@test.local", "User", secretResetUrl, 2);

            Assert.False(otpSent);
            Assert.False(resetSent);
            Assert.NotEmpty(logger.Messages);
            foreach (var msg in logger.Messages)
            {
                Assert.DoesNotContain(secretOtp, msg);
                Assert.DoesNotContain(secretToken, msg);
                Assert.DoesNotContain(secretResetUrl, msg);
            }
        }
        finally
        {
            Environment.SetEnvironmentVariable("SMTP_HOST", prevHost);
            Environment.SetEnvironmentVariable("SMTP_USERNAME", prevUser);
            Environment.SetEnvironmentVariable("SMTP_PASSWORD", prevPass);
            Environment.SetEnvironmentVariable("DEV_MAIL_CATCHER_DIR", prevCatcher);
        }
    }

    // -------------------------------------------------------------------------
    // P1-10: Test Database Safety Guard (Fail-Closed Allowlist, No Secret Leak)
    // -------------------------------------------------------------------------
    [Fact]
    public void P1_10_TestDatabaseGuard_RejectsMissingLiveRemoteAndNonTestDatabases_WithoutExposingPassword()
    {
        const string fakeSecret = "SuperSecretPwd_DoNotLeak_999!";

        Assert.False(TestInfrastructureFixtureHelper.TryValidateTestConnectionString(null, out _, out var errNull));
        Assert.Contains("ADAPTIVE_DASHBOARD_TEST_DB_CONNECTION", errNull);

        Assert.False(TestInfrastructureFixtureHelper.TryValidateTestConnectionString(
            $"Host=127.0.0.1;Port=5442;Database=adaptive_dashboard_db;Username=u;Password={fakeSecret}",
            out _, out var errLive));
        Assert.Contains("adaptive_dashboard_db", errLive);
        Assert.DoesNotContain(fakeSecret, errLive);

        Assert.False(TestInfrastructureFixtureHelper.TryValidateTestConnectionString(
            $"Host=127.0.0.1;Port=5443;Database=production_copy;Username=u;Password={fakeSecret}",
            out _, out var errNonTest));
        Assert.Contains("test", errNonTest, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(fakeSecret, errNonTest);

        Assert.False(TestInfrastructureFixtureHelper.TryValidateTestConnectionString(
            $"Host=10.0.0.55;Port=5432;Database=adaptive_dashboard_test_isolated;Username=u;Password={fakeSecret}",
            out _, out var errRemote));
        Assert.Contains("allowlist", errRemote, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(fakeSecret, errRemote);

        Assert.True(TestInfrastructureFixtureHelper.TryValidateTestConnectionString(
            "Host=127.0.0.1;Port=5443;Database=adaptive_dashboard_test_isolated;Username=adaptive_test_user;Password=ignored",
            out var valid, out var errOk));
        Assert.NotNull(valid);
        Assert.Null(errOk);
    }

    // -------------------------------------------------------------------------
    // P1-06: Student Without Profile Cannot Read All Schedules (IDOR Fail-Closed)
    // -------------------------------------------------------------------------
    [IsolatedTestDbFact]
    public async Task P1_06_StudentWithoutProfile_GetsEmptyList_And403WhenRequestingClassCode()
    {
        var orphanStudentUserId = Guid.Parse("99880000-0000-0000-0000-000000000041");
        var orphanUserName = "iso.orphan.student.p41";
        var existingUser = await _db!.Users.FirstOrDefaultAsync(u => u.Id == orphanStudentUserId);
        if (existingUser == null)
        {
            var hasher = _scope!.ServiceProvider.GetRequiredService<IPasswordHasher<ApplicationUser>>();
            existingUser = new ApplicationUser
            {
                Id = orphanStudentUserId,
                UserName = orphanUserName,
                NormalizedUserName = orphanUserName.ToUpperInvariant(),
                Email = "iso.orphan.student.p41@test.local",
                NormalizedEmail = "ISO.ORPHAN.STUDENT.P41@TEST.LOCAL",
                EmailConfirmed = true,
                FullName = "Orphan Student Test P41",
                Department = "Test",
                ActiveRoleId = null,
                IsActive = true,
                AccountStatus = AccountStatuses.Active,
                IsDemoAccount = false,
                SecurityStamp = Guid.NewGuid().ToString("N"),
                ConcurrencyStamp = Guid.NewGuid().ToString("N"),
                CreatedAt = DateTimeOffset.UtcNow,
                UpdatedAt = DateTimeOffset.UtcNow
            };
            existingUser.PasswordHash = hasher.HashPassword(existingUser, TestInfrastructureFixtureHelper.TestPassword);
            _db.Users.Add(existingUser);
            await _db.SaveChangesAsync();

            _db.UserRoles.Add(new ApplicationUserRole
            {
                UserId = orphanStudentUserId,
                RoleId = DatabaseSeeder.StudentRoleId,
                AssignedAt = DateTimeOffset.UtcNow
            });
            await _db.SaveChangesAsync();

            existingUser.ActiveRoleId = DatabaseSeeder.StudentRoleId;
            await _db.SaveChangesAsync();
        }

        // Ensure no Student profile exists for this user
        var orphanProfiles = await _db.Students.Where(s => s.UserId == orphanStudentUserId).ToListAsync();
        if (orphanProfiles.Count > 0)
        {
            _db.Students.RemoveRange(orphanProfiles);
            await _db.SaveChangesAsync();
        }

        var jwt = CreateJwtForUser(orphanStudentUserId, RoleCodes.Student, orphanUserName);

        using var reqAll = new HttpRequestMessage(HttpMethod.Get, "/api/schedules");
        reqAll.Headers.Authorization = new AuthenticationHeaderValue("Bearer", jwt);
        var respAll = await _client!.SendAsync(reqAll);
        Assert.Equal(HttpStatusCode.OK, respAll.StatusCode);
        using var docAll = JsonDocument.Parse(await respAll.Content.ReadAsStringAsync());
        Assert.Equal(0, docAll.RootElement.GetProperty("totalCount").GetInt32());
        Assert.Empty(docAll.RootElement.GetProperty("items").EnumerateArray().ToList());

        using var reqClass = new HttpRequestMessage(HttpMethod.Get, "/api/schedules?classCode=CNTTK23M");
        reqClass.Headers.Authorization = new AuthenticationHeaderValue("Bearer", jwt);
        var respClass = await _client!.SendAsync(reqClass);
        Assert.Equal(HttpStatusCode.Forbidden, respClass.StatusCode);
    }

    // -------------------------------------------------------------------------
    // P1-13: Preference Signal Integrity (No Double-Count, Idempotent Accept/Reject)
    // -------------------------------------------------------------------------
    [IsolatedTestDbFact]
    public async Task P1_13_PreferenceSignals_LikeDoesNotMutateImplicit_AndAcceptUpdatesExplicitOnce()
    {
        var student = await _db!.Students.AsNoTracking().Include(s => s.User)
            .FirstAsync(s => s.StudentCode == TestInfrastructureFixtureHelper.TestStudent2UserName);
        var jwt = CreateJwtForUser(student.UserId, RoleCodes.Student, student.User.UserName!);

        // Reset student2 preferences to clean neutral state
        using var resetReq = new HttpRequestMessage(HttpMethod.Post, "/api/preferences/reset");
        resetReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", jwt);
        var resetResp = await _client!.SendAsync(resetReq);
        Assert.Equal(HttpStatusCode.OK, resetResp.StatusCode);

        // 1. Sending LIKE to /api/interactions must NOT add +3 to ImplicitScore
        using var likeEventReq = new HttpRequestMessage(HttpMethod.Post, "/api/interactions/events");
        likeEventReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", jwt);
        likeEventReq.Content = JsonContent.Create(new
        {
            widgetCode = "W10",
            actionType = "LIKE",
            sessionId = Guid.NewGuid().ToString(),
            clientSequence = 1,
            occurredAt = DateTimeOffset.UtcNow.ToString("o"),
            dashboardMode = "D2"
        });
        var likeEventResp = await _client!.SendAsync(likeEventReq);
        Assert.Equal(HttpStatusCode.OK, likeEventResp.StatusCode);

        // 2. Sending RATING to /api/widgets/W10/feedback must update ONLY ExplicitScore, never ImplicitScore
        using var ratingReq = new HttpRequestMessage(HttpMethod.Post, "/api/widgets/W10/feedback");
        ratingReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", jwt);
        ratingReq.Content = JsonContent.Create(new { feedback = "RATING", ratingValue = 5 });
        var ratingResp = await _client!.SendAsync(ratingReq);
        Assert.Equal(HttpStatusCode.OK, ratingResp.StatusCode);

        // 3. Repeated LIKE must stay idempotent at +3.0 (not +6.0)
        using var likeFbReq = new HttpRequestMessage(HttpMethod.Post, "/api/widgets/W10/feedback");
        likeFbReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", jwt);
        likeFbReq.Content = JsonContent.Create(new { feedback = "LIKE" });
        await _client!.SendAsync(likeFbReq);

        var w10Id = await _db.Widgets.Where(w => w.Code == "W10").Select(w => w.Id).FirstAsync();
        var prefAfterLike = await _db.UserPreferences.AsNoTracking()
            .FirstAsync(p => p.UserId == student.UserId && p.RoleId == DatabaseSeeder.StudentRoleId && p.WidgetId == w10Id);
        Assert.Equal(0.0, prefAfterLike.ImplicitScore);
        Assert.Equal(3.0, prefAfterLike.ExplicitScore);

        // 4. Generate recommendations and call Accept TWICE on W11 recommendation -> ExplicitScore updates ONCE (+1.5)
        using var recReq = new HttpRequestMessage(HttpMethod.Get, "/api/recommendations?algorithm=A3&refresh=true");
        recReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", jwt);
        var recResp = await _client!.SendAsync(recReq);
        Assert.Equal(HttpStatusCode.OK, recResp.StatusCode);
        using var recDoc = JsonDocument.Parse(await recResp.Content.ReadAsStringAsync());
        var w11Rec = recDoc.RootElement.GetProperty("recommendations").EnumerateArray()
            .First(r => r.GetProperty("widgetCode").GetString() == "W11");
        var recId = w11Rec.GetProperty("recommendationId").GetString()!;

        using var accept1 = new HttpRequestMessage(HttpMethod.Post, $"/api/recommendations/{recId}/accept");
        accept1.Headers.Authorization = new AuthenticationHeaderValue("Bearer", jwt);
        accept1.Content = JsonContent.Create(new { algorithm = "A3" });
        Assert.Equal(HttpStatusCode.OK, (await _client!.SendAsync(accept1)).StatusCode);

        using var accept2 = new HttpRequestMessage(HttpMethod.Post, $"/api/recommendations/{recId}/accept");
        accept2.Headers.Authorization = new AuthenticationHeaderValue("Bearer", jwt);
        accept2.Content = JsonContent.Create(new { algorithm = "A3" });
        Assert.Equal(HttpStatusCode.OK, (await _client!.SendAsync(accept2)).StatusCode);

        var w11Id = await _db.Widgets.Where(w => w.Code == "W11").Select(w => w.Id).FirstAsync();
        var prefW11 = await _db.UserPreferences.AsNoTracking()
            .FirstAsync(p => p.UserId == student.UserId && p.RoleId == DatabaseSeeder.StudentRoleId && p.WidgetId == w11Id);
        Assert.Equal(1.5, prefW11.ExplicitScore);
        Assert.Equal(0.0, prefW11.ImplicitScore);
    }

    private sealed class CapturingLogger<T> : ILogger<T>
    {
        public List<string> Messages { get; } = new();
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
            => Messages.Add(formatter(state, exception));
    }
}
