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
using Npgsql;

namespace AdaptiveDashboard.Tests;

/// <summary>
/// Custom Fact attribute for P7 DB integration tests.
/// Uses ONLY ADAPTIVE_DASHBOARD_TEST_DB_CONNECTION, NEVER falls back to live 'adaptive_dashboard_db',
/// and refuses to execute unless the target Database name explicitly identifies an isolated test DB.
/// </summary>
public sealed class IsolatedP7TestDbFactAttribute : FactAttribute
{
    public IsolatedP7TestDbFactAttribute()
    {
        var (_, skipReason) = ExperimentEvaluationP7Tests.ValidateIsolatedTestConnectionString(
            Environment.GetEnvironmentVariable("ADAPTIVE_DASHBOARD_TEST_DB_CONNECTION"));

        if (!string.IsNullOrEmpty(skipReason))
        {
            Skip = skipReason;
        }
    }
}

public class ExperimentEvaluationP7Tests : IAsyncLifetime
{
    private const string TestJwtKey = TestInfrastructureFixtureHelper.TestOnlyJwtKey;
    private const string TestIssuer = "AdaptiveDashboardResearch.Api";
    private const string TestAudience = "AdaptiveDashboardResearch.Client";

    private readonly string? _connectionString;
    private WebApplication? _app;
    private HttpClient? _client;
    private ApplicationDbContext? _db;

    public static (string? ValidConnectionString, string? RejectionReason) ValidateIsolatedTestConnectionString(string? rawConnectionString)
    {
        if (string.IsNullOrWhiteSpace(rawConnectionString))
        {
            return (null, "Requires isolated test PostgreSQL DB via ADAPTIVE_DASHBOARD_TEST_DB_CONNECTION (fallback to live database 'adaptive_dashboard_db' is disabled).");
        }

        NpgsqlConnectionStringBuilder builder;
        try
        {
            builder = new NpgsqlConnectionStringBuilder(rawConnectionString);
        }
        catch (Exception ex)
        {
            return (null, $"Invalid ADAPTIVE_DASHBOARD_TEST_DB_CONNECTION format: {ex.Message}");
        }

        var dbName = builder.Database?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(dbName))
        {
            return (null, "ADAPTIVE_DASHBOARD_TEST_DB_CONNECTION must specify a Database name.");
        }

