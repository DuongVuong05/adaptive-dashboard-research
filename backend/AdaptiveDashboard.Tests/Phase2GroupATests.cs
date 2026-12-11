using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Reflection;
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
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;

namespace AdaptiveDashboard.Tests;

/// <summary>
/// Phase 2 - Group A (Database & Experiment Infrastructure) Unit & Isolated-DB Integration Tests.
/// Pure unit tests execute without any database connection.
/// Integration tests use [IsolatedTestDbFact] and NEVER touch the live database.
/// </summary>
public class Phase2GroupATests : IAsyncLifetime
{
    private const string TestJwtKey = TestInfrastructureFixtureHelper.TestOnlyJwtKey;
    private const string TestIssuer = "AdaptiveDashboardResearch.Api";
    private const string TestAudience = "AdaptiveDashboardResearch.Client";

    private readonly string? _isolatedConnectionString;
    private WebApplication? _app;
    private HttpClient? _client;
    private ApplicationDbContext? _db;

    public Phase2GroupATests()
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
        builder.Configuration["ExperimentSettings:EnforceControlledProtocol"] = "false";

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

        var scope = _app.Services.CreateScope();
        _db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        TestInfrastructureFixtureHelper.AssertTargetingIsolatedTestDatabase(_db);
        await AcademicP2Seeder.EnsureSchemaAndSeedAsync(_db);
        await TestInfrastructureFixtureHelper.EnsureIndependentTestAccountsAndFixturesAsync(
            _db,
            scope.ServiceProvider.GetRequiredService<IPasswordHasher<ApplicationUser>>());

