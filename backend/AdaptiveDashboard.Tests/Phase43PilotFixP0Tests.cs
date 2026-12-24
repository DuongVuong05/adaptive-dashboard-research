using System.Data;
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
/// ĐỢT A (Pre-Pilot P0 remediation) — regression tests cho các sửa đổi:
///  - A1: GET survey-status read-only (không tự tạo mapping / không tự cấp ResearchConsent);
///        opt-out PUT /api/auth/consent trả 200 sạch; StartSession fail-closed 403 khi chưa đồng ý.
///  - A11: CreateMember không dùng StudentCode làm AnonymizedSubjectCode.
///  - A7: AssignNextBalancedBlockAsync cân bằng 3 OFF_FIRST + 3 ON_FIRST trong 6 phiên đầu
///        và phủ đủ 12/12 block ở 12 phiên.
/// Runs strictly against isolated test DB (adaptive_dashboard_test_isolated).
/// </summary>
public class Phase43PilotFixP0Tests : IAsyncLifetime
{
    private const string TestJwtKey = TestInfrastructureFixtureHelper.TestOnlyJwtKey;
    private const string TestIssuer = "AdaptiveDashboardResearch.Api";
    private const string TestAudience = "AdaptiveDashboardResearch.Client";

    private readonly string _isolatedConnectionString;
    private WebApplication? _app;
    private HttpClient? _client;
    private IServiceScope? _scope;
    private ApplicationDbContext? _db;

    public Phase43PilotFixP0Tests()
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
        builder.Configuration["ExperimentSettings:ActivePhase"] = "PILOT";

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
            .AddApplicationPart(typeof(ExperimentsController).Assembly);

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

