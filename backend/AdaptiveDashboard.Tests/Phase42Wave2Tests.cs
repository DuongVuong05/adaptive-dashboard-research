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
/// Phase 4.2B – Wave 2 Regression Tests (Batches C, D, E).
/// Runs strictly against isolated test DB (adaptive_dashboard_test_isolated) with
/// 100% PRODUCTION DEFAULT ExperimentSettings:EnforceControlledProtocol = true.
/// </summary>
public class Phase42Wave2Tests : IAsyncLifetime
{
    private const string TestJwtKey = TestInfrastructureFixtureHelper.TestOnlyJwtKey;
    private const string TestIssuer = "AdaptiveDashboardResearch.Api";
    private const string TestAudience = "AdaptiveDashboardResearch.Client";

    private readonly string _isolatedConnectionString;
    private WebApplication? _app;
    private HttpClient? _client;
    private IServiceScope? _scope;
    private ApplicationDbContext? _db;

    public Phase42Wave2Tests()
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
        // Production default: EnforceControlledProtocol = true (not overridden to false!)
        builder.Configuration["ExperimentSettings:ActivePhase"] = "PILOT";
        // Phase 4.3B (Batch B2): this suite tests other concerns — remove the LEARNING gate
        // wait so the D2 walk can freeze immediately (B2's own tests cover the gate).
        builder.Configuration["ExperimentSettings:MinLearningSeconds"] = "0";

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

