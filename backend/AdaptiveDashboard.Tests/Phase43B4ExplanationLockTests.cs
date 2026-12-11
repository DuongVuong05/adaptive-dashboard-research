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
/// Phase 4.3B – Batch B4 (ESC-03): ở điều kiện D2_OFF không API nào trả explanationText —
/// gồm POST /api/recommendation-feedbacks (response), GET /api/recommendation-feedbacks/me,
/// và GET /api/experiments/sessions/{id}/recommendation-feedbacks. DB vẫn lưu reason.
/// Runs strictly against isolated test DB (adaptive_dashboard_test_isolated) with
/// 100% PRODUCTION DEFAULT ExperimentSettings:EnforceControlledProtocol = true.
/// </summary>
public class Phase43B4ExplanationLockTests : IAsyncLifetime
{
    private const string TestJwtKey = TestInfrastructureFixtureHelper.TestOnlyJwtKey;
    private const string TestIssuer = "AdaptiveDashboardResearch.Api";
    private const string TestAudience = "AdaptiveDashboardResearch.Client";

    private readonly string _isolatedConnectionString;
    private WebApplication? _app;
    private HttpClient? _client;
    private IServiceScope? _scope;
    private ApplicationDbContext? _db;

    public Phase43B4ExplanationLockTests()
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
        // Phase 4.3B (Batch B2): this suite tests explanation locking — remove the LEARNING gate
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
        var password = $"B4Lock!{suffix}9";

