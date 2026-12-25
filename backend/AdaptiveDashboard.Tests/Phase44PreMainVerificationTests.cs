using System.IdentityModel.Tokens.Jwt;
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
/// Phase 4.4 (Đợt B + Đợt C) Pre-Main Verification Tests covering:
///  - V3-01: A3 monotonicity, E=0.5 when ExplicitScore==null, rawExplicitScore preserved as JSON null.
///  - V3-02: MatchIndex parity between generation and reuse (NO 50% floor).
///  - V3-04: GET /api/preferences/me 403 in D2_OFF, 200 in D2_ON; POST /api/preferences/reset 409 when frozen.
///  - V3-05: Frozen profile reuses batch without generating extra IGNORED/PENDING batches + FrozenProfileSnapshotJson.
///  - V3-06: Controlled session cold-start guard cannot be bypassed by refresh=true.
///  - V3-07: POST /api/recommendations/impressions 10-field validation + EventId idempotency + 409 conflict.
///  - V3-08: DecisionEventHistory append-only sequence (Accept -> Undo -> Accept), EventId idempotency/409, layout linkage.
///  - V3-09: LEADERSHIP participant in controlled session is locked to A3 and blocked in D0/D1.
///  - Đợt C: CSV Formula Injection neutralization in ExperimentsController.EscapeCsv.
/// </summary>
public class Phase44PreMainVerificationTests : IAsyncLifetime
{
    private const string TestJwtKey = TestInfrastructureFixtureHelper.TestOnlyJwtKey;
    private const string TestIssuer = "AdaptiveDashboardResearch.Api";
    private const string TestAudience = "AdaptiveDashboardResearch.Client";

    private readonly string _isolatedConnectionString;
    private WebApplication? _app;
    private HttpClient? _client;
    private IServiceScope? _scope;
    private ApplicationDbContext? _db;