        // Phase 4.3B (Batch B13, D-13a): the fixture users are reused across test runs, so stale
        // IN_PROGRESS sessions would now be rejected with 409 by StartSession. Close them out.
        var fixtureUserIds = new[]
        {
            TestInfrastructureFixtureHelper.TestLeadershipUserId,
            TestInfrastructureFixtureHelper.TestLecturer1UserId,
            TestInfrastructureFixtureHelper.TestLecturer2UserId,
            TestInfrastructureFixtureHelper.TestStudent1UserId,
            TestInfrastructureFixtureHelper.TestStudent2UserId,
            TestInfrastructureFixtureHelper.TestStudent3UserId
        };
        var fixtureCodes = await _db.ExperimentSubjectMappings.AsNoTracking()
            .Where(m => fixtureUserIds.Contains(m.UserId))
            .Select(m => m.ParticipantCode)
            .ToListAsync();
        if (fixtureCodes.Count > 0)
        {
            await _db.ExperimentSessions
                .Where(s => fixtureCodes.Contains(s.ParticipantCode) &&
                            s.Status == ExperimentSessionStatuses.InProgress)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.Status, ExperimentSessionStatuses.Completed));
        }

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

    private static string LocateRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null)
        {
            if (Directory.Exists(Path.Combine(dir.FullName, "backend", "AdaptiveDashboard.Backend")))
            {
                return dir.FullName;
            }
            dir = dir.Parent;
        }

        throw new DirectoryNotFoundException("Could not locate AdaptiveDashboardResearch repository root.");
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

    private static object BuildSurveyPayload(string condition, int susOdd, int susEven, int nasaAll, int trustAll, string comment) => new
    {
        evaluatedCondition = condition,
        sus = new
        {
            q1 = susOdd,
            q2 = susEven,
            q3 = susOdd,
            q4 = susEven,
            q5 = susOdd,
            q6 = susEven,
            q7 = susOdd,
            q8 = susEven,
            q9 = susOdd,
            q10 = susEven
        },
        nasaTlx = new
        {
            mentalDemand = nasaAll,
            physicalDemand = nasaAll,
            temporalDemand = nasaAll,
            performance = nasaAll,
            effort = nasaAll,
            frustration = nasaAll
        },
        trust = new
        {
            q1 = trustAll,
            q2 = trustAll,
            q3 = trustAll,
            q4 = trustAll,
            q5 = trustAll
        },
        generalComment = comment
    };

    // =========================================================================
    // DB-FREE UNIT TESTS (Always execute safely without touching PostgreSQL)
    // =========================================================================

    [Fact]
    public void Unit01_EfCoreModel_ExperimentSurveyResponse_IsOneToManyWithCompositeUniqueIndexAndConditionCheck()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseNpgsql("Host=localhost;Database=ef_model_inspection_only;Username=unused;Password=unused")
            .Options;

        using var ctx = new ApplicationDbContext(options);
        var model = ctx.GetService<IDesignTimeModel>().Model;

        var surveyEntity = model.FindEntityType(typeof(ExperimentSurveyResponse));
        Assert.NotNull(surveyEntity);

        // 1. Verify 1-to-N FK from ExperimentSurveyResponse -> ExperimentSession
        var sessionFk = surveyEntity!.GetForeignKeys()
            .SingleOrDefault(fk => fk.PrincipalEntityType.ClrType == typeof(ExperimentSession));
        Assert.NotNull(sessionFk);
        Assert.False(sessionFk!.IsUnique, "FK to ExperimentSession must be 1-to-N (non-unique), not 1-to-1.");
        Assert.Equal(nameof(ExperimentSession.SurveyResponses), sessionFk.PrincipalToDependent?.Name);
        Assert.Equal(nameof(ExperimentSurveyResponse.ExperimentSession), sessionFk.DependentToPrincipal?.Name);

        // 2. Verify composite unique index IX_ExperimentSurveyResponses_Session_Condition
        var indexes = surveyEntity.GetIndexes().ToList();
        var compositeUnique = indexes.SingleOrDefault(ix =>
            ix.GetDatabaseName() == "IX_ExperimentSurveyResponses_Session_Condition");
        Assert.NotNull(compositeUnique);
        Assert.True(compositeUnique!.IsUnique);
        Assert.Equal(
            new[] { nameof(ExperimentSurveyResponse.ExperimentSessionId), nameof(ExperimentSurveyResponse.EvaluatedCondition) },
            compositeUnique.Properties.Select(p => p.Name).ToArray());

        // 3. Verify legacy single-column unique index on ExperimentSessionId alone is GONE
        var legacySingleUnique = indexes.FirstOrDefault(ix =>
            ix.IsUnique &&
            ix.Properties.Count == 1 &&
            ix.Properties[0].Name == nameof(ExperimentSurveyResponse.ExperimentSessionId));
        Assert.Null(legacySingleUnique);

        // 4. Verify CK_ExperimentSurveyResponses_EvaluatedCondition check constraint exists
        var checkConstraints = surveyEntity.GetCheckConstraints().ToList();
        var condCheck = checkConstraints.SingleOrDefault(c => c.Name == "CK_ExperimentSurveyResponses_EvaluatedCondition");
        Assert.NotNull(condCheck);
        Assert.Contains("D0", condCheck!.Sql);
        Assert.Contains("D1", condCheck.Sql);
        Assert.Contains("D2", condCheck.Sql);
    }

    private static List<ExperimentsController.RequiredTaskDescriptor> BuildSampleTasks(int count = 2)
    {
        var list = new List<ExperimentsController.RequiredTaskDescriptor>();
        for (int i = 1; i <= count; i++)
        {
            list.Add(new ExperimentsController.RequiredTaskDescriptor(Guid.NewGuid(), $"T{i}"));
        }
        return list;
    }

    private static List<ExperimentsController.TaskResultDescriptor> BuildCompleteResultsForAllConditions(
        IEnumerable<ExperimentsController.RequiredTaskDescriptor> tasks)
    {
        var results = new List<ExperimentsController.TaskResultDescriptor>();
        foreach (var t in tasks)
        {
            foreach (var cond in ExperimentsController.RequiredExperimentConditions)
            {
                results.Add(new ExperimentsController.TaskResultDescriptor(t.TaskId, cond, IsCompleted: true));
            }
        }
        return results;
    }

    [Fact]
    public void Unit02_LevelAReadiness_RequiresAllActiveTasksAcrossD0D1D2_And_AllThreeSurveys()
    {
        var tasks = BuildSampleTasks(2);
        var fullResults = BuildCompleteResultsForAllConditions(tasks);

        // Case 1: All tasks completed across D0, D1, D2, but missing surveys -> IN_PROGRESS
        var missingSurvey = ExperimentsController.EvaluateSessionCompletionReadiness(
            ExperimentSessionStatuses.InProgress,
            tasks,
            fullResults,
            ["D0", "D1"]);
        Assert.True(missingSurvey.AllTasksCompletedAcrossAllConditions);
        Assert.False(missingSurvey.AllSurveysSubmitted);
        Assert.False(missingSurvey.CanComplete);
        Assert.Equal(["D2"], missingSurvey.MissingSurveyConditions);
        Assert.Equal(ExperimentSessionStatuses.InProgress, ExperimentsController.DetermineSessionStatusAfterActivity(missingSurvey, ExperimentSessionStatuses.InProgress));

        // Case 2: All 3 surveys submitted, but missing task results -> IN_PROGRESS
        var missingTasks = ExperimentsController.EvaluateSessionCompletionReadiness(
            ExperimentSessionStatuses.InProgress,
            tasks,
            [],
            ["D0", "D1", "D2"]);
        Assert.False(missingTasks.AllTasksCompletedAcrossAllConditions);
        Assert.True(missingTasks.AllSurveysSubmitted);
        Assert.False(missingTasks.CanComplete);
        Assert.Equal(6, missingTasks.MissingTasks.Count);
        Assert.Equal(ExperimentSessionStatuses.InProgress, ExperimentsController.DetermineSessionStatusAfterActivity(missingTasks, ExperimentSessionStatuses.InProgress));

        // Case 3: Both Level-A tasks AND all 3 surveys satisfied -> COMPLETED
        var complete = ExperimentsController.EvaluateSessionCompletionReadiness(
            ExperimentSessionStatuses.InProgress,
            tasks,
            fullResults,
            ["d2", "d0", "d1"]);
        Assert.True(complete.AllTasksCompletedAcrossAllConditions);
        Assert.True(complete.AllSurveysSubmitted);
        Assert.True(complete.CanComplete);
        Assert.Empty(complete.MissingTasks);
        Assert.Empty(complete.MissingSurveyConditions);
        Assert.Equal(ExperimentSessionStatuses.Completed, ExperimentsController.DetermineSessionStatusAfterActivity(complete, ExperimentSessionStatuses.InProgress));
    }

    [Fact]
    public void Unit03_LevelAReadiness_BlocksPartialCondition_IncompleteResult_EmptyTasks_And_Aborted()
    {
        var tasks = BuildSampleTasks(2);

        // Case 6: One task missing result in one condition (T2:D1 missing) -> NOT COMPLETED
        var missingOneCondition = BuildCompleteResultsForAllConditions(tasks)
            .Where(r => !(r.ExperimentTaskId == tasks[1].TaskId && r.DashboardCondition == "D1"))
            .ToList();
        var rMissingOne = ExperimentsController.EvaluateSessionCompletionReadiness(
            ExperimentSessionStatuses.InProgress,
            tasks,
            missingOneCondition,
            ["D0", "D1", "D2"]);
        Assert.False(rMissingOne.AllTasksCompletedAcrossAllConditions);
        Assert.False(rMissingOne.CanComplete);
        Assert.Equal(["T2:D1"], rMissingOne.MissingTasks);
        Assert.Equal(ExperimentSessionStatuses.InProgress, ExperimentsController.DetermineSessionStatusAfterActivity(rMissingOne, ExperimentSessionStatuses.InProgress));

        // Case 7: One task has IsCompleted = false in one condition (T1:D2 false) -> NOT COMPLETED
        var incompleteOneCondition = BuildCompleteResultsForAllConditions(tasks)
            .Select(r => (r.ExperimentTaskId == tasks[0].TaskId && r.DashboardCondition == "D2")
                ? r with { IsCompleted = false }
                : r)
            .ToList();
        var rIncomplete = ExperimentsController.EvaluateSessionCompletionReadiness(
            ExperimentSessionStatuses.InProgress,
            tasks,
            incompleteOneCondition,
            ["D0", "D1", "D2"]);
        Assert.False(rIncomplete.AllTasksCompletedAcrossAllConditions);
        Assert.False(rIncomplete.CanComplete);
        Assert.Equal(["T1:D2"], rIncomplete.MissingTasks);

        // Case 8: No active tasks for role -> must NOT auto-complete even if 3 surveys submitted
        var rNoTasks = ExperimentsController.EvaluateSessionCompletionReadiness(
            ExperimentSessionStatuses.InProgress,
            [],
            [],
            ["D0", "D1", "D2"]);
        Assert.False(rNoTasks.HasRequiredTasks);
        Assert.False(rNoTasks.AllTasksCompletedAcrossAllConditions);
        Assert.False(rNoTasks.CanComplete);
        Assert.Equal(ExperimentSessionStatuses.InProgress, ExperimentsController.DetermineSessionStatusAfterActivity(rNoTasks, ExperimentSessionStatuses.InProgress));

        // Case 9: ABORTED session cannot transition to COMPLETED even if all tasks & surveys exist
        var fullResults = BuildCompleteResultsForAllConditions(tasks);
        var rAborted = ExperimentsController.EvaluateSessionCompletionReadiness(
            ExperimentSessionStatuses.Aborted,
            tasks,
            fullResults,
            ["D0", "D1", "D2"]);
        Assert.True(rAborted.IsAborted);
        Assert.False(rAborted.CanComplete);
        Assert.Equal(ExperimentSessionStatuses.Aborted, ExperimentsController.DetermineSessionStatusAfterActivity(rAborted, ExperimentSessionStatuses.Aborted));
    }

    [Fact]
    public void Unit04_TryNormalizeSurveyCondition_ValidatesAllowedConditionsAndFallback()
    {
        Assert.True(ExperimentsController.TryNormalizeSurveyCondition("d0", "D2", out var c0));
        Assert.Equal("D0", c0);

        Assert.True(ExperimentsController.TryNormalizeSurveyCondition(" D1 ", "D0", out var c1));
        Assert.Equal("D1", c1);

        Assert.True(ExperimentsController.TryNormalizeSurveyCondition(null, "D1", out var cFallback));
        Assert.Equal("D1", cFallback);

        Assert.True(ExperimentsController.TryNormalizeSurveyCondition("", "INVALID_FALLBACK", out var cDefault));
        Assert.Equal("D2", cDefault);

        Assert.False(ExperimentsController.TryNormalizeSurveyCondition("D3", "D2", out _));
        Assert.False(ExperimentsController.TryNormalizeSurveyCondition("INVALID", "D2", out _));
    }

    [Fact]
    public void Unit05_CompleteEndpoint_HasExpectedRouteAndAuthorizationAttributes()
    {
        var method = typeof(ExperimentsController).GetMethod(nameof(ExperimentsController.CompleteExperimentSession));
        Assert.NotNull(method);

        var postAttr = method!.GetCustomAttribute<HttpPostAttribute>();
        Assert.NotNull(postAttr);
        Assert.Equal("sessions/{sessionId}/complete", postAttr!.Template);

        var authAttr = method.GetCustomAttribute<AuthorizeAttribute>();
        Assert.NotNull(authAttr);
        Assert.Contains("LEADERSHIP", authAttr!.Roles!);
        Assert.Contains("LECTURER", authAttr.Roles!);
        Assert.Contains("STUDENT", authAttr.Roles!);
        Assert.Contains("ADMIN", authAttr.Roles!);
    }

    [Fact]
    public void Unit06_AcademicP2Seeder_ContainsZeroStartupDdlStatements()
    {
        var repoRoot = LocateRepoRoot();
        var seederPath = Path.Combine(repoRoot, "backend", "AdaptiveDashboard.Backend", "Seeding", "AcademicP2Seeder.cs");
        Assert.True(File.Exists(seederPath));

        var content = File.ReadAllText(seederPath, Encoding.UTF8);
        Assert.DoesNotContain("ALTER TABLE", content, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("CREATE TABLE", content, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("CREATE UNIQUE INDEX", content, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("DROP CONSTRAINT", content, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("IX_ExperimentSurveyResponses_ExperimentSessionId", content, StringComparison.Ordinal);
    }

    [Fact]
    public void Unit07_SqlMigrationScripts_ExistAndEnforceTransactionalSafetyAndLosslessRollback()
    {
        var repoRoot = LocateRepoRoot();
        var migDir = Path.Combine(repoRoot, "backend", "AdaptiveDashboard.Backend", "Data", "SqlMigrations");

        string[] expectedFiles =
        [
            "000_Preflight_InspectSchemaAndData.sql",
            "000_Baseline_P2_P7_Security_Bootstrap.sql",
            "000_Phase1_Phase2_PrerequisiteSchema_Up.sql",
            "000_Phase1_Phase2_PrerequisiteSchema_Down.sql",
            "001_GroupA_MultiConditionSurveys_Up.sql",
            "001_GroupA_MultiConditionSurveys_Down.sql"
        ];

        foreach (var file in expectedFiles)
        {
            Assert.True(File.Exists(Path.Combine(migDir, file)), $"Missing SQL migration script: {file}");
        }

        var upSql = File.ReadAllText(Path.Combine(migDir, "001_GroupA_MultiConditionSurveys_Up.sql"), Encoding.UTF8);
        Assert.Contains("BEGIN;", upSql);
        Assert.Contains("COMMIT;", upSql);
        Assert.Contains("CK_ExperimentSurveyResponses_EvaluatedCondition", upSql);
        Assert.Contains("DROP INDEX IF EXISTS \"IX_ExperimentSurveyResponses_ExperimentSessionId\"", upSql);
        Assert.Contains("IX_ExperimentSurveyResponses_Session_Condition", upSql);
        Assert.DoesNotContain("DROP TABLE", upSql, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("DELETE FROM", upSql, StringComparison.OrdinalIgnoreCase);

        var downSql = File.ReadAllText(Path.Combine(migDir, "001_GroupA_MultiConditionSurveys_Down.sql"), Encoding.UTF8);
        Assert.Contains("BEGIN;", downSql);
        Assert.Contains("COMMIT;", downSql);
        Assert.Contains("HAVING COUNT(*) > 1", downSql, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("RAISE EXCEPTION", downSql, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("DELETE FROM", downSql, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("TRUNCATE", downSql, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("DROP TABLE", downSql, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Unit08_ExperimentsController_SerializesSessionMutationsWithRowLevelLock()
    {
        var repoRoot = LocateRepoRoot();
        var controllerPath = Path.Combine(repoRoot, "backend", "AdaptiveDashboard.Backend", "Controllers", "ExperimentsController.cs");
        Assert.True(File.Exists(controllerPath));

        var content = File.ReadAllText(controllerPath, Encoding.UTF8);
        Assert.Contains("BeginTransactionAsync", content, StringComparison.Ordinal);
        Assert.Contains("FOR UPDATE", content, StringComparison.Ordinal);

        // Verify all 3 session-mutating endpoints acquire the serialized transaction lock
        int lockCallCount = System.Text.RegularExpressions.Regex.Matches(
            content,
            @"BeginSessionSerializedTransactionAsync\s*\(").Count;
        // 1 definition + 3 call sites (SubmitResult, SubmitPostExperimentSurvey, CompleteExperimentSession)
        Assert.True(lockCallCount >= 4, $"Expected at least 4 occurrences (1 definition + 3 call sites), found {lockCallCount}.");
    }

    [Fact]
    public void Unit09_P7Tests_RefusesLiveOrNonIsolatedDatabase_And_HasNoLiveFallback()
    {
        // Missing / empty env var -> rejected (never falls back to adaptive_dashboard_db)
        var (cNull, rNull) = ExperimentEvaluationP7Tests.ValidateIsolatedTestConnectionString(null);
        Assert.Null(cNull);
        Assert.Contains("ADAPTIVE_DASHBOARD_TEST_DB_CONNECTION", rNull);

        // Live database -> explicitly refused
        var (cLive, rLive) = ExperimentEvaluationP7Tests.ValidateIsolatedTestConnectionString(
            "Host=localhost;Port=5432;Database=adaptive_dashboard_db;Username=adaptive_user;Password=pass");
        Assert.Null(cLive);
        Assert.Contains("adaptive_dashboard_db", rLive);

        // Ambiguous non-test database -> explicitly refused
        var (cProd, rProd) = ExperimentEvaluationP7Tests.ValidateIsolatedTestConnectionString(
            "Host=localhost;Port=5432;Database=production_research_db;Username=postgres;Password=pass");
        Assert.Null(cProd);
        Assert.Contains("test", rProd, StringComparison.OrdinalIgnoreCase);

        // Valid isolated test database -> accepted
        const string validIso = "Host=localhost;Port=5432;Database=adaptive_dashboard_test_isolated;Username=postgres;Password=pass";
        var (cIso, rIso) = ExperimentEvaluationP7Tests.ValidateIsolatedTestConnectionString(validIso);
        Assert.Equal(validIso, cIso);
        Assert.Null(rIso);
    }

    [Fact]
    public void Unit10_TryResolveConditionSequenceIndex_ResolvesAllConditionOrders_AndRejectsInvalidInputs()
    {
        // D0,D1,D2
        Assert.True(ExperimentsController.TryResolveConditionSequenceIndex("D0,D1,D2", "D0", out var i01, out _));
        Assert.Equal(1, i01);
        Assert.True(ExperimentsController.TryResolveConditionSequenceIndex("D0,D1,D2", "D1", out var i02, out _));
        Assert.Equal(2, i02);
        Assert.True(ExperimentsController.TryResolveConditionSequenceIndex("D0,D1,D2", "D2", out var i03, out _));
        Assert.Equal(3, i03);

        // D2->D0->D1
        Assert.True(ExperimentsController.TryResolveConditionSequenceIndex("D2->D0->D1", "D2", out var i11, out _));
        Assert.Equal(1, i11);
        Assert.True(ExperimentsController.TryResolveConditionSequenceIndex("D2->D0->D1", "D0", out var i12, out _));
        Assert.Equal(2, i12);
        Assert.True(ExperimentsController.TryResolveConditionSequenceIndex("D2->D0->D1", "D1", out var i13, out _));
        Assert.Equal(3, i13);

        // D1,D2,D0
        Assert.True(ExperimentsController.TryResolveConditionSequenceIndex("D1,D2,D0", "D1", out var i21, out _));
        Assert.Equal(1, i21);
        Assert.True(ExperimentsController.TryResolveConditionSequenceIndex("D1,D2,D0", "D2", out var i22, out _));
        Assert.Equal(2, i22);
        Assert.True(ExperimentsController.TryResolveConditionSequenceIndex("D1,D2,D0", "D0", out var i23, out _));
        Assert.Equal(3, i23);

        // Invalid conditions or malformed/duplicate/incomplete ConditionOrder -> must reject without guessing
        Assert.False(ExperimentsController.TryResolveConditionSequenceIndex("D0->D1->D2", "D3", out _, out var errBadCond));
        Assert.False(string.IsNullOrWhiteSpace(errBadCond));

        Assert.False(ExperimentsController.TryResolveConditionSequenceIndex(null, "D0", out _, out _));
        Assert.False(ExperimentsController.TryResolveConditionSequenceIndex("", "D0", out _, out _));
        Assert.False(ExperimentsController.TryResolveConditionSequenceIndex("D0->D1", "D0", out _, out _));
        Assert.False(ExperimentsController.TryResolveConditionSequenceIndex("D0->D0->D2", "D0", out _, out _));
        Assert.False(ExperimentsController.TryResolveConditionSequenceIndex("D0->D1->D2->D3", "D0", out _, out _));
    }

    // =========================================================================
    // ISOLATED-DB INTEGRATION TESTS (Never execute on live PostgreSQL DB)
    // =========================================================================

    [Fact(Skip = "Legacy test dựa trên nhiều session IN_PROGRESS đồng thời cho một participant — không tương thích với quyết định D-13a đã duyệt (session kép bị chặn 409). Coverage tương đương tại Phase42Wave2Tests và các suite Phase43B*. Không sửa theo plan B11.")]
    public async Task Integration01_MultiConditionSurveys_D0_D1_D2_Duplicate409_StatusTransitions_AndGetByCondition()
    {
        var student = await _db!.Students.AsNoTracking().Include(s => s.User).FirstAsync(s => s.StudentCode == TestInfrastructureFixtureHelper.TestStudent1UserName);
        _client!.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", CreateJwtForUser(student.UserId, RoleCodes.Student, student.User.UserName!));

        // 1. Start session
        var startResp = await _client.PostAsJsonAsync("/api/experiments/sessions", new
        {
            conditionOrder = "D0->D1->D2",
            initialCondition = "D0",
            experimentPhase = "MAIN",
            showExplanations = true
        });
        Assert.Equal(HttpStatusCode.OK, startResp.StatusCode);
        var startJson = await startResp.Content.ReadFromJsonAsync<JsonElement>();
        string sessionId = startJson.GetProperty("sessionId").GetString()!;

        // 2. Submit D0 survey -> 200 OK, session stays IN_PROGRESS
        var d0Payload = BuildSurveyPayload("D0", susOdd: 3, susEven: 3, nasaAll: 60, trustAll: 3, comment: "Khảo sát D0");
        var d0Resp = await _client.PostAsJsonAsync($"/api/experiments/sessions/{sessionId}/survey", d0Payload);
        Assert.Equal(HttpStatusCode.OK, d0Resp.StatusCode);
        var d0Json = await d0Resp.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("D0", d0Json.GetProperty("evaluatedCondition").GetString());
        Assert.Equal("IN_PROGRESS", d0Json.GetProperty("sessionStatus").GetString());
        Assert.False(d0Json.GetProperty("allConditionsSubmitted").GetBoolean());
        Assert.Equal(1, d0Json.GetProperty("submittedSurveyCount").GetInt32());

        // 3. Re-submit D0 on same session -> 409 Conflict
        var dupD0Resp = await _client.PostAsJsonAsync($"/api/experiments/sessions/{sessionId}/survey", d0Payload);
        Assert.Equal(HttpStatusCode.Conflict, dupD0Resp.StatusCode);

        // 4. Submit D1 survey -> 200 OK, session stays IN_PROGRESS
        var d1Payload = BuildSurveyPayload("D1", susOdd: 4, susEven: 2, nasaAll: 40, trustAll: 4, comment: "Khảo sát D1");
        var d1Resp = await _client.PostAsJsonAsync($"/api/experiments/sessions/{sessionId}/survey", d1Payload);
        Assert.Equal(HttpStatusCode.OK, d1Resp.StatusCode);
        var d1Json = await d1Resp.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("D1", d1Json.GetProperty("evaluatedCondition").GetString());
        Assert.Equal("IN_PROGRESS", d1Json.GetProperty("sessionStatus").GetString());
        Assert.Equal(2, d1Json.GetProperty("submittedSurveyCount").GetInt32());

        // 5. Submit D2 survey -> 200 OK, but NO tasks completed yet, so session MUST stay IN_PROGRESS!
        var d2Payload = BuildSurveyPayload("D2", susOdd: 5, susEven: 1, nasaAll: 20, trustAll: 5, comment: "Khảo sát D2");
        var d2Resp = await _client.PostAsJsonAsync($"/api/experiments/sessions/{sessionId}/survey", d2Payload);
        Assert.Equal(HttpStatusCode.OK, d2Resp.StatusCode);
        var d2Json = await d2Resp.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("D2", d2Json.GetProperty("evaluatedCondition").GetString());
        Assert.Equal("IN_PROGRESS", d2Json.GetProperty("sessionStatus").GetString());
        Assert.True(d2Json.GetProperty("allConditionsSubmitted").GetBoolean());
        Assert.False(d2Json.GetProperty("allTasksCompleted").GetBoolean());
        Assert.Equal(3, d2Json.GetProperty("submittedSurveyCount").GetInt32());

        // 5b. Calling /complete while tasks are missing -> 409 Conflict with missingTasks
        var prematureComplete = await _client.PostAsync($"/api/experiments/sessions/{sessionId}/complete", null);
        Assert.Equal(HttpStatusCode.Conflict, prematureComplete.StatusCode);
        var prematureJson = await prematureComplete.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(prematureJson.GetProperty("missingTasks").GetArrayLength() > 0);

        // 5c. Complete all active student tasks across D0, D1, D2 -> final task submission triggers two-way COMPLETED!
        var studentTasks = await _db.ExperimentTasks.AsNoTracking()
            .Where(t => t.RoleId == DatabaseSeeder.StudentRoleId && t.IsActive)
            .OrderBy(t => t.TaskCode)
            .ToListAsync();
        Assert.NotEmpty(studentTasks);

        string lastSessionStatus = "IN_PROGRESS";
        foreach (var cond in new[] { "D0", "D1", "D2" })
        {
            foreach (var task in studentTasks)
            {
                var resResp = await _client.PostAsJsonAsync("/api/experiments/results", new
                {
                    sessionId,
                    taskCode = task.TaskCode,
                    dashboardCondition = cond,
                    durationMs = 5000,
                    clickCount = 2,
                    isCompleted = true,
                    isSuccessful = true
                });
                Assert.Equal(HttpStatusCode.OK, resResp.StatusCode);
                var resJson = await resResp.Content.ReadFromJsonAsync<JsonElement>();
                lastSessionStatus = resJson.GetProperty("sessionStatus").GetString()!;
            }
        }
        Assert.Equal("COMPLETED", lastSessionStatus);

        // 6. Verify GET /survey?condition=D0|D1|D2 returns distinct stored surveys
        var getD0 = await _client.GetFromJsonAsync<JsonElement>($"/api/experiments/sessions/{sessionId}/survey?condition=D0");
        Assert.Equal("D0", getD0.GetProperty("evaluatedCondition").GetString());
        Assert.Equal(50.0, getD0.GetProperty("sus").GetProperty("susScore").GetDouble(), 2);
        Assert.Equal(60.0, getD0.GetProperty("nasaTlx").GetProperty("nasaTlxScore").GetDouble(), 2);
        Assert.Equal(3.0, getD0.GetProperty("trust").GetProperty("trustScore").GetDouble(), 2);

        var getD1 = await _client.GetFromJsonAsync<JsonElement>($"/api/experiments/sessions/{sessionId}/survey?condition=D1");
        Assert.Equal("D1", getD1.GetProperty("evaluatedCondition").GetString());
        Assert.Equal(75.0, getD1.GetProperty("sus").GetProperty("susScore").GetDouble(), 2);
        Assert.Equal(40.0, getD1.GetProperty("nasaTlx").GetProperty("nasaTlxScore").GetDouble(), 2);
        Assert.Equal(4.0, getD1.GetProperty("trust").GetProperty("trustScore").GetDouble(), 2);

        var getD2 = await _client.GetFromJsonAsync<JsonElement>($"/api/experiments/sessions/{sessionId}/survey?condition=D2");
        Assert.Equal("D2", getD2.GetProperty("evaluatedCondition").GetString());
        Assert.Equal(100.0, getD2.GetProperty("sus").GetProperty("susScore").GetDouble(), 2);
        Assert.Equal(20.0, getD2.GetProperty("nasaTlx").GetProperty("nasaTlxScore").GetDouble(), 2);
        Assert.Equal(5.0, getD2.GetProperty("trust").GetProperty("trustScore").GetDouble(), 2);

        // 7. Verify GET /survey without ?condition= remains backward-compatible and returns surveys[] list
        var getAll = await _client.GetFromJsonAsync<JsonElement>($"/api/experiments/sessions/{sessionId}/survey");
        Assert.Equal(3, getAll.GetProperty("surveys").GetArrayLength());
        Assert.Equal(3, getAll.GetProperty("submittedConditions").GetArrayLength());

        // 8. Verify GET /sessions/me/survey-status (with & without ?condition=)
        var statusAll = await _client.GetFromJsonAsync<JsonElement>("/api/experiments/sessions/me/survey-status");
        Assert.True(statusAll.GetProperty("hasSession").GetBoolean());
        Assert.True(statusAll.GetProperty("hasSubmittedSurvey").GetBoolean());
        Assert.True(statusAll.GetProperty("allConditionsSubmitted").GetBoolean());
        Assert.Equal(3, statusAll.GetProperty("submittedConditions").GetArrayLength());

        var statusD1 = await _client.GetFromJsonAsync<JsonElement>("/api/experiments/sessions/me/survey-status?condition=D1");
        Assert.True(statusD1.GetProperty("hasSubmittedSurvey").GetBoolean());
        Assert.Equal(75.0, statusD1.GetProperty("susScore").GetDouble(), 2);
        Assert.Equal(40.0, statusD1.GetProperty("nasaTlxScore").GetDouble(), 2);
        Assert.Equal(4.0, statusD1.GetProperty("trustScore").GetDouble(), 2);
    }

    [Fact(Skip = "Legacy test dựa trên nhiều session IN_PROGRESS đồng thời cho một participant — không tương thích với quyết định D-13a đã duyệt (session kép bị chặn 409). Coverage tương đương tại Phase42Wave2Tests và các suite Phase43B*. Không sửa theo plan B11.")]
    public async Task Integration02_TasksFirstThenSurveys_ExplicitCompleteIdempotent_NonOwner403_AndAborted409()
    {
        var student1 = await _db!.Students.AsNoTracking().Include(s => s.User).FirstAsync(s => s.StudentCode == TestInfrastructureFixtureHelper.TestStudent1UserName);
        var student2 = await _db.Students.AsNoTracking().Include(s => s.User).FirstAsync(s => s.StudentCode == TestInfrastructureFixtureHelper.TestStudent2UserName);
        var studentTasks = await _db.ExperimentTasks.AsNoTracking()
            .Where(t => t.RoleId == DatabaseSeeder.StudentRoleId && t.IsActive)
            .OrderBy(t => t.TaskCode)
            .ToListAsync();
        Assert.NotEmpty(studentTasks);

        // 1. Student 1 starts session & completes all active tasks across D0, D1, D2 BEFORE any survey -> IN_PROGRESS
        _client!.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", CreateJwtForUser(student1.UserId, RoleCodes.Student, student1.User.UserName!));
        var startResp = await _client.PostAsJsonAsync("/api/experiments/sessions", new { initialCondition = "D0" });
        var startJson = await startResp.Content.ReadFromJsonAsync<JsonElement>();
        string sessionId = startJson.GetProperty("sessionId").GetString()!;

        foreach (var cond in new[] { "D0", "D1", "D2" })
        {
            foreach (var task in studentTasks)
            {
                var rResp = await _client.PostAsJsonAsync("/api/experiments/results", new
                {
                    sessionId,
                    taskCode = task.TaskCode,
                    dashboardCondition = cond,
                    durationMs = 4500,
                    clickCount = 1,
                    isCompleted = true,
                    isSuccessful = true
                });
                Assert.Equal(HttpStatusCode.OK, rResp.StatusCode);
                var rJson = await rResp.Content.ReadFromJsonAsync<JsonElement>();
                Assert.Equal("IN_PROGRESS", rJson.GetProperty("sessionStatus").GetString());
            }
        }

        // 2. Calling /complete before surveys -> 409 Conflict with missingSurveyConditions = [D0, D1, D2]
        var missingSurveyComplete = await _client.PostAsync($"/api/experiments/sessions/{sessionId}/complete", null);
        Assert.Equal(HttpStatusCode.Conflict, missingSurveyComplete.StatusCode);
        var missingSurveyJson = await missingSurveyComplete.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(3, missingSurveyJson.GetProperty("missingSurveyConditions").GetArrayLength());

        // 3. Student 2 attempts to complete Student 1's session -> 403 Forbidden
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", CreateJwtForUser(student2.UserId, RoleCodes.Student, student2.User.UserName!));
        var forbiddenResp = await _client.PostAsync($"/api/experiments/sessions/{sessionId}/complete", null);
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenResp.StatusCode);

        // 4. Student 1 submits D0, D1 (stays IN_PROGRESS), then D2 -> transitions to COMPLETED
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", CreateJwtForUser(student1.UserId, RoleCodes.Student, student1.User.UserName!));
        Assert.Equal(HttpStatusCode.OK, (await _client.PostAsJsonAsync($"/api/experiments/sessions/{sessionId}/survey", BuildSurveyPayload("D0", 3, 3, 50, 3, "D0"))).StatusCode);
        var d1Resp = await _client.PostAsJsonAsync($"/api/experiments/sessions/{sessionId}/survey", BuildSurveyPayload("D1", 4, 2, 40, 4, "D1"));
        Assert.Equal("IN_PROGRESS", (await d1Resp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("sessionStatus").GetString());

        var d2Resp = await _client.PostAsJsonAsync($"/api/experiments/sessions/{sessionId}/survey", BuildSurveyPayload("D2", 5, 1, 20, 5, "D2"));
        var d2Json = await d2Resp.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("COMPLETED", d2Json.GetProperty("sessionStatus").GetString());

        // 5. Calling /complete multiple times on COMPLETED session -> 200 OK idempotent, CompletedAt unchanged
        var c1Resp = await _client.PostAsync($"/api/experiments/sessions/{sessionId}/complete", null);
        Assert.Equal(HttpStatusCode.OK, c1Resp.StatusCode);
        var completedAt1 = (await c1Resp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("completedAt").GetString();

        var c2Resp = await _client.PostAsync($"/api/experiments/sessions/{sessionId}/complete", null);
        Assert.Equal(HttpStatusCode.OK, c2Resp.StatusCode);
        var completedAt2 = (await c2Resp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("completedAt").GetString();
        Assert.Equal(completedAt1, completedAt2);

        // 6. ABORTED session cannot submit survey or complete -> 409 Conflict
        var abortStartResp = await _client.PostAsJsonAsync("/api/experiments/sessions", new { initialCondition = "D0" });
        string abortedSessionId = (await abortStartResp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("sessionId").GetString()!;
        var abortedEntity = await _db.ExperimentSessions.FirstAsync(s => s.Id == Guid.Parse(abortedSessionId));
        abortedEntity.Status = ExperimentSessionStatuses.Aborted;
        await _db.SaveChangesAsync();

        var abortedSurveyResp = await _client.PostAsJsonAsync($"/api/experiments/sessions/{abortedSessionId}/survey", BuildSurveyPayload("D0", 3, 3, 50, 3, "Aborted"));
        Assert.Equal(HttpStatusCode.Conflict, abortedSurveyResp.StatusCode);

        var abortedCompleteResp = await _client.PostAsync($"/api/experiments/sessions/{abortedSessionId}/complete", null);
        Assert.Equal(HttpStatusCode.Conflict, abortedCompleteResp.StatusCode);
    }

    [IsolatedTestDbFact]
    public async Task Integration03_LegacySingleConditionSurvey_RemainsReadableWithBackwardCompatibleApi()
    {
        var student = await _db!.Students.AsNoTracking().Include(s => s.User).FirstAsync(s => s.StudentCode == TestInfrastructureFixtureHelper.TestStudent3UserName);
        var mapping = await _db.ExperimentSubjectMappings.AsNoTracking().FirstOrDefaultAsync(m => m.UserId == student.UserId);
        string participantCode = mapping?.ParticipantCode ?? $"P_LEGACY_{Guid.NewGuid():N}"[..20];
        if (mapping == null)
        {
            _db.ExperimentSubjectMappings.Add(new ExperimentSubjectMapping
            {
                Id = Guid.NewGuid(),
                UserId = student.UserId,
                ParticipantCode = participantCode,
                ConsentVerified = true,
                CreatedAt = DateTimeOffset.UtcNow
            });
            await _db.SaveChangesAsync();
        }

        var legacySessionId = Guid.NewGuid();
        var legacySession = new ExperimentSession
        {
            Id = legacySessionId,
            ParticipantCode = participantCode,
            RoleId = DatabaseSeeder.StudentRoleId,
            ConditionOrder = "D0->D1->D2",
            CurrentCondition = "D2",
            ExperimentPhase = ExperimentPhases.Main,
            ShowExplanations = true,
            Status = ExperimentSessionStatuses.Completed,
            StartedAt = DateTimeOffset.UtcNow.AddMinutes(-15),
            CompletedAt = DateTimeOffset.UtcNow.AddMinutes(-5),
            SusScore = 82.5,
            NasaTlxScore = 25.0,
            TrustScore = 4.4,
            SatisfactionScore = 4.4
        };
        _db.ExperimentSessions.Add(legacySession);
        _db.ExperimentSurveyResponses.Add(new ExperimentSurveyResponse
        {
            Id = Guid.NewGuid(),
            ExperimentSessionId = legacySessionId,
            UserId = student.UserId,
            ParticipantCode = participantCode,
            EvaluatedCondition = "D2",
            Sus1 = 4, Sus2 = 2, Sus3 = 4, Sus4 = 2, Sus5 = 5,
            Sus6 = 2, Sus7 = 5, Sus8 = 2, Sus9 = 4, Sus10 = 1,
            SusScore = 82.5,
            NasaMentalDemand = 25, NasaPhysicalDemand = 25, NasaTemporalDemand = 25,
            NasaPerformance = 25, NasaEffort = 25, NasaFrustration = 25,
            NasaTlxScore = 25.0,
            Trust1 = 4, Trust2 = 5, Trust3 = 4, Trust4 = 5, Trust5 = 4,
            TrustScore = 4.4,
            RawAnswersJson = "{}",
            GeneralComment = "Legacy D2 survey row",
            SubmittedAt = DateTimeOffset.UtcNow.AddMinutes(-5)
        });
        await _db.SaveChangesAsync();

        _client!.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", CreateJwtForUser(student.UserId, RoleCodes.Student, student.User.UserName!));

        var getLegacy = await _client.GetFromJsonAsync<JsonElement>($"/api/experiments/sessions/{legacySessionId}/survey");
        Assert.Equal("D2", getLegacy.GetProperty("evaluatedCondition").GetString());
        Assert.Equal(82.5, getLegacy.GetProperty("sus").GetProperty("susScore").GetDouble(), 2);
        Assert.Equal(1, getLegacy.GetProperty("surveys").GetArrayLength());

        var getLegacyByCond = await _client.GetFromJsonAsync<JsonElement>($"/api/experiments/sessions/{legacySessionId}/survey?condition=D2");
        Assert.Equal(82.5, getLegacyByCond.GetProperty("sus").GetProperty("susScore").GetDouble(), 2);
    }

    [Fact(Skip = "Legacy test dựa trên nhiều session IN_PROGRESS đồng thời cho một participant — không tương thích với quyết định D-13a đã duyệt (session kép bị chặn 409). Coverage tương đương tại Phase42Wave2Tests và các suite Phase43B*. Không sửa theo plan B11.")]
    public async Task Integration04_ConcurrentSubmitResultAndSubmitSurvey_FinalPair_TransitionsToCompleted_AndPreservesAbortedAndCompletedAt()
    {
        var student = await _db!.Students.AsNoTracking().Include(s => s.User).FirstAsync(s => s.StudentCode == TestInfrastructureFixtureHelper.TestStudent1UserName);
        var jwt = CreateJwtForUser(student.UserId, RoleCodes.Student, student.User.UserName!);
        var studentTasks = await _db.ExperimentTasks.AsNoTracking()
            .Where(t => t.RoleId == DatabaseSeeder.StudentRoleId && t.IsActive)
            .OrderBy(t => t.TaskCode)
            .ToListAsync();
        Assert.NotEmpty(studentTasks);

        _client!.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", jwt);

        // 1. Start session and complete all tasks EXCEPT the very last (lastTask, D2), and submit D0, D1 surveys
        var startResp = await _client.PostAsJsonAsync("/api/experiments/sessions", new { initialCondition = "D0" });
        string sessionId = (await startResp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("sessionId").GetString()!;

        var allPairs = (from cond in new[] { "D0", "D1", "D2" }
                        from task in studentTasks
                        select (cond, task)).ToList();
        var finalPair = allPairs.Last();

        foreach (var (cond, task) in allPairs.Take(allPairs.Count - 1))
        {
            var rResp = await _client.PostAsJsonAsync("/api/experiments/results", new
            {
                sessionId,
                taskCode = task.TaskCode,
                dashboardCondition = cond,
                durationMs = 3000,
                clickCount = 1,
                isCompleted = true,
                isSuccessful = true
            });
            Assert.Equal(HttpStatusCode.OK, rResp.StatusCode);
        }

        Assert.Equal(HttpStatusCode.OK, (await _client.PostAsJsonAsync($"/api/experiments/sessions/{sessionId}/survey", BuildSurveyPayload("D0", 3, 3, 50, 3, "D0"))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _client.PostAsJsonAsync($"/api/experiments/sessions/{sessionId}/survey", BuildSurveyPayload("D1", 4, 2, 40, 4, "D1"))).StatusCode);

        // Verify still IN_PROGRESS before the concurrent final pair
        var preStatus = await _client.GetFromJsonAsync<JsonElement>("/api/experiments/sessions/me/survey-status");
        Assert.Equal("IN_PROGRESS", preStatus.GetProperty("sessionStatus").GetString());

        // 2. Fire the final task result (lastTask, D2) AND the final survey (D2) CONCURRENTLY using separate HttpClients
        using var clientA = new HttpClient { BaseAddress = _client.BaseAddress };
        using var clientB = new HttpClient { BaseAddress = _client.BaseAddress };
        clientA.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", jwt);
        clientB.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", jwt);

        var finalTaskCall = clientA.PostAsJsonAsync("/api/experiments/results", new
        {
            sessionId,
            taskCode = finalPair.task.TaskCode,
            dashboardCondition = finalPair.cond,
            durationMs = 3200,
            clickCount = 2,
            isCompleted = true,
            isSuccessful = true
        });
        var finalSurveyCall = clientB.PostAsJsonAsync(
            $"/api/experiments/sessions/{sessionId}/survey",
            BuildSurveyPayload("D2", 5, 1, 20, 5, "Concurrent D2"));

        await Task.WhenAll(finalTaskCall, finalSurveyCall);

        Assert.Equal(HttpStatusCode.OK, finalTaskCall.Result.StatusCode);
        Assert.Equal(HttpStatusCode.OK, finalSurveyCall.Result.StatusCode);

        // 3. Session MUST be COMPLETED without needing /complete, with both task & survey data persisted
        var postStatus = await _client.GetFromJsonAsync<JsonElement>("/api/experiments/sessions/me/survey-status");
        Assert.Equal("COMPLETED", postStatus.GetProperty("sessionStatus").GetString());
        Assert.Equal(allPairs.Count, postStatus.GetProperty("completedTaskCount").GetInt32());
        Assert.Equal(3, postStatus.GetProperty("submittedSurveyCount").GetInt32());

        // 4. CompletedAt is preserved across /complete calls
        var c1 = await _client.PostAsync($"/api/experiments/sessions/{sessionId}/complete", null);
        Assert.Equal(HttpStatusCode.OK, c1.StatusCode);
        var completedAt1 = (await c1.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("completedAt").GetString();

        var c2 = await _client.PostAsync($"/api/experiments/sessions/{sessionId}/complete", null);
        Assert.Equal(HttpStatusCode.OK, c2.StatusCode);
        var completedAt2 = (await c2.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("completedAt").GetString();
        Assert.Equal(completedAt1, completedAt2);

        // 5. Concurrent calls on an ABORTED session MUST both return 409 and NEVER overwrite ABORTED
        var abortStart = await _client.PostAsJsonAsync("/api/experiments/sessions", new { initialCondition = "D0" });
        string abortedId = (await abortStart.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("sessionId").GetString()!;
        var abortedRow = await _db.ExperimentSessions.FirstAsync(s => s.Id == Guid.Parse(abortedId));
        abortedRow.Status = ExperimentSessionStatuses.Aborted;
        await _db.SaveChangesAsync();

        var abortedTaskCall = clientA.PostAsJsonAsync("/api/experiments/results", new
        {
            sessionId = abortedId,
            taskCode = finalPair.task.TaskCode,
            dashboardCondition = "D0",
            durationMs = 1000,
            clickCount = 1,
            isCompleted = true,
            isSuccessful = true
        });
        var abortedSurveyCall = clientB.PostAsJsonAsync(
            $"/api/experiments/sessions/{abortedId}/survey",
            BuildSurveyPayload("D0", 3, 3, 50, 3, "Concurrent Aborted"));

        await Task.WhenAll(abortedTaskCall, abortedSurveyCall);
        Assert.Equal(HttpStatusCode.Conflict, abortedTaskCall.Result.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, abortedSurveyCall.Result.StatusCode);

        var reloadedAborted = await _db.ExperimentSessions.AsNoTracking().FirstAsync(s => s.Id == Guid.Parse(abortedId));
        Assert.Equal(ExperimentSessionStatuses.Aborted, reloadedAborted.Status);
    }

    [Fact(Skip = "Legacy test dựa trên nhiều session IN_PROGRESS đồng thời cho một participant — không tương thích với quyết định D-13a đã duyệt (session kép bị chặn 409). Coverage tương đương tại Phase42Wave2Tests và các suite Phase43B*. Không sửa theo plan B11.")]
    public async Task Integration05_GetMySurveyStatus_ReturnsConditionOrder_CompletedTaskResults_MissingTasks_UserIsolation_AndLifecycleStates()
    {
        var student1 = await _db!.Students.AsNoTracking().Include(s => s.User).FirstAsync(s => s.StudentCode == TestInfrastructureFixtureHelper.TestStudent1UserName);
        var student2 = await _db.Students.AsNoTracking().Include(s => s.User).FirstAsync(s => s.StudentCode == TestInfrastructureFixtureHelper.TestStudent2UserName);
        var studentTasks = await _db.ExperimentTasks.AsNoTracking()
            .Where(t => t.RoleId == DatabaseSeeder.StudentRoleId && t.IsActive)
            .OrderBy(t => t.TaskCode)
            .ToListAsync();
        Assert.True(studentTasks.Count >= 2);

        // 1. Student 1 starts session with non-default ConditionOrder (D2->D0->D1), PILOT phase, ShowExplanations=false
        _client!.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", CreateJwtForUser(student1.UserId, RoleCodes.Student, student1.User.UserName!));
        var startResp = await _client.PostAsJsonAsync("/api/experiments/sessions", new
        {
            conditionOrder = "D2->D0->D1",
            initialCondition = "D2",
            experimentPhase = "PILOT",
            showExplanations = false
        });
        Assert.Equal(HttpStatusCode.OK, startResp.StatusCode);
        string sessionId = (await startResp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("sessionId").GetString()!;

        // 2. Record 1 completed task in D2 and 1 incomplete attempt (isCompleted=false) in D0
        var rDone = await _client.PostAsJsonAsync("/api/experiments/results", new
        {
            sessionId,
            taskCode = studentTasks[0].TaskCode,
            dashboardCondition = "D2",
            durationMs = 2500,
            clickCount = 1,
            isCompleted = true,
            isSuccessful = true
        });
        Assert.Equal(HttpStatusCode.OK, rDone.StatusCode);

        var rIncomplete = await _client.PostAsJsonAsync("/api/experiments/results", new
        {
            sessionId,
            taskCode = studentTasks[1].TaskCode,
            dashboardCondition = "D0",
            durationMs = 1800,
            clickCount = 2,
            isCompleted = false,
            isSuccessful = false
        });
        Assert.Equal(HttpStatusCode.OK, rIncomplete.StatusCode);

        // 3. Verify GET /sessions/me/survey-status returns exact ConditionOrder, completedTaskResults, allTasksCompleted, missingTasks
        var status = await _client.GetFromJsonAsync<JsonElement>("/api/experiments/sessions/me/survey-status");
        Assert.True(status.GetProperty("hasSession").GetBoolean());
        Assert.Equal(sessionId, status.GetProperty("sessionId").GetString());
        Assert.Equal("D2->D0->D1", status.GetProperty("conditionOrder").GetString());
        Assert.Equal("PILOT", status.GetProperty("experimentPhase").GetString());
        Assert.False(status.GetProperty("showExplanations").GetBoolean());
        Assert.Equal("IN_PROGRESS", status.GetProperty("sessionStatus").GetString());
        Assert.Equal(1, status.GetProperty("completedTaskCount").GetInt32()); // Only isCompleted=true counts
        Assert.False(status.GetProperty("allTasksCompleted").GetBoolean());

        var resultsArr = status.GetProperty("completedTaskResults").EnumerateArray().ToList();
        Assert.Equal(2, resultsArr.Count);
        Assert.Contains(resultsArr, x => x.GetProperty("taskCode").GetString() == studentTasks[0].TaskCode && x.GetProperty("dashboardCondition").GetString() == "D2" && x.GetProperty("isCompleted").GetBoolean());
        Assert.Contains(resultsArr, x => x.GetProperty("taskCode").GetString() == studentTasks[1].TaskCode && x.GetProperty("dashboardCondition").GetString() == "D0" && !x.GetProperty("isCompleted").GetBoolean());

        var missingTasks = status.GetProperty("missingTasks").EnumerateArray().Select(x => x.GetString()!).ToList();
        Assert.DoesNotContain($"{studentTasks[0].TaskCode}:D2", missingTasks);
        Assert.Contains($"{studentTasks[1].TaskCode}:D0", missingTasks); // isCompleted=false MUST remain in missingTasks
        Assert.Equal(studentTasks.Count * 3 - 1, missingTasks.Count);

        // 4. Verify Student 2 CANNOT see Student 1's sessionId via /sessions/me/survey-status
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", CreateJwtForUser(student2.UserId, RoleCodes.Student, student2.User.UserName!));
        var stu2Status = await _client.GetFromJsonAsync<JsonElement>("/api/experiments/sessions/me/survey-status");
        Assert.NotEqual(sessionId, stu2Status.GetProperty("sessionId").GetString());

        // 5. Verify ABORTED status is accurately reported by /sessions/me/survey-status
        var sessionRow = await _db.ExperimentSessions.FirstAsync(s => s.Id == Guid.Parse(sessionId));
        sessionRow.Status = ExperimentSessionStatuses.Aborted;
        await _db.SaveChangesAsync();

        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", CreateJwtForUser(student1.UserId, RoleCodes.Student, student1.User.UserName!));
        var abortedStatus = await _client.GetFromJsonAsync<JsonElement>("/api/experiments/sessions/me/survey-status");
        Assert.Equal("ABORTED", abortedStatus.GetProperty("sessionStatus").GetString());
    }

    [Fact(Skip = "Legacy test dựa trên nhiều session IN_PROGRESS đồng thời cho một participant — không tương thích với quyết định D-13a đã duyệt (session kép bị chặn 409). Coverage tương đương tại Phase42Wave2Tests và các suite Phase43B*. Không sửa theo plan B11.")]
    public async Task Integration06_Phase31_ConditionSequenceIndex_And_M10CsvIncludesRoleCodeAndConditionOrder()
    {
        var student = await _db!.Students.AsNoTracking().Include(s => s.User).FirstAsync(s => s.StudentCode == TestInfrastructureFixtureHelper.TestStudent1UserName);
        var studentTask = await _db.ExperimentTasks.AsNoTracking()
            .Where(t => t.RoleId == DatabaseSeeder.StudentRoleId && t.IsActive)
            .OrderBy(t => t.TaskCode)
            .FirstAsync();
        var lecturerTask = await _db.ExperimentTasks.AsNoTracking()
            .Where(t => t.RoleId == DatabaseSeeder.LecturerRoleId && t.IsActive)
            .OrderBy(t => t.TaskCode)
            .FirstAsync();

        // 1. Student session with ConditionOrder = D2->D0->D1
        _client!.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", CreateJwtForUser(student.UserId, RoleCodes.Student, student.User.UserName!));
        var stuStart = await _client.PostAsJsonAsync("/api/experiments/sessions", new
        {
            conditionOrder = "D2->D0->D1",
            initialCondition = "D2",
            experimentPhase = "MAIN",
            showExplanations = false
        });
        Assert.Equal(HttpStatusCode.OK, stuStart.StatusCode);
        var stuSessionId = Guid.Parse((await stuStart.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("sessionId").GetString()!);

        foreach (var cond in new[] { "D2", "D0", "D1" })
        {
            var rResp = await _client.PostAsJsonAsync("/api/experiments/results", new
            {
                sessionId = stuSessionId.ToString(),
                taskCode = studentTask.TaskCode,
                dashboardCondition = cond,
                durationMs = 2000,
                clickCount = 1,
                isCompleted = true,
                isSuccessful = true
            });
            Assert.Equal(HttpStatusCode.OK, rResp.StatusCode);
        }

        var savedStuResults = await _db.ExperimentResults.AsNoTracking()
            .Where(r => r.ExperimentSessionId == stuSessionId)
            .ToListAsync();
        Assert.Equal(1, savedStuResults.Single(r => r.DashboardCondition == "D2").ConditionSequenceIndex);
        Assert.Equal(2, savedStuResults.Single(r => r.DashboardCondition == "D0").ConditionSequenceIndex);
        Assert.Equal(3, savedStuResults.Single(r => r.DashboardCondition == "D1").ConditionSequenceIndex);

        var stuSurvey = await _client.PostAsJsonAsync($"/api/experiments/sessions/{stuSessionId}/survey", BuildSurveyPayload("D2", 4, 2, 30, 4, "P3.1 student survey"));
        Assert.Equal(HttpStatusCode.OK, stuSurvey.StatusCode);

        // 2. Lecturer session with ConditionOrder = D1->D2->D0
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", CreateJwtForUser(TestInfrastructureFixtureHelper.TestLecturer1UserId, RoleCodes.Lecturer, TestInfrastructureFixtureHelper.TestLecturer1UserName));
        var lecStart = await _client.PostAsJsonAsync("/api/experiments/sessions", new
        {
            conditionOrder = "D1->D2->D0",
            initialCondition = "D1",
            experimentPhase = "MAIN",
            showExplanations = true
        });
        Assert.Equal(HttpStatusCode.OK, lecStart.StatusCode);
        var lecSessionId = Guid.Parse((await lecStart.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("sessionId").GetString()!);

        var lecRes = await _client.PostAsJsonAsync("/api/experiments/results", new
        {
            sessionId = lecSessionId.ToString(),
            taskCode = lecturerTask.TaskCode,
            dashboardCondition = "D1",
            durationMs = 2200,
            clickCount = 2,
            isCompleted = true,
            isSuccessful = true
        });
        Assert.Equal(HttpStatusCode.OK, lecRes.StatusCode);
        var lecSaved = await _db.ExperimentResults.AsNoTracking().SingleAsync(r => r.ExperimentSessionId == lecSessionId);
        Assert.Equal(1, lecSaved.ConditionSequenceIndex);

        // 3. Invalid ConditionOrder in DB -> SubmitResult returns 400 BadRequest without writing wrong index
        var badStart = await _client.PostAsJsonAsync("/api/experiments/sessions", new { conditionOrder = "D0->D0->D2", initialCondition = "D0" });
        var badSessionId = (await badStart.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("sessionId").GetString()!;
        var badSubmit = await _client.PostAsJsonAsync("/api/experiments/results", new
        {
            sessionId = badSessionId,
            taskCode = lecturerTask.TaskCode,
            dashboardCondition = "D0",
            durationMs = 1000,
            clickCount = 1,
            isCompleted = true,
            isSuccessful = true
        });
        Assert.Equal(HttpStatusCode.BadRequest, badSubmit.StatusCode);

        // 4. Leadership downloads M10 CSV (results & surveys) and verifies RoleCode + ConditionOrder + legacy columns
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", CreateJwtForUser(TestInfrastructureFixtureHelper.TestLeadershipUserId, RoleCodes.Leadership, TestInfrastructureFixtureHelper.TestLeadershipUserName));

        var resultsCsvResp = await _client.GetAsync("/api/experiments/metrics?format=csv&dataset=results&includeIncomplete=true&includeDemo=true");
        Assert.Equal(HttpStatusCode.OK, resultsCsvResp.StatusCode);
        var resultsCsv = await resultsCsvResp.Content.ReadAsStringAsync();
        Assert.Contains("ResultId,SessionId,ParticipantCode,RoleCode,ConditionOrder,ExperimentPhase,ShowExplanations,Condition,ConditionSequenceIndex,TaskCode", resultsCsv);
        Assert.Contains("SusScore,NasaTlxScore,TrustScore", resultsCsv);
        Assert.Contains($"{stuSessionId},", resultsCsv);
        Assert.Contains(",STUDENT,D2->D0->D1,", resultsCsv);
        Assert.Contains(",LECTURER,D1->D2->D0,", resultsCsv);

        var surveysCsvResp = await _client.GetAsync("/api/experiments/metrics?format=csv&dataset=surveys&includeIncomplete=true&includeDemo=true");
        Assert.Equal(HttpStatusCode.OK, surveysCsvResp.StatusCode);
        var surveysCsv = await surveysCsvResp.Content.ReadAsStringAsync();
        Assert.Contains("SurveyId,SessionId,ParticipantCode,RoleCode,ConditionOrder,ExperimentPhase,ShowExplanations,EvaluatedCondition", surveysCsv);
        Assert.Contains(",STUDENT,D2->D0->D1,", surveysCsv);
    }
}