        var hasher = _scope!.ServiceProvider.GetRequiredService<IPasswordHasher<ApplicationUser>>();
        var user = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            UserName = userName,
            NormalizedUserName = userName.ToUpperInvariant(),
            Email = email,
            NormalizedEmail = email.ToUpperInvariant(),
            EmailConfirmed = true,
            FullName = $"B4 Test {roleCode} {suffix}",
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
        generalComment = $"B4 test survey for {condition}"
    };

    // =========================================================================
    // BATCH B4 (ESC-03): explanationText must be hidden at D2_OFF on every API
    // =========================================================================

    [Fact]
    public async Task B4_01_FeedbackHistory_ExplanationHiddenAtD2Off_VisibleElsewhere()
    {
        var (userId, token) = await CreateAndLoginTestUserAsync(
            DatabaseSeeder.StudentRoleId,
            RoleCodes.Student,
            "b4_01_stu");

        // Start controlled session (server-assigned 4-condition order, D2_OFF/D2_ON inside)
        var startRes = await _client!.SendAsync(AuthRequest(HttpMethod.Post, "/api/experiments/sessions", token, new { }));
        Assert.Equal(HttpStatusCode.OK, startRes.StatusCode);
        var startJson = await startRes.Content.ReadFromJsonAsync<JsonElement>();
        string sessionId = startJson.GetProperty("sessionId").GetString()!;
        string condOrder = startJson.GetProperty("conditionOrder").GetString()!;
        Assert.True(ExperimentControlService.TryParseConditionSequence(condOrder, out var sequence, out var isFour, out _));
        Assert.True(isFour);
        Assert.Equal(4, sequence.Count);

        var tasksRes = await _client!.SendAsync(AuthRequest(HttpMethod.Get, "/api/experiments/tasks", token));
        Assert.Equal(HttpStatusCode.OK, tasksRes.StatusCode);
        var tasksJson = await tasksRes.Content.ReadFromJsonAsync<JsonElement>();
        var taskCodes = tasksJson.EnumerateArray().Select(t => t.GetProperty("taskCode").GetString()!).ToList();
        Assert.NotEmpty(taskCodes);

        bool frozenDone = false;
        bool feedbackCreated = false;
        Guid feedbackRecommendationId = Guid.Empty;

        for (int idx = 0; idx < sequence.Count; idx++)
        {
            var cond = sequence[idx];

            // Phase 4.3B (Batch B13, D-13b): at D0/D1 the feed is blocked server-side (empty +
            // flag) — assert the guard here; feedback creation is deferred to D2_ON below.
            if (cond is ExperimentConditions.D0 or ExperimentConditions.D1)
            {
                var blockedFeed = await _client!.SendAsync(AuthRequest(
                    HttpMethod.Get, "/api/recommendations?refresh=true", token));
                Assert.Equal(HttpStatusCode.OK, blockedFeed.StatusCode);
                var blockedJson = await blockedFeed.Content.ReadFromJsonAsync<JsonElement>();
                Assert.True(blockedJson.GetProperty("recommendationsBlockedByExperiment").GetBoolean());
                Assert.Empty(blockedJson.GetProperty("recommendations").EnumerateArray().ToList());
            }

            // Create P7.1 explanation feedback at D2_ON (feed available + explanations ON)
            if (!feedbackCreated && cond == ExperimentConditions.D2On)
            {
                var feedRes = await _client!.SendAsync(AuthRequest(
                    HttpMethod.Get, "/api/recommendations?refresh=true", token));
                Assert.Equal(HttpStatusCode.OK, feedRes.StatusCode);
                var feedJson = await feedRes.Content.ReadFromJsonAsync<JsonElement>();
                string recId = feedJson.GetProperty("recommendations")[0].GetProperty("recommendationId").GetString()!;
                feedbackRecommendationId = Guid.Parse(recId);
                Assert.False(string.IsNullOrWhiteSpace(
                    feedJson.GetProperty("recommendations")[0].GetProperty("reason").GetString()));

                var submitRes = await _client!.SendAsync(AuthRequest(HttpMethod.Post, "/api/recommendation-feedbacks", token, new
                {
                    recommendationId = recId,
                    sessionId,
                    usefulnessScore = 5,
                    trustScore = 4
                }));
                Assert.Equal(HttpStatusCode.OK, submitRes.StatusCode);
                var submitJson = await submitRes.Content.ReadFromJsonAsync<JsonElement>();
                // ON: response explanationText must be present
                Assert.False(string.IsNullOrWhiteSpace(submitJson.GetProperty("explanationText").GetString()));

                var meOn = await _client!.SendAsync(AuthRequest(HttpMethod.Get, "/api/recommendation-feedbacks/me", token));
                Assert.Equal(HttpStatusCode.OK, meOn.StatusCode);
                var meOnJson = await meOn.Content.ReadFromJsonAsync<JsonElement>();
                var myItemOn = meOnJson.GetProperty("items").EnumerateArray()
                    .First(i => i.GetProperty("sessionId").GetString() == sessionId);
                Assert.False(string.IsNullOrWhiteSpace(myItemOn.GetProperty("explanationText").GetString()));

                feedbackCreated = true;
            }

            // D2 conditions: freeze D2 profile before evaluation task submissions
            if (ExperimentControlService.IsD2Condition(cond) && !frozenDone)
            {
                var freezeRes = await _client!.SendAsync(AuthRequest(
                    HttpMethod.Post, $"/api/experiments/sessions/{sessionId}/d2-stage/freeze", token));
                Assert.Equal(HttpStatusCode.OK, freezeRes.StatusCode);
                frozenDone = true;
            }

            // At D2_OFF: P7.1 submission stays blocked (existing Batch C guard) and, when a
            // feedback row already exists for this session, ALL endpoints must hide
            // explanationText (even though DB still stores it)
            if (cond == ExperimentConditions.D2Off)
            {
                var feedOff = await _client!.SendAsync(AuthRequest(
                    HttpMethod.Get, "/api/recommendations?refresh=true", token));
                Assert.Equal(HttpStatusCode.OK, feedOff.StatusCode);
                var feedOffJson = await feedOff.Content.ReadFromJsonAsync<JsonElement>();
                string offRecId = feedOffJson.GetProperty("recommendations")[0].GetProperty("recommendationId").GetString()!;

                var p71Blocked = await _client!.SendAsync(AuthRequest(HttpMethod.Post, "/api/recommendation-feedbacks", token, new
                {
                    recommendationId = offRecId,
                    sessionId,
                    usefulnessScore = 4,
                    trustScore = 4
                }));
                Assert.Equal(HttpStatusCode.Conflict, p71Blocked.StatusCode);

                if (feedbackCreated)
                {
                    var meOff = await _client!.SendAsync(AuthRequest(HttpMethod.Get, "/api/recommendation-feedbacks/me", token));
                    Assert.Equal(HttpStatusCode.OK, meOff.StatusCode);
                    var meOffJson = await meOff.Content.ReadFromJsonAsync<JsonElement>();
                    var myItemsOff = meOffJson.GetProperty("items").EnumerateArray()
                        .Where(i => i.GetProperty("sessionId").ValueKind != JsonValueKind.Null &&
                                    i.GetProperty("sessionId").GetString() == sessionId)
                        .ToList();
                    Assert.NotEmpty(myItemsOff);
                    Assert.All(myItemsOff, i => Assert.Equal(JsonValueKind.Null, i.GetProperty("explanationText").ValueKind));

                    var sessOff = await _client!.SendAsync(AuthRequest(
                        HttpMethod.Get, $"/api/experiments/sessions/{sessionId}/recommendation-feedbacks", token));
                    Assert.Equal(HttpStatusCode.OK, sessOff.StatusCode);
                    var sessOffJson = await sessOff.Content.ReadFromJsonAsync<JsonElement>();
                    Assert.NotEmpty(sessOffJson.GetProperty("items").EnumerateArray().ToList());
                    Assert.All(sessOffJson.GetProperty("items").EnumerateArray(),
                        i => Assert.Equal(JsonValueKind.Null, i.GetProperty("explanationText").ValueKind));

                    // DB proof: the reason is still stored — only the API layer redacts it
                    var recRow = await _db!.Recommendations.AsNoTracking()
                        .FirstAsync(r => r.Id == feedbackRecommendationId);
                    Assert.False(string.IsNullOrWhiteSpace(recRow.RecommendationReason));
                }
            }

            // D2_ON after D2_OFF: history becomes visible again
            if (cond == ExperimentConditions.D2On && feedbackCreated)
            {
                var meOn2 = await _client!.SendAsync(AuthRequest(HttpMethod.Get, "/api/recommendation-feedbacks/me", token));
                Assert.Equal(HttpStatusCode.OK, meOn2.StatusCode);
                var meOn2Json = await meOn2.Content.ReadFromJsonAsync<JsonElement>();
                var myItemOn2 = meOn2Json.GetProperty("items").EnumerateArray()
                    .First(i => i.GetProperty("sessionId").ValueKind != JsonValueKind.Null &&
                                i.GetProperty("sessionId").GetString() == sessionId);
                Assert.False(string.IsNullOrWhiteSpace(myItemOn2.GetProperty("explanationText").GetString()));
            }

            // Complete all required tasks + survey for current condition, then advance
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

            var surveyRes = await _client!.SendAsync(AuthRequest(
                HttpMethod.Post,
                $"/api/experiments/sessions/{sessionId}/survey",
                token,
                BuildSurveyPayload(cond)));
            Assert.Equal(HttpStatusCode.OK, surveyRes.StatusCode);

            if (idx < sequence.Count - 1)
            {
                var advRes = await _client!.SendAsync(AuthRequest(
                    HttpMethod.Post,
                    $"/api/experiments/sessions/{sessionId}/advance-condition",
                    token));
                Assert.Equal(HttpStatusCode.OK, advRes.StatusCode);
            }
        }

        Assert.True(feedbackCreated);
        Assert.True(frozenDone);
    }

    [Fact]
    public async Task B4_02_FeedbackOutsideSession_ExplanationKeptUnchanged()
    {
        var (_, token) = await CreateAndLoginTestUserAsync(
            DatabaseSeeder.StudentRoleId,
            RoleCodes.Student,
            "b4_02_stu");

        // No experiment session -> current behavior must be fully preserved
        var feedRes = await _client!.SendAsync(AuthRequest(
            HttpMethod.Get, "/api/recommendations?refresh=true", token));
        Assert.Equal(HttpStatusCode.OK, feedRes.StatusCode);
        var feedJson = await feedRes.Content.ReadFromJsonAsync<JsonElement>();
        string recId = feedJson.GetProperty("recommendations")[0].GetProperty("recommendationId").GetString()!;

        var submitRes = await _client!.SendAsync(AuthRequest(HttpMethod.Post, "/api/recommendation-feedbacks", token, new
        {
            recommendationId = recId,
            usefulnessScore = 4,
            trustScore = 4
        }));
        Assert.Equal(HttpStatusCode.OK, submitRes.StatusCode);
        var submitJson = await submitRes.Content.ReadFromJsonAsync<JsonElement>();
        Assert.False(string.IsNullOrWhiteSpace(submitJson.GetProperty("explanationText").GetString()));

        var meRes = await _client!.SendAsync(AuthRequest(HttpMethod.Get, "/api/recommendation-feedbacks/me", token));
        Assert.Equal(HttpStatusCode.OK, meRes.StatusCode);
        var meJson = await meRes.Content.ReadFromJsonAsync<JsonElement>();
        var item = meJson.GetProperty("items").EnumerateArray()
            .First(i => i.GetProperty("recommendationId").GetString() == recId);
        Assert.False(string.IsNullOrWhiteSpace(item.GetProperty("explanationText").GetString()));
    }

    [Fact]
    public async Task B4_03_DeterministicHide_ProvisionedD2OffSession_HidesThenRevealsAtD2On()
    {
        // Deterministic hide-path coverage independent of the 12-block rotation:
        // provision an IN_PROGRESS session directly at D2_OFF with a linked feedback row.
        var (userId, token) = await CreateAndLoginTestUserAsync(
            DatabaseSeeder.StudentRoleId,
            RoleCodes.Student,
            "b4_03_stu");

        var db = _db!;
        var now = DateTimeOffset.UtcNow;
        var participantCode = $"B4DET-{Guid.NewGuid():N}"[..24];

        db.ExperimentSubjectMappings.Add(new ExperimentSubjectMapping
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            ParticipantCode = participantCode,
            ConsentVerified = true,
            CreatedAt = now
        });
        await db.SaveChangesAsync();

        var session = new ExperimentSession
        {
            Id = Guid.NewGuid(),
            ParticipantCode = participantCode,
            RoleId = DatabaseSeeder.StudentRoleId,
            ConditionOrder = "D0->D1->D2_OFF->D2_ON",
            CurrentCondition = ExperimentConditions.D2Off,
            ExperimentPhase = ExperimentPhases.Pilot,
            ShowExplanations = false,
            ModelEvaluated = RecommendationModels.HybridWeightedRanking,
            AlgorithmVersion = "A3-HYBRID_WEIGHTED",
            D2Stage = ExperimentD2Stages.Learning,
            D2ExplanationOrder = D2ExplanationOrders.OffFirst,
            Status = ExperimentSessionStatuses.InProgress,
            StartedAt = now
        };
        db.ExperimentSessions.Add(session);
        await db.SaveChangesAsync();

        var widget = await (from p in db.WidgetRolePermissions
                            join w in db.Widgets on p.WidgetId equals w.Id
                            where p.RoleId == DatabaseSeeder.StudentRoleId && p.IsAllowed && w.Status == WidgetStatuses.Active
                            orderby p.RolePriorityOrder
                            select w).FirstAsync();

        var recommendation = new Recommendation
        {
            Id = Guid.NewGuid(),
            BatchId = Guid.NewGuid(),
            UserId = userId,
            RoleId = DatabaseSeeder.StudentRoleId,
            WidgetId = widget.Id,
            ExperimentSessionId = session.Id,
            Score = 0.95,
            Rank = 1,
            ModelName = RecommendationModels.HybridWeightedRanking,
            ModelVersion = "A3-HYBRID_WEIGHTED",
            RecommendationReason = "B4-DET-REASON-ONLY-VISIBLE-WHEN-ON",
            Status = RecommendationStatuses.Pending,
            CreatedAt = now
        };
        db.Recommendations.Add(recommendation);
        await db.SaveChangesAsync();

        db.RecommendationFeedbacks.Add(new RecommendationFeedback
        {
            Id = Guid.NewGuid(),
            RecommendationId = recommendation.Id,
            UserId = userId,
            SessionId = session.Id,
            FeedbackAction = RecommendationFeedbackActions.Evaluated,
            UsefulnessScore = 4,
            TrustScore = 4,
            CreatedAt = now,
            EvaluatedAt = now
        });
        await db.SaveChangesAsync();

        string recId = recommendation.Id.ToString();

        // At D2_OFF: both history endpoints hide explanationText
        var meOff = await _client!.SendAsync(AuthRequest(HttpMethod.Get, "/api/recommendation-feedbacks/me", token));
        Assert.Equal(HttpStatusCode.OK, meOff.StatusCode);
        var meOffJson = await meOff.Content.ReadFromJsonAsync<JsonElement>();
        var itemOff = meOffJson.GetProperty("items").EnumerateArray()
            .First(i => i.GetProperty("recommendationId").GetString() == recId);
        Assert.Equal(JsonValueKind.Null, itemOff.GetProperty("explanationText").ValueKind);

        var sessOff = await _client!.SendAsync(AuthRequest(
            HttpMethod.Get, $"/api/experiments/sessions/{session.Id}/recommendation-feedbacks", token));
        Assert.Equal(HttpStatusCode.OK, sessOff.StatusCode);
        var sessOffJson = await sessOff.Content.ReadFromJsonAsync<JsonElement>();
        var sessItemOff = sessOffJson.GetProperty("items").EnumerateArray()
            .First(i => i.GetProperty("recommendationId").GetString() == recId);
        Assert.Equal(JsonValueKind.Null, sessItemOff.GetProperty("explanationText").ValueKind);

        // DB still stores the reason — only the API layer redacts
        var stored = await db.Recommendations.AsNoTracking().FirstAsync(r => r.Id == recommendation.Id);
        Assert.Equal("B4-DET-REASON-ONLY-VISIBLE-WHEN-ON", stored.RecommendationReason);

        // Move the same session to D2_ON: explanationText becomes visible again
        var tracked = await db.ExperimentSessions.FirstAsync(s => s.Id == session.Id);
        tracked.CurrentCondition = ExperimentConditions.D2On;
        tracked.ShowExplanations = true;
        await db.SaveChangesAsync();

        var meOn = await _client!.SendAsync(AuthRequest(HttpMethod.Get, "/api/recommendation-feedbacks/me", token));
        Assert.Equal(HttpStatusCode.OK, meOn.StatusCode);
        var meOnJson = await meOn.Content.ReadFromJsonAsync<JsonElement>();
        var itemOn = meOnJson.GetProperty("items").EnumerateArray()
            .First(i => i.GetProperty("recommendationId").GetString() == recId);
        Assert.Equal("B4-DET-REASON-ONLY-VISIBLE-WHEN-ON", itemOn.GetProperty("explanationText").GetString());

        var sessOn = await _client!.SendAsync(AuthRequest(
            HttpMethod.Get, $"/api/experiments/sessions/{session.Id}/recommendation-feedbacks", token));
        Assert.Equal(HttpStatusCode.OK, sessOn.StatusCode);
        var sessOnJson = await sessOn.Content.ReadFromJsonAsync<JsonElement>();
        var sessItemOn = sessOnJson.GetProperty("items").EnumerateArray()
            .First(i => i.GetProperty("recommendationId").GetString() == recId);
        Assert.Equal("B4-DET-REASON-ONLY-VISIBLE-WHEN-ON", sessItemOn.GetProperty("explanationText").GetString());
    }
}