        if (string.Equals(dbName, "adaptive_dashboard_db", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(dbName, "postgres", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(dbName, "template0", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(dbName, "template1", StringComparison.OrdinalIgnoreCase))
        {
            return (null, $"Refused to execute P7 tests against protected database '{dbName}'. Configure an isolated test database.");
        }

        bool looksLikeIsolatedTestDb =
            dbName.Contains("test", StringComparison.OrdinalIgnoreCase) ||
            dbName.Contains("isolated", StringComparison.OrdinalIgnoreCase);

        if (!looksLikeIsolatedTestDb)
        {
            return (null, $"Refused to execute P7 tests against database '{dbName}': database name must explicitly contain 'test' or 'isolated' to prevent accidental live DB writes.");
        }

        return (rawConnectionString, null);
    }

    public ExperimentEvaluationP7Tests()
    {
        var (validConn, _) = ValidateIsolatedTestConnectionString(
            Environment.GetEnvironmentVariable("ADAPTIVE_DASHBOARD_TEST_DB_CONNECTION"));
        _connectionString = validConn;
    }

    public async Task InitializeAsync()
    {
        // Do NOT open any DB connection or invoke AcademicP2Seeder unless a validated isolated test DB is configured.
        // This allows pure unit test Test01 to run safely while DB integration tests Test02..Test05 skip.
        if (string.IsNullOrWhiteSpace(_connectionString))
        {
            return;
        }

        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");

        builder.Configuration["Jwt:Key"] = TestJwtKey;
        builder.Configuration["Jwt:Issuer"] = TestIssuer;
        builder.Configuration["Jwt:Audience"] = TestAudience;
        builder.Configuration["Jwt:ExpireMinutes"] = "480";
        builder.Configuration["ExperimentSettings:EnforceControlledProtocol"] = "false";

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
            options.Events = TestInfrastructureFixtureHelper.CreateProductionParityJwtEvents();
        });

        builder.Services.AddAuthorization();
        builder.Services.AddControllers()
            .AddApplicationPart(typeof(AuthController).Assembly);

        builder.Services.AddScoped<AdaptiveDashboardDomainService>();
        builder.Services.AddScoped<RecommendationEngineService>();
        builder.Services.AddScoped<IPasswordHasher<ApplicationUser>, PasswordHasher<ApplicationUser>>();
        builder.Services.AddScoped<ExcelImportService>();
        builder.Services.AddScoped<UserExcelImportService>();
        builder.Services.AddScoped<IEmailService, NoOpEmailService>();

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

    private async Task<string> LoginAndGetTokenAsync(string usernameOrEmail, string password)
    {
        var resp = await _client!.PostAsJsonAsync("/api/auth/login", new { usernameOrEmail, password });
        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        var json = await resp.Content.ReadFromJsonAsync<JsonElement>();
        return json.GetProperty("token").GetString()!;
    }

    /// <summary>
    /// G1 STEP 1 (test isolation): P7 tests previously shared the fixed fixture users
    /// (TestLecturer1/2, TestStudent1/2, TestLeadership) with other parallel test classes, which
    /// caused cross-class session interference — observed as a flaky "COMPLETED vs IN_PROGRESS"
    /// assertion in Test04 (session/survey state of the shared participant polluted by concurrent
    /// collections). Each P7 DB test now provisions its own unique, active, email-verified,
    /// consented user so no test can ever touch another test's experiment state.
    /// </summary>
    private async Task<(Guid UserId, string Token)> CreateAndLoginUniqueUserAsync(Guid roleId, string roleCode, string prefix)
    {
        var db = _db!;
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var userName = $"{prefix}_{suffix}";
        var email = $"{userName.ToLowerInvariant()}@test.local";
        var password = $"P7Iso!{suffix}9";

        var hasher = _app!.Services.GetRequiredService<IPasswordHasher<ApplicationUser>>();
        var user = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            UserName = userName,
            NormalizedUserName = userName.ToUpperInvariant(),
            Email = email,
            NormalizedEmail = email.ToUpperInvariant(),
            EmailConfirmed = true,
            FullName = $"P7 Test {roleCode} {suffix}",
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

    /// <summary>
    /// Phase 4.3B (Batch B13, D-13a): the fixture users are reused across test runs, so stale
    /// IN_PROGRESS sessions from earlier runs would now be rejected with 409 by StartSession.
    /// Close them out (mark Completed) before starting a new session in a test.
    /// </summary>
    private async Task CompleteAnyInProgressSessionsAsync(string userName)
    {
        var user = await _db!.Users.AsNoTracking().FirstAsync(u => u.UserName == userName);
        var codes = await _db.ExperimentSubjectMappings.AsNoTracking()
            .Where(m => m.UserId == user.Id)
            .Select(m => m.ParticipantCode)
            .ToListAsync();

        if (codes.Count == 0)
        {
            return;
        }

        await _db.ExperimentSessions
            .Where(s => codes.Contains(s.ParticipantCode) &&
                        s.Status == ExperimentSessionStatuses.InProgress)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.Status, ExperimentSessionStatuses.Completed));
    }