    private async Task<(Guid UserId, string Token)> CreateAndLoginTestUserAsync(Guid roleId, string roleCode, string prefix)
    {
        var db = _db!;
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var userName = $"{prefix}_{suffix}";
        var email = $"{userName.ToLowerInvariant()}@test.local";
        var password = $"Wave2!{suffix}9";

        var hasher = _scope!.ServiceProvider.GetRequiredService<IPasswordHasher<ApplicationUser>>();
        var user = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            UserName = userName,
            NormalizedUserName = userName.ToUpperInvariant(),
            Email = email,
            NormalizedEmail = email.ToUpperInvariant(),
            EmailConfirmed = true,
            FullName = $"Wave2 Test {roleCode} {suffix}",
            AccountStatus = AccountStatuses.Active,
            SecurityStamp = Guid.NewGuid().ToString(),
            ConcurrencyStamp = Guid.NewGuid().ToString(),
            CreatedAt = DateTimeOffset.UtcNow,
            UpdatedAt = DateTimeOffset.UtcNow,
            ResearchConsent = true,
            ResearchConsentAt = DateTimeOffset.UtcNow,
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

        var loginResp = await _client!.PostAsJsonAsync("/api/auth/login", new
        {
            usernameOrEmail = userName,
            password
        });
        Assert.Equal(HttpStatusCode.OK, loginResp.StatusCode);
        var loginJson = await loginResp.Content.ReadFromJsonAsync<JsonElement>();
        var token = loginJson.TryGetProperty("token", out var tProp)
            ? tProp.GetString()!
            : loginJson.GetProperty("accessToken").GetString()!;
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

    private static object BuildSurveyPayload(string condition) => new
    {
        evaluatedCondition = condition,
        sus = new { q1 = 4, q2 = 2, q3 = 4, q4 = 2, q5 = 4, q6 = 2, q7 = 4, q8 = 2, q9 = 4, q10 = 2 },
        nasaTlx = new { mentalDemand = 30, physicalDemand = 20, temporalDemand = 25, performance = 20, effort = 30, frustration = 15 },
        trust = new { q1 = 4, q2 = 4, q3 = 5, q4 = 4, q5 = 4 },
        generalComment = $"Wave2 test survey for {condition}"
    };

    // =========================================================================
    // BATCH C: Server-side 12-Block Counterbalancing, D2 Freeze, DEC-02/04/05
    // =========================================================================

    [Fact]
    public async Task BatchC_01_TwelveConsecutiveSessions_CoverAll12BalancedBlocks_WithoutClientOverride()
    {
        // Create 12 distinct LECTURER participants (attempting to forge MAIN + D0->D1->D2 + showExplanations=false)
        var assignedOrders = new List<string>();
        var assignedPhases = new List<string>();
        var assignedAlgVersions = new List<string>();

        for (int i = 0; i < 12; i++)
        {
            var (_, token) = await CreateAndLoginTestUserAsync(
                DatabaseSeeder.LecturerRoleId,
                RoleCodes.Lecturer,
                $"w2_c01_lec{i:D2}");

            var res = await _client!.SendAsync(AuthRequest(HttpMethod.Post, "/api/experiments/sessions", token, new
            {
                conditionOrder = "D0->D1->D2",
                initialCondition = "D0",
                experimentPhase = "MAIN",
                showExplanations = false,
                allowCoordinatorOverride = true // Regular LECTURER MUST NOT be allowed to override
            }));
            Assert.Equal(HttpStatusCode.OK, res.StatusCode);
            var json = await res.Content.ReadFromJsonAsync<JsonElement>();

            assignedOrders.Add(json.GetProperty("conditionOrder").GetString()!);
            assignedPhases.Add(json.GetProperty("experimentPhase").GetString()!);
            assignedAlgVersions.Add(json.GetProperty("algorithmVersion").GetString()!);
            Assert.True(json.GetProperty("controlledProtocolActive").GetBoolean());
            Assert.Equal("LEARNING", json.GetProperty("d2Stage").GetString());
            Assert.False(json.GetProperty("isProfileFrozen").GetBoolean());
        }

        // All 12 MUST have server-locked PILOT phase & A3-HYBRID_WEIGHTED
        Assert.All(assignedPhases, p => Assert.Equal("PILOT", p));
        Assert.All(assignedAlgVersions, v => Assert.Equal("A3-HYBRID_WEIGHTED", v));

        // ĐỢT A (A7): mỗi order được gán phải là 1 trong 12 block cân bằng hợp lệ. Tính chất
        // "12 phiên liên tiếp phủ đủ 12/12 block" được chứng minh xác định (deterministic) ở
        // Phase43PilotFixP0Tests.PilotA_04 (cấu trúc mảng AllBalancedBlocks + đối chiếu từng
        // pick của AssignNextBalancedBlockAsync với đặc tả trong tx RepeatableRead) — không
        // thể khẳng định tại đây khi các test class khác ghi phiên LECTURER/PILOT song song
        // (race làm 12 phiên liên tiếp đôi khi chỉ phủ 11 block).
        Assert.All(assignedOrders, o =>
            Assert.Contains(o, ExperimentControlService.AllBalancedBlocks.Select(b => b.ConditionOrder)));
    }

    [Fact]
    public async Task BatchC_02_SequentialConditionLock_And_D2FreezeGate_And_Dec02SatisfactionNull()
    {
        var (userId, token) = await CreateAndLoginTestUserAsync(
            DatabaseSeeder.StudentRoleId,
            RoleCodes.Student,
            "w2_c02_stu");

        // Start controlled session (server assigns 4-condition order)
        var startRes = await _client!.SendAsync(AuthRequest(HttpMethod.Post, "/api/experiments/sessions", token, new { }));
        Assert.Equal(HttpStatusCode.OK, startRes.StatusCode);
        var startJson = await startRes.Content.ReadFromJsonAsync<JsonElement>();
        string sessionId = startJson.GetProperty("sessionId").GetString()!;
        string condOrder = startJson.GetProperty("conditionOrder").GetString()!;
        Assert.True(ExperimentControlService.TryParseConditionSequence(condOrder, out var sequence, out var isFour, out _));
        Assert.True(isFour);
        Assert.Equal(4, sequence.Count);
        Assert.Equal(sequence[0], startJson.GetProperty("assignedMode").GetString());

        // Fetch active required tasks for STUDENT
        var tasksRes = await _client!.SendAsync(AuthRequest(HttpMethod.Get, "/api/experiments/tasks", token));
        Assert.Equal(HttpStatusCode.OK, tasksRes.StatusCode);
        var tasksJson = await tasksRes.Content.ReadFromJsonAsync<JsonElement>();
        var taskCodes = tasksJson.EnumerateArray().Select(t => t.GetProperty("taskCode").GetString()!).ToList();
        Assert.NotEmpty(taskCodes);

        // 1. Attempting to skip ahead to sequence[1] MUST return 409 Conflict
        var skipTaskRes = await _client!.SendAsync(AuthRequest(HttpMethod.Post, "/api/experiments/results", token, new
        {
            sessionId,
            taskCode = taskCodes[0],
            dashboardCondition = sequence[1],
            durationMs = 5000,
            clickCount = 2,
            isCompleted = true,
            isSuccessful = true
        }));
        Assert.Equal(HttpStatusCode.Conflict, skipTaskRes.StatusCode);

        var skipSurveyRes = await _client!.SendAsync(AuthRequest(
            HttpMethod.Post,
            $"/api/experiments/sessions/{sessionId}/survey",
            token,
            BuildSurveyPayload(sequence[1])));
        Assert.Equal(HttpStatusCode.Conflict, skipSurveyRes.StatusCode);

        // 2. Attempting to advance before completing tasks + survey of sequence[0] MUST return 409 Conflict
        var earlyAdvance = await _client!.SendAsync(AuthRequest(
            HttpMethod.Post,
            $"/api/experiments/sessions/{sessionId}/advance-condition",
            token));
        Assert.Equal(HttpStatusCode.Conflict, earlyAdvance.StatusCode);

        // 3. Walk strictly through all 4 conditions in server-assigned order
        bool frozenDone = false;
        List<(string Code, double Score)>? d2OffRanking = null;
        List<(string Code, double Score)>? d2OnRanking = null;

        for (int idx = 0; idx < sequence.Count; idx++)
        {
            var cond = sequence[idx];

            // If entering first D2 sub-condition (D2_OFF or D2_ON):
            if (ExperimentControlService.IsD2Condition(cond) && !frozenDone)
            {
                // Before Freeze: submitting a D2 evaluation task MUST return 409 Conflict!
                var preFreezeSubmit = await _client!.SendAsync(AuthRequest(HttpMethod.Post, "/api/experiments/results", token, new
                {
                    sessionId,
                    taskCode = taskCodes[0],
                    dashboardCondition = cond,
                    durationMs = 4000,
                    clickCount = 1,
                    isCompleted = true,
                    isSuccessful = true
                }));
                Assert.Equal(HttpStatusCode.Conflict, preFreezeSubmit.StatusCode);

                // Learning phase interaction MUST mutate UserPreferences
                var learnClick = await _client!.SendAsync(AuthRequest(HttpMethod.Post, "/api/interactions", token, new
                {
                    sessionId = Guid.NewGuid().ToString(),
                    actionType = "CLICK",
                    widgetCode = "W11",
                    dashboardMode = "D2",
                    clientSequence = 1,
                    occurredAt = DateTimeOffset.UtcNow.ToString("o"),
                    metadata = new { source = "LEARNING_PHASE" }
                }));
                Assert.Equal(HttpStatusCode.OK, learnClick.StatusCode);

                var w11 = await _db!.Widgets.AsNoTracking().FirstAsync(w => w.Code == "W11");
                var prefBeforeFreeze = await _db.UserPreferences.AsNoTracking()
                    .FirstOrDefaultAsync(p => p.UserId == userId && p.RoleId == DatabaseSeeder.StudentRoleId && p.WidgetId == w11.Id);
                Assert.NotNull(prefBeforeFreeze);
                double scoreAtFreeze = prefBeforeFreeze!.ImplicitScore;
                Assert.True(scoreAtFreeze >= 1.0);

                // Freeze D2 profile (LEARNING -> EVALUATION)
                var freezeRes = await _client!.SendAsync(AuthRequest(
                    HttpMethod.Post,
                    $"/api/experiments/sessions/{sessionId}/d2-stage/freeze",
                    token));
                Assert.Equal(HttpStatusCode.OK, freezeRes.StatusCode);
                frozenDone = true;

                // Evaluation phase interaction MUST be logged in UserInteractions, but MUST NOT change UserPreferences!
                var evalClick = await _client!.SendAsync(AuthRequest(HttpMethod.Post, "/api/interactions", token, new
                {
                    sessionId = Guid.NewGuid().ToString(),
                    actionType = "FILTER",
                    widgetCode = "W11",
                    dashboardMode = "D2",
                    clientSequence = 2,
                    occurredAt = DateTimeOffset.UtcNow.ToString("o"),
                    metadata = new { source = "EVALUATION_PHASE" }
                }));
                Assert.Equal(HttpStatusCode.OK, evalClick.StatusCode);

                var prefAfterEvalClick = await _db.UserPreferences.AsNoTracking()
                    .FirstAsync(p => p.UserId == userId && p.RoleId == DatabaseSeeder.StudentRoleId && p.WidgetId == w11.Id);
                Assert.Equal(scoreAtFreeze, prefAfterEvalClick.ImplicitScore, precision: 4);
            }

            // Verify D2_OFF vs D2_ON API behavior (DEC-05): identical ranking, different explanations & P7.1 lock
            if (cond == ExperimentConditions.D2Off || cond == ExperimentConditions.D2On)
            {
                // Even if participant tries ?algorithm=A0, server pins to A3 during active session
                var recRes = await _client!.SendAsync(
                    AuthRequest(HttpMethod.Get, "/api/recommendations?algorithm=A0&refresh=true", token));
                Assert.Equal(HttpStatusCode.OK, recRes.StatusCode);
                var recJson = await recRes.Content.ReadFromJsonAsync<JsonElement>();
                Assert.Equal("A3", recJson.GetProperty("algorithm").GetString());

                var recs = recJson.GetProperty("recommendations").EnumerateArray().ToList();
                var recIds = recs.Select(r => Guid.Parse(r.GetProperty("recommendationId").GetString()!)).ToList();
                var storedScores = await _db!.Recommendations.AsNoTracking()
                    .Where(r => recIds.Contains(r.Id))
                    .ToDictionaryAsync(r => r.Id, r => r.Score);
                var ranking = recs.Select((r, idx) => (r.GetProperty("widgetCode").GetString()!, storedScores[recIds[idx]])).ToList();

                if (cond == ExperimentConditions.D2Off)
                {
                    d2OffRanking = ranking;
                    Assert.False(recJson.GetProperty("showExplanations").GetBoolean());
                    Assert.All(recs, r =>
                    {
                        Assert.Equal(JsonValueKind.Null, r.GetProperty("reason").ValueKind);
                        Assert.Equal(JsonValueKind.Null, r.GetProperty("score").ValueKind);
                        Assert.Equal(JsonValueKind.Null, r.GetProperty("matchPercentage").ValueKind);
                    });

                    // P7.1 blocked in D2_OFF
                    var p71Blocked = await _client!.SendAsync(AuthRequest(HttpMethod.Post, "/api/recommendation-feedbacks", token, new
                    {
                        recommendationId = recs[0].GetProperty("recommendationId").GetString(),
                        sessionId,
                        usefulnessScore = 4,
                        trustScore = 4
                    }));
                    Assert.Equal(HttpStatusCode.Conflict, p71Blocked.StatusCode);
                }
                else
                {
                    d2OnRanking = ranking;
                    Assert.True(recJson.GetProperty("showExplanations").GetBoolean());
                    Assert.All(recs, r => Assert.False(string.IsNullOrWhiteSpace(r.GetProperty("reason").GetString())));

                    // P7.1 allowed in D2_ON
                    var p71Allowed = await _client!.SendAsync(AuthRequest(HttpMethod.Post, "/api/recommendation-feedbacks", token, new
                    {
                        recommendationId = recs[0].GetProperty("recommendationId").GetString(),
                        sessionId,
                        usefulnessScore = 5,
                        trustScore = 4
                    }));
                    Assert.Equal(HttpStatusCode.OK, p71Allowed.StatusCode);
                }
            }

            // Complete all required tasks for current condition (passing non-empty submittedAnswer for Batch D server validation)
            // Phase 4.3B (Batch B7): StartTask first — server-side StartedAt is required for submit
            foreach (var tc in taskCodes)
            {
                var startTaskRes = await _client!.SendAsync(AuthRequest(
                    HttpMethod.Post, $"/api/experiments/sessions/{sessionId}/tasks/{tc}/start", token,
                    new { dashboardCondition = cond }));
                Assert.Equal(HttpStatusCode.OK, startTaskRes.StatusCode);
            }

            foreach (var tc in taskCodes)
            {
                var taskRes = await _client!.SendAsync(AuthRequest(HttpMethod.Post, "/api/experiments/results", token, new
                {
                    sessionId,
                    taskCode = tc,
                    dashboardCondition = cond,
                    durationMs = 5000,
                    clickCount = 3,
                    isCompleted = true,
                    submittedAnswer = "IT004"
                }));
                Assert.Equal(HttpStatusCode.OK, taskRes.StatusCode);
            }

            // Submit survey for current condition
            var surveyRes = await _client!.SendAsync(AuthRequest(
                HttpMethod.Post,
                $"/api/experiments/sessions/{sessionId}/survey",
                token,
                BuildSurveyPayload(cond)));
            Assert.Equal(HttpStatusCode.OK, surveyRes.StatusCode);
            var surveyJson = await surveyRes.Content.ReadFromJsonAsync<JsonElement>();
            // DEC-02: SatisfactionScore MUST remain null (never copied from TrustScore!)
            Assert.Equal(JsonValueKind.Null, surveyJson.GetProperty("satisfactionScore").ValueKind);

            // Advance to next condition if not the last
            if (idx < sequence.Count - 1)
            {
                var advRes = await _client!.SendAsync(AuthRequest(
                    HttpMethod.Post,
                    $"/api/experiments/sessions/{sessionId}/advance-condition",
                    token));
                Assert.Equal(HttpStatusCode.OK, advRes.StatusCode);
                var advJson = await advRes.Content.ReadFromJsonAsync<JsonElement>();
                Assert.Equal(sequence[idx + 1], advJson.GetProperty("currentCondition").GetString());
            }
        }

        // Verify D2_OFF and D2_ON produced IDENTICAL A3 ranking & scores (DEC-05)
        Assert.NotNull(d2OffRanking);
        Assert.NotNull(d2OnRanking);
        Assert.Equal(d2OffRanking!.Count, d2OnRanking!.Count);
        for (int i = 0; i < d2OffRanking.Count; i++)
        {
            Assert.Equal(d2OffRanking[i].Code, d2OnRanking[i].Code);
            Assert.Equal(d2OffRanking[i].Score, d2OnRanking[i].Score, precision: 4);
        }

        // Session MUST auto-complete after all 4 conditions' tasks + 4 surveys, with SatisfactionScore == null
        var dbSession = await _db!.ExperimentSessions.AsNoTracking()
            .Include(s => s.SurveyResponses)
            .FirstAsync(s => s.Id == Guid.Parse(sessionId));
        Assert.Equal(ExperimentSessionStatuses.Completed, dbSession.Status);
        Assert.Equal(4, dbSession.SurveyResponses.Count);
        Assert.Null(dbSession.SatisfactionScore);
        Assert.True(dbSession.IsProfileFrozen);
        Assert.Equal(ExperimentD2Stages.Evaluation, dbSession.D2Stage);
    }

    // =========================================================================
    // BATCH D: DEC-03 CorrectAnswer, Server Validation, 409 Lock, 4/4/4 & W08
    // =========================================================================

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

    private async Task<string> CreateAdminTokenAsync(string prefix)
    {
        var db = _db!;
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var userName = $"{prefix}_{suffix}";
        var hasher = _scope!.ServiceProvider.GetRequiredService<IPasswordHasher<ApplicationUser>>();
        var adminUser = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            UserName = userName,
            NormalizedUserName = userName.ToUpperInvariant(),
            Email = $"{userName}@test.local",
            NormalizedEmail = $"{userName}@test.local".ToUpperInvariant(),
            EmailConfirmed = true,
            FullName = $"Wave2 Test Admin {suffix}",
            AccountStatus = AccountStatuses.Active,
            SecurityStamp = Guid.NewGuid().ToString(),
            ConcurrencyStamp = Guid.NewGuid().ToString(),
            CreatedAt = DateTimeOffset.UtcNow,
            UpdatedAt = DateTimeOffset.UtcNow,
            ActiveRoleId = null
        };
        adminUser.PasswordHash = hasher.HashPassword(adminUser, $"Adm!{suffix}9");
        db.Users.Add(adminUser);
        await db.SaveChangesAsync();

        db.UserRoles.Add(new ApplicationUserRole
        {
            UserId = adminUser.Id,
            RoleId = DatabaseSeeder.AdminRoleId,
            AssignedAt = DateTimeOffset.UtcNow
        });
        await db.SaveChangesAsync();

        adminUser.ActiveRoleId = DatabaseSeeder.AdminRoleId;
        await db.SaveChangesAsync();

        return CreateJwtForUser(adminUser.Id, RoleCodes.Admin, userName);
    }