    public Phase44PreMainVerificationTests()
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
        builder.Configuration["ExperimentSettings:ActivePhase"] = "MAIN";
        builder.Configuration["ExperimentSettings:MinD2LearningSeconds"] = "0";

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
            options.TokenValidationParameters = new TokenValidationParameters
            {
                ValidateIssuer = true,
                ValidateAudience = true,
                ValidateLifetime = true,
                ValidateIssuerSigningKey = true,
                ValidIssuer = TestIssuer,
                ValidAudience = TestAudience,
                IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(TestJwtKey))
            };
        });

        builder.Services.AddAuthorization();
        builder.Services.AddScoped<AdaptiveDashboardDomainService>();
        builder.Services.AddScoped<RecommendationEngineService>();
        builder.Services.AddControllers()
            .AddApplicationPart(typeof(RecommendationsController).Assembly);

        _app = builder.Build();
        _app.UseAuthentication();
        _app.UseAuthorization();
        _app.MapControllers();
        await _app.StartAsync();

        var address = _app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First();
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

    private string GenerateJwt(Guid userId, Guid roleId, string roleCode, string username)
    {
        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, userId.ToString()),
            new Claim(ClaimTypes.Name, username),
            new Claim(ClaimTypes.Role, roleCode),
            new Claim("role_id", roleId.ToString())
        };

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(TestJwtKey));
        var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);
        var token = new JwtSecurityToken(
            issuer: TestIssuer,
            audience: TestAudience,
            claims: claims,
            expires: DateTime.UtcNow.AddHours(2),
            signingCredentials: creds);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    private async Task<(ApplicationUser User, string Token)> CreateTestUserAsync(Guid roleId, string roleCode, bool consent = true)
    {
        var tag = Guid.NewGuid().ToString("N")[..8].ToUpperInvariant();
        var user = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            UserName = $"p44_{roleCode.ToLowerInvariant()}_{tag}",
            NormalizedUserName = $"P44_{roleCode}_{tag}",
            Email = $"p44_{tag}@test.local",
            NormalizedEmail = $"P44_{tag}@TEST.LOCAL",
            FullName = $"Phase44 Test {tag}",
            ActiveRoleId = null,
            ResearchConsent = consent,
            AnonymizedSubjectCode = $"SUBJ_P44_{tag}",
            IsActive = true,
            AccountStatus = AccountStatuses.Active
        };
        _db!.Users.Add(user);
        await _db.SaveChangesAsync();

        _db.UserRoles.Add(new ApplicationUserRole { UserId = user.Id, RoleId = roleId });
        if (consent)
        {
            _db.ExperimentSubjectMappings.Add(new ExperimentSubjectMapping
            {
                Id = Guid.NewGuid(),
                UserId = user.Id,
                ParticipantCode = user.AnonymizedSubjectCode!,
                ConsentVerified = true
            });
        }
        await _db.SaveChangesAsync();

        user.ActiveRoleId = roleId;
        await _db.SaveChangesAsync();
        return (user, GenerateJwt(user.Id, roleId, roleCode, user.UserName!));
    }

    private async Task SeedWarmPreferenceAsync(Guid userId, Guid roleId, string widgetCode, double implicitScore, double? explicitScore)
    {
        var widget = await _db!.Widgets.FirstAsync(w => w.Code == widgetCode);
        _db.UserPreferences.Add(new UserPreference
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            RoleId = roleId,
            WidgetId = widget.Id,
            ImplicitScore = implicitScore,
            ExplicitScore = explicitScore,
            PreferenceScore = InteractionsController.ComputeCombinedPreferenceScore(implicitScore, explicitScore),
            ViewCount = 5,
            MeaningfulInteractionCount = 4,
            LastInteractedAt = DateTimeOffset.UtcNow.AddMinutes(-2),
            UpdatedAt = DateTimeOffset.UtcNow.AddMinutes(-2)
        });
        await _db.SaveChangesAsync();
    }

    [Fact]
    public void V3_01_A3Formula_NullExplicitDefaultsToHalf_AndStrictMonotonicity()
    {
        var wId = Guid.NewGuid();
        var baseCand = new WidgetRankingCandidate(
            wId, "W05", "Test", "ACADEMIC", 4, false,
            RawImplicitScore: 0.0, RawExplicitScore: null,
            ViewCount: 0, MeaningfulInteractionCount: 4, FilterInteractionCount: 0, RoleGlobalInteractionCount: 0, LastInteractedAt: null);

        var higherImplicit = baseCand with { RawImplicitScore = 5.0 };
        var higherExplicit = baseCand with { RawExplicitScore = 2.0 };

        var batchBase = RecommendationEngineService.ComputeRankedWidgets(new[] { baseCand }, "A3", Guid.NewGuid(), DateTimeOffset.UtcNow)[0];
        var batchImp = RecommendationEngineService.ComputeRankedWidgets(new[] { higherImplicit }, "A3", Guid.NewGuid(), DateTimeOffset.UtcNow)[0];
        var batchExp = RecommendationEngineService.ComputeRankedWidgets(new[] { higherExplicit }, "A3", Guid.NewGuid(), DateTimeOffset.UtcNow)[0];

        Assert.Null(batchBase.RawExplicitScore);
        Assert.Equal(0.5, batchBase.ExplicitScoreNormalized);
        // R(order=4) = 0.55 -> S = 0.4*0.55 + 0.4*0 + 0.2*0.5 = 0.32 -> MatchIndex = 32 (NO 50% floor!)
        Assert.Equal(0.32, batchBase.Score);
        Assert.Equal(32, batchBase.MatchPercentage);
        Assert.True(batchImp.Score > batchBase.Score);
        Assert.True(batchExp.Score > batchBase.Score);
    }

    [Fact]
    public void DotC_EscapeCsv_NeutralizesFormulaInjectionPrefixes()
    {
        Assert.Equal("'=CMD|' /C calc'!A0", ExperimentsController.EscapeCsv("=CMD|' /C calc'!A0"));
        Assert.Equal("'+1+1", ExperimentsController.EscapeCsv("+1+1"));
        Assert.Equal("'-2+3", ExperimentsController.EscapeCsv("-2+3"));
        Assert.Equal("'@SUM(A1:A2)", ExperimentsController.EscapeCsv("@SUM(A1:A2)"));
        Assert.Equal("NORMAL_TEXT", ExperimentsController.EscapeCsv("NORMAL_TEXT"));
    }

    [Fact]
    public async Task V3_02_MatchIndex_ParityBetweenGenerationAndReuse_No50Floor()
    {
        var (user, token) = await CreateTestUserAsync(DatabaseSeeder.LecturerRoleId, RoleCodes.Lecturer);
        await SeedWarmPreferenceAsync(user.Id, DatabaseSeeder.LecturerRoleId, "W05", implicitScore: 4.0, explicitScore: null);

        using var req1 = new HttpRequestMessage(HttpMethod.Get, "/api/recommendations?algorithm=A3");
        req1.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var res1 = await _client!.SendAsync(req1);
        Assert.Equal(HttpStatusCode.OK, res1.StatusCode);
        var json1 = JsonDocument.Parse(await res1.Content.ReadAsStringAsync()).RootElement;
        var recs1 = json1.GetProperty("recommendations");
        Assert.True(recs1.GetArrayLength() >= 4);

        // Second call hits reuse branch
        using var req2 = new HttpRequestMessage(HttpMethod.Get, "/api/recommendations?algorithm=A3");
        req2.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var res2 = await _client.SendAsync(req2);
        Assert.Equal(HttpStatusCode.OK, res2.StatusCode);
        var json2 = JsonDocument.Parse(await res2.Content.ReadAsStringAsync()).RootElement;
        var recs2 = json2.GetProperty("recommendations");

        Assert.Equal(json1.GetProperty("batchId").GetString(), json2.GetProperty("batchId").GetString());
        bool foundBelow50 = false;
        for (int i = 0; i < recs1.GetArrayLength(); i++)
        {
            int m1 = recs1[i].GetProperty("matchPercentage").GetInt32();
            int m2 = recs2[i].GetProperty("matchPercentage").GetInt32();
            Assert.Equal(m1, m2);
            if (m1 < 50) foundBelow50 = true;
        }
        Assert.True(foundBelow50, "Expected at least one widget with honest MatchIndex < 50 (no 50% floor).");

        // Verify ContextMetadata preserves rawExplicitScore: null
        var batchId = Guid.Parse(json1.GetProperty("batchId").GetString()!);
        var storedRow = await _db!.Recommendations.AsNoTracking().FirstAsync(r => r.BatchId == batchId && r.Rank == 1);
        using var metaDoc = JsonDocument.Parse(storedRow.ContextMetadata);
        Assert.True(metaDoc.RootElement.TryGetProperty("rawExplicitScore", out var rawExpProp));
        Assert.Equal(JsonValueKind.Null, rawExpProp.ValueKind);
        Assert.Equal("QD2-W_BASE-v1.0", metaDoc.RootElement.GetProperty("weightsVersion").GetString());
    }

    [Fact]
    public async Task V3_04_V3_05_V3_06_PreferencesLeakage_FrozenBatchReuse_ColdStartLock()
    {
        var (user, token) = await CreateTestUserAsync(DatabaseSeeder.LecturerRoleId, RoleCodes.Lecturer);
        var session = new ExperimentSession
        {
            Id = Guid.NewGuid(),
            ParticipantCode = user.AnonymizedSubjectCode!,
            RoleId = DatabaseSeeder.LecturerRoleId,
            ConditionOrder = "D0->D1->D2_OFF->D2_ON",
            CurrentCondition = ExperimentConditions.D2Off,
            ExperimentPhase = ExperimentPhases.Main,
            ShowExplanations = false,
            AlgorithmVersion = "A3-HYBRID_WEIGHTED",
            D2Stage = ExperimentD2Stages.Learning,
            D2LearningStartedAt = DateTimeOffset.UtcNow.AddMinutes(-5),
            IsProfileFrozen = false,
            D2ExplanationOrder = "OFF_FIRST",
            Status = ExperimentSessionStatuses.InProgress
        };
        _db!.ExperimentSessions.Add(session);
        await _db.SaveChangesAsync();

        // V3-06: Cold-start user in controlled session with refresh=true MUST still be blocked (empty recs)
        using (var csReq = new HttpRequestMessage(HttpMethod.Get, "/api/recommendations?algorithm=A3&refresh=true"))
        {
            csReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            var csRes = await _client!.SendAsync(csReq);
            Assert.Equal(HttpStatusCode.OK, csRes.StatusCode);
            var csJson = JsonDocument.Parse(await csRes.Content.ReadAsStringAsync()).RootElement;
            Assert.Equal(0, csJson.GetProperty("recommendations").GetArrayLength());
        }

        // V3-04: GET /api/preferences/me in D2_OFF MUST return 403 Forbidden
        using (var prefOffReq = new HttpRequestMessage(HttpMethod.Get, "/api/preferences/me"))
        {
            prefOffReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            var prefOffRes = await _client!.SendAsync(prefOffReq);
            Assert.Equal(HttpStatusCode.Forbidden, prefOffRes.StatusCode);
        }

        // Warm up profile then freeze D2 profile -> check FrozenProfileSnapshotJson + reset 409 + no extra batch
        await SeedWarmPreferenceAsync(user.Id, DatabaseSeeder.LecturerRoleId, "W05", 5.0, null);

        using (var freezeReq = new HttpRequestMessage(HttpMethod.Post, $"/api/experiments/sessions/{session.Id}/d2-stage/freeze"))
        {
            freezeReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            var freezeRes = await _client!.SendAsync(freezeReq);
            Assert.Equal(HttpStatusCode.OK, freezeRes.StatusCode);
        }

        var frozenSession = await _db.ExperimentSessions.AsNoTracking().FirstAsync(s => s.Id == session.Id);
        Assert.True(frozenSession.IsProfileFrozen);
        Assert.Equal("QD2-W_BASE-v1.0", frozenSession.WeightsVersion);
        Assert.False(string.IsNullOrWhiteSpace(frozenSession.FrozenProfileSnapshotJson));

        // Reset preferences while frozen MUST return 409 Conflict
        using (var resetReq = new HttpRequestMessage(HttpMethod.Post, "/api/preferences/reset"))
        {
            resetReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            var resetRes = await _client!.SendAsync(resetReq);
            Assert.Equal(HttpStatusCode.Conflict, resetRes.StatusCode);
        }

        // Generate 1st batch in frozen D2_OFF, log an interaction, then GET again -> MUST reuse same batchId (V3-05)
        string batchId1;
        using (var g1 = new HttpRequestMessage(HttpMethod.Get, "/api/recommendations?algorithm=A3"))
        {
            g1.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            var r1 = await _client!.SendAsync(g1);
            batchId1 = JsonDocument.Parse(await r1.Content.ReadAsStringAsync()).RootElement.GetProperty("batchId").GetString()!;
        }

        using (var intReq = new HttpRequestMessage(HttpMethod.Post, "/api/interactions/events"))
        {
            intReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            intReq.Content = JsonContent.Create(new
            {
                widgetCode = "W05",
                actionType = "CLICK",
                sessionId = session.Id.ToString(),
                clientSequence = 1,
                occurredAt = DateTimeOffset.UtcNow.ToString("o"),
                dashboardMode = "D2"
            });
            var intRes = await _client!.SendAsync(intReq);
            Assert.Equal(HttpStatusCode.OK, intRes.StatusCode);
        }

        using (var g2 = new HttpRequestMessage(HttpMethod.Get, "/api/recommendations?algorithm=A3"))
        {
            g2.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            var r2 = await _client!.SendAsync(g2);
            var batchId2 = JsonDocument.Parse(await r2.Content.ReadAsStringAsync()).RootElement.GetProperty("batchId").GetString()!;
            Assert.Equal(batchId1, batchId2);
        }

        // Switch session to D2_ON -> GET /api/preferences/me MUST return 200 OK
        await _db.ExperimentSessions.Where(s => s.Id == session.Id)
            .ExecuteUpdateAsync(s => s
                .SetProperty(x => x.CurrentCondition, ExperimentConditions.D2On)
                .SetProperty(x => x.ShowExplanations, true));

        using (var prefOnReq = new HttpRequestMessage(HttpMethod.Get, "/api/preferences/me"))
        {
            prefOnReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            var prefOnRes = await _client!.SendAsync(prefOnReq);
            Assert.Equal(HttpStatusCode.OK, prefOnRes.StatusCode);
        }
    }

    [Fact]
    public async Task V3_07_V3_08_ImpressionIdempotency_And_DecisionEventHistorySequence()
    {
        var (user, token) = await CreateTestUserAsync(DatabaseSeeder.LecturerRoleId, RoleCodes.Lecturer);
        await SeedWarmPreferenceAsync(user.Id, DatabaseSeeder.LecturerRoleId, "W05", 5.0, null);

        var session = new ExperimentSession
        {
            Id = Guid.NewGuid(),
            ParticipantCode = user.AnonymizedSubjectCode!,
            RoleId = DatabaseSeeder.LecturerRoleId,
            ConditionOrder = "D0->D1->D2_ON->D2_OFF",
            CurrentCondition = ExperimentConditions.D2On,
            ExperimentPhase = ExperimentPhases.Main,
            ShowExplanations = true,
            AlgorithmVersion = "A3-HYBRID_WEIGHTED",
            D2Stage = ExperimentD2Stages.Evaluation,
            IsProfileFrozen = true,
            ProfileFrozenAt = DateTimeOffset.UtcNow,
            D2ExplanationOrder = "ON_FIRST",
            Status = ExperimentSessionStatuses.InProgress
        };
        _db!.ExperimentSessions.Add(session);
        await _db.SaveChangesAsync();

        using var getReq = new HttpRequestMessage(HttpMethod.Get, "/api/recommendations?algorithm=A3");
        getReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var getRes = await _client!.SendAsync(getReq);
        var getJson = JsonDocument.Parse(await getRes.Content.ReadAsStringAsync()).RootElement;
        var batchId = Guid.Parse(getJson.GetProperty("batchId").GetString()!);
        var rec0 = getJson.GetProperty("recommendations")[0];
        var recId = Guid.Parse(rec0.GetProperty("recommendationId").GetString()!);
        var widgetCode = rec0.GetProperty("widgetCode").GetString()!;

        // V3-07: Impression insert + identical retry (200) + conflicting payload (409)
        var impEventId = Guid.NewGuid();
        var impPayload = new
        {
            eventId = impEventId,
            experimentSessionId = session.Id,
            dashboardCondition = "D2_ON",
            canonicalBatchId = batchId,
            recommendationId = recId,
            widgetCode,
            rank = 1,
            visibilityRatio = 0.85,
            visibleDurationMs = 1400,
            isResearchEligible = true,
            occurredAt = DateTimeOffset.UtcNow.ToString("o")
        };

        using (var impReq1 = new HttpRequestMessage(HttpMethod.Post, "/api/recommendations/impressions"))
        {
            impReq1.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            impReq1.Content = JsonContent.Create(impPayload);
            var r1 = await _client.SendAsync(impReq1);
            Assert.Equal(HttpStatusCode.OK, r1.StatusCode);
        }

        using (var impReq2 = new HttpRequestMessage(HttpMethod.Post, "/api/recommendations/impressions"))
        {
            impReq2.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            impReq2.Content = JsonContent.Create(impPayload);
            var r2 = await _client.SendAsync(impReq2);
            Assert.Equal(HttpStatusCode.OK, r2.StatusCode);
            var body2 = JsonDocument.Parse(await r2.Content.ReadAsStringAsync()).RootElement;
            Assert.True(body2.GetProperty("idempotentReplay").GetBoolean());
        }

        using (var impConflict = new HttpRequestMessage(HttpMethod.Post, "/api/recommendations/impressions"))
        {
            impConflict.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            impConflict.Content = JsonContent.Create(new
            {
                eventId = impEventId,
                experimentSessionId = session.Id,
                dashboardCondition = "D2_ON",
                canonicalBatchId = batchId,
                recommendationId = recId,
                widgetCode = "W99",
                rank = 1,
                visibilityRatio = 0.85,
                visibleDurationMs = 1400,
                isResearchEligible = true,
                occurredAt = DateTimeOffset.UtcNow.ToString("o")
            });
            var rc = await _client.SendAsync(impConflict);
            Assert.Equal(HttpStatusCode.Conflict, rc.StatusCode);
        }

        // V3-08: Accept (EventId 1) -> retry Accept (EventId 1 => 200 idempotent) -> Undo (EventId 2) -> Accept (EventId 3)
        var ev1 = Guid.NewGuid();
        using (var acc1 = new HttpRequestMessage(HttpMethod.Post, $"/api/recommendations/{recId}/accept"))
        {
            acc1.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            acc1.Content = JsonContent.Create(new { algorithm = "A3", eventId = ev1 });
            Assert.Equal(HttpStatusCode.OK, (await _client.SendAsync(acc1)).StatusCode);
        }

        // Duplicate EventId with same payload -> 200 idempotent
        using (var acc1Retry = new HttpRequestMessage(HttpMethod.Post, $"/api/recommendations/{recId}/accept"))
        {
            acc1Retry.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            acc1Retry.Content = JsonContent.Create(new { algorithm = "A3", eventId = ev1 });
            var resRetry = await _client.SendAsync(acc1Retry);
            Assert.Equal(HttpStatusCode.OK, resRetry.StatusCode);
            Assert.True(JsonDocument.Parse(await resRetry.Content.ReadAsStringAsync()).RootElement.GetProperty("idempotentReplay").GetBoolean());
        }

        // Duplicate EventId with DIFFERENT eventType (Reject using ev1) -> 409 Conflict
        using (var rejConflict = new HttpRequestMessage(HttpMethod.Post, $"/api/recommendations/{recId}/reject"))
        {
            rejConflict.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            rejConflict.Content = JsonContent.Create(new { eventId = ev1 });
            Assert.Equal(HttpStatusCode.Conflict, (await _client.SendAsync(rejConflict)).StatusCode);
        }

        // Undo (EventId 2)
        var ev2 = Guid.NewGuid();
        using (var undoReq = new HttpRequestMessage(HttpMethod.Post, $"/api/recommendations/{recId}/undo"))
        {
            undoReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            undoReq.Content = JsonContent.Create(new { eventId = ev2 });
            Assert.Equal(HttpStatusCode.OK, (await _client.SendAsync(undoReq)).StatusCode);
        }

        // Re-Accept (EventId 3)
        var ev3 = Guid.NewGuid();
        using (var acc3 = new HttpRequestMessage(HttpMethod.Post, $"/api/recommendations/{recId}/accept"))
        {
            acc3.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            acc3.Content = JsonContent.Create(new { algorithm = "A3", eventId = ev3 });
            Assert.Equal(HttpStatusCode.OK, (await _client.SendAsync(acc3)).StatusCode);
        }

        var history = await _db.DecisionEventHistory
            .AsNoTracking()
            .Where(e => e.RecommendationId == recId)
            .OrderBy(e => e.EventSequence)
            .ToListAsync();

        Assert.Equal(3, history.Count);
        Assert.Equal(new[] { "ACCEPT", "UNDO", "ACCEPT" }, history.Select(h => h.EventType).ToArray());
        Assert.Equal(new[] { 1, 2, 3 }, history.Select(h => h.EventSequence).ToArray());

        // Source Contract #3: AI_ADAPTATION layout stores ExperimentSessionId & DashboardCondition
        var adaptedLayout = await _db.DashboardLayouts
            .AsNoTracking()
            .Where(l => l.UserId == user.Id && l.IsActive && l.TriggerSource == LayoutTriggerSources.AiAdaptation)
            .FirstOrDefaultAsync();
        Assert.NotNull(adaptedLayout);
        Assert.Equal(session.Id, adaptedLayout!.ExperimentSessionId);
        Assert.Equal("D2_ON", adaptedLayout.DashboardCondition);
    }

    [Fact]
    public async Task V3_09_LeadershipParticipantInControlledSession_IsLockedToA3_AndBlockedInD0()
    {
        var (leader, token) = await CreateTestUserAsync(DatabaseSeeder.LeadershipRoleId, RoleCodes.Leadership);
        var session = new ExperimentSession
        {
            Id = Guid.NewGuid(),
            ParticipantCode = leader.AnonymizedSubjectCode!,
            RoleId = DatabaseSeeder.LeadershipRoleId,
            ConditionOrder = "D0->D1->D2_OFF->D2_ON",
            CurrentCondition = ExperimentConditions.D0,
            ExperimentPhase = ExperimentPhases.Main,
            ShowExplanations = false,
            AlgorithmVersion = "A3-HYBRID_WEIGHTED",
            D2Stage = ExperimentD2Stages.Learning,
            D2ExplanationOrder = "OFF_FIRST",
            Status = ExperimentSessionStatuses.InProgress
        };
        _db!.ExperimentSessions.Add(session);
        await _db.SaveChangesAsync();

        // In D0, LEADERSHIP controlled participant MUST be blocked from recommendations & pinned to A3
        using var req = new HttpRequestMessage(HttpMethod.Get, "/api/recommendations?algorithm=POPULARITY");
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var res = await _client!.SendAsync(req);
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var json = JsonDocument.Parse(await res.Content.ReadAsStringAsync()).RootElement;
        Assert.True(json.GetProperty("recommendationsBlockedByExperiment").GetBoolean());
        Assert.Equal("A3", json.GetProperty("algorithm").GetString());
        Assert.Equal(0, json.GetProperty("recommendations").GetArrayLength());
    }
}