    [Fact]
    public void Test01_Unit_Sus_NasaTlx_And_TrustScore_Formulas_MatchResearchStandards()
    {
        // 1. Standard SUS formula:
        // Odd items = 5 (contribution = 4 each -> 5*4 = 20)
        // Even items = 1 (contribution = 4 each -> 5*4 = 20)
        // Total = (20 + 20) * 2.5 = 100.0
        double maxSus = ExperimentsController.ComputeStandardSusScore([5, 1, 5, 1, 5, 1, 5, 1, 5, 1]);
        Assert.Equal(100.0, maxSus, 2);

        // All neutral 3s -> each contribution = 2 -> 10 * 2 * 2.5 = 50.0
        double neutralSus = ExperimentsController.ComputeStandardSusScore([3, 3, 3, 3, 3, 3, 3, 3, 3, 3]);
        Assert.Equal(50.0, neutralSus, 2);

        // Mixed realistic answers: Q1=4(3), Q2=2(3), Q3=5(4), Q4=2(3), Q5=4(3), Q6=1(4), Q7=4(3), Q8=2(3), Q9=5(4), Q10=2(3) -> sum = 33 * 2.5 = 82.5
        double realisticSus = ExperimentsController.ComputeStandardSusScore([4, 2, 5, 2, 4, 1, 4, 2, 5, 2]);
        Assert.Equal(82.5, realisticSus, 2);

        // 2. Standard Raw NASA-TLX (6 dimensions 0..100 unweighted mean)
        // (30 + 20 + 25 + 15 + 30 + 12) / 6 = 132 / 6 = 22.0
        double nasaScore = ExperimentsController.ComputeRawNasaTlxScore(30, 20, 25, 15, 30, 12);
        Assert.Equal(22.0, nasaScore, 2);

        // 3. Trust Score (5 items 1..5 mean)
        // (5 + 4 + 5 + 5 + 4) / 5 = 23 / 5 = 4.6
        double trustScore = ExperimentsController.ComputeTrustScore([5, 4, 5, 5, 4]);
        Assert.Equal(4.6, trustScore, 2);
    }

    [IsolatedP7TestDbFact]
    public async Task Test02_P71_SubmitExplanationFeedback_PersistsToPostgreSQL_LinksSession_And_BlocksDuplicatesWith409()
    {
        var (userId, token) = await CreateAndLoginUniqueUserAsync(DatabaseSeeder.LecturerRoleId, RoleCodes.Lecturer, "p7_t02_lec");
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        // Phase 4.4 (QD3-07): Warm up user profile so MAIN session passes cold-start guard
        var w05 = await _db!.Widgets.FirstAsync(w => w.Code == "W05");
        _db.UserPreferences.Add(new UserPreference
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            RoleId = DatabaseSeeder.LecturerRoleId,
            WidgetId = w05.Id,
            ImplicitScore = 4.0,
            ExplicitScore = null,
            PreferenceScore = InteractionsController.ComputeCombinedPreferenceScore(4.0, null),
            ViewCount = 5,
            MeaningfulInteractionCount = 4,
            LastInteractedAt = DateTimeOffset.UtcNow,
            UpdatedAt = DateTimeOffset.UtcNow
        });
        await _db.SaveChangesAsync();

        // Start an experiment session for Lecturer 1
        var sessionResp = await _client.PostAsJsonAsync("/api/experiments/sessions", new
        {
            initialCondition = "D2"
        });
        Assert.Equal(HttpStatusCode.OK, sessionResp.StatusCode);
        var sessionJson = await sessionResp.Content.ReadFromJsonAsync<JsonElement>();
        string sessionId = sessionJson.GetProperty("sessionId").GetString()!;

        // Generate a fresh recommendation batch so we have an unevaluated RecommendationId
        var recResp = await _client.GetFromJsonAsync<JsonElement>("/api/recommendations?algorithm=A3&refresh=true");
        var firstRec = recResp.GetProperty("recommendations")[0];
        string recId = firstRec.GetProperty("recommendationId").GetString()!;

        // 1. Submit P7.1 explanation evaluation (Usefulness=5, Trust=4)
        var fbResp = await _client.PostAsJsonAsync("/api/recommendation-feedbacks", new
        {
            recommendationId = recId,
            sessionId,
            usefulnessScore = 5,
            trustScore = 4,
            comment = "Lời giải thích hiển thị rõ trọng số vai trò và số thao tác gần đây."
        });
        Assert.Equal(HttpStatusCode.OK, fbResp.StatusCode);
        var fbJson = await fbResp.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(5, fbJson.GetProperty("usefulnessScore").GetInt32());
        Assert.Equal(4, fbJson.GetProperty("trustScore").GetInt32());
        Assert.Equal(sessionId, fbJson.GetProperty("sessionId").GetString());