    [Fact]
    public void BatchD_01_AnswerNormalizationAndMatching_AllFourTypes()
    {
        // NUMERIC_EXACT
        Assert.True(ExperimentAnswerValidationService.MatchSubmittedAgainstExpected(
            TaskAnswerValidationTypes.NumericExact, " 12 SV ", ["12"]).IsSuccessful);
        Assert.False(ExperimentAnswerValidationService.MatchSubmittedAgainstExpected(
            TaskAnswerValidationTypes.NumericExact, "11", ["12"]).IsSuccessful);

        // NUMERIC_TOLERANCE
        Assert.True(ExperimentAnswerValidationService.MatchSubmittedAgainstExpected(
            TaskAnswerValidationTypes.NumericTolerance, "86,5%", ["86.7"], tolerance: 0.5).IsSuccessful);
        Assert.False(ExperimentAnswerValidationService.MatchSubmittedAgainstExpected(
            TaskAnswerValidationTypes.NumericTolerance, "85.0%", ["86.7"], tolerance: 0.5).IsSuccessful);
        Assert.True(ExperimentAnswerValidationService.MatchSubmittedAgainstExpected(
            TaskAnswerValidationTypes.NumericTolerance, "3.24/4.0", ["3.26"], tolerance: 0.05).IsSuccessful);

        // MULTIPLE_CHOICE
        Assert.True(ExperimentAnswerValidationService.MatchSubmittedAgainstExpected(
            TaskAnswerValidationTypes.MultipleChoice, "IT003 - Mạng máy tính", ["IT003"]).IsSuccessful);
        Assert.True(ExperimentAnswerValidationService.MatchSubmittedAgainstExpected(
            TaskAnswerValidationTypes.MultipleChoice, "KTPM K23A", ["KTPMK23A"]).IsSuccessful);
        Assert.False(ExperimentAnswerValidationService.MatchSubmittedAgainstExpected(
            TaskAnswerValidationTypes.MultipleChoice, "IT001", ["IT003"]).IsSuccessful);

        // TEXT_NORMALIZED (Room codes with Vietnamese diacritics & prefixes)
        Assert.True(ExperimentAnswerValidationService.MatchSubmittedAgainstExpected(
            TaskAnswerValidationTypes.TextNormalized, "Phòng Lab B104", ["Lab B104"]).IsSuccessful);
        Assert.True(ExperimentAnswerValidationService.MatchSubmittedAgainstExpected(
            TaskAnswerValidationTypes.TextNormalized, "b104", ["Lab B104"]).IsSuccessful);
        Assert.False(ExperimentAnswerValidationService.MatchSubmittedAgainstExpected(
            TaskAnswerValidationTypes.TextNormalized, "Phòng A201", ["Lab B104"]).IsSuccessful);
    }

