using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Encodings.Web;
using System.Text.Json;
using AdaptiveDashboard.Backend.Controllers;
using AdaptiveDashboard.Backend.Data;
using AdaptiveDashboard.Backend.Entities;
using AdaptiveDashboard.Backend.Models;
using AdaptiveDashboard.Backend.Security;
using AdaptiveDashboard.Backend.Seeding;
using AdaptiveDashboard.Backend.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.HttpsPolicy;
using Microsoft.Extensions.Logging;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace AdaptiveDashboard.Tests;

/// <summary>
/// Phase 4.2 — P1-04 (HTTPS/ForwardedHeaders/HSTS) & P1-05 (Rate Limiting) regression tests.
/// Middleware parity host: UseForwardedHeaders -> HSTS/HTTPS guard -> UseRateLimiter, matching Program.cs.
/// </summary>
public class Phase42SecurityRemediationTests
{
    private const string TestJwtKey = TestInfrastructureFixtureHelper.TestOnlyJwtKey;
    private const string TestIssuer = "AdaptiveDashboardResearch.Api";
    private const string TestAudience = "AdaptiveDashboardResearch.Client";

    private readonly string? _isolatedConnectionString;

    public Phase42SecurityRemediationTests()
    {
        var conn = Environment.GetEnvironmentVariable("ADAPTIVE_DASHBOARD_TEST_DB_CONNECTION")
                   ?? Environment.GetEnvironmentVariable("ADAPTIVE_DASHBOARD_ISOLATED_TEST_DB_CONNECTION");
        if (TestInfrastructureFixtureHelper.TryValidateTestConnectionString(conn, out var validated, out _))
        {
            _isolatedConnectionString = validated;
        }
    }

    private sealed record HostSpec(
        bool EnforceHttps = false,
        bool EnableHsts = false,
        bool ClearTrustedLoopback = false,
        int LoginPermit = 30,
        int EmailPermit = 5,
        int VerifyPermit = 15,
        string? DbConnectionString = null);