    private async Task<(Guid UserId, string Token)> CreateAndLoginTestUserAsync(
        Guid roleId,
        string roleCode,
        string prefix,
        bool researchConsent)
    {
        var db = _db!;
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var userName = $"{prefix}_{suffix}";
        var email = $"{userName.ToLowerInvariant()}@test.local";
        var password = $"PilotA!{suffix}9";

        var hasher = _scope!.ServiceProvider.GetRequiredService<IPasswordHasher<ApplicationUser>>();
        var user = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            UserName = userName,
            NormalizedUserName = userName.ToUpperInvariant(),
            Email = email,
            NormalizedEmail = email.ToUpperInvariant(),
            EmailConfirmed = true,
            FullName = $"PilotA {roleCode} {suffix}",
            AccountStatus = AccountStatuses.Active,
            SecurityStamp = Guid.NewGuid().ToString(),
            ConcurrencyStamp = Guid.NewGuid().ToString(),
            CreatedAt = DateTimeOffset.UtcNow,
            UpdatedAt = DateTimeOffset.UtcNow,
            ResearchConsent = researchConsent,
            ResearchConsentAt = researchConsent ? DateTimeOffset.UtcNow : null,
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

        string token;
        if (roleCode == RoleCodes.Admin)
        {
            // ADMIN đi theo luồng OTP — cấp JWT ký trực tiếp cho mục đích kiểm thử (như PP_06).
            var handler = new System.IdentityModel.Tokens.Jwt.JwtSecurityTokenHandler();
            var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(TestJwtKey));
            var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);
            var claims = new[]
            {
                new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
                new Claim(ClaimTypes.Name, userName),
                new Claim(ClaimTypes.Role, roleCode),
                new Claim("jti", Guid.NewGuid().ToString())
            };
            var jwt = new System.IdentityModel.Tokens.Jwt.JwtSecurityToken(
                issuer: TestIssuer,
                audience: TestAudience,
                claims: claims,
                expires: DateTime.UtcNow.AddHours(2),
                signingCredentials: creds);
            token = handler.WriteToken(jwt);
        }
        else
        {
            var loginResp = await _client!.PostAsJsonAsync("/api/auth/login", new
            {
                usernameOrEmail = userName,
                password
            });
            var loginBody = await loginResp.Content.ReadAsStringAsync();
            Assert.True(loginResp.StatusCode == HttpStatusCode.OK, $"Login failed {loginResp.StatusCode}: {loginBody}");
            var loginJson = await loginResp.Content.ReadFromJsonAsync<JsonElement>();
            token = loginJson.TryGetProperty("token", out var tProp)
                ? tProp.GetString()!
                : loginJson.GetProperty("accessToken").GetString()!;
        }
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
    // A1 — GET survey-status 100% read-only: không tạo ExperimentSubjectMapping,
    //      không tự cấp ResearchConsent.
    // =========================================================================
    [Fact]
    public async Task PilotA_01_SurveyStatusGet_IsReadOnly_NoMappingCreated_NoAutoConsent()
    {
        var (userId, token) = await CreateAndLoginTestUserAsync(
            DatabaseSeeder.LecturerRoleId, RoleCodes.Lecturer, "pilotA01", researchConsent: false);

        var res = await _client!.SendAsync(AuthRequest(
            HttpMethod.Get, "/api/experiments/sessions/me/survey-status", token));
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var json = await res.Content.ReadFromJsonAsync<JsonElement>();
        Assert.False(json.GetProperty("hasSession").GetBoolean());

        // Không tự tạo mapping và không tự cấp consent
        var mappingCount = await _db!.ExperimentSubjectMappings
            .AsNoTracking().CountAsync(m => m.UserId == userId);
        Assert.Equal(0, mappingCount);

        var storedUser = await _db.Users.AsNoTracking().FirstAsync(u => u.Id == userId);
        Assert.False(storedUser.ResearchConsent);

        // Sau khi người dùng CHỦ ĐỘNG đồng ý qua PUT /api/auth/consent, GET vẫn không tạo mapping
        var consentRes = await _client.SendAsync(AuthRequest(HttpMethod.Put, "/api/auth/consent", token, new { consent = true }));
        Assert.Equal(HttpStatusCode.OK, consentRes.StatusCode);

        var res2 = await _client.SendAsync(AuthRequest(
            HttpMethod.Get, "/api/experiments/sessions/me/survey-status", token));
        Assert.Equal(HttpStatusCode.OK, res2.StatusCode);

        mappingCount = await _db.ExperimentSubjectMappings
            .AsNoTracking().CountAsync(m => m.UserId == userId);
        Assert.Equal(0, mappingCount);

        storedUser = await _db.Users.AsNoTracking().FirstAsync(u => u.Id == userId);
        Assert.True(storedUser.ResearchConsent);
    }

    // =========================================================================
    // A1 — Opt-out sau khi đã có mapping trả 200 sạch (không 500), giữ mapping lịch sử,
    //      chặn ghi telemetry; StartSession fail-closed 403 khi chưa đồng ý.
    // =========================================================================
    [Fact]
    public async Task PilotA_02_OptOutAfterMapping_Returns200_And_BlocksTelemetry_And_StartSessionFailClosed()
    {
        // 1) User chưa đồng ý → StartSession bị chặn 403
        var (noConsentUserId, noConsentToken) = await CreateAndLoginTestUserAsync(
            DatabaseSeeder.LecturerRoleId, RoleCodes.Lecturer, "pilotA02nc", researchConsent: false);

        var forbiddenStart = await _client!.SendAsync(AuthRequest(
            HttpMethod.Post, "/api/experiments/sessions", noConsentToken, new { }));
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenStart.StatusCode);

        // 2) User đã đồng ý → tạo phiên (mapping được tạo) → opt-out → 200 sạch
        var (userId, token) = await CreateAndLoginTestUserAsync(
            DatabaseSeeder.LecturerRoleId, RoleCodes.Lecturer, "pilotA02", researchConsent: true);

        var startRes = await _client.SendAsync(AuthRequest(
            HttpMethod.Post, "/api/experiments/sessions", token, new { }));
        var startBody = await startRes.Content.ReadAsStringAsync();
        Assert.True(startRes.StatusCode == HttpStatusCode.OK, $"StartSession failed {startRes.StatusCode}: {startBody}");
        var startJson = JsonDocument.Parse(startBody).RootElement;
        var createdSessionId = startJson.GetProperty("sessionId").GetString()!;

        var mappingBefore = await _db!.ExperimentSubjectMappings
            .AsNoTracking().FirstAsync(m => m.UserId == userId);
        Assert.True(mappingBefore.ConsentVerified);

        var optOutRes = await _client.SendAsync(AuthRequest(
            HttpMethod.Put, "/api/auth/consent", token, new { consent = false }));
        Assert.Equal(HttpStatusCode.OK, optOutRes.StatusCode);

        // Mapping lịch sử giữ nguyên (không vi phạm CK_ExperimentSubjectMappings_Consent)
        var mappingAfter = await _db.ExperimentSubjectMappings
            .AsNoTracking().FirstAsync(m => m.UserId == userId);
        Assert.True(mappingAfter.ConsentVerified);

        var userAfter = await _db.Users.AsNoTracking().FirstAsync(u => u.Id == userId);
        Assert.False(userAfter.ResearchConsent);

        // 3) Tracking gate: sau opt-out, mọi sự kiện bị chặn sạch (consentSkipped, 0 dòng)
        var eventRes = await _client.SendAsync(AuthRequest(
            HttpMethod.Post, "/api/interactions/events", token, new
            {
                widgetCode = "W05",
                actionType = "CLICK",
                sessionId = createdSessionId,
                clientSequence = 90001,
                occurredAt = DateTimeOffset.UtcNow.AddSeconds(-1).ToString("o"),
                dwellTimeMs = 100,
                dashboardMode = "D2"
            }));
        Assert.Equal(HttpStatusCode.OK, eventRes.StatusCode);
        var eventJson = await eventRes.Content.ReadFromJsonAsync<JsonElement>();
        if (eventJson.TryGetProperty("consentSkipped", out var cs))
        {
            Assert.True(cs.GetBoolean());
        }
        Assert.Equal(0, eventJson.GetProperty("recordedCount").GetInt32());

        var interactionCount = await _db.UserInteractions
            .AsNoTracking().CountAsync(i => i.UserId == userId);
        Assert.Equal(0, interactionCount);
    }

    // =========================================================================
    // A11 — CreateMember không dùng StudentCode làm AnonymizedSubjectCode.
    // =========================================================================
    [Fact]
    public async Task PilotA_03_CreateMember_StudentCode_IsNot_AnonymizedSubjectCode()
    {
        var (_, adminToken) = await CreateAndLoginTestUserAsync(
            DatabaseSeeder.AdminRoleId, RoleCodes.Admin, "pilotA03adm", researchConsent: false);

        const string testStudentCode = "SVTEST2026PILOTA03";
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var createRes = await _client!.SendAsync(AuthRequest(
            HttpMethod.Post, "/api/admin/accounts", adminToken, new
            {
                fullName = "PilotA03 Sinh viên test",
                email = $"pilota03_{suffix}@test.local",
                role = RoleCodes.Student,
                department = "Khoa CNTT",
                userCode = $"pilota03u_{suffix}",
                studentCode = testStudentCode
            }));
        Assert.Equal(HttpStatusCode.Created, createRes.StatusCode);
        var createJson = await createRes.Content.ReadFromJsonAsync<JsonElement>();
        var newUserId = Guid.Parse(createJson.GetProperty("userId").GetString()!);

        var storedUser = await _db!.Users.AsNoTracking().FirstAsync(u => u.Id == newUserId);
        Assert.NotNull(storedUser.AnonymizedSubjectCode);
        Assert.NotEqual(testStudentCode, storedUser.AnonymizedSubjectCode);
        Assert.StartsWith("SUBJ_", storedUser.AnonymizedSubjectCode, StringComparison.Ordinal);
    }

    // =========================================================================
    // A7 — Cân bằng OFF_FIRST / ON_FIRST ở cỡ mẫu nhỏ.
    // (a) Cấu trúc AllBalancedBlocks: 12 block duy nhất (6 hoán vị × 2 thứ tự), xen kẽ OFF/ON
    //     → với pool mới (cỡ mẫu Pilot 6..8), 6 phiên đầu chắc chắn = 3 OFF_FIRST + 3 ON_FIRST,
    //     và 12 phiên phủ đủ 12/12 block (tie-break giữ thứ tự mảng).
    // (b) Phương thức thật AssignNextBalancedBlockAsync được đối chiếu từng pick với đặc tả
    //     (block chưa dùng ít nhất, ưu tiên theo thứ tự mảng) trong transaction REPEATABLE READ
    //     + ROLLBACK — miễn nhiễm với các test song song, không để lại dữ liệu.
    // =========================================================================
    [Fact]
    public async Task PilotA_04_BlockAssignment_FirstSixBalanced_ThreeOff_ThreeOn_And_TwelveCoverAll()
    {
        // (a) Bất biến cấu trúc — đây chính là hợp đồng của A7 với cỡ mẫu nhỏ.
        var blocks = ExperimentControlService.AllBalancedBlocks;
        Assert.Equal(12, blocks.Count);
        Assert.Equal(12, blocks.Select(b => b.ConditionOrder).Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.Equal(6, blocks.Count(b => b.D2ExplanationOrder == D2ExplanationOrders.OffFirst));
        Assert.Equal(6, blocks.Count(b => b.D2ExplanationOrder == D2ExplanationOrders.OnFirst));

        // 6 block đầu (thứ tự gán của pool mới): đúng 3 OFF_FIRST + 3 ON_FIRST
        var firstSix = blocks.Take(6).ToList();
        Assert.Equal(3, firstSix.Count(b => b.D2ExplanationOrder == D2ExplanationOrders.OffFirst));
        Assert.Equal(3, firstSix.Count(b => b.D2ExplanationOrder == D2ExplanationOrders.OnFirst));

        // Bất kỳ 6 block liên tiếp nào trong mảng cũng cân bằng 3/3 (kháng mọi trạng thái
        // "chu kỳ + phần dư" do chính thuật toán tạo ra).
        for (int start = 0; start <= 6; start++)
        {
            var window = blocks.Skip(start).Take(6).ToList();
            Assert.Equal(3, window.Count(b => b.D2ExplanationOrder == D2ExplanationOrders.OffFirst));
            Assert.Equal(3, window.Count(b => b.D2ExplanationOrder == D2ExplanationOrders.OnFirst));
        }

        // (b) Phương thức thật: mỗi pick phải đúng = block ít dùng nhất theo thứ tự mảng.
        await using var tx = await _db!.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead);

        var suffix = Guid.NewGuid().ToString("N")[..8];
        var txUser = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            UserName = $"pilota04_{suffix}",
            NormalizedUserName = $"PILOTA04_{suffix}",
            Email = $"pilota04_{suffix}@test.local",
            NormalizedEmail = $"PILOTA04_{suffix}@TEST.LOCAL",
            EmailConfirmed = true,
            FullName = "PilotA04 Tx User",
            AccountStatus = AccountStatuses.Active,
            SecurityStamp = Guid.NewGuid().ToString(),
            ConcurrencyStamp = Guid.NewGuid().ToString(),
            CreatedAt = DateTimeOffset.UtcNow,
            UpdatedAt = DateTimeOffset.UtcNow,
            ResearchConsent = true,
            ResearchConsentAt = DateTimeOffset.UtcNow
        };
        _db.Users.Add(txUser);

        var participantCode = $"PILOTA04_SUBJ_{suffix}";
        _db.ExperimentSubjectMappings.Add(new ExperimentSubjectMapping
        {
            Id = Guid.NewGuid(),
            UserId = txUser.Id,
            ParticipantCode = participantCode,
            ConsentVerified = true,
            CreatedAt = DateTimeOffset.UtcNow
        });
        await _db.SaveChangesAsync();

        for (int i = 0; i < 12; i++)
        {
            var picked = await ExperimentControlService.AssignNextBalancedBlockAsync(
                _db, DatabaseSeeder.LecturerRoleId, ExperimentPhases.Pilot, CancellationToken.None);

            // Đối chiếu: đặc tả = block có số phiên ít nhất; bằng nhau thì lấy block đầu tiên
            // trong thứ tự mảng (tie-break strict "<" của production).
            var validOrders = blocks.Select(b => b.ConditionOrder).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var counts = await _db.ExperimentSessions.AsNoTracking()
                .Where(s => s.RoleId == DatabaseSeeder.LecturerRoleId &&
                            s.ExperimentPhase == ExperimentPhases.Pilot &&
                            s.Status != ExperimentSessionStatuses.Aborted &&
                            validOrders.Contains(s.ConditionOrder))
                .GroupBy(s => s.ConditionOrder)
                .Select(g => new { ConditionOrder = g.Key, Count = g.Count() })
                .ToListAsync();
            var countMap = counts.ToDictionary(x => x.ConditionOrder, x => x.Count, StringComparer.OrdinalIgnoreCase);

            ExperimentControlService.BalancedBlockDefinition? expected = null;
            int minCount = int.MaxValue;
            foreach (var block in blocks)
            {
                int c = countMap.TryGetValue(block.ConditionOrder, out var val) ? val : 0;
                if (c < minCount)
                {
                    minCount = c;
                    expected = block;
                }
            }

            Assert.NotNull(expected);
            Assert.Equal(expected!.ConditionOrder, picked.ConditionOrder, StringComparer.OrdinalIgnoreCase);
            Assert.Equal(expected.D2ExplanationOrder, picked.D2ExplanationOrder, StringComparer.OrdinalIgnoreCase);

            _db.ExperimentSessions.Add(new ExperimentSession
            {
                Id = Guid.NewGuid(),
                ParticipantCode = participantCode,
                RoleId = DatabaseSeeder.LecturerRoleId,
                ConditionOrder = picked.ConditionOrder,
                CurrentCondition = picked.FirstCondition,
                ExperimentPhase = ExperimentPhases.Pilot,
                D2ExplanationOrder = picked.D2ExplanationOrder,
                Status = ExperimentSessionStatuses.InProgress,
                StartedAt = DateTimeOffset.UtcNow
            });
            await _db.SaveChangesAsync();
        }

        // ROLLBACK — không để lại dữ liệu test trong pool (RoleId, PILOT) thật.
        await tx.RollbackAsync();
    }
}