    [Fact]
    public async Task BatchD_02_FourByFourByFourTasks_M1Variants_NoCorrectAnswerLeak_And_W08SyntheticData()
    {
        await AcademicP2Seeder.EnsureWave2SyntheticAcademicAndTaskDataAsync(_db!);

        var (_, leaderToken) = await CreateAndLoginTestUserAsync(DatabaseSeeder.LeadershipRoleId, RoleCodes.Leadership, "w2_d02_lead");
        var (_, lecToken) = await CreateAndLoginTestUserAsync(DatabaseSeeder.LecturerRoleId, RoleCodes.Lecturer, "w2_d02_lec");
        var (_, stuToken) = await CreateAndLoginTestUserAsync(DatabaseSeeder.StudentRoleId, RoleCodes.Student, "w2_d02_stu");

        // Verify 4/4/4 balanced tasks across all 3 roles + ZERO CorrectAnswer leak
        foreach (var (token, expectedCodes) in new[]
        {
            (leaderToken, new[] { "LEA-T1", "LEA-T2", "LEA-T3", "LEA-T4" }),
            (lecToken, new[] { "T1", "T2", "T3", "T4" }),
            (stuToken, new[] { "STU-T1", "STU-T2", "STU-T3", "STU-T4" })
        })
        {
            var resD0 = await _client!.SendAsync(AuthRequest(HttpMethod.Get, "/api/experiments/tasks?condition=D0", token));
            Assert.Equal(HttpStatusCode.OK, resD0.StatusCode);
            var rawJson = await resD0.Content.ReadAsStringAsync();

            // Security invariant: NEVER leak correctAnswer, validationEvaluatorKey, or answerTolerance
            Assert.DoesNotContain("correctAnswer", rawJson, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("validationEvaluatorKey", rawJson, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("answerTolerance", rawJson, StringComparison.OrdinalIgnoreCase);

            var arrD0 = JsonSerializer.Deserialize<JsonElement>(rawJson).EnumerateArray().ToList();
            Assert.Equal(4, arrD0.Count);
            var actualCodes = arrD0.Select(x => x.GetProperty("taskCode").GetString()!).OrderBy(c => c).ToArray();
            Assert.Equal(expectedCodes.OrderBy(c => c).ToArray(), actualCodes);

            // M1 anti-memorization check: D1 instruction differs from D0 instruction
            var resD1 = await _client!.SendAsync(AuthRequest(HttpMethod.Get, "/api/experiments/tasks?condition=D1", token));
            var arrD1 = (await resD1.Content.ReadFromJsonAsync<JsonElement>()).EnumerateArray().ToList();
            Assert.NotEqual(
                arrD0[0].GetProperty("instruction").GetString(),
                arrD1[0].GetProperty("instruction").GetString());
        }

        // Verify W08 synthetic data consistency on Leadership overview (at least 3 high-risk WARNING students + KTPMK23A populated)
        var ovRes = await _client!.SendAsync(AuthRequest(HttpMethod.Get, "/api/dashboard/overview", leaderToken));
        Assert.Equal(HttpStatusCode.OK, ovRes.StatusCode);
        var ovJson = await ovRes.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(ovJson.GetProperty("kpis").GetProperty("atRiskCount").GetInt32() >= 3);
        Assert.True(ovJson.GetProperty("kpis").GetProperty("warningCount").GetInt32() >= 3);
        var ktpmClass = ovJson.GetProperty("classSummaries").EnumerateArray()
            .First(c => c.GetProperty("classCode").GetString() == "KTPMK23A");
        Assert.True(ktpmClass.GetProperty("studentCount").GetInt32() >= 3);
    }

    [Fact]
    public async Task BatchD_03_ServerSideValidation_IgnoresClientIsSuccessful_StartTaskTiming_And_409Lock()
    {
        await AcademicP2Seeder.EnsureWave2SyntheticAcademicAndTaskDataAsync(_db!);

        var adminToken = await CreateAdminTokenAsync("w2_d03_adm");
        var (stuUserId, stuToken) = await CreateAndLoginTestUserAsync(DatabaseSeeder.StudentRoleId, RoleCodes.Student, "w2_d03_stu");

        // W2-Q3: Provision standardized synthetic academic data for this new STUDENT participant
        var provRes = await _client!.SendAsync(AuthRequest(HttpMethod.Post, "/api/experiments/admin/provision-participant-data", adminToken, new
        {
            userId = stuUserId.ToString()
        }));
        Assert.Equal(HttpStatusCode.OK, provRes.StatusCode);

        // Start controlled session & read server-assigned first condition
        var startRes = await _client!.SendAsync(AuthRequest(HttpMethod.Post, "/api/experiments/sessions", stuToken, new { }));
        Assert.Equal(HttpStatusCode.OK, startRes.StatusCode);
        var startJson = await startRes.Content.ReadFromJsonAsync<JsonElement>();
        string sessionId = startJson.GetProperty("sessionId").GetString()!;
        string firstCond = startJson.GetProperty("assignedMode").GetString()!;

        if (ExperimentControlService.IsD2Condition(firstCond))
        {
            var freezeRes = await _client!.SendAsync(AuthRequest(HttpMethod.Post, $"/api/experiments/sessions/{sessionId}/d2-stage/freeze", stuToken));
            Assert.Equal(HttpStatusCode.OK, freezeRes.StatusCode);
        }

        // 1. Blank submittedAnswer -> 400 BadRequest
        var blankRes = await _client!.SendAsync(AuthRequest(HttpMethod.Post, "/api/experiments/results", stuToken, new
        {
            sessionId,
            taskCode = "STU-T1",
            dashboardCondition = firstCond,
            durationMs = 1000,
            isCompleted = true,
            isSuccessful = true,
            submittedAnswer = "   "
        }));
        Assert.Equal(HttpStatusCode.BadRequest, blankRes.StatusCode);

        // 2. Call StartTask -> wait 180ms -> submit WRONG answer with client trying isSuccessful=true & durationMs=1
        var startTaskRes = await _client!.SendAsync(AuthRequest(
            HttpMethod.Post,
            $"/api/experiments/sessions/{sessionId}/tasks/STU-T1/start",
            stuToken,
            new { dashboardCondition = firstCond }));
        Assert.Equal(HttpStatusCode.OK, startTaskRes.StatusCode);

        await Task.Delay(180);

        var wrongSubmitRes = await _client!.SendAsync(AuthRequest(HttpMethod.Post, "/api/experiments/results", stuToken, new
        {
            sessionId,
            taskCode = "STU-T1",
            dashboardCondition = firstCond,
            durationMs = 1,
            clickCount = 2,
            isCompleted = true,
            isSuccessful = true, // Client tries to forge true!
            submittedAnswer = "WRONG_COURSE_XYZ"
        }));
        Assert.Equal(HttpStatusCode.OK, wrongSubmitRes.StatusCode);
        var wrongRaw = await wrongSubmitRes.Content.ReadAsStringAsync();
        // W2-Q2 = V1: Never leak expectedAnswerSnapshot or correctAnswer to client
        Assert.DoesNotContain("expectedAnswerSnapshot", wrongRaw, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("correctAnswer", wrongRaw, StringComparison.OrdinalIgnoreCase);

        var stuT1Task = await _db!.ExperimentTasks.AsNoTracking().FirstAsync(t => t.TaskCode == "STU-T1");
        var storedWrong = await _db.ExperimentResults.AsNoTracking().FirstAsync(r =>
            r.ExperimentSessionId == Guid.Parse(sessionId) &&
            r.ExperimentTaskId == stuT1Task.Id &&
            r.DashboardCondition == firstCond);
        Assert.False(storedWrong.IsSuccessful); // Server overrode client's isSuccessful=true!
        Assert.Equal("WRONG_COURSE_XYZ", storedWrong.SubmittedAnswer);
        Assert.False(string.IsNullOrWhiteSpace(storedWrong.ExpectedAnswerSnapshot));
        Assert.NotNull(storedWrong.StartedAt);
        Assert.True(storedWrong.DurationMs >= 150); // Server computed duration from StartedAt, ignored forged durationMs=1!

        // 3. Re-submitting already completed STU-T1 MUST return 409 Conflict & keep original record untouched
        var resubmitRes = await _client!.SendAsync(AuthRequest(HttpMethod.Post, "/api/experiments/results", stuToken, new
        {
            sessionId,
            taskCode = "STU-T1",
            dashboardCondition = firstCond,
            durationMs = 999,
            isCompleted = true,
            submittedAnswer = "IT004"
        }));
        Assert.Equal(HttpStatusCode.Conflict, resubmitRes.StatusCode);

        var storedAfterResubmit = await _db.ExperimentResults.AsNoTracking().FirstAsync(r => r.Id == storedWrong.Id);
        Assert.Equal("WRONG_COURSE_XYZ", storedAfterResubmit.SubmittedAnswer);
        Assert.False(storedAfterResubmit.IsSuccessful);

        // 4. Concurrent duplicate submission on STU-T4 -> exactly ONE 200 OK and ONE 409 Conflict (0 x 500)
        string expectedRoom = firstCond switch
        {
            "D0" => "Lab B104",
            "D1" => "Phòng A302",
            "D2_OFF" => "Lab B102",
            _ => "Phòng A201"
        };

        // Phase 4.3B (Batch B7): StartTask first — server-side StartedAt is required for submit
        var startT4Res = await _client!.SendAsync(AuthRequest(
            HttpMethod.Post, $"/api/experiments/sessions/{sessionId}/tasks/STU-T4/start", stuToken,
            new { dashboardCondition = firstCond }));
        Assert.Equal(HttpStatusCode.OK, startT4Res.StatusCode);

        var tA = _client!.SendAsync(AuthRequest(HttpMethod.Post, "/api/experiments/results", stuToken, new
        {
            sessionId,
            taskCode = "STU-T4",
            dashboardCondition = firstCond,
            durationMs = 3000,
            isCompleted = true,
            submittedAnswer = expectedRoom
        }));
        var tB = _client!.SendAsync(AuthRequest(HttpMethod.Post, "/api/experiments/results", stuToken, new
        {
            sessionId,
            taskCode = "STU-T4",
            dashboardCondition = firstCond,
            durationMs = 3100,
            isCompleted = true,
            submittedAnswer = expectedRoom
        }));
        var concResults = await Task.WhenAll(tA, tB);
        var statuses = concResults.Select(r => r.StatusCode).ToList();
        Assert.Equal(1, statuses.Count(s => s == HttpStatusCode.OK));
        Assert.Equal(1, statuses.Count(s => s == HttpStatusCode.Conflict));

        var stuT4Task = await _db.ExperimentTasks.AsNoTracking().FirstAsync(t => t.TaskCode == "STU-T4");
        var storedRight = await _db.ExperimentResults.AsNoTracking().FirstAsync(r =>
            r.ExperimentSessionId == Guid.Parse(sessionId) &&
            r.ExperimentTaskId == stuT4Task.Id &&
            r.DashboardCondition == firstCond);
        Assert.True(storedRight.IsSuccessful);
    }

    [Fact]
    public async Task BatchD_04_AdminProvisionLecturer_IsolatedBenchmarkClass_PreservesRbacAndW08()
    {
        var adminToken = await CreateAdminTokenAsync("w2_d04_adm");
        var (lec1Id, lec1Token) = await CreateAndLoginTestUserAsync(DatabaseSeeder.LecturerRoleId, RoleCodes.Lecturer, "w2_d04_lec1");
        var (_, lec2Token) = await CreateAndLoginTestUserAsync(DatabaseSeeder.LecturerRoleId, RoleCodes.Lecturer, "w2_d04_lec2");

        var provRes = await _client!.SendAsync(AuthRequest(HttpMethod.Post, "/api/experiments/admin/provision-participant-data", adminToken, new
        {
            userId = lec1Id.ToString()
        }));
        Assert.Equal(HttpStatusCode.OK, provRes.StatusCode);

        // Lecturer 1 calls /api/dashboard/overview (no hardcoded classCode) -> sees 5 courses & exactly 3 high-risk students on W08
        var ovRes = await _client!.SendAsync(AuthRequest(HttpMethod.Get, "/api/dashboard/overview", lec1Token));
        Assert.Equal(HttpStatusCode.OK, ovRes.StatusCode);
        var ovJson = await ovRes.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(3, ovJson.GetProperty("kpis").GetProperty("atRiskCount").GetInt32());
        Assert.Equal(5, ovJson.GetProperty("courseSummaries").GetArrayLength());

        // Lecturer 2 MUST NOT access Lecturer 1's provisioned course (RBAC isolation preserved!)
        var lec1CourseId = await _db!.Courses.AsNoTracking()
            .Where(c => c.LecturerUserId == lec1Id)
            .Select(c => c.Id)
            .FirstAsync();
        var crossRes = await _client!.SendAsync(AuthRequest(HttpMethod.Get, $"/api/dashboard/lecturer/courses/{lec1CourseId}", lec2Token));
        Assert.Equal(HttpStatusCode.Forbidden, crossRes.StatusCode);
    }

    // =========================================================================
    // BATCH E: Interaction/Recommendation Session Linkage, Partial Unique Index,
    //          M10 Phase Isolation & ConditionSequenceIndex Results CSV
    // =========================================================================

    [Fact]
    public async Task BatchD_05_AdminCreateMember_AssignsRoleMembershipAndActiveRole_WithoutTriggerViolation()
    {
        // G1 P0-5 regression: POST /api/admin/accounts used to set ActiveRoleId on the new user
        // before the AspNetUserRoles row existed — trigger trg_enforce_active_role_membership
        // rejected the INSERT with 23503 and the endpoint returned HTTP 500 (caught by the E2E
        // rehearsal on 2026-12-12). The fix persists membership first, then assigns ActiveRoleId.
        var adminToken = await CreateAdminTokenAsync("d05_adm");
        _client!.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);

        var email = $"d05_mem_{Guid.NewGuid().ToString("N")[..8]}@test.local";
        var createResp = await _client.PostAsJsonAsync("/api/admin/accounts", new
        {
            fullName = "D05 Member",
            email,
            role = "STUDENT"
        });
        Assert.Equal(HttpStatusCode.Created, createResp.StatusCode);
        var createJson = await createResp.Content.ReadFromJsonAsync<JsonElement>();
        Guid newUserId = Guid.Parse(createJson.GetProperty("userId").GetString()!);

        var user = await _db!.Users.AsNoTracking().FirstAsync(u => u.Id == newUserId);
        Assert.Equal(AccountStatuses.Invited, user.AccountStatus);
        Assert.False(user.IsActive);
        Assert.False(user.EmailConfirmed);

        var membership = await _db.UserRoles.AsNoTracking()
            .SingleAsync(ur => ur.UserId == newUserId);
        Assert.Equal(DatabaseSeeder.StudentRoleId, membership.RoleId);
        Assert.Equal(DatabaseSeeder.StudentRoleId, user.ActiveRoleId);

        var invitation = await _db.AccountInvitations.AsNoTracking()
            .SingleAsync(i => i.UserId == newUserId);
        Assert.False(invitation.IsAccepted);
        Assert.False(invitation.IsRevoked);
    }

    [Fact]
    public async Task BatchD_06_AdminProvisionLecturer_GetTasksMatchesCourseCodes_W09Populated_AndGradesT1ToT4Successfully()
    {
        // P0-6 regression: Provisioned real LECTURER accounts own isolated benchmark courses L<tag>_01..05.
        // Verify: (1) provisioning is idempotent and populates W09 TeachingSchedules,
        //         (2) GET /api/experiments/tasks dynamically returns L<tag>_01..05 options for T1/T2/T4,
        //         (3) submitting the exact answers from those options grades IsSuccessful == true for all 4/4 tasks (T1..T4).
        var adminToken = await CreateAdminTokenAsync("d06_adm");
        var (lecId, lecToken) = await CreateAndLoginTestUserAsync(DatabaseSeeder.LecturerRoleId, RoleCodes.Lecturer, "d06_lec");

        // Provision twice to prove idempotency
        for (int attempt = 0; attempt < 2; attempt++)
        {
            var provRes = await _client!.SendAsync(AuthRequest(HttpMethod.Post, "/api/experiments/admin/provision-participant-data", adminToken, new
            {
                userId = lecId.ToString()
            }));
            Assert.Equal(HttpStatusCode.OK, provRes.StatusCode);
        }

        // Verify W09 schedules & courses exist without duplicates
        var ovRes = await _client!.SendAsync(AuthRequest(HttpMethod.Get, "/api/dashboard/overview", lecToken));
        Assert.Equal(HttpStatusCode.OK, ovRes.StatusCode);
        var ovJson = await ovRes.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(5, ovJson.GetProperty("courseSummaries").GetArrayLength());
        Assert.Equal(3, ovJson.GetProperty("schedules").GetArrayLength());
        Assert.Equal(3, ovJson.GetProperty("kpis").GetProperty("atRiskCount").GetInt32());

        // Start controlled session and pin condition to D0 for deterministic T1..T4 answer verification
        var startRes = await _client.SendAsync(AuthRequest(HttpMethod.Post, "/api/experiments/sessions", lecToken, new { }));
        Assert.Equal(HttpStatusCode.OK, startRes.StatusCode);
        var startJson = await startRes.Content.ReadFromJsonAsync<JsonElement>();
        Guid sessionId = Guid.Parse(startJson.GetProperty("sessionId").GetString()!);

        var sess = await _db!.ExperimentSessions.FirstAsync(s => s.Id == sessionId);
        sess.ConditionOrder = "D0->D1->D2_OFF->D2_ON";
        sess.CurrentCondition = ExperimentConditions.D0;
        await _db.SaveChangesAsync();

        // GET /api/experiments/tasks?condition=D0 must return L<tag>_01..05 options for T1, T2, T4
        string tag = lecId.ToString("N")[..6].ToUpperInvariant();
        var tasksRes = await _client.SendAsync(AuthRequest(HttpMethod.Get, "/api/experiments/tasks?condition=D0", lecToken));
        Assert.Equal(HttpStatusCode.OK, tasksRes.StatusCode);
        var tasksJson = await tasksRes.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(4, tasksJson.GetArrayLength());

        foreach (var taskEl in tasksJson.EnumerateArray())
        {
            string code = taskEl.GetProperty("taskCode").GetString()!;
            if (code is "T1" or "T2" or "T4")
            {
                var optValues = taskEl.GetProperty("answerOptions")
                    .EnumerateArray()
                    .Select(o => o.GetProperty("value").GetString()!)
                    .ToList();
                Assert.Equal(5, optValues.Count);
                Assert.Contains($"L{tag}_03", optValues);
                Assert.Contains($"L{tag}_04", optValues);
                Assert.DoesNotContain("IT004", optValues);
            }
        }

        // Submit the exact correct D0 answers for T1..T4 and assert IsSuccessful == true for 4/4
        var expectedD0Answers = new Dictionary<string, string>
        {
            ["T1"] = $"L{tag}_04", // lowest submission rate (40%)
            ["T2"] = $"L{tag}_03", // lowest average score (4.48)
            ["T3"] = "3",          // 3 high-risk students
            ["T4"] = $"L{tag}_04"  // nearest pending assignment (baseDue + 0)
        };

        foreach (var (taskCode, answer) in expectedD0Answers)
        {
            var startTaskRes = await _client.SendAsync(AuthRequest(
                HttpMethod.Post,
                $"/api/experiments/sessions/{sessionId}/tasks/{taskCode}/start",
                lecToken,
                new { dashboardCondition = ExperimentConditions.D0 }));
            Assert.Equal(HttpStatusCode.OK, startTaskRes.StatusCode);

            var submitRes = await _client.SendAsync(AuthRequest(HttpMethod.Post, "/api/experiments/results", lecToken, new
            {
                sessionId = sessionId.ToString(),
                taskCode,
                dashboardCondition = ExperimentConditions.D0,
                durationMs = 1500,
                clickCount = 1,
                isCompleted = true,
                isSuccessful = false,
                submittedAnswer = answer
            }));
            Assert.Equal(HttpStatusCode.OK, submitRes.StatusCode);

            var taskEntity = await _db.ExperimentTasks.AsNoTracking().FirstAsync(t => t.TaskCode == taskCode);
            var stored = await _db.ExperimentResults.AsNoTracking().FirstAsync(r =>
                r.ExperimentSessionId == sessionId &&
                r.ExperimentTaskId == taskEntity.Id &&
                r.DashboardCondition == ExperimentConditions.D0);
            Assert.True(stored.IsSuccessful, $"Expected {taskCode} with answer '{answer}' to be graded successful (expected snapshot: '{stored.ExpectedAnswerSnapshot}').");
        }
    }

    [Fact]
    public async Task BatchE_01_InteractionAndRecommendation_LinkExperimentSessionAndTask_NullOutsideSession()
    {
        await AcademicP2Seeder.EnsureWave2SyntheticAcademicAndTaskDataAsync(_db!);

        var (stuUserId, stuToken) = await CreateAndLoginTestUserAsync(
            DatabaseSeeder.StudentRoleId,
            RoleCodes.Student,
            "w2_e01_stu");

        var stuTask = await _db!.ExperimentTasks.AsNoTracking().FirstAsync(t => t.TaskCode == "STU-T1");
        var leadTask = await _db.ExperimentTasks.AsNoTracking().FirstAsync(t => t.TaskCode == "LEA-T1");
        var clientSessionId = Guid.NewGuid();

        // 1. Outside any ExperimentSession -> ExperimentSessionId MUST be null
        var outsideRes = await _client!.SendAsync(AuthRequest(HttpMethod.Post, "/api/interactions", stuToken, new
        {
            sessionId = clientSessionId.ToString(),
            actionType = "CLICK",
            widgetCode = "W11",
            dashboardMode = "D2",
            clientSequence = 1,
            occurredAt = DateTimeOffset.UtcNow.ToString("o")
        }));
        Assert.Equal(HttpStatusCode.OK, outsideRes.StatusCode);

        var outsideRow = await _db.UserInteractions.AsNoTracking()
            .FirstAsync(i => i.UserId == stuUserId && i.SessionId == clientSessionId && i.ClientSequence == 1);
        Assert.Null(outsideRow.ExperimentSessionId);
        Assert.Null(outsideRow.ExperimentTaskId);

        // 2. Start active ExperimentSession
        var startRes = await _client.SendAsync(AuthRequest(HttpMethod.Post, "/api/experiments/sessions", stuToken, new { }));
        Assert.Equal(HttpStatusCode.OK, startRes.StatusCode);
        var expSessionId = Guid.Parse((await startRes.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("sessionId").GetString()!);

        // 3. Interaction with valid STUDENT experimentTaskId -> links both ExperimentSessionId & ExperimentTaskId
        var insideValidRes = await _client.SendAsync(AuthRequest(HttpMethod.Post, "/api/interactions", stuToken, new
        {
            sessionId = clientSessionId.ToString(),
            actionType = "CLICK",
            widgetCode = "W11",
            dashboardMode = "D2",
            clientSequence = 2,
            experimentTaskId = stuTask.Id.ToString(),
            occurredAt = DateTimeOffset.UtcNow.ToString("o")
        }));
        Assert.Equal(HttpStatusCode.OK, insideValidRes.StatusCode);

        var insideValidRow = await _db.UserInteractions.AsNoTracking()
            .FirstAsync(i => i.UserId == stuUserId && i.SessionId == clientSessionId && i.ClientSequence == 2);
        Assert.Equal(expSessionId, insideValidRow.ExperimentSessionId);
        Assert.Equal(stuTask.Id, insideValidRow.ExperimentTaskId);

        // 4. Interaction with foreign-role (LEADERSHIP) experimentTaskId -> ExperimentSessionId linked, foreign taskId safely nulled
        var insideForeignRes = await _client.SendAsync(AuthRequest(HttpMethod.Post, "/api/interactions", stuToken, new
        {
            sessionId = clientSessionId.ToString(),
            actionType = "VIEW",
            widgetCode = "W11",
            dashboardMode = "D2",
            clientSequence = 3,
            experimentTaskId = leadTask.Id.ToString(),
            occurredAt = DateTimeOffset.UtcNow.ToString("o")
        }));
        Assert.Equal(HttpStatusCode.OK, insideForeignRes.StatusCode);

        var insideForeignRow = await _db.UserInteractions.AsNoTracking()
            .FirstAsync(i => i.UserId == stuUserId && i.SessionId == clientSessionId && i.ClientSequence == 3);
        Assert.Equal(expSessionId, insideForeignRow.ExperimentSessionId);
        Assert.Null(insideForeignRow.ExperimentTaskId);

        // Phase 4.3B (Batch B13): GET feed is D2-only — move the session to D2_OFF deterministically
        var expSessionRow = await _db!.ExperimentSessions.FirstAsync(s => s.Id == expSessionId);
        expSessionRow.CurrentCondition = ExperimentConditions.D2Off;
        expSessionRow.ShowExplanations = false;
        await _db.SaveChangesAsync();

        // 5. Recommendations generated during active session MUST carry ExperimentSessionId
        var recRes = await _client.SendAsync(AuthRequest(HttpMethod.Get, "/api/recommendations?refresh=true", stuToken));
        Assert.Equal(HttpStatusCode.OK, recRes.StatusCode);

        var linkedRecCount = await _db.Recommendations.AsNoTracking()
            .CountAsync(r => r.UserId == stuUserId && r.ExperimentSessionId == expSessionId);
        Assert.True(linkedRecCount > 0);
    }

    [Fact]
    public async Task BatchE_02_ConcurrentClientSequence_ProtectedByPartialUniqueIndex_Zero500()
    {
        var (stuUserId, stuToken) = await CreateAndLoginTestUserAsync(
            DatabaseSeeder.StudentRoleId,
            RoleCodes.Student,
            "w2_e02_stu");

        var clientSessionId = Guid.NewGuid();
        object BuildPayload(int? seq) => new
        {
            sessionId = clientSessionId.ToString(),
            actionType = "CLICK",
            widgetCode = "W10",
            dashboardMode = "D2",
            clientSequence = seq,
            occurredAt = DateTimeOffset.UtcNow.ToString("o")
        };

        // 1. Fire two concurrent requests with identical (UserId, SessionId, ClientSequence = 777)
        var t1 = _client!.SendAsync(AuthRequest(HttpMethod.Post, "/api/interactions", stuToken, BuildPayload(777)));
        var t2 = _client!.SendAsync(AuthRequest(HttpMethod.Post, "/api/interactions", stuToken, BuildPayload(777)));
        var responses = await Task.WhenAll(t1, t2);

        Assert.All(responses, r => Assert.Equal(HttpStatusCode.OK, r.StatusCode));
        var jsons = new List<JsonElement>();
        foreach (var r in responses)
        {
            jsons.Add(await r.Content.ReadFromJsonAsync<JsonElement>());
        }

        int totalRecorded = jsons.Sum(j => j.GetProperty("recordedCount").GetInt32());
        int totalDuplicateSkipped = jsons.Count(j => j.GetProperty("duplicateSkipped").GetBoolean());
        Assert.Equal(1, totalRecorded);
        Assert.Equal(1, totalDuplicateSkipped);

        int storedSeqCount = await _db!.UserInteractions.AsNoTracking()
            .CountAsync(i => i.UserId == stuUserId && i.SessionId == clientSessionId && i.ClientSequence == 777);
        Assert.Equal(1, storedSeqCount);

        // 2. Partial unique index WHERE "ClientSequence" IS NOT NULL MUST allow multiple NULL ClientSequence rows
        var null1 = await _client.SendAsync(AuthRequest(HttpMethod.Post, "/api/interactions", stuToken, BuildPayload(null)));
        var null2 = await _client.SendAsync(AuthRequest(HttpMethod.Post, "/api/interactions", stuToken, BuildPayload(null)));
        Assert.Equal(HttpStatusCode.OK, null1.StatusCode);
        Assert.Equal(HttpStatusCode.OK, null2.StatusCode);

        int storedNullSeqCount = await _db.UserInteractions.AsNoTracking()
            .CountAsync(i => i.UserId == stuUserId && i.SessionId == clientSessionId && i.ClientSequence == null);
        Assert.Equal(2, storedNullSeqCount);
    }

    [Fact]
    public async Task BatchE_03_M10Metrics_IsolatesPilotAndMain_AcrossRecommendationsAndInteractions()
    {
        var adminToken = await CreateAdminTokenAsync("w2_e03_adm");
        var (_, leadPilotToken) = await CreateAndLoginTestUserAsync(DatabaseSeeder.LeadershipRoleId, RoleCodes.Leadership, "w2_e03_pilot");
        var (_, leadMainToken) = await CreateAndLoginTestUserAsync(DatabaseSeeder.LeadershipRoleId, RoleCodes.Leadership, "w2_e03_main");

        // Coordinator-overridden PILOT session
        var pilotStart = await _client!.SendAsync(AuthRequest(HttpMethod.Post, "/api/experiments/sessions", leadPilotToken, new
        {
            conditionOrder = "D0->D1->D2_OFF->D2_ON",
            experimentPhase = "PILOT",
            allowCoordinatorOverride = true
        }));
        Assert.Equal(HttpStatusCode.OK, pilotStart.StatusCode);
        var pilotSessionId = Guid.Parse((await pilotStart.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("sessionId").GetString()!);

        // Coordinator-overridden MAIN session
        var mainStart = await _client.SendAsync(AuthRequest(HttpMethod.Post, "/api/experiments/sessions", leadMainToken, new
        {
            conditionOrder = "D0->D1->D2_OFF->D2_ON",
            experimentPhase = "MAIN",
            allowCoordinatorOverride = true
        }));
        Assert.Equal(HttpStatusCode.OK, mainStart.StatusCode);
        var mainSessionId = Guid.Parse((await mainStart.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("sessionId").GetString()!);

        // Record interactions & recommendations in PILOT and MAIN separately
        var pInt = await _client.SendAsync(AuthRequest(HttpMethod.Post, "/api/interactions", leadPilotToken, new
        {
            sessionId = Guid.NewGuid().ToString(),
            actionType = "CLICK",
            widgetCode = "W01",
            dashboardMode = "D2",
            clientSequence = 1,
            occurredAt = DateTimeOffset.UtcNow.ToString("o")
        }));
        Assert.Equal(HttpStatusCode.OK, pInt.StatusCode);

        var pRec = await _client.SendAsync(AuthRequest(HttpMethod.Get, "/api/recommendations?refresh=true", leadPilotToken));
        Assert.Equal(HttpStatusCode.OK, pRec.StatusCode);

        var mInt = await _client.SendAsync(AuthRequest(HttpMethod.Post, "/api/interactions", leadMainToken, new
        {
            sessionId = Guid.NewGuid().ToString(),
            actionType = "FILTER",
            widgetCode = "W02",
            dashboardMode = "D2",
            clientSequence = 1,
            occurredAt = DateTimeOffset.UtcNow.ToString("o")
        }));
        Assert.Equal(HttpStatusCode.OK, mInt.StatusCode);

        var mRec = await _client.SendAsync(AuthRequest(HttpMethod.Get, "/api/recommendations?refresh=true", leadMainToken));
        Assert.Equal(HttpStatusCode.OK, mRec.StatusCode);

        // Compute authoritative DB counts per phase
        var pilotSessionIds = await _db!.ExperimentSessions.AsNoTracking()
            .Where(s => s.ExperimentPhase == ExperimentPhases.Pilot)
            .Select(s => s.Id)
            .ToListAsync();
        var mainSessionIds = await _db.ExperimentSessions.AsNoTracking()
            .Where(s => s.ExperimentPhase == ExperimentPhases.Main)
            .Select(s => s.Id)
            .ToListAsync();

        Assert.Contains(pilotSessionId, pilotSessionIds);
        Assert.Contains(mainSessionId, mainSessionIds);

        // G1 STEP 1 (test isolation): the metrics API totals cover ALL sessions of the phase in the
        // DB, and parallel test collections may insert additional rows between the snapshot and the
        // API call (observed 3 -> 5 race). Bracket the API values between pre- and post-call DB
        // snapshots — same concurrency-proof interval pattern as B8_01 — instead of exact equality.
        int pilotInteractionsBefore = await _db.UserInteractions.AsNoTracking()
            .CountAsync(i => i.ExperimentSessionId != null && pilotSessionIds.Contains(i.ExperimentSessionId.Value));
        int mainInteractionsBefore = await _db.UserInteractions.AsNoTracking()
            .CountAsync(i => i.ExperimentSessionId != null && mainSessionIds.Contains(i.ExperimentSessionId.Value));
        int pilotRecsBefore = await _db.Recommendations.AsNoTracking()
            .CountAsync(r => r.ExperimentSessionId != null && pilotSessionIds.Contains(r.ExperimentSessionId.Value));
        int mainRecsBefore = await _db.Recommendations.AsNoTracking()
            .CountAsync(r => r.ExperimentSessionId != null && mainSessionIds.Contains(r.ExperimentSessionId.Value));

        Assert.True(pilotInteractionsBefore >= 1);
        Assert.True(mainInteractionsBefore >= 1);
        Assert.True(pilotRecsBefore >= 1);
        Assert.True(mainRecsBefore >= 1);

        var pilotMetricsRes = await _client.SendAsync(AuthRequest(HttpMethod.Get, "/api/experiments/metrics?phase=PILOT&includeIncomplete=true&includeAborted=true&includeAdmin=true&includeDemo=true", adminToken));
        var mainMetricsRes = await _client.SendAsync(AuthRequest(HttpMethod.Get, "/api/experiments/metrics?phase=MAIN&includeIncomplete=true&includeAborted=true&includeAdmin=true&includeDemo=true", adminToken));
        Assert.Equal(HttpStatusCode.OK, pilotMetricsRes.StatusCode);
        Assert.Equal(HttpStatusCode.OK, mainMetricsRes.StatusCode);

        var pilotMetrics = await pilotMetricsRes.Content.ReadFromJsonAsync<JsonElement>();
        var mainMetrics = await mainMetricsRes.Content.ReadFromJsonAsync<JsonElement>();

        int pilotInteractionsAfter = await _db.UserInteractions.AsNoTracking()
            .CountAsync(i => i.ExperimentSessionId != null && pilotSessionIds.Contains(i.ExperimentSessionId.Value));
        int mainInteractionsAfter = await _db.UserInteractions.AsNoTracking()
            .CountAsync(i => i.ExperimentSessionId != null && mainSessionIds.Contains(i.ExperimentSessionId.Value));
        int pilotRecsAfter = await _db.Recommendations.AsNoTracking()
            .CountAsync(r => r.ExperimentSessionId != null && pilotSessionIds.Contains(r.ExperimentSessionId.Value));
        int mainRecsAfter = await _db.Recommendations.AsNoTracking()
            .CountAsync(r => r.ExperimentSessionId != null && mainSessionIds.Contains(r.ExperimentSessionId.Value));

        Assert.Equal("PILOT", pilotMetrics.GetProperty("appliedPhaseFilter").GetString());
        Assert.Equal("MAIN", mainMetrics.GetProperty("appliedPhaseFilter").GetString());

        Assert.InRange(pilotMetrics.GetProperty("summary").GetProperty("interactionStats").GetProperty("totalRawEvents").GetInt32(), pilotInteractionsBefore, pilotInteractionsAfter);
        Assert.InRange(mainMetrics.GetProperty("summary").GetProperty("interactionStats").GetProperty("totalRawEvents").GetInt32(), mainInteractionsBefore, mainInteractionsAfter);
        Assert.InRange(pilotMetrics.GetProperty("summary").GetProperty("recommendationStats").GetProperty("totalRecommendations").GetInt32(), pilotRecsBefore, pilotRecsAfter);
        Assert.InRange(mainMetrics.GetProperty("summary").GetProperty("recommendationStats").GetProperty("totalRecommendations").GetInt32(), mainRecsBefore, mainRecsAfter);

        // Cross-phase leakage check: PILOT summary must have 0 mainSessions; MAIN summary must have 0 pilotSessions
        Assert.Equal(0, pilotMetrics.GetProperty("summary").GetProperty("mainSessions").GetInt32());
        Assert.Equal(0, mainMetrics.GetProperty("summary").GetProperty("pilotSessions").GetInt32());
    }

    [Fact]
    public async Task BatchE_04_M10ResultsCsv_IncludesConditionSequenceIndex_AndNoPii()
    {
        await AcademicP2Seeder.EnsureWave2SyntheticAcademicAndTaskDataAsync(_db!);

        var adminToken = await CreateAdminTokenAsync("w2_e04_adm");
        var (stuId, stuToken) = await CreateAndLoginTestUserAsync(DatabaseSeeder.StudentRoleId, RoleCodes.Student, "w2_e04_stu");

        var provRes = await _client!.SendAsync(AuthRequest(HttpMethod.Post, "/api/experiments/admin/provision-participant-data", adminToken, new
        {
            userId = stuId.ToString()
        }));
        Assert.Equal(HttpStatusCode.OK, provRes.StatusCode);

        var startRes = await _client.SendAsync(AuthRequest(HttpMethod.Post, "/api/experiments/sessions", stuToken, new { }));
        Assert.Equal(HttpStatusCode.OK, startRes.StatusCode);
        var startJson = await startRes.Content.ReadFromJsonAsync<JsonElement>();
        string sessionId = startJson.GetProperty("sessionId").GetString()!;
        string firstCond = startJson.GetProperty("assignedMode").GetString()!;

        if (ExperimentControlService.IsD2Condition(firstCond))
        {
            var freezeRes = await _client.SendAsync(AuthRequest(HttpMethod.Post, $"/api/experiments/sessions/{sessionId}/d2-stage/freeze", stuToken));
            Assert.Equal(HttpStatusCode.OK, freezeRes.StatusCode);
        }

        // Phase 4.3B (Batch B7): StartTask first — server-side StartedAt is required for submit
        var startTaskRes = await _client.SendAsync(AuthRequest(
            HttpMethod.Post, $"/api/experiments/sessions/{sessionId}/tasks/STU-T1/start", stuToken,
            new { dashboardCondition = firstCond }));
        Assert.Equal(HttpStatusCode.OK, startTaskRes.StatusCode);

        var submitRes = await _client.SendAsync(AuthRequest(HttpMethod.Post, "/api/experiments/results", stuToken, new
        {
            sessionId,
            taskCode = "STU-T1",
            dashboardCondition = firstCond,
            durationMs = 2500,
            clickCount = 2,
            isCompleted = true,
            submittedAnswer = "IT004"
        }));
        Assert.Equal(HttpStatusCode.OK, submitRes.StatusCode);

        var csvRes = await _client.SendAsync(AuthRequest(HttpMethod.Get, "/api/experiments/metrics?format=csv&dataset=results&includeIncomplete=true", adminToken));
        Assert.Equal(HttpStatusCode.OK, csvRes.StatusCode);
        var rawBytes = await csvRes.Content.ReadAsByteArrayAsync();

        // UTF-8 BOM check for Excel compatibility
        Assert.True(rawBytes.Length >= 3 && rawBytes[0] == 0xEF && rawBytes[1] == 0xBB && rawBytes[2] == 0xBF);

        var csvText = Encoding.UTF8.GetString(rawBytes, 3, rawBytes.Length - 3);
        var lines = csvText.Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries);
        Assert.True(lines.Length >= 2);

        var headers = lines[0].Split(',');
        int seqIdxCol = Array.IndexOf(headers, "ConditionSequenceIndex");
        int sessionCol = Array.IndexOf(headers, "SessionId");
        int condCol = Array.IndexOf(headers, "Condition");

        Assert.True(seqIdxCol >= 0, "Header must include ConditionSequenceIndex");
        Assert.True(sessionCol >= 0, "Header must include SessionId");
        Assert.True(condCol >= 0, "Header must include Condition");
        Assert.DoesNotContain("UserId", headers);
        Assert.DoesNotContain("Email", headers);

        var targetRow = lines.Skip(1).FirstOrDefault(l => l.Contains(sessionId, StringComparison.OrdinalIgnoreCase));
        Assert.NotNull(targetRow);
        var cols = targetRow!.Split(',');
        Assert.Equal(firstCond, cols[condCol]);
        Assert.Equal("1", cols[seqIdxCol]);
    }
}