        // 2. Duplicate explanation evaluation for the same RecommendationId MUST be rejected with 409 Conflict
        var dupResp = await _client.PostAsJsonAsync("/api/recommendation-feedbacks", new
        {
            recommendationId = recId,
            sessionId,
            usefulnessScore = 3,
            trustScore = 3,
            comment = "Gửi trùng lần 2"
        });
        Assert.Equal(HttpStatusCode.Conflict, dupResp.StatusCode);

        // 3. Verify GET /api/recommendation-feedbacks/me returns the saved feedback
        var myFb = await _client.GetFromJsonAsync<JsonElement>("/api/recommendation-feedbacks/me");
        Assert.True(myFb.GetProperty("totalCount").GetInt32() >= 1);
        Assert.Contains(
            myFb.GetProperty("items").EnumerateArray(),
            x => x.GetProperty("recommendationId").GetString() == recId &&
                 x.GetProperty("usefulnessScore").GetInt32() == 5 &&
                 x.GetProperty("trustScore").GetInt32() == 4);

        // 4. Verify GET /api/experiments/sessions/{sessionId}/recommendation-feedbacks returns it linked to sessionId
        var sessFb = await _client.GetFromJsonAsync<JsonElement>($"/api/experiments/sessions/{sessionId}/recommendation-feedbacks");
        Assert.Equal(sessionId, sessFb.GetProperty("sessionId").GetString());
        Assert.Equal(1, sessFb.GetProperty("totalCount").GetInt32());
    }

    [IsolatedP7TestDbFact]
    public async Task Test03_P71_ValidationAndSecurity_BlocksOutOfRangeScoresWith400_And_BlocksOtherUserWith403()
    {
        // Lecturer 1 generates recommendation
        var (_, token1) = await CreateAndLoginUniqueUserAsync(DatabaseSeeder.LecturerRoleId, RoleCodes.Lecturer, "p7_t03_lecA");
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token1);
        var recResp = await _client.GetFromJsonAsync<JsonElement>("/api/recommendations?algorithm=A3&refresh=true");
        string recId1 = recResp.GetProperty("recommendations")[0].GetProperty("recommendationId").GetString()!;

        // 1. Out of range UsefulnessScore (6) -> 400 BadRequest
        var badScoreResp = await _client.PostAsJsonAsync("/api/recommendation-feedbacks", new
        {
            recommendationId = recId1,
            usefulnessScore = 6,
            trustScore = 4
        });
        Assert.Equal(HttpStatusCode.BadRequest, badScoreResp.StatusCode);

        // 2. Lecturer 2 attempts to evaluate Lecturer 1's recommendation -> 403 Forbidden
        var (_, token2) = await CreateAndLoginUniqueUserAsync(DatabaseSeeder.LecturerRoleId, RoleCodes.Lecturer, "p7_t03_lecB");
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token2);
        var forbiddenResp = await _client.PostAsJsonAsync("/api/recommendation-feedbacks", new
        {
            recommendationId = recId1,
            usefulnessScore = 5,
            trustScore = 5
        });
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenResp.StatusCode);
    }

    [IsolatedP7TestDbFact]
    public async Task Test04_P72_PostExperimentSurvey_SavesRawAnswers_ComputesScores_UpdatesSession_And_BlocksDuplicateSubmission()
    {
        var (_, token) = await CreateAndLoginUniqueUserAsync(DatabaseSeeder.StudentRoleId, RoleCodes.Student, "p7_t04_stu");
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        // 1. Start session for Student 1
        var sessionResp = await _client.PostAsJsonAsync("/api/experiments/sessions", new
        {
            initialCondition = "D2"
        });
        Assert.Equal(HttpStatusCode.OK, sessionResp.StatusCode);
        var sessionJson = await sessionResp.Content.ReadFromJsonAsync<JsonElement>();
        string sessionId = sessionJson.GetProperty("sessionId").GetString()!;

        // 2. Complete an experiment task for Student 1
        var tasks = await _client.GetFromJsonAsync<JsonElement>("/api/experiments/tasks");
        Assert.True(tasks.GetArrayLength() >= 1);
        string firstTaskCode = tasks[0].GetProperty("taskCode").GetString()!;

        // Phase 4.3B (Batch B7): StartTask first — server-side StartedAt is required for submit
        var startTaskResp = await _client.PostAsJsonAsync(
            $"/api/experiments/sessions/{sessionId}/tasks/{firstTaskCode}/start",
            new { dashboardCondition = "D2" });
        Assert.Equal(HttpStatusCode.OK, startTaskResp.StatusCode);

        var taskResultResp = await _client.PostAsJsonAsync("/api/experiments/results", new
        {
            sessionId,
            taskCode = firstTaskCode,
            dashboardCondition = "D2",
            durationMs = 14200,
            clickCount = 3,
            isCompleted = true,
            isSuccessful = true
        });
        Assert.Equal(HttpStatusCode.OK, taskResultResp.StatusCode);

        // 3. Submit Post-Experiment Survey (SUS + NASA-TLX + Trust Score)
        var surveyPayload = new
        {
            evaluatedCondition = "D2",
            sus = new
            {
                q1 = 5,
                q2 = 2,
                q3 = 4,
                q4 = 1,
                q5 = 5,
                q6 = 2,
                q7 = 4,
                q8 = 1,
                q9 = 5,
                q10 = 2
            }, // Contributions: (4+3+3+4+4+3+3+4+4+3) = 35 * 2.5 = 87.5
            nasaTlx = new
            {
                mentalDemand = 25,
                physicalDemand = 15,
                temporalDemand = 20,
                performance = 15,
                effort = 25,
                frustration = 20
            }, // Mean: 120 / 6 = 20.0
            trust = new
            {
                q1 = 5,
                q2 = 5,
                q3 = 4,
                q4 = 5,
                q5 = 5
            }, // Mean: 24 / 5 = 4.8
            generalComment = "Giao diện D2 thích ứng rất trực quan và lời giải thích rõ ràng."
        };

        var submitResp = await _client.PostAsJsonAsync($"/api/experiments/sessions/{sessionId}/survey", surveyPayload);
        Assert.Equal(HttpStatusCode.OK, submitResp.StatusCode);
        var submitJson = await submitResp.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal(87.5, submitJson.GetProperty("susScore").GetDouble(), 2);
        Assert.Equal(20.0, submitJson.GetProperty("nasaTlxScore").GetDouble(), 2);
        Assert.Equal(4.8, submitJson.GetProperty("trustScore").GetDouble(), 2);
        // Group A multi-condition rule: submitting only 1 condition (D2) keeps session IN_PROGRESS until all 3 (D0, D1, D2) or explicit /complete
        Assert.Equal("IN_PROGRESS", submitJson.GetProperty("sessionStatus").GetString());

        // 4. Attempting to submit a second survey for the same (sessionId, evaluatedCondition) -> 409 Conflict
        var dupSurveyResp = await _client.PostAsJsonAsync($"/api/experiments/sessions/{sessionId}/survey", surveyPayload);
        Assert.Equal(HttpStatusCode.Conflict, dupSurveyResp.StatusCode);

        // 5. Verify GET /api/experiments/sessions/{sessionId}/survey returns exact raw answers and computed scores
        var detailJson = await _client.GetFromJsonAsync<JsonElement>($"/api/experiments/sessions/{sessionId}/survey");
        Assert.Equal(87.5, detailJson.GetProperty("sus").GetProperty("susScore").GetDouble(), 2);
        Assert.Equal(5, detailJson.GetProperty("sus").GetProperty("q1").GetInt32());
        Assert.Equal(20.0, detailJson.GetProperty("nasaTlx").GetProperty("nasaTlxScore").GetDouble(), 2);
        Assert.Equal(25, detailJson.GetProperty("nasaTlx").GetProperty("mentalDemand").GetInt32());
        Assert.Equal(4.8, detailJson.GetProperty("trust").GetProperty("trustScore").GetDouble(), 2);

        // 6. Verify GET /api/experiments/sessions/me/survey-status reflects completed survey
        var statusJson = await _client.GetFromJsonAsync<JsonElement>("/api/experiments/sessions/me/survey-status");
        Assert.True(statusJson.GetProperty("hasSession").GetBoolean());
        Assert.True(statusJson.GetProperty("hasSubmittedSurvey").GetBoolean());
        Assert.Equal(87.5, statusJson.GetProperty("susScore").GetDouble(), 2);
        Assert.Equal(20.0, statusJson.GetProperty("nasaTlxScore").GetDouble(), 2);
        Assert.Equal(4.8, statusJson.GetProperty("trustScore").GetDouble(), 2);
    }

    [IsolatedP7TestDbFact]
    public async Task Test05_P72_Security_UserCannotReadOrSubmitSurveyForAnotherParticipantsSession_Returns403()
    {
        // Student 1 starts a session
        var (_, token1) = await CreateAndLoginUniqueUserAsync(DatabaseSeeder.StudentRoleId, RoleCodes.Student, "p7_t05_stuA");
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token1);
        var sessionResp = await _client.PostAsJsonAsync("/api/experiments/sessions", new { initialCondition = "D2" });
        var sessionJson = await sessionResp.Content.ReadFromJsonAsync<JsonElement>();
        string student1SessionId = sessionJson.GetProperty("sessionId").GetString()!;

        // Student 2 attempts to submit or read Student 1's session survey or feedbacks -> 403 Forbidden
        var (_, token2) = await CreateAndLoginUniqueUserAsync(DatabaseSeeder.StudentRoleId, RoleCodes.Student, "p7_t05_stuB");
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token2);

        var readOtherSurvey = await _client.GetAsync($"/api/experiments/sessions/{student1SessionId}/survey");
        Assert.Equal(HttpStatusCode.Forbidden, readOtherSurvey.StatusCode);

        var readOtherFb = await _client.GetAsync($"/api/experiments/sessions/{student1SessionId}/recommendation-feedbacks");
        Assert.Equal(HttpStatusCode.Forbidden, readOtherFb.StatusCode);

        var writeOtherSurvey = await _client.PostAsJsonAsync($"/api/experiments/sessions/{student1SessionId}/survey", new
        {
            evaluatedCondition = "D2",
            sus = new { q1 = 4, q2 = 2, q3 = 4, q4 = 2, q5 = 4, q6 = 2, q7 = 4, q8 = 2, q9 = 4, q10 = 2 },
            nasaTlx = new { mentalDemand = 20, physicalDemand = 20, temporalDemand = 20, performance = 20, effort = 20, frustration = 20 },
            trust = new { q1 = 4, q2 = 4, q3 = 4, q4 = 4, q5 = 4 }
        });
        Assert.Equal(HttpStatusCode.Forbidden, writeOtherSurvey.StatusCode);
    }

    [IsolatedP7TestDbFact]
    public async Task Test06_ResearchExport_LeadershipCanRetrieveAggregatedMetricsAndSurveys()
    {
        var (_, leaderToken) = await CreateAndLoginUniqueUserAsync(DatabaseSeeder.LeadershipRoleId, RoleCodes.Leadership, "p7_t06_lead");
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", leaderToken);

        var metricsResp = await _client.GetAsync("/api/experiments/metrics");
        Assert.Equal(HttpStatusCode.OK, metricsResp.StatusCode);
        var metricsJson = await metricsResp.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(metricsJson.TryGetProperty("surveys", out _));
        Assert.True(metricsJson.TryGetProperty("explanationFeedbacks", out _));

        var csvResp = await _client.GetAsync("/api/experiments/metrics?format=csv");
        Assert.Equal(HttpStatusCode.OK, csvResp.StatusCode);
        var csvText = await csvResp.Content.ReadAsStringAsync();
        Assert.Contains("SusScore,NasaTlxScore,TrustScore", csvText);
    }
}