    private static async Task<(WebApplication App, HttpClient Client)> BuildHostAsync(HostSpec spec)
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");

        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["RateLimiting:LoginPermitLimit"] = spec.LoginPermit.ToString(),
            ["RateLimiting:LoginWindowMinutes"] = "1",
            ["RateLimiting:EmailTriggerPermitLimit"] = spec.EmailPermit.ToString(),
            ["RateLimiting:EmailTriggerWindowMinutes"] = "5",
            ["RateLimiting:TokenVerifyPermitLimit"] = spec.VerifyPermit.ToString(),
            ["RateLimiting:TokenVerifyWindowMinutes"] = "5",
            ["Jwt:Key"] = TestJwtKey,
            ["Jwt:Issuer"] = TestIssuer,
            ["Jwt:Audience"] = TestAudience,
            ["Jwt:ExpireMinutes"] = "480"
        });

        var transport = new SecurityTransportOptions
        {
            EnforceHttps = spec.EnforceHttps,
            EnableHsts = spec.EnableHsts,
            HstsMaxAgeDays = 365,
            TrustedNetworks = "10.88.0.0/24",
            TrustedProxies = string.Empty,
            ForwardLimit = 2
        };
        builder.Services.AddSingleton(transport);
        builder.Services.AddSingleton<IOptions<SecurityTransportOptions>>(
            sp => Options.Create(sp.GetRequiredService<SecurityTransportOptions>()));

        builder.Services.AddAdaptiveRateLimiting(builder.Configuration);

        // Minimal auth scheme so [Authorize] endpoints challenge with 401 (instead of 500)
        // when no token is supplied; the handler itself never authenticates anyone.
        builder.Services.AddAuthentication("TestBearer")
            .AddScheme<AuthenticationSchemeOptions, NeverAuthenticatingHandler>("TestBearer", _ => { });

        // Test host clears the built-in loopback exclusions so HSTS emission is observable.
        builder.Services.Configure<HstsOptions>(hsts => hsts.ExcludedHosts.Clear());

        if (spec.DbConnectionString is not null)
        {
            builder.Services.AddDbContext<ApplicationDbContext>(o => o.UseNpgsql(spec.DbConnectionString));
            builder.Services.AddScoped<IPasswordHasher<ApplicationUser>, PasswordHasher<ApplicationUser>>();
            builder.Services.AddSingleton<ITokenRevocationService, InMemoryTokenRevocationService>();
            builder.Services.AddSingleton<IEmailService, NoOpEmailService>();
        }

        builder.Services.AddControllers().AddApplicationPart(typeof(AuthController).Assembly);

        var app = builder.Build();

        // Middleware parity with Program.cs (P1-04 + P1-05 ordering).
        var fho = new ForwardedHeadersOptions
        {
            ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto,
            ForwardLimit = 2
        };
        if (spec.ClearTrustedLoopback)
        {
            fho.KnownNetworks.Clear();
            fho.KnownProxies.Clear();
        }
        foreach (var network in transport.ParsedTrustedNetworks())
        {
            fho.KnownNetworks.Add(network);
        }
        app.UseForwardedHeaders(fho);

        if (transport.EnableHsts)
        {
            // Production HSTS excludes loopback hosts by design; clear the exclusions in the
            // test host so we can assert the Strict-Transport-Security header is emitted.
            app.UseHsts();
        }

        if (transport.EnforceHttps)
        {
            app.Use(async (context, next) =>
            {
                if (context.Request.Path.StartsWithSegments("/api/health"))
                {
                    await next();
                    return;
                }

                if (!context.Request.IsHttps)
                {
                    context.Response.StatusCode = StatusCodes.Status426UpgradeRequired;
                    context.Response.ContentType = "application/json";
                    await context.Response.WriteAsJsonAsync(new
                    {
                        message = "Kết nối phải sử dụng HTTPS. Vui lòng truy cập hệ thống qua địa chỉ https:// (giao thức HTTP không được chấp nhận)."
                    });
                    return;
                }

                await next();
            });
        }

        app.UseRateLimiter();
        app.MapControllers();

        app.MapGet("/api/health", () => Results.Ok(new { status = "healthy" }))
           .AllowAnonymous()
           .DisableRateLimiting();

        // Test-only probes for observing the middleware behaviour.
        app.MapGet("/test/transport-info", (HttpContext ctx) => Results.Ok(new
        {
            https = ctx.Request.IsHttps,
            scheme = ctx.Request.Scheme,
            ip = ctx.Connection.RemoteIpAddress?.ToString()
        })).AllowAnonymous().DisableRateLimiting();

        app.MapGet("/test/limited-login", () => Results.Ok(new { ok = true }))
           .AllowAnonymous()
           .RequireRateLimiting(RateLimitPolicies.AuthLogin);

        app.MapGet("/test/limited-email", () => Results.Ok(new { ok = true }))
           .AllowAnonymous()
           .RequireRateLimiting(RateLimitPolicies.AuthEmailTrigger);

        app.MapGet("/test/limited-verify", () => Results.Ok(new { ok = true }))
           .AllowAnonymous()
           .RequireRateLimiting(RateLimitPolicies.AuthTokenVerify);

        await app.StartAsync();
        var server = app.Services.GetRequiredService<IServer>();
        var address = server.Features.Get<IServerAddressesFeature>()!.Addresses.First();
        return (app, new HttpClient { BaseAddress = new Uri(address) });
    }

    private static HttpRequestMessage WithForwardedFor(HttpRequestMessage request, string ip, string proto = "https")
    {
        request.Headers.Add("X-Forwarded-For", ip);
        request.Headers.Add("X-Forwarded-Proto", proto);
        return request;
    }

    private sealed class NeverAuthenticatingHandler : AuthenticationHandler<AuthenticationSchemeOptions>
    {
        public NeverAuthenticatingHandler(
            IOptionsMonitor<AuthenticationSchemeOptions> options,
            ILoggerFactory logger,
            UrlEncoder encoder)
            : base(options, logger, encoder)
        {
        }

        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
            => Task.FromResult(AuthenticateResult.NoResult());
    }

    // =========================================================================
    // P1-04: ForwardedHeaders trust model
    // =========================================================================

    [Fact]
    public async Task P104_ForwardedProto_FromTrustedProxy_IsRespected()
    {
        var (app, client) = await BuildHostAsync(new HostSpec());
        try
        {
            using var req = WithForwardedFor(new HttpRequestMessage(HttpMethod.Get, "/test/transport-info"), "203.0.113.10");
            var resp = await client.SendAsync(req);
            Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
            using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync());
            Assert.True(doc.RootElement.GetProperty("https").GetBoolean());
            Assert.Equal("203.0.113.10", doc.RootElement.GetProperty("ip").GetString());
        }
        finally { await app.StopAsync(); await app.DisposeAsync(); }
    }

    [Fact]
    public async Task P104_ForwardedProto_FromUntrustedProxy_IsIgnored()
    {
        var (app, client) = await BuildHostAsync(new HostSpec(ClearTrustedLoopback: true));
        try
        {
            using var req = WithForwardedFor(new HttpRequestMessage(HttpMethod.Get, "/test/transport-info"), "203.0.113.10");
            var resp = await client.SendAsync(req);
            Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
            using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync());
            Assert.False(doc.RootElement.GetProperty("https").GetBoolean());
            Assert.Equal("127.0.0.1", doc.RootElement.GetProperty("ip").GetString());
        }
        finally { await app.StopAsync(); await app.DisposeAsync(); }
    }

    [Fact]
    public async Task P104_EnforceHttps_RejectsPlainHttp_HealthStillWorks_AndHstsEmittedOverHttps()
    {
        var (app, client) = await BuildHostAsync(new HostSpec(EnforceHttps: true, EnableHsts: true));
        try
        {
            // Plain HTTP -> 426 with JSON message (except /api/health).
            var plainResp = await client.GetAsync("/test/transport-info");
            Assert.Equal(HttpStatusCode.UpgradeRequired, plainResp.StatusCode);
            using var plainDoc = JsonDocument.Parse(await plainResp.Content.ReadAsStringAsync());
            Assert.False(string.IsNullOrWhiteSpace(plainDoc.RootElement.GetProperty("message").GetString()));

            // /api/health stays reachable over plain HTTP (Docker healthcheck).
            var healthResp = await client.GetAsync("/api/health");
            Assert.Equal(HttpStatusCode.OK, healthResp.StatusCode);

            // HTTPS via trusted proxy -> 200 + Strict-Transport-Security header.
            using var httpsReq = WithForwardedFor(new HttpRequestMessage(HttpMethod.Get, "/test/transport-info"), "203.0.113.10");
            var httpsResp = await client.SendAsync(httpsReq);
            Assert.Equal(HttpStatusCode.OK, httpsResp.StatusCode);
            Assert.True(httpsResp.Headers.TryGetValues("Strict-Transport-Security", out var hstsValues));
            Assert.Contains(hstsValues, v => v.Contains("max-age=", StringComparison.OrdinalIgnoreCase));
        }
        finally { await app.StopAsync(); await app.DisposeAsync(); }
    }

    [Fact]
    public async Task P104_EnforceHttpsFalse_PlainHttpStillWorks()
    {
        var (app, client) = await BuildHostAsync(new HostSpec());
        try
        {
            var resp = await client.GetAsync("/test/transport-info");
            Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        }
        finally { await app.StopAsync(); await app.DisposeAsync(); }
    }

    // =========================================================================
    // P1-05: Rate limiting — 429 format, per-IP buckets, health/interactions untouched
    // =========================================================================

    [Fact]
    public async Task P105_RateLimit_Returns429_WithRetryAfterHeader_AndJsonContract()
    {
        var (app, client) = await BuildHostAsync(new HostSpec(LoginPermit: 3));
        try
        {
            for (var i = 0; i < 3; i++)
            {
                var okResp = await client.GetAsync("/test/limited-login");
                Assert.Equal(HttpStatusCode.OK, okResp.StatusCode);
            }

            var rejected = await client.GetAsync("/test/limited-login");
            Assert.Equal(HttpStatusCode.TooManyRequests, rejected.StatusCode);
            Assert.True(rejected.Headers.TryGetValues("Retry-After", out var retryAfter));
            Assert.True(int.TryParse(retryAfter.First(), out var seconds) && seconds >= 1);

            using var doc = JsonDocument.Parse(await rejected.Content.ReadAsStringAsync());
            Assert.False(string.IsNullOrWhiteSpace(doc.RootElement.GetProperty("message").GetString()));
            Assert.True(doc.RootElement.GetProperty("retryAfterSeconds").GetInt32() >= 1);
        }
        finally { await app.StopAsync(); await app.DisposeAsync(); }
    }

    [Fact]
    public async Task P105_RateLimit_TwoClientIps_UseIndependentBuckets()
    {
        var (app, client) = await BuildHostAsync(new HostSpec(LoginPermit: 2));
        try
        {
            for (var i = 0; i < 3; i++)
            {
                using var reqA = WithForwardedFor(new HttpRequestMessage(HttpMethod.Get, "/test/limited-login"), "203.0.113.10");
                await client.SendAsync(reqA);
            }

            using var reqARejected = WithForwardedFor(new HttpRequestMessage(HttpMethod.Get, "/test/limited-login"), "203.0.113.10");
            Assert.Equal(HttpStatusCode.TooManyRequests, (await client.SendAsync(reqARejected)).StatusCode);

            using var reqB = WithForwardedFor(new HttpRequestMessage(HttpMethod.Get, "/test/limited-login"), "203.0.113.20");
            Assert.Equal(HttpStatusCode.OK, (await client.SendAsync(reqB)).StatusCode);
        }
        finally { await app.StopAsync(); await app.DisposeAsync(); }
    }

    [Fact]
    public async Task P105_HealthEndpoint_NeverReturns429()
    {
        var (app, client) = await BuildHostAsync(new HostSpec(LoginPermit: 1, EmailPermit: 1, VerifyPermit: 1));
        try
        {
            for (var i = 0; i < 12; i++)
            {
                var resp = await client.GetAsync("/api/health");
                Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
            }
        }
        finally { await app.StopAsync(); await app.DisposeAsync(); }
    }

    [Fact]
    public async Task P105_InteractionsEndpoints_AreNotRateLimitedByAuthPolicies()
    {
        var (app, client) = await BuildHostAsync(new HostSpec(LoginPermit: 1, EmailPermit: 1, VerifyPermit: 1));
        try
        {
            for (var i = 0; i < 8; i++)
            {
                using var req = new HttpRequestMessage(HttpMethod.Post, "/api/interactions/events")
                {
                    Content = JsonContent.Create(new { actionType = "VIEW" })
                };
                var resp = await client.SendAsync(req);
                Assert.NotEqual(HttpStatusCode.TooManyRequests, resp.StatusCode);
                Assert.Equal(HttpStatusCode.Unauthorized, resp.StatusCode);
            }
        }
        finally { await app.StopAsync(); await app.DisposeAsync(); }
    }

    // =========================================================================
    // P1-04 + P1-05: DB-backed integration (isolated test database only)
    // =========================================================================

    [IsolatedTestDbFact]
    public async Task P104P105_LoginRateLimited_AfterThreshold_With429Contract()
    {
        var (app, client) = await BuildHostAsync(new HostSpec(LoginPermit: 3, DbConnectionString: _isolatedConnectionString));
        try
        {
            await using var scope = app.Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            TestInfrastructureFixtureHelper.AssertTargetingIsolatedTestDatabase(db);
            await AcademicP2Seeder.EnsureSchemaAndSeedAsync(db);

            for (var i = 0; i < 3; i++)
            {
                var resp = await client.PostAsJsonAsync("/api/auth/login",
                    new { usernameOrEmail = "nonexistent.rate.limit@test.local", password = "WrongPass_123!" });
                Assert.Equal(HttpStatusCode.Unauthorized, resp.StatusCode);
            }

            var rejected = await client.PostAsJsonAsync("/api/auth/login",
                new { usernameOrEmail = "nonexistent.rate.limit@test.local", password = "WrongPass_123!" });
            Assert.Equal(HttpStatusCode.TooManyRequests, rejected.StatusCode);
            Assert.True(rejected.Headers.TryGetValues("Retry-After", out _));
            using var doc = JsonDocument.Parse(await rejected.Content.ReadAsStringAsync());
            Assert.False(string.IsNullOrWhiteSpace(doc.RootElement.GetProperty("message").GetString()));
        }
        finally { await app.StopAsync(); await app.DisposeAsync(); }
    }

    [IsolatedTestDbFact]
    public async Task P105_ForgotPassword_Cooldown60s_SendsEmailOnlyOnce()
    {
        var (app, client) = await BuildHostAsync(new HostSpec(EmailPermit: 10, DbConnectionString: _isolatedConnectionString));
        try
        {
            await using var scope = app.Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            TestInfrastructureFixtureHelper.AssertTargetingIsolatedTestDatabase(db);
            await AcademicP2Seeder.EnsureSchemaAndSeedAsync(db);
            await TestInfrastructureFixtureHelper.EnsureIndependentTestAccountsAndFixturesAsync(
                db, scope.ServiceProvider.GetRequiredService<IPasswordHasher<ApplicationUser>>());

            var student = await db.Users.AsNoTracking()
                .FirstAsync(u => u.UserName == TestInfrastructureFixtureHelper.TestStudent1UserName);
            var email = student.Email!;

            // Clean slate: remove any previous reset tokens for this user.
            var oldTokens = await db.PasswordResetTokens.Where(t => t.UserId == student.Id).ToListAsync();
            db.PasswordResetTokens.RemoveRange(oldTokens);
            await db.SaveChangesAsync();

            var first = await client.PostAsJsonAsync("/api/auth/forgot-password", new { email });
            Assert.Equal(HttpStatusCode.OK, first.StatusCode);

            var second = await client.PostAsJsonAsync("/api/auth/forgot-password", new { email });
            Assert.Equal(HttpStatusCode.OK, second.StatusCode);

            var tokenCount = await db.PasswordResetTokens.CountAsync(t => t.UserId == student.Id);
            Assert.Equal(1, tokenCount);
        }
        finally { await app.StopAsync(); await app.DisposeAsync(); }
    }

    [IsolatedTestDbFact]
    public async Task P105_ResendVerification_Cooldown60s_Returns429()
    {
        var (app, client) = await BuildHostAsync(new HostSpec(EmailPermit: 10, DbConnectionString: _isolatedConnectionString));
        try
        {
            await using var scope = app.Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher<ApplicationUser>>();
            TestInfrastructureFixtureHelper.AssertTargetingIsolatedTestDatabase(db);
            await AcademicP2Seeder.EnsureSchemaAndSeedAsync(db);

            // Create an independent unverified user for this test.
            var userId = Guid.Parse("99890000-0000-0000-0000-0000000000a1");
            var existing = await db.Users.FirstOrDefaultAsync(u => u.Id == userId);
            if (existing is not null)
            {
                var existingInvites = await db.AccountInvitations.Where(i => i.UserId == userId).ToListAsync();
                db.AccountInvitations.RemoveRange(existingInvites);
                await db.SaveChangesAsync();
            }
            else
            {
                var user = new ApplicationUser
                {
                    Id = userId,
                    UserName = "iso.unverified.p105",
                    NormalizedUserName = "ISO.UNVERIFIED.P105",
                    Email = "iso.unverified.p105@test.local",
                    NormalizedEmail = "ISO.UNVERIFIED.P105@TEST.LOCAL",
                    EmailConfirmed = false,
                    FullName = "Unverified Test P105",
                    Department = "Test",
                    IsActive = true,
                    AccountStatus = AccountStatuses.Invited,
                    IsDemoAccount = false,
                    SecurityStamp = Guid.NewGuid().ToString("N"),
                    ConcurrencyStamp = Guid.NewGuid().ToString("N"),
                    CreatedAt = DateTimeOffset.UtcNow,
                    UpdatedAt = DateTimeOffset.UtcNow
                };
                user.PasswordHash = hasher.HashPassword(user, TestInfrastructureFixtureHelper.TestPassword);
                db.Users.Add(user);
                await db.SaveChangesAsync();
            }

            var first = await client.PostAsJsonAsync("/api/auth/resend-verification", new { email = "iso.unverified.p105@test.local" });
            Assert.Equal(HttpStatusCode.OK, first.StatusCode);

            var second = await client.PostAsJsonAsync("/api/auth/resend-verification", new { email = "iso.unverified.p105@test.local" });
            Assert.Equal(HttpStatusCode.TooManyRequests, second.StatusCode);
            using var doc = JsonDocument.Parse(await second.Content.ReadAsStringAsync());
            Assert.True(doc.RootElement.GetProperty("retryAfterSeconds").GetInt32() >= 1);
        }
        finally { await app.StopAsync(); await app.DisposeAsync(); }
    }

    [IsolatedTestDbFact]
    public async Task P104_LoginCookie_HasSecureFlag_BehindTrustedTlsProxy()
    {
        var (app, client) = await BuildHostAsync(new HostSpec(DbConnectionString: _isolatedConnectionString));
        try
        {
            await using var scope = app.Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            TestInfrastructureFixtureHelper.AssertTargetingIsolatedTestDatabase(db);
            await AcademicP2Seeder.EnsureSchemaAndSeedAsync(db);
            await TestInfrastructureFixtureHelper.EnsureIndependentTestAccountsAndFixturesAsync(
                db, scope.ServiceProvider.GetRequiredService<IPasswordHasher<ApplicationUser>>());

            var credentials = new
            {
                usernameOrEmail = "iso.stu001@test.adaptivedashboard.local",
                password = TestInfrastructureFixtureHelper.TestPassword
            };

            // Plain HTTP: cookie must NOT carry the Secure flag.
            var plainResp = await client.PostAsJsonAsync("/api/auth/login", credentials);
            Assert.Equal(HttpStatusCode.OK, plainResp.StatusCode);
            var plainSetCookie = plainResp.Headers.GetValues("Set-Cookie").First();
            Assert.Contains("httponly", plainSetCookie, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("secure", plainSetCookie, StringComparison.OrdinalIgnoreCase);

            // HTTPS via trusted proxy: cookie MUST carry the Secure flag.
            using var httpsReq = WithForwardedFor(new HttpRequestMessage(HttpMethod.Post, "/api/auth/login"), "203.0.113.10");
            httpsReq.Content = JsonContent.Create(credentials);
            var httpsResp = await client.SendAsync(httpsReq);
            Assert.Equal(HttpStatusCode.OK, httpsResp.StatusCode);
            var secureSetCookie = httpsResp.Headers.GetValues("Set-Cookie").First();
            Assert.Contains("httponly", secureSetCookie, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("secure", secureSetCookie, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("samesite=lax", secureSetCookie, StringComparison.OrdinalIgnoreCase);
        }
        finally { await app.StopAsync(); await app.DisposeAsync(); }
    }
}
