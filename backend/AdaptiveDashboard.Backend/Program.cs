using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using AdaptiveDashboard.Backend.Data;
using AdaptiveDashboard.Backend.Entities;
using AdaptiveDashboard.Backend.Models;
using AdaptiveDashboard.Backend.Security;
using AdaptiveDashboard.Backend.Seeding;
using AdaptiveDashboard.Backend.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

// Phase 4.2 — SEC-13.2: Development-only .env loading; never overrides OS/Docker/CI env vars;
// never auto-loads .env in Production. Values are never logged.
DotEnvLoader.LoadDotEnvFiles(
    Directory.GetCurrentDirectory(),
    Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT")
        ?? Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT"));

var builder = WebApplication.CreateBuilder(args);

// Phase 4.2 — SEC-13.1: no hard-coded fallback connection string. Fail-fast when missing;
// Production requires a database password. Secret values never appear in errors/logs.
var connectionString = DatabaseConnectionStringResolver.Resolve(
    builder.Configuration, builder.Environment.EnvironmentName);

// Phase 4.2 — P1-04: transport security options (HTTPS enforcement, HSTS, trusted proxies).
var transportOptions = SecurityTransportOptions.FromConfiguration(builder.Configuration);
builder.Services.AddSingleton(transportOptions);
builder.Services.AddSingleton<IOptions<SecurityTransportOptions>>(
    sp => Options.Create(sp.GetRequiredService<SecurityTransportOptions>()));

// Phase 4.2 — P1-05: per-endpoint rate limiting (429 + Retry-After + JSON). No global limiter.
builder.Services.AddAdaptiveRateLimiting(builder.Configuration);

builder.Services.AddDbContext<ApplicationDbContext>(options =>
{
    options.UseNpgsql(connectionString);
    options.ConfigureWarnings(w => w.Ignore(Microsoft.EntityFrameworkCore.Diagnostics.RelationalEventId.PendingModelChangesWarning));
});

builder.Services
    .AddIdentityCore<ApplicationUser>(options =>
    {
        options.Password.RequireDigit = true;
        options.Password.RequiredLength = 8;
        options.Password.RequireNonAlphanumeric = true;
        options.Password.RequireUppercase = true;
        options.Password.RequireLowercase = true;
        options.User.RequireUniqueEmail = true;
        options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
        options.Lockout.MaxFailedAccessAttempts = 5;
        options.Lockout.AllowedForNewUsers = true;
    })
    .AddRoles<ApplicationRole>()
    .AddEntityFrameworkStores<ApplicationDbContext>();

// Phase 4.1 — P1-01 (B-01): JWT signing key must come from the environment / external secret.
// Fail-fast when missing, too short, or matching a known-compromised key. No default key.
var jwtKey = JwtSigningKeyResolver.ResolveSigningKey(builder.Configuration);

var jwtIssuer = builder.Configuration["Jwt:Issuer"] ?? "AdaptiveDashboardResearch.Api";
var jwtAudience = builder.Configuration["Jwt:Audience"] ?? "AdaptiveDashboardResearch.Client";

builder.Services.AddSingleton<ITokenRevocationService, InMemoryTokenRevocationService>();

builder.Services.AddAuthentication(options =>
{
    options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
    options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
})
.AddJwtBearer(options =>
{
    options.RequireHttpsMetadata = builder.Environment.IsProduction();
    options.SaveToken = false;
    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuerSigningKey = true,
        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey)),
        ValidateIssuer = true,
        ValidIssuer = jwtIssuer,
        ValidateAudience = true,
        ValidAudience = jwtAudience,
        ValidateLifetime = true,
        ClockSkew = TimeSpan.Zero,
        NameClaimType = ClaimTypes.NameIdentifier,
        RoleClaimType = ClaimTypes.Role
    };

    options.Events = new JwtBearerEvents
    {
        OnMessageReceived = context =>
        {
            // Priority 1: Standard Authorization: Bearer <token> header
            var authHeader = context.Request.Headers.Authorization.FirstOrDefault();
            if (!string.IsNullOrWhiteSpace(authHeader) &&
                authHeader.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
            {
                context.Token = authHeader["Bearer ".Length..].Trim();
                return Task.CompletedTask;
            }

            // Priority 2: HttpOnly Secure Cookie (XSS-resilient token storage)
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
                context.Fail("Phiên đăng nhập đã kết thúc (Token đã bị thu hồi).");
                return;
            }

            if (context.Principal == null || !context.Principal.TryGetAuthenticatedUserId(out var userId))
            {
                context.Fail("Token không chứa định danh người dùng hợp lệ.");
                return;
            }

            var db = context.HttpContext.RequestServices.GetRequiredService<ApplicationDbContext>();
            var roleCode = context.Principal.GetRequiredRoleCode();

            var userRecord = await (from u in db.Users.AsNoTracking()
                                    join ur in db.UserRoles.AsNoTracking() on u.Id equals ur.UserId
                                    join r in db.Roles.AsNoTracking() on ur.RoleId equals r.Id
                                    where u.Id == userId && r.Code == roleCode
                                    select new { u.IsActive, u.EmailConfirmed, u.AccountStatus, u.IsDemoAccount })
                                   .FirstOrDefaultAsync(context.HttpContext.RequestAborted);

            if (userRecord == null)
            {
                context.Fail("Tài khoản hoặc vai trò không tồn tại trong hệ thống.");
                return;
            }

            if (userRecord.IsDemoAccount || userRecord.AccountStatus == AccountStatuses.DemoDisabled)
            {
                context.Fail("Tài khoản demo đã bị vô hiệu hóa trong hệ thống.");
                return;
            }

            if (!userRecord.EmailConfirmed)
            {
                context.Fail("Tài khoản chưa hoàn tất xác thực email (IsEmailVerified = false).");
                return;
            }

            if (!userRecord.IsActive || userRecord.AccountStatus != AccountStatuses.Active)
            {
                context.Fail("Tài khoản chưa ở trạng thái ACTIVE hoặc đã bị khóa.");
                return;
            }
        }
    };
});

builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("LeaderOnly", policy =>
        policy.RequireAuthenticatedUser().RequireRole(RoleCodes.Leadership, RoleCodes.Admin));
    options.AddPolicy("LecturerOnly", policy =>
        policy.RequireAuthenticatedUser().RequireRole(RoleCodes.Lecturer, RoleCodes.Admin));
    options.AddPolicy("StudentOnly", policy =>
        policy.RequireAuthenticatedUser().RequireRole(RoleCodes.Student, RoleCodes.Admin));
    options.AddPolicy("AdminOnly", policy =>
        policy.RequireAuthenticatedUser().RequireRole(RoleCodes.Admin));
});

builder.Services.AddControllers();

builder.Services.AddCors(options =>
{
    options.AddPolicy("AdaptiveCorsPolicy", policy =>
    {
        // Phase 4.2 (P1-04): keep the 3 localhost origins for Development and allow
        // operator-configured origins (CORS_ALLOWED_ORIGINS, comma-separated) plus the
        // FRONTEND_BASE_URL origin for TLS deployments behind a reverse proxy.
        var origins = new List<string> { "http://localhost:5173", "http://localhost:3000", "http://127.0.0.1:5173" };

        var extraOrigins = Environment.GetEnvironmentVariable("CORS_ALLOWED_ORIGINS");
        if (!string.IsNullOrWhiteSpace(extraOrigins))
        {
            origins.AddRange(extraOrigins.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
        }

        var frontendBase = Environment.GetEnvironmentVariable("FRONTEND_BASE_URL");
        if (!string.IsNullOrWhiteSpace(frontendBase) &&
            Uri.TryCreate(frontendBase, UriKind.Absolute, out var frontendUri) &&
            (frontendUri.Scheme == Uri.UriSchemeHttp || frontendUri.Scheme == Uri.UriSchemeHttps))
        {
            var frontendOrigin = frontendUri.GetLeftPart(UriPartial.Authority);
            if (!origins.Contains(frontendOrigin))
            {
                origins.Add(frontendOrigin);
            }
        }

        policy.WithOrigins(origins.Distinct().ToArray())
              .AllowAnyHeader()
              .AllowAnyMethod()
              .AllowCredentials();
    });
});

builder.Services.AddScoped<AdaptiveDashboardDomainService>();
builder.Services.AddScoped<RecommendationEngineService>();
builder.Services.AddScoped<IPasswordHasher<ApplicationUser>, PasswordHasher<ApplicationUser>>();
builder.Services.AddScoped<ExcelImportService>();
builder.Services.AddScoped<UserExcelImportService>();
builder.Services.AddScoped<IEmailService, SmtpEmailService>();

var app = builder.Build();

// Phase 4.2 (P1-04): trust only configured proxies for X-Forwarded-For / X-Forwarded-Proto.
// Must run FIRST so Request.IsHttps, RemoteIpAddress and cookies are correct downstream.
var forwardedHeadersOptions = new ForwardedHeadersOptions
{
    ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto,
    ForwardLimit = transportOptions.ForwardLimit
};
foreach (var network in transportOptions.ParsedTrustedNetworks())
{
    forwardedHeadersOptions.KnownNetworks.Add(network);
}
foreach (var proxyIp in transportOptions.ParsedTrustedProxies())
{
    forwardedHeadersOptions.KnownProxies.Add(proxyIp);
}
app.UseForwardedHeaders(forwardedHeadersOptions);

// Phase 4.2 (P1-04): HSTS (emitted only for HTTPS requests) then HTTPS enforcement guard.
if (transportOptions.EnableHsts)
{
    app.UseHsts();
}

if (transportOptions.EnforceHttps)
{
    app.Use(async (context, next) =>
    {
        // /api/health stays plain-HTTP for the Docker healthcheck (curl http://localhost:5000/api/health).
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

app.UseCors("AdaptiveCorsPolicy");
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapGet("/api/health", () => Results.Ok(new
{
    status = "healthy",
    timestamp = DateTimeOffset.UtcNow,
    framework = ".NET 10.0 (ASP.NET Core)",
    database = "PostgreSQL 16",
    features = new[] { "Authentication", "RBAC", "DashboardLayouts", "Interactions", "Preferences", "Recommendations", "Experiments" }
})).AllowAnonymous()
  .DisableRateLimiting();

app.MapControllers();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
    if (args.Contains("--migrate-and-seed"))
    {
        // Phase 4.3B.1 (PA-C): EF migration failures must fail fast with a loud log —
        // never silently swallowed. Raw SQL migrations under Data/SqlMigrations/ are
        // NOT auto-run here (administrators apply them manually per DATABASE-PROVISIONING.md).
        // The connection string is never logged.
        try
        {
            await db.Database.MigrateAsync();
        }
        catch (Exception ex)
        {
            app.Logger.LogCritical(ex,
                "[MIGRATION] EF Core migration failed (--migrate-and-seed). Startup aborted (fail-fast). " +
                "Apply the raw SQL migrations under Data/SqlMigrations/ (000..004) before starting the application. " +
                "See docs/research/phase-4.3-experiment-implementation/DATABASE-PROVISIONING.md.");
            throw;
        }
        await AcademicP2Seeder.EnsureSchemaAndSeedAsync(db, app.Configuration, app.Logger);
        return;
    }

    await AcademicP2Seeder.EnsureSchemaAndSeedAsync(db, app.Configuration, app.Logger);
}

app.Run();

public partial class Program { }
