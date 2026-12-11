using System.Globalization;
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
/// Phase 4.3 – Pre-Pilot Telemetry &amp; Freeze Integrity Patch Regression Suite (PP-01 .. PP-08).
/// Verifies GAP-P0-04, GAP-P0-06, and GAP-P1-01 .. GAP-P1-06 + Migration 006 (Option 1)
/// strictly against the isolated Test DB (port 5443, adaptive_dashboard_test_isolated).
/// NEVER touches Live DB (adaptive_dashboard_db).
/// </summary>
public class Phase43PrePilotTelemetryTests : IAsyncLifetime
{
    private const string TestJwtKey = TestInfrastructureFixtureHelper.TestOnlyJwtKey;
    private const string TestIssuer = "AdaptiveDashboardResearch.Api";
    private const string TestAudience = "AdaptiveDashboardResearch.Client";

    private readonly string _isolatedConnectionString;
    private WebApplication? _app;
    private HttpClient? _client;
    private IServiceScope? _scope;
    private ApplicationDbContext? _db;

    public Phase43PrePilotTelemetryTests()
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

        await AcademicP2Seeder.EnsureWave2SyntheticAcademicAndTaskDataAsync(_db);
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

    private async Task<(Guid UserId, string Token, string Email, string FullName)> CreateAndLoginTestUserAsync(
        Guid roleId,
        string roleCode,
        string prefix,
        bool isDemoAccount = false,
        bool researchConsent = true)
    {
        var db = _db!;
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var userName = $"{prefix}_{suffix}";
        var email = $"{userName.ToLowerInvariant()}@test.local";
        var fullName = $"PP Test {roleCode} {suffix}";
        var password = $"PpTest!{suffix}9";

        var hasher = _scope!.ServiceProvider.GetRequiredService<IPasswordHasher<ApplicationUser>>();
        var user = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            UserName = userName,
            NormalizedUserName = userName.ToUpperInvariant(),
            Email = email,
            NormalizedEmail = email.ToUpperInvariant(),
            EmailConfirmed = true,
            FullName = fullName,
            AccountStatus = AccountStatuses.Active,
            IsDemoAccount = isDemoAccount,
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
        if (roleCode == RoleCodes.Admin || isDemoAccount)
        {
            // Issue signed JWT directly for ADMIN (OTP flow) and demo accounts (login blocked by design)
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
            Assert.Equal(HttpStatusCode.OK, loginResp.StatusCode);
            var loginJson = await loginResp.Content.ReadFromJsonAsync<JsonElement>();
            token = loginJson.TryGetProperty("token", out var tProp)
                ? tProp.GetString()!
                : loginJson.GetProperty("accessToken").GetString()!;
        }

        return (user.Id, token, email, fullName);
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

    private async Task<(Guid SessionId, string ParticipantCode)> ProvisionSessionAsync(
        Guid userId,
        Guid roleId,
        string prefix,
        string conditionOrder,
        string currentCondition,
        string phase = ExperimentPhases.Pilot,
        string status = ExperimentSessionStatuses.InProgress,
        string d2Stage = ExperimentD2Stages.Learning,
        bool isProfileFrozen = false,
        string? d2ExplanationOrder = D2ExplanationOrders.OffFirst)
    {
        var db = _db!;
        var now = DateTimeOffset.UtcNow;
        var participantCode = $"{prefix}-{Guid.NewGuid():N}"[..24];

        var mapping = await db.ExperimentSubjectMappings.FirstOrDefaultAsync(m => m.UserId == userId);
        if (mapping == null)
        {
            mapping = new ExperimentSubjectMapping
            {
                Id = Guid.NewGuid(),
                UserId = userId,
                ParticipantCode = participantCode,
                ConsentVerified = true,
                CreatedAt = now
            };
            db.ExperimentSubjectMappings.Add(mapping);
            await db.SaveChangesAsync();
        }
        else
        {
            participantCode = mapping.ParticipantCode;
        }

        bool showExplanations = ExperimentControlService.ResolveShowExplanationsForCondition(currentCondition, true);
        var session = new ExperimentSession
        {
            Id = Guid.NewGuid(),
            ParticipantCode = participantCode,
            RoleId = roleId,
            ConditionOrder = conditionOrder,
            CurrentCondition = currentCondition,
            ExperimentPhase = phase,
            ShowExplanations = showExplanations,
            ModelEvaluated = RecommendationModels.HybridWeightedRanking,
            AlgorithmVersion = "A3-HYBRID_WEIGHTED",
            D2Stage = d2Stage,
            D2LearningStartedAt = ExperimentControlService.IsD2Condition(currentCondition) ? now.AddMinutes(-5) : null,
            IsProfileFrozen = isProfileFrozen,
            ProfileFrozenAt = isProfileFrozen ? now.AddMinutes(-1) : null,
            D2ExplanationOrder = d2ExplanationOrder,
            Status = status,
            StartedAt = now.AddMinutes(-10),
            CompletedAt = status == ExperimentSessionStatuses.Completed ? now : null
        };
        db.ExperimentSessions.Add(session);
        await db.SaveChangesAsync();
        return (session.Id, participantCode);
    }

    private static object BuildSurveyPayload(string evaluatedCondition, int susOdd, int susEven, int nasaDim, int trustVal, string comment)
    {
        return new
        {
            evaluatedCondition,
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
                mentalDemand = nasaDim,
                physicalDemand = nasaDim,
                temporalDemand = nasaDim,
                performance = nasaDim,
                effort = nasaDim,
                frustration = nasaDim
            },
            trust = new
            {
                q1 = trustVal,
                q2 = trustVal,
                q3 = trustVal,
                q4 = trustVal,
                q5 = trustVal
            },
            generalComment = comment
        };
    }

    private static List<string[]> ParseCsvRows(string csvWithOptionalBom)
    {
        string text = csvWithOptionalBom.TrimStart('\uFEFF');
        var rows = new List<string[]>();
        foreach (var line in text.Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries))
        {
            var cols = new List<string>();
            var sb = new StringBuilder();
            bool inQuotes = false;
            for (int i = 0; i < line.Length; i++)
            {
                char c = line[i];
                if (inQuotes)
                {
                    if (c == '"')
                    {
                        if (i + 1 < line.Length && line[i + 1] == '"')
                        {
                            sb.Append('"');
                            i++;
                        }
                        else
                        {
                            inQuotes = false;
                        }
                    }
                    else
                    {
                        sb.Append(c);
                    }
                }
                else if (c == '"')
                {
                    inQuotes = true;
                }
                else if (c == ',')
                {
                    cols.Add(sb.ToString());
                    sb.Clear();
                }
                else
                {
                    sb.Append(c);
                }
            }
            cols.Add(sb.ToString());
            rows.Add(cols.ToArray());
        }
        return rows;
    }

    // =========================================================================
    // PP-01 (GAP-P0-04): IsProfileFrozen protects UserPreferences across ALL
    // explicit feedback paths (Like, Dislike, Accept, Reject, Undo).
    // =========================================================================
    [Fact]
    public async Task PP_01_IsProfileFrozen_BlocksExplicitScoreMutation_ForLikeDislikeAcceptRejectUndo()
    {
        var (userId, token, _, _) = await CreateAndLoginTestUserAsync(
            DatabaseSeeder.StudentRoleId, RoleCodes.Student, "pp01_stu");

        var (sessionId, _) = await ProvisionSessionAsync(
            userId,
            DatabaseSeeder.StudentRoleId,
            "PP01",
            "D0->D1->D2_OFF->D2_ON",
            ExperimentConditions.D2On,
            d2Stage: ExperimentD2Stages.Evaluation,
            isProfileFrozen: true);

        // Fetch fresh recommendations in frozen D2_ON session
        var recRes = await _client!.SendAsync(AuthRequest(HttpMethod.Get, "/api/recommendations?refresh=true", token));
        Assert.Equal(HttpStatusCode.OK, recRes.StatusCode);
        var recJson = await recRes.Content.ReadFromJsonAsync<JsonElement>();
        var firstRec = recJson.GetProperty("recommendations")[0];
        string recId = firstRec.GetProperty("recommendationId").GetString()!;
        string widgetCode = firstRec.GetProperty("widgetCode").GetString()!;

        var widget = await _db!.Widgets.AsNoTracking().SingleAsync(w => w.Code == widgetCode);
        var fixedLastInteracted = new DateTimeOffset(2026, 12, 1, 10, 0, 0, TimeSpan.Zero);

        // Seed deterministic frozen preference snapshot
        var existingPref = await _db.UserPreferences
            .FirstOrDefaultAsync(p => p.UserId == userId && p.RoleId == DatabaseSeeder.StudentRoleId && p.WidgetId == widget.Id);
        if (existingPref == null)
        {
            existingPref = new UserPreference
            {
                Id = Guid.NewGuid(),
                UserId = userId,
                RoleId = DatabaseSeeder.StudentRoleId,
                WidgetId = widget.Id,
                ImplicitScore = 4.0,
                ExplicitScore = 1.0,
                PreferenceScore = 0.65,
                ViewCount = 3,
                MeaningfulInteractionCount = 2,
                LastInteractedAt = fixedLastInteracted,
                UpdatedAt = fixedLastInteracted
            };
            _db.UserPreferences.Add(existingPref);
        }
        else
        {
            existingPref.ImplicitScore = 4.0;
            existingPref.ExplicitScore = 1.0;
            existingPref.PreferenceScore = 0.65;
            existingPref.LastInteractedAt = fixedLastInteracted;
        }
        await _db.SaveChangesAsync();

        // 1. LIKE while frozen
        var likeRes = await _client.SendAsync(AuthRequest(HttpMethod.Post, "/api/preferences/feedback", token, new
        {
            widgetCode,
            feedback = "LIKE"
        }));
        Assert.Equal(HttpStatusCode.OK, likeRes.StatusCode);
        var likeJson = await likeRes.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(likeJson.GetProperty("profileFrozen").GetBoolean());

        // 2. DISLIKE while frozen (different rating so not deduped)
        var dislikeRes = await _client.SendAsync(AuthRequest(HttpMethod.Post, "/api/preferences/feedback", token, new
        {
            widgetCode,
            feedback = "DISLIKE"
        }));
        Assert.Equal(HttpStatusCode.OK, dislikeRes.StatusCode);
        var dislikeJson = await dislikeRes.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(dislikeJson.GetProperty("profileFrozen").GetBoolean());

        // Verify WidgetFeedbacks rows were STILL logged with SessionId & DashboardCondition = D2_ON
        var wfRows = await _db.WidgetFeedbacks.AsNoTracking()
            .Where(f => f.UserId == userId && f.WidgetId == widget.Id)
            .ToListAsync();
        Assert.Equal(2, wfRows.Count);
        Assert.All(wfRows, r =>
        {
            Assert.Equal(sessionId, r.SessionId);
            Assert.Equal(ExperimentConditions.D2On, r.DashboardCondition);
        });

        // 3. ACCEPT recommendation while frozen
        var acceptRes = await _client.SendAsync(AuthRequest(
            HttpMethod.Post, $"/api/recommendations/{recId}/accept", token, new { algorithm = "A3" }));
        Assert.Equal(HttpStatusCode.OK, acceptRes.StatusCode);

        // 4. UNDO recommendation while frozen
        var undoRes = await _client.SendAsync(AuthRequest(
            HttpMethod.Post, $"/api/recommendations/{recId}/undo", token));
        Assert.Equal(HttpStatusCode.OK, undoRes.StatusCode);

        // 5. REJECT recommendation while frozen
        var rejectRes = await _client.SendAsync(AuthRequest(
            HttpMethod.Post, $"/api/recommendations/{recId}/reject", token, new { reason = "Frozen eval reject" }));
        Assert.Equal(HttpStatusCode.OK, rejectRes.StatusCode);

        // Final proof: UserPreferences remained 100% invariant across all 5 actions!
        var prefAfter = await _db.UserPreferences.AsNoTracking()
            .SingleAsync(p => p.UserId == userId && p.RoleId == DatabaseSeeder.StudentRoleId && p.WidgetId == widget.Id);

        Assert.Equal(4.0, prefAfter.ImplicitScore, precision: 6);
        Assert.Equal(1.0, prefAfter.ExplicitScore!.Value, precision: 6);
        Assert.Equal(0.65, prefAfter.PreferenceScore, precision: 6);
        Assert.Equal(fixedLastInteracted, prefAfter.LastInteractedAt);
    }

    // =========================================================================
    // PP-02 (GAP-P1-04): D0 and D1 block Preview/Accept/Reject/Undo and
    // SubmitFeedback (even without dashboardMode in request body) with HTTP 409.
    // =========================================================================
    [Theory]
    [InlineData("D0")]
    [InlineData("D1")]
    public async Task PP_02_D0AndD1_BlockAdaptiveEndpointsAndWidgetFeedback_ServerSide409(string blockedCondition)
    {
        var (userId, token, _, _) = await CreateAndLoginTestUserAsync(
            DatabaseSeeder.StudentRoleId, RoleCodes.Student, $"pp02_{blockedCondition.ToLowerInvariant()}");

        // Create a valid recommendation BEFORE entering D0/D1 so accept/reject/undo hit the condition guard, not 404
        var seedRecRes = await _client!.SendAsync(AuthRequest(HttpMethod.Get, "/api/recommendations?refresh=true", token));
        Assert.Equal(HttpStatusCode.OK, seedRecRes.StatusCode);
        var seedRecJson = await seedRecRes.Content.ReadFromJsonAsync<JsonElement>();
        string recId = seedRecJson.GetProperty("recommendations")[0].GetProperty("recommendationId").GetString()!;
        string widgetCode = seedRecJson.GetProperty("recommendations")[0].GetProperty("widgetCode").GetString()!;

        await ProvisionSessionAsync(
            userId,
            DatabaseSeeder.StudentRoleId,
            $"PP02{blockedCondition}",
            "D0->D1->D2_OFF->D2_ON",
            blockedCondition);

        var previewRes = await _client.SendAsync(AuthRequest(HttpMethod.Post, "/api/recommendations/preview", token, new { algorithm = "A3" }));
        Assert.Equal(HttpStatusCode.Conflict, previewRes.StatusCode);

        var acceptRes = await _client.SendAsync(AuthRequest(HttpMethod.Post, $"/api/recommendations/{recId}/accept", token, new { algorithm = "A3" }));
        Assert.Equal(HttpStatusCode.Conflict, acceptRes.StatusCode);

        var rejectRes = await _client.SendAsync(AuthRequest(HttpMethod.Post, $"/api/recommendations/{recId}/reject", token, new { reason = "blocked" }));
        Assert.Equal(HttpStatusCode.Conflict, rejectRes.StatusCode);

        var undoRes = await _client.SendAsync(AuthRequest(HttpMethod.Post, $"/api/recommendations/{recId}/undo", token));
        Assert.Equal(HttpStatusCode.Conflict, undoRes.StatusCode);

        // Intentionally OMIT dashboardMode from payload — server must enforce active session condition!
        var feedbackRes = await _client.SendAsync(AuthRequest(HttpMethod.Post, "/api/preferences/feedback", token, new
        {
            widgetCode,
            feedback = "LIKE"
        }));
        Assert.Equal(HttpStatusCode.Conflict, feedbackRes.StatusCode);
    }

    // =========================================================================
    // PP-03 (GAP-P1-01, GAP-P1-02): SessionId & DashboardCondition persisted on
    // all 4 telemetry tables; 2-second WidgetFeedback retry dedup; D2_OFF vs
    // D2_ON recommendation batches never bleed across condition transition.
    // =========================================================================
    [Fact]
    public async Task PP_03_SessionIdAndDashboardConditionLinkage_WidgetFeedbackDedup_AndD2OffOnBatchSeparation()
    {
        var (userId, token, _, _) = await CreateAndLoginTestUserAsync(
            DatabaseSeeder.StudentRoleId, RoleCodes.Student, "pp03_stu");

        var (sessionId, _) = await ProvisionSessionAsync(
            userId,
            DatabaseSeeder.StudentRoleId,
            "PP03",
            "D0->D1->D2_OFF->D2_ON",
            ExperimentConditions.D2Off,
            d2Stage: ExperimentD2Stages.Learning,
            isProfileFrozen: false);

        // 1. D2_OFF recommendations batch
        var offRecRes = await _client!.SendAsync(AuthRequest(HttpMethod.Get, "/api/recommendations?refresh=true", token));
        Assert.Equal(HttpStatusCode.OK, offRecRes.StatusCode);
        var offRecJson = await offRecRes.Content.ReadFromJsonAsync<JsonElement>();
        string offBatchId = offRecJson.GetProperty("batchId").GetString()!;
        string offRecId = offRecJson.GetProperty("recommendations")[0].GetProperty("recommendationId").GetString()!;
        string widgetCode = offRecJson.GetProperty("recommendations")[0].GetProperty("widgetCode").GetString()!;

        var offRecRows = await _db!.Recommendations.AsNoTracking()
            .Where(r => r.BatchId == Guid.Parse(offBatchId))
            .ToListAsync();
        Assert.NotEmpty(offRecRows);
        Assert.All(offRecRows, r =>
        {
            Assert.Equal(sessionId, r.ExperimentSessionId);
            Assert.Equal(ExperimentConditions.D2Off, r.DashboardCondition);
        });

        // 2. RejectRecommendation links BOTH SessionId & DashboardCondition = D2_OFF
        var rejRes = await _client.SendAsync(AuthRequest(
            HttpMethod.Post, $"/api/recommendations/{offRecId}/reject", token, new { reason = "Not useful in D2_OFF" }));
        Assert.Equal(HttpStatusCode.OK, rejRes.StatusCode);

        var rejFb = await _db.RecommendationFeedbacks.AsNoTracking()
            .SingleAsync(f => f.RecommendationId == Guid.Parse(offRecId));
        Assert.Equal(sessionId, rejFb.SessionId);
        Assert.Equal(ExperimentConditions.D2Off, rejFb.DashboardCondition);
        Assert.Equal(RecommendationFeedbackActions.Rejected, rejFb.FeedbackAction);

        // 3. SubmitFeedback rapid retry dedup (< 2 seconds) + SessionId/DashboardCondition linkage
        var fb1 = await _client.SendAsync(AuthRequest(HttpMethod.Post, "/api/preferences/feedback", token, new
        {
            widgetCode,
            feedback = "LIKE"
        }));
        Assert.Equal(HttpStatusCode.OK, fb1.StatusCode);
        var fb1Json = await fb1.Content.ReadFromJsonAsync<JsonElement>();
        Assert.False(fb1Json.GetProperty("duplicateSkipped").GetBoolean());
        double explicitAfterFirst = fb1Json.GetProperty("explicitScore").GetDouble();

        var fb2 = await _client.SendAsync(AuthRequest(HttpMethod.Post, "/api/preferences/feedback", token, new
        {
            widgetCode,
            feedback = "LIKE"
        }));
        Assert.Equal(HttpStatusCode.OK, fb2.StatusCode);
        var fb2Json = await fb2.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(fb2Json.GetProperty("duplicateSkipped").GetBoolean());
        Assert.Equal(explicitAfterFirst, fb2Json.GetProperty("explicitScore").GetDouble(), precision: 6);

        var wfRowsOff = await _db.WidgetFeedbacks.AsNoTracking()
            .Where(f => f.UserId == userId)
            .ToListAsync();
        Assert.Single(wfRowsOff);
        Assert.Equal(sessionId, wfRowsOff[0].SessionId);
        Assert.Equal(ExperimentConditions.D2Off, wfRowsOff[0].DashboardCondition);

        // 4. UserInteraction links DashboardCondition = D2_OFF
        var interOff = await _client.SendAsync(AuthRequest(HttpMethod.Post, "/api/interactions", token, new
        {
            widgetCode,
            actionType = "CLICK",
            sessionId = Guid.NewGuid().ToString(),
            clientSequence = 1,
            dashboardMode = "D2",
            occurredAt = DateTimeOffset.UtcNow.ToString("o")
        }));
        Assert.Equal(HttpStatusCode.OK, interOff.StatusCode);

        var offInterRow = await _db.UserInteractions.AsNoTracking()
            .Where(i => i.UserId == userId && i.ExperimentSessionId == sessionId)
            .OrderByDescending(i => i.ReceivedAt)
            .FirstAsync();
        Assert.Equal(ExperimentConditions.D2Off, offInterRow.DashboardCondition);

        // 5. Transition session to D2_ON — GET /api/recommendations (WITHOUT refresh=true) MUST generate
        //    a fresh D2_ON batch rather than reusing the pending D2_OFF batch!
        var trackedSession = await _db.ExperimentSessions.FirstAsync(s => s.Id == sessionId);
        trackedSession.CurrentCondition = ExperimentConditions.D2On;
        trackedSession.ShowExplanations = true;
        await _db.SaveChangesAsync();

        var onRecRes = await _client.SendAsync(AuthRequest(HttpMethod.Get, "/api/recommendations", token));
        Assert.Equal(HttpStatusCode.OK, onRecRes.StatusCode);
        var onRecJson = await onRecRes.Content.ReadFromJsonAsync<JsonElement>();
        string onBatchId = onRecJson.GetProperty("batchId").GetString()!;
        Assert.NotEqual(offBatchId, onBatchId);

        var onRecRows = await _db.Recommendations.AsNoTracking()
            .Where(r => r.BatchId == Guid.Parse(onBatchId))
            .ToListAsync();
        Assert.NotEmpty(onRecRows);
        Assert.All(onRecRows, r =>
        {
            Assert.Equal(sessionId, r.ExperimentSessionId);
            Assert.Equal(ExperimentConditions.D2On, r.DashboardCondition);
        });

        var interOn = await _client.SendAsync(AuthRequest(HttpMethod.Post, "/api/interactions", token, new
        {
            widgetCode,
            actionType = "CLICK",
            sessionId = Guid.NewGuid().ToString(),
            clientSequence = 2,
            dashboardMode = "D2",
            occurredAt = DateTimeOffset.UtcNow.ToString("o")
        }));
        Assert.Equal(HttpStatusCode.OK, interOn.StatusCode);

        var onInterRow = await _db.UserInteractions.AsNoTracking()
            .Where(i => i.UserId == userId && i.ExperimentSessionId == sessionId && i.DashboardCondition == ExperimentConditions.D2On)
            .FirstOrDefaultAsync();
        Assert.NotNull(onInterRow);
    }

    // =========================================================================
    // PP-04 (GAP-P1-03): POST /api/dashboard/layout/undo synchronizes
    // AI_ADAPTATION layouts (reverts Recommendation.Status=PENDING, sets
    // FeedbackAction=UNDO preserving previousAction, reverses ExplicitScore
    // ONLY when !IsProfileFrozen) while keeping USER_MANUAL undo separate.
    // =========================================================================
    [Fact]
    public async Task PP_04_DashboardLayoutUndo_SyncsAiAdaptationVsUserManual_PreservesPreviousAction_AndRespectsFreeze()
    {
        var (userId, token, _, _) = await CreateAndLoginTestUserAsync(
            DatabaseSeeder.StudentRoleId, RoleCodes.Student, "pp04_stu");

        var (sessionId, _) = await ProvisionSessionAsync(
            userId,
            DatabaseSeeder.StudentRoleId,
            "PP04",
            "D0->D1->D2_OFF->D2_ON",
            ExperimentConditions.D2On,
            d2Stage: ExperimentD2Stages.Learning,
            isProfileFrozen: false);

        // Initialize baseline D2 layout v1
        var initLayoutRes = await _client!.SendAsync(AuthRequest(HttpMethod.Get, "/api/dashboard/layout?mode=D2", token));
        Assert.Equal(HttpStatusCode.OK, initLayoutRes.StatusCode);

        // Generate recommendations and pick #1
        var recRes = await _client.SendAsync(AuthRequest(HttpMethod.Get, "/api/recommendations?refresh=true", token));
        Assert.Equal(HttpStatusCode.OK, recRes.StatusCode);
        var recItems = (await recRes.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("recommendations");
        Guid rec1Id = Guid.Parse(recItems[0].GetProperty("recommendationId").GetString()!);
        string rec1WidgetCode = recItems[0].GetProperty("widgetCode").GetString()!;
        var rec1Widget = await _db!.Widgets.AsNoTracking().SingleAsync(w => w.Code == rec1WidgetCode);

        // Part A: Unfrozen LEARNING — Accept -> Dashboard Layout Undo reverts recommendation & ExplicitScore
        var acc1Res = await _client.SendAsync(AuthRequest(
            HttpMethod.Post, $"/api/recommendations/{rec1Id}/accept", token, new { algorithm = "A3" }));
        Assert.Equal(HttpStatusCode.OK, acc1Res.StatusCode);

        var prefAfterAccept1 = await _db.UserPreferences.AsNoTracking()
            .SingleAsync(p => p.UserId == userId && p.RoleId == DatabaseSeeder.StudentRoleId && p.WidgetId == rec1Widget.Id);
        Assert.True(prefAfterAccept1.ExplicitScore >= 1.5 - 1e-6);

        var undoAiRes = await _client.SendAsync(AuthRequest(HttpMethod.Post, "/api/dashboard/layout/undo?mode=D2", token));
        Assert.Equal(HttpStatusCode.OK, undoAiRes.StatusCode);
        var undoAiJson = await undoAiRes.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(LayoutTriggerSources.AiAdaptation, undoAiJson.GetProperty("undoneTriggerSource").GetString());
        Assert.Equal(rec1Id.ToString(), undoAiJson.GetProperty("undoneRecommendationId").GetString());
        Assert.Equal(RecommendationFeedbackActions.Accepted, undoAiJson.GetProperty("previousDecisionAction").GetString());
        Assert.False(undoAiJson.GetProperty("profileFrozen").GetBoolean());

        var rec1AfterUndo = await _db.Recommendations.AsNoTracking().SingleAsync(r => r.Id == rec1Id);
        Assert.Equal(RecommendationStatuses.Pending, rec1AfterUndo.Status);
        Assert.Null(rec1AfterUndo.RespondedAt);

        var fb1AfterUndo = await _db.RecommendationFeedbacks.AsNoTracking().SingleAsync(f => f.RecommendationId == rec1Id);
        Assert.Equal(RecommendationFeedbackActions.Undo, fb1AfterUndo.FeedbackAction);
        Assert.Equal(ExperimentConditions.D2On, fb1AfterUndo.DashboardCondition);
        Assert.NotNull(fb1AfterUndo.Comment);
        Assert.Contains("\"previousAction\":\"ACCEPTED\"", fb1AfterUndo.Comment);

        var prefAfterUndo1 = await _db.UserPreferences.AsNoTracking()
            .SingleAsync(p => p.UserId == userId && p.RoleId == DatabaseSeeder.StudentRoleId && p.WidgetId == rec1Widget.Id);
        Assert.Equal(prefAfterAccept1.ExplicitScore!.Value - 1.5, prefAfterUndo1.ExplicitScore!.Value, precision: 6);

        // Part B: USER_MANUAL layout undo MUST NOT undo an earlier AI_ADAPTATION recommendation
        var acc1Again = await _client.SendAsync(AuthRequest(
            HttpMethod.Post, $"/api/recommendations/{rec1Id}/accept", token, new { algorithm = "A3" }));
        Assert.Equal(HttpStatusCode.OK, acc1Again.StatusCode);
        var acc1Layout = (await acc1Again.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("layout");
        var manualItems = acc1Layout.GetProperty("items").EnumerateArray().Select(it => new
        {
            widgetId = it.GetProperty("widgetId").GetString(),
            widgetCode = it.GetProperty("widgetCode").GetString(),
            posX = it.GetProperty("posX").GetInt32(),
            posY = it.GetProperty("posY").GetInt32(),
            width = it.GetProperty("width").GetInt32(),
            height = it.GetProperty("height").GetInt32(),
            isPinned = it.GetProperty("isPinned").GetBoolean(),
            isVisible = it.GetProperty("isVisible").GetBoolean(),
            displayOrder = it.GetProperty("displayOrder").GetInt32()
        }).ToList();

        var saveManualRes = await _client.SendAsync(AuthRequest(HttpMethod.Put, "/api/dashboard/layout", token, new
        {
            mode = "D2",
            items = manualItems
        }));
        Assert.Equal(HttpStatusCode.OK, saveManualRes.StatusCode);

        var undoManualRes = await _client.SendAsync(AuthRequest(HttpMethod.Post, "/api/dashboard/layout/undo?mode=D2", token));
        Assert.Equal(HttpStatusCode.OK, undoManualRes.StatusCode);
        var undoManualJson = await undoManualRes.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(LayoutTriggerSources.UserManual, undoManualJson.GetProperty("undoneTriggerSource").GetString());
        Assert.Equal(JsonValueKind.Null, undoManualJson.GetProperty("undoneRecommendationId").ValueKind);

        // Recommendation #1 must STILL be ACCEPTED because only USER_MANUAL layout was undone!
        var rec1StillAccepted = await _db.Recommendations.AsNoTracking().SingleAsync(r => r.Id == rec1Id);
        Assert.Equal(RecommendationStatuses.Accepted, rec1StillAccepted.Status);

        // Part C: Frozen EVALUATION — AI_ADAPTATION layout undo reverts recommendation status WITHOUT mutating ExplicitScore
        var sess = await _db.ExperimentSessions.FirstAsync(s => s.Id == sessionId);
        sess.D2Stage = ExperimentD2Stages.Evaluation;
        sess.IsProfileFrozen = true;
        sess.ProfileFrozenAt = DateTimeOffset.UtcNow;
        await _db.SaveChangesAsync();

        var prefFrozenBefore = await _db.UserPreferences.AsNoTracking()
            .SingleAsync(p => p.UserId == userId && p.RoleId == DatabaseSeeder.StudentRoleId && p.WidgetId == rec1Widget.Id);

        var undoFrozenAiRes = await _client.SendAsync(AuthRequest(HttpMethod.Post, "/api/dashboard/layout/undo?mode=D2", token));
        Assert.Equal(HttpStatusCode.OK, undoFrozenAiRes.StatusCode);
        var undoFrozenAiJson = await undoFrozenAiRes.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(LayoutTriggerSources.AiAdaptation, undoFrozenAiJson.GetProperty("undoneTriggerSource").GetString());
        Assert.True(undoFrozenAiJson.GetProperty("profileFrozen").GetBoolean());

        var rec1RevertedFrozen = await _db.Recommendations.AsNoTracking().SingleAsync(r => r.Id == rec1Id);
        Assert.Equal(RecommendationStatuses.Pending, rec1RevertedFrozen.Status);

        var prefFrozenAfter = await _db.UserPreferences.AsNoTracking()
            .SingleAsync(p => p.UserId == userId && p.RoleId == DatabaseSeeder.StudentRoleId && p.WidgetId == rec1Widget.Id);
        Assert.Equal(prefFrozenBefore.ExplicitScore!.Value, prefFrozenAfter.ExplicitScore!.Value, precision: 6);
        Assert.Equal(prefFrozenBefore.PreferenceScore, prefFrozenAfter.PreferenceScore, precision: 6);
    }

    // =========================================================================
    // PP-05 (GAP-P1-05): D2_OFF redacts reason, score, component scores,
    // matchPercentage, and preview changes[].summary while D2_ON exposes full
    // explanation details and DB always retains exact unredacted scores.
    // =========================================================================
    [Fact]
    public async Task PP_05_D2OffRedactsScoreMatchAndPreviewSummary_WhileD2OnShowsFullValuesAndDbPreservesData()
    {
        var (userId, token, _, _) = await CreateAndLoginTestUserAsync(
            DatabaseSeeder.StudentRoleId, RoleCodes.Student, "pp05_stu");

        var (sessionId, _) = await ProvisionSessionAsync(
            userId,
            DatabaseSeeder.StudentRoleId,
            "PP05",
            "D0->D1->D2_OFF->D2_ON",
            ExperimentConditions.D2Off);

        // Phase 1.5 Cold-Start Rule: seed >= 2 meaningful interactions so the engine
        // may generate a batch for the D2_ON feed later in this test (fresh users stay on D1 baseline).
        var seedWidgetCode = await (from p in _db!.WidgetRolePermissions
                                    join w in _db.Widgets on p.WidgetId equals w.Id
                                    where p.RoleId == DatabaseSeeder.StudentRoleId && p.IsAllowed && w.Status == WidgetStatuses.Active
                                    orderby p.RolePriorityOrder
                                    select w.Code).FirstAsync();
        for (int seq = 1; seq <= 2; seq++)
        {
            var seedRes = await _client!.SendAsync(AuthRequest(HttpMethod.Post, "/api/interactions", token, new
            {
                widgetCode = seedWidgetCode,
                actionType = "CLICK",
                sessionId = Guid.NewGuid().ToString(),
                clientSequence = seq,
                dashboardMode = "D2",
                occurredAt = DateTimeOffset.UtcNow.ToString("o")
            }));
            Assert.Equal(HttpStatusCode.OK, seedRes.StatusCode);
        }

        // 1. D2_OFF feed redaction
        var offFeedRes = await _client!.SendAsync(AuthRequest(HttpMethod.Get, "/api/recommendations?refresh=true", token));
        Assert.Equal(HttpStatusCode.OK, offFeedRes.StatusCode);
        var offFeedJson = await offFeedRes.Content.ReadFromJsonAsync<JsonElement>();
        Assert.False(offFeedJson.GetProperty("showExplanations").GetBoolean());
        var offItems = offFeedJson.GetProperty("recommendations").EnumerateArray().ToList();
        Assert.NotEmpty(offItems);
        foreach (var item in offItems)
        {
            Assert.Equal(JsonValueKind.Null, item.GetProperty("reason").ValueKind);
            Assert.Equal(JsonValueKind.Null, item.GetProperty("score").ValueKind);
            Assert.Equal(JsonValueKind.Null, item.GetProperty("roleScore").ValueKind);
            Assert.Equal(JsonValueKind.Null, item.GetProperty("implicitScore").ValueKind);
            Assert.Equal(JsonValueKind.Null, item.GetProperty("explicitScore").ValueKind);
            Assert.Equal(JsonValueKind.Null, item.GetProperty("matchPercentage").ValueKind);
        }

        // DB still preserves exact unredacted Score & RecommendationReason
        var dbRecsOff = await _db!.Recommendations.AsNoTracking()
            .Where(r => r.ExperimentSessionId == sessionId && r.DashboardCondition == ExperimentConditions.D2Off)
            .ToListAsync();
        Assert.NotEmpty(dbRecsOff);
        Assert.All(dbRecsOff, r =>
        {
            Assert.True(r.Score >= 0.0 && r.Score <= 1.0);
            Assert.False(string.IsNullOrWhiteSpace(r.RecommendationReason));
        });

        // 2. D2_OFF history redaction
        var offHistRes = await _client.SendAsync(AuthRequest(HttpMethod.Get, "/api/recommendations/history?limit=5", token));
        Assert.Equal(HttpStatusCode.OK, offHistRes.StatusCode);
        var offHistJson = await offHistRes.Content.ReadFromJsonAsync<JsonElement>();
        var histItems = offHistJson.GetProperty("items").EnumerateArray().ToList();
        Assert.NotEmpty(histItems);
        foreach (var h in histItems)
        {
            Assert.Equal(JsonValueKind.Null, h.GetProperty("reason").ValueKind);
            Assert.Equal(JsonValueKind.Null, h.GetProperty("score").ValueKind);
        }

        // 3. D2_OFF preview neutralizes changes[].summary and redacts changes[].score
        var offPrevRes = await _client.SendAsync(AuthRequest(HttpMethod.Post, "/api/recommendations/preview", token, new { algorithm = "A3" }));
        Assert.Equal(HttpStatusCode.OK, offPrevRes.StatusCode);
        var offPrevJson = await offPrevRes.Content.ReadFromJsonAsync<JsonElement>();
        Assert.False(offPrevJson.GetProperty("showExplanations").GetBoolean());
        var offChanges = offPrevJson.GetProperty("changes").EnumerateArray().ToList();
        Assert.NotEmpty(offChanges);
        foreach (var ch in offChanges)
        {
            Assert.Equal(JsonValueKind.Null, ch.GetProperty("score").ValueKind);
            string summary = ch.GetProperty("summary").GetString() ?? string.Empty;
            Assert.DoesNotContain("S=", summary);
            Assert.DoesNotContain("A3", summary);
            Assert.DoesNotContain("Rank #", summary);
        }

        // 4. Transition to D2_ON -> full values & explanations visible again
        var sess = await _db.ExperimentSessions.FirstAsync(s => s.Id == sessionId);
        sess.CurrentCondition = ExperimentConditions.D2On;
        sess.ShowExplanations = true;
        await _db.SaveChangesAsync();

        var onFeedRes = await _client.SendAsync(AuthRequest(HttpMethod.Get, "/api/recommendations", token));
        Assert.Equal(HttpStatusCode.OK, onFeedRes.StatusCode);
        var onFeedJson = await onFeedRes.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(onFeedJson.GetProperty("showExplanations").GetBoolean());
        var onItems = onFeedJson.GetProperty("recommendations").EnumerateArray().ToList();
        Assert.NotEmpty(onItems);
        foreach (var item in onItems)
        {
            Assert.Equal(JsonValueKind.String, item.GetProperty("reason").ValueKind);
            Assert.False(string.IsNullOrWhiteSpace(item.GetProperty("reason").GetString()));
            Assert.Equal(JsonValueKind.Number, item.GetProperty("score").ValueKind);
            int matchPct = item.GetProperty("matchPercentage").GetInt32();
            // Phase 1.5 Honest MatchPercentage: no artificial 50% floor — value mirrors Score*100.
            Assert.InRange(matchPct, 0, 99);
        }

        var onPrevRes = await _client.SendAsync(AuthRequest(HttpMethod.Post, "/api/recommendations/preview", token, new { algorithm = "A3" }));
        Assert.Equal(HttpStatusCode.OK, onPrevRes.StatusCode);
        var onPrevJson = await onPrevRes.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(onPrevJson.GetProperty("showExplanations").GetBoolean());
        Assert.All(onPrevJson.GetProperty("changes").EnumerateArray(),
            ch => Assert.Equal(JsonValueKind.Number, ch.GetProperty("score").ValueKind));
    }

    // =========================================================================
    // PP-06 (GAP-P1-06): Telemetry & Ranking Hygiene:
    //  (1) SubmitFeedback does NOT overwrite LastInteractedAt
    //  (2) Unpin (isPinned:false / UNPIN_WIDGET) does NOT inflate ImplicitScore
    //  (3) ExperimentResult.InteractionCount excludes meta-UI & container VIEW
    //  (4) ExperimentResult.RecommendationAcceptedCount is condition-scoped
    //  (5) Preview fallback layout creates IsPinned=false for all widgets
    // =========================================================================
    [Fact]
    public async Task PP_06_TelemetryHygiene_LastInteractedAt_Unpin_InteractionCount_AcceptedCount_FallbackPin()
    {
        var adminInfo = await CreateAndLoginTestUserAsync(DatabaseSeeder.AdminRoleId, RoleCodes.Admin, "pp06_adm");
        var (userId, token, _, _) = await CreateAndLoginTestUserAsync(
            DatabaseSeeder.StudentRoleId, RoleCodes.Student, "pp06_stu");

        // Provision academic data so STU-T1 validation succeeds
        var provRes = await _client!.SendAsync(AuthRequest(HttpMethod.Post, "/api/experiments/admin/provision-participant-data", adminInfo.Token, new
        {
            userId = userId.ToString()
        }));
        Assert.Equal(HttpStatusCode.OK, provRes.StatusCode);

        var (sessionId, _) = await ProvisionSessionAsync(
            userId,
            DatabaseSeeder.StudentRoleId,
            "PP06",
            "D0->D1->D2_OFF->D2_ON",
            ExperimentConditions.D2Off,
            d2Stage: ExperimentD2Stages.Learning,
            isProfileFrozen: false);

        // (5) Preview on a fresh user with NO saved D2 layout -> fallback currentLayout has IsPinned=false everywhere
        var previewRes = await _client.SendAsync(AuthRequest(HttpMethod.Post, "/api/recommendations/preview", token, new { algorithm = "A3" }));
        Assert.Equal(HttpStatusCode.OK, previewRes.StatusCode);
        var previewJson = await previewRes.Content.ReadFromJsonAsync<JsonElement>();
        var currentLayoutItems = previewJson.GetProperty("currentLayout").GetProperty("items").EnumerateArray().ToList();
        Assert.NotEmpty(currentLayoutItems);
        Assert.All(currentLayoutItems, it => Assert.False(it.GetProperty("isPinned").GetBoolean()));

        string targetWidgetCode = currentLayoutItems[0].GetProperty("widgetCode").GetString()!;
        var targetWidget = await _db!.Widgets.AsNoTracking().SingleAsync(w => w.Code == targetWidgetCode);

        // (1) SubmitFeedback must NOT overwrite LastInteractedAt
        var historicalTime = new DateTimeOffset(2026, 11, 15, 9, 30, 0, TimeSpan.Zero);
        _db.UserPreferences.Add(new UserPreference
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            RoleId = DatabaseSeeder.StudentRoleId,
            WidgetId = targetWidget.Id,
            ImplicitScore = 2.0,
            ExplicitScore = null,
            PreferenceScore = 0.5,
            ViewCount = 1,
            MeaningfulInteractionCount = 1,
            LastInteractedAt = historicalTime,
            UpdatedAt = historicalTime
        });
        await _db.SaveChangesAsync();

        var likeRes = await _client.SendAsync(AuthRequest(HttpMethod.Post, "/api/preferences/feedback", token, new
        {
            widgetCode = targetWidgetCode,
            feedback = "LIKE"
        }));
        Assert.Equal(HttpStatusCode.OK, likeRes.StatusCode);

        var prefAfterLike = await _db.UserPreferences.AsNoTracking()
            .SingleAsync(p => p.UserId == userId && p.RoleId == DatabaseSeeder.StudentRoleId && p.WidgetId == targetWidget.Id);
        Assert.Equal(3.0, prefAfterLike.ExplicitScore!.Value, precision: 6);
        Assert.Equal(historicalTime, prefAfterLike.LastInteractedAt); // Preserved!

        // (2) Unpin logged as CLICK (both with explicit UNPIN_WIDGET & legacy {"isPinned":false}) MUST NOT add +1.0 ImplicitScore
        var unpin1 = await _client.SendAsync(AuthRequest(HttpMethod.Post, "/api/interactions", token, new
        {
            widgetCode = targetWidgetCode,
            actionType = "CLICK",
            sessionId = Guid.NewGuid().ToString(),
            clientSequence = 10,
            dashboardMode = "D2",
            occurredAt = DateTimeOffset.UtcNow.ToString("o"),
            metadata = new { action = "UNPIN_WIDGET", isPinned = false, isMetaAction = true }
        }));
        Assert.Equal(HttpStatusCode.OK, unpin1.StatusCode);

        var unpin2 = await _client.SendAsync(AuthRequest(HttpMethod.Post, "/api/interactions", token, new
        {
            widgetCode = targetWidgetCode,
            actionType = "CLICK",
            sessionId = Guid.NewGuid().ToString(),
            clientSequence = 11,
            dashboardMode = "D2",
            occurredAt = DateTimeOffset.UtcNow.ToString("o"),
            metadata = new { isPinned = false }
        }));
        Assert.Equal(HttpStatusCode.OK, unpin2.StatusCode);

        var prefAfterUnpin = await _db.UserPreferences.AsNoTracking()
            .SingleAsync(p => p.UserId == userId && p.RoleId == DatabaseSeeder.StudentRoleId && p.WidgetId == targetWidget.Id);
        Assert.Equal(2.0, prefAfterUnpin.ImplicitScore, precision: 6);
        Assert.Equal(1, prefAfterUnpin.MeaningfulInteractionCount);

        // (3) & (4) Freeze D2 -> StartTask STU-T1 -> log 2 real interactions + 4 meta/container events
        //           + accept 1 recommendation in D2_OFF -> submit STU-T1
        var freezeRes = await _client.SendAsync(AuthRequest(HttpMethod.Post, $"/api/experiments/sessions/{sessionId}/d2-stage/freeze", token));
        Assert.Equal(HttpStatusCode.OK, freezeRes.StatusCode);

        var taskEntity = await _db.ExperimentTasks.AsNoTracking()
            .SingleAsync(t => t.TaskCode == "STU-T1" && t.RoleId == DatabaseSeeder.StudentRoleId);

        var startOffRes = await _client.SendAsync(AuthRequest(
            HttpMethod.Post, $"/api/experiments/sessions/{sessionId}/tasks/STU-T1/start", token,
            new { dashboardCondition = ExperimentConditions.D2Off }));
        Assert.Equal(HttpStatusCode.OK, startOffRes.StatusCode);

        var clientSess = Guid.NewGuid().ToString();
        // 2 genuine widget interactions
        for (int seq = 1; seq <= 2; seq++)
        {
            var r = await _client.SendAsync(AuthRequest(HttpMethod.Post, "/api/interactions", token, new
            {
                widgetCode = targetWidgetCode,
                actionType = "CLICK",
                sessionId = clientSess,
                clientSequence = seq,
                dashboardMode = "D2",
                experimentTaskId = taskEntity.Id.ToString(),
                occurredAt = DateTimeOffset.UtcNow.ToString("o")
            }));
            Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        }
        // 4 meta/container interactions (MUST all be excluded from InteractionCount)
        var metaPayloads = new object[]
        {
            new { widgetCode = "DASHBOARD_CONTAINER", actionType = "VIEW", sessionId = clientSess, clientSequence = 3, dashboardMode = "D2", experimentTaskId = taskEntity.Id.ToString(), occurredAt = DateTimeOffset.UtcNow.ToString("o"), metadata = new { note = "Auto view", isMetaAction = true } },
            new { widgetCode = targetWidgetCode, actionType = "VIEW", sessionId = clientSess, clientSequence = 4, dashboardMode = "D2", experimentTaskId = taskEntity.Id.ToString(), occurredAt = DateTimeOffset.UtcNow.ToString("o"), metadata = new { action = "PREVIEW_RECOMMENDATION_LAYOUT", isMetaAction = true } },
            new { widgetCode = targetWidgetCode, actionType = "CLICK", sessionId = clientSess, clientSequence = 5, dashboardMode = "D2", experimentTaskId = taskEntity.Id.ToString(), occurredAt = DateTimeOffset.UtcNow.ToString("o"), metadata = new { action = "UNPIN_WIDGET", isPinned = false, isMetaAction = true } },
            new { widgetCode = targetWidgetCode, actionType = "CLICK", sessionId = clientSess, clientSequence = 6, dashboardMode = "D2", experimentTaskId = taskEntity.Id.ToString(), occurredAt = DateTimeOffset.UtcNow.ToString("o"), metadata = new { action = "EXPERIMENT_SURVEY_SUBMIT_P72", isMetaAction = true } }
        };
        foreach (var mp in metaPayloads)
        {
            var r = await _client.SendAsync(AuthRequest(HttpMethod.Post, "/api/interactions", token, mp));
            Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        }

        // Phase 1.5 Cold-Start Rule: the preview at step (5) no longer persists a batch for a
        // fresh user. Generate the D2_OFF session-linked batch explicitly (refresh bypasses reuse).
        var genOffRes = await _client!.SendAsync(AuthRequest(HttpMethod.Get, "/api/recommendations?refresh=true", token));
        Assert.Equal(HttpStatusCode.OK, genOffRes.StatusCode);

        // Accept 1 recommendation in D2_OFF
        var offRec = await _db.Recommendations.AsNoTracking()
            .Where(r => r.ExperimentSessionId == sessionId && r.DashboardCondition == ExperimentConditions.D2Off)
            .OrderBy(r => r.Rank)
            .FirstAsync();
        var accOffRes = await _client.SendAsync(AuthRequest(
            HttpMethod.Post, $"/api/recommendations/{offRec.Id}/accept", token, new { algorithm = "A3" }));
        Assert.Equal(HttpStatusCode.OK, accOffRes.StatusCode);

        var submitOffRes = await _client.SendAsync(AuthRequest(HttpMethod.Post, "/api/experiments/results", token, new
        {
            sessionId = sessionId.ToString(),
            taskCode = "STU-T1",
            dashboardCondition = ExperimentConditions.D2Off,
            durationMs = 1000,
            clickCount = 99,
            isCompleted = true,
            submittedAnswer = "IT004"
        }));
        Assert.Equal(HttpStatusCode.OK, submitOffRes.StatusCode);

        var offResultRow = await _db.ExperimentResults.AsNoTracking()
            .SingleAsync(r => r.ExperimentSessionId == sessionId && r.DashboardCondition == ExperimentConditions.D2Off && r.ExperimentTaskId == taskEntity.Id);
        Assert.Equal(2, offResultRow.InteractionCount);            // Strictly 2 genuine interactions (4 meta/container excluded!)
        Assert.Equal(1, offResultRow.RecommendationAcceptedCount); // 1 accept in D2_OFF

        // Move to D2_ON WITHOUT accepting any D2_ON recommendation -> RecommendationAcceptedCount MUST be 0!
        var trackedSess = await _db.ExperimentSessions.FirstAsync(s => s.Id == sessionId);
        trackedSess.CurrentCondition = ExperimentConditions.D2On;
        trackedSess.ShowExplanations = true;
        await _db.SaveChangesAsync();

        var startOnRes = await _client.SendAsync(AuthRequest(
            HttpMethod.Post, $"/api/experiments/sessions/{sessionId}/tasks/STU-T1/start", token,
            new { dashboardCondition = ExperimentConditions.D2On }));
        Assert.Equal(HttpStatusCode.OK, startOnRes.StatusCode);

        var submitOnRes = await _client.SendAsync(AuthRequest(HttpMethod.Post, "/api/experiments/results", token, new
        {
            sessionId = sessionId.ToString(),
            taskCode = "STU-T1",
            dashboardCondition = ExperimentConditions.D2On,
            durationMs = 1000,
            clickCount = 1,
            isCompleted = true,
            submittedAnswer = "IT004"
        }));
        Assert.Equal(HttpStatusCode.OK, submitOnRes.StatusCode);

        var onResultRow = await _db.ExperimentResults.AsNoTracking()
            .SingleAsync(r => r.ExperimentSessionId == sessionId && r.DashboardCondition == ExperimentConditions.D2On && r.ExperimentTaskId == taskEntity.Id);
        Assert.Equal(0, onResultRow.RecommendationAcceptedCount); // Strictly isolated from D2_OFF!
    }

    // =========================================================================
    // PP-07 (GAP-P0-06): M10 Export (JSON + CSV) joins per-condition
    // SUS/NASA-TLX/Trust & ShowExplanations accurately; excludes ABORTED,
    // IN_PROGRESS, ADMIN, demo by default with excludedSessionsSummary;
    // never leaks SessionId==null explanationFeedbacks.
    // =========================================================================
    [Fact]
    public async Task PP_07_M10Export_PerConditionSurveysAndShowExplanations_CohortExclusion_AndNoNullSessionLeak()
    {
        var leader = await CreateAndLoginTestUserAsync(DatabaseSeeder.LeadershipRoleId, RoleCodes.Leadership, "pp07_lead");
        var cleanStu = await CreateAndLoginTestUserAsync(DatabaseSeeder.StudentRoleId, RoleCodes.Student, "pp07_clean");
        var abortedStu = await CreateAndLoginTestUserAsync(DatabaseSeeder.StudentRoleId, RoleCodes.Student, "pp07_abort");
        var inProgStu = await CreateAndLoginTestUserAsync(DatabaseSeeder.StudentRoleId, RoleCodes.Student, "pp07_inprog");
        var adminUser = await CreateAndLoginTestUserAsync(DatabaseSeeder.AdminRoleId, RoleCodes.Admin, "pp07_admin");
        var demoStu = await CreateAndLoginTestUserAsync(DatabaseSeeder.StudentRoleId, RoleCodes.Student, "pp07_demo", isDemoAccount: true);

        var task = await _db!.ExperimentTasks.AsNoTracking()
            .FirstAsync(t => t.RoleId == DatabaseSeeder.StudentRoleId && t.TaskCode == "STU-T1");
        var widget = await _db.Widgets.AsNoTracking().FirstAsync(w => w.Code == "W15");
        var now = DateTimeOffset.UtcNow;

        // 1. Clean COMPLETED session with 4 distinct conditions + 4 distinct survey scores
        var (sClean, pClean) = await ProvisionSessionAsync(
            cleanStu.UserId, DatabaseSeeder.StudentRoleId, "PP07CLN",
            "D0->D1->D2_OFF->D2_ON", ExperimentConditions.D2On,
            phase: ExperimentPhases.Pilot, status: ExperimentSessionStatuses.Completed,
            d2Stage: ExperimentD2Stages.Evaluation, isProfileFrozen: true);

        // Deliberately set session-level summary scores to D2_ON values (90/20/4.8) to prove M10
        // does NOT copy session-level scores onto D0/D1/D2_OFF rows!
        var trackedClean = await _db.ExperimentSessions.FirstAsync(s => s.Id == sClean);
        trackedClean.SusScore = 90.0;
        trackedClean.NasaTlxScore = 20.0;
        trackedClean.TrustScore = 4.8;
        trackedClean.ShowExplanations = true; // Session ended on D2_ON
        await _db.SaveChangesAsync();

        var condSpecs = new[]
        {
            (Cond: ExperimentConditions.D0,    Seq: 1, Sus: 55.0, Nasa: 60.0, Trust: 2.6, ExpectedExp: false),
            (Cond: ExperimentConditions.D1,    Seq: 2, Sus: 67.5, Nasa: 45.0, Trust: 3.4, ExpectedExp: false),
            (Cond: ExperimentConditions.D2Off, Seq: 3, Sus: 75.0, Nasa: 35.0, Trust: 3.8, ExpectedExp: false),
            (Cond: ExperimentConditions.D2On,  Seq: 4, Sus: 90.0, Nasa: 20.0, Trust: 4.8, ExpectedExp: true)
        };

        foreach (var cs in condSpecs)
        {
            _db.ExperimentResults.Add(new ExperimentResult
            {
                Id = Guid.NewGuid(),
                ExperimentSessionId = sClean,
                ExperimentTaskId = task.Id,
                DashboardCondition = cs.Cond,
                ConditionSequenceIndex = cs.Seq,
                DurationMs = 15000 - cs.Seq * 1000,
                IsCompleted = true,
                IsSuccessful = true,
                StartedAt = now.AddMinutes(-cs.Seq),
                ClickCount = 3,
                InteractionCount = 2,
                RecommendationAcceptedCount = cs.Cond == ExperimentConditions.D2On ? 1 : 0,
                RecordedAt = now
            });

            _db.ExperimentSurveyResponses.Add(new ExperimentSurveyResponse
            {
                Id = Guid.NewGuid(),
                ExperimentSessionId = sClean,
                UserId = cleanStu.UserId,
                ParticipantCode = pClean,
                EvaluatedCondition = cs.Cond,
                Sus1 = 4, Sus2 = 2, Sus3 = 4, Sus4 = 2, Sus5 = 4, Sus6 = 2, Sus7 = 4, Sus8 = 2, Sus9 = 4, Sus10 = 2,
                SusScore = cs.Sus,
                NasaMentalDemand = 30, NasaPhysicalDemand = 20, NasaTemporalDemand = 30, NasaPerformance = 20, NasaEffort = 30, NasaFrustration = 20,
                NasaTlxScore = cs.Nasa,
                Trust1 = 4, Trust2 = 4, Trust3 = 4, Trust4 = 4, Trust5 = 4,
                TrustScore = cs.Trust,
                SubmittedAt = now
            });
        }

        // Valid session-linked P7.1 explanation feedback for sClean
        var cleanRec = new Recommendation
        {
            Id = Guid.NewGuid(),
            BatchId = Guid.NewGuid(),
            UserId = cleanStu.UserId,
            RoleId = DatabaseSeeder.StudentRoleId,
            WidgetId = widget.Id,
            ExperimentSessionId = sClean,
            DashboardCondition = ExperimentConditions.D2On,
            Score = 0.88,
            Rank = 1,
            ModelName = RecommendationModels.HybridWeightedRanking,
            ModelVersion = "A3-HYBRID_WEIGHTED",
            RecommendationReason = "PP07 valid D2_ON explanation",
            Status = RecommendationStatuses.Accepted,
            CreatedAt = now
        };
        _db.Recommendations.Add(cleanRec);
        var cleanFb = new RecommendationFeedback
        {
            Id = Guid.NewGuid(),
            RecommendationId = cleanRec.Id,
            UserId = cleanStu.UserId,
            SessionId = sClean,
            DashboardCondition = ExperimentConditions.D2On,
            FeedbackAction = RecommendationFeedbackActions.Evaluated,
            UsefulnessScore = 5,
            TrustScore = 5,
            Comment = "PP07 clean feedback",
            CreatedAt = now,
            EvaluatedAt = now
        };
        _db.RecommendationFeedbacks.Add(cleanFb);

        // Out-of-experiment P7.1 feedback (SessionId == NULL) — MUST NEVER LEAK!
        var orphanRec = new Recommendation
        {
            Id = Guid.NewGuid(),
            BatchId = Guid.NewGuid(),
            UserId = cleanStu.UserId,
            RoleId = DatabaseSeeder.StudentRoleId,
            WidgetId = widget.Id,
            ExperimentSessionId = null,
            DashboardCondition = null,
            Score = 0.77,
            Rank = 1,
            ModelName = RecommendationModels.HybridWeightedRanking,
            ModelVersion = "A3-HYBRID_WEIGHTED",
            RecommendationReason = "PP07 orphan rec",
            Status = RecommendationStatuses.Pending,
            CreatedAt = now
        };
        _db.Recommendations.Add(orphanRec);
        var orphanFb = new RecommendationFeedback
        {
            Id = Guid.NewGuid(),
            RecommendationId = orphanRec.Id,
            UserId = cleanStu.UserId,
            SessionId = null,
            DashboardCondition = null,
            FeedbackAction = RecommendationFeedbackActions.Evaluated,
            UsefulnessScore = 5,
            TrustScore = 5,
            Comment = "ORPHAN-NULL-SESSION-MUST-NOT-LEAK",
            CreatedAt = now,
            EvaluatedAt = now
        };
        _db.RecommendationFeedbacks.Add(orphanFb);

        // 2..5. Excluded sessions: ABORTED, IN_PROGRESS, ADMIN, DEMO
        var (sAborted, _) = await ProvisionSessionAsync(abortedStu.UserId, DatabaseSeeder.StudentRoleId, "PP07ABT",
            "D0->D1->D2_OFF->D2_ON", ExperimentConditions.D0, ExperimentPhases.Pilot, ExperimentSessionStatuses.Aborted);
        var (sInProg, _) = await ProvisionSessionAsync(inProgStu.UserId, DatabaseSeeder.StudentRoleId, "PP07INP",
            "D0->D1->D2_OFF->D2_ON", ExperimentConditions.D0, ExperimentPhases.Pilot, ExperimentSessionStatuses.InProgress);
        var (sAdmin, _) = await ProvisionSessionAsync(adminUser.UserId, DatabaseSeeder.AdminRoleId, "PP07ADM",
            "D0->D1->D2_OFF->D2_ON", ExperimentConditions.D2On, ExperimentPhases.Pilot, ExperimentSessionStatuses.Completed);
        var (sDemo, _) = await ProvisionSessionAsync(demoStu.UserId, DatabaseSeeder.StudentRoleId, "PP07DMO",
            "D0->D1->D2_OFF->D2_ON", ExperimentConditions.D2On, ExperimentPhases.Pilot, ExperimentSessionStatuses.Completed);

        foreach (var exId in new[] { sAborted, sInProg, sAdmin, sDemo })
        {
            _db.ExperimentResults.Add(new ExperimentResult
            {
                Id = Guid.NewGuid(),
                ExperimentSessionId = exId,
                ExperimentTaskId = task.Id,
                DashboardCondition = ExperimentConditions.D0,
                ConditionSequenceIndex = 1,
                DurationMs = 9999,
                IsCompleted = true,
                IsSuccessful = true,
                StartedAt = now.AddMinutes(-2),
                RecordedAt = now
            });
        }
        await _db.SaveChangesAsync();

        // A. Default JSON export (?phase=PILOT)
        var jsonRes = await _client!.SendAsync(AuthRequest(
            HttpMethod.Get, "/api/experiments/metrics?format=json&phase=PILOT", leader.Token));
        Assert.Equal(HttpStatusCode.OK, jsonRes.StatusCode);
        var json = await jsonRes.Content.ReadFromJsonAsync<JsonElement>();

        var excl = json.GetProperty("excludedSessionsSummary");
        Assert.True(excl.GetProperty("excludedAbortedCount").GetInt32() >= 1);
        Assert.True(excl.GetProperty("excludedIncompleteCount").GetInt32() >= 1);
        Assert.True(excl.GetProperty("excludedAdminCount").GetInt32() >= 1);
        Assert.True(excl.GetProperty("excludedDemoCount").GetInt32() >= 1);

        var resultItems = json.GetProperty("results").EnumerateArray().ToList();
        var cleanResultRows = resultItems.Where(r => r.GetProperty("sessionId").GetString() == sClean.ToString()).ToList();
        Assert.Equal(4, cleanResultRows.Count);

        foreach (var cs in condSpecs)
        {
            var row = cleanResultRows.Single(r => r.GetProperty("condition").GetString() == cs.Cond);
            Assert.Equal(cs.Sus, row.GetProperty("susScore").GetDouble(), precision: 4);
            Assert.Equal(cs.Nasa, row.GetProperty("nasaTlxScore").GetDouble(), precision: 4);
            Assert.Equal(cs.Trust, row.GetProperty("trustScore").GetDouble(), precision: 4);
            Assert.Equal(cs.ExpectedExp, row.GetProperty("showExplanations").GetBoolean());
            Assert.Equal(ExperimentSessionStatuses.Completed, row.GetProperty("sessionStatus").GetString());
        }

        // None of the 4 excluded sessions appear in results!
        foreach (var exId in new[] { sAborted, sInProg, sAdmin, sDemo })
        {
            Assert.DoesNotContain(resultItems, r => r.GetProperty("sessionId").GetString() == exId.ToString());
        }

        // Surveys show accurate per-condition ShowExplanations
        var cleanSurveys = json.GetProperty("surveys").EnumerateArray()
            .Where(s => s.GetProperty("sessionId").GetString() == sClean.ToString())
            .ToList();
        Assert.Equal(4, cleanSurveys.Count);
        foreach (var cs in condSpecs)
        {
            var sRow = cleanSurveys.Single(s => s.GetProperty("evaluatedCondition").GetString() == cs.Cond);
            Assert.Equal(cs.ExpectedExp, sRow.GetProperty("showExplanations").GetBoolean());
        }

        // ExplanationFeedbacks: clean included, orphan SessionId==null excluded (BOTH with ?phase=PILOT AND without ?phase=)
        var fbItemsPilot = json.GetProperty("explanationFeedbacks").EnumerateArray().ToList();
        Assert.Contains(fbItemsPilot, f => f.GetProperty("feedbackId").GetString() == cleanFb.Id.ToString());
        Assert.DoesNotContain(fbItemsPilot, f => f.GetProperty("feedbackId").GetString() == orphanFb.Id.ToString());

        var jsonAllPhaseRes = await _client.SendAsync(AuthRequest(
            HttpMethod.Get, "/api/experiments/metrics?format=json", leader.Token));
        Assert.Equal(HttpStatusCode.OK, jsonAllPhaseRes.StatusCode);
        var jsonAllPhase = await jsonAllPhaseRes.Content.ReadFromJsonAsync<JsonElement>();
        Assert.All(jsonAllPhase.GetProperty("explanationFeedbacks").EnumerateArray(),
            f => Assert.NotEqual(JsonValueKind.Null, f.GetProperty("sessionId").ValueKind));
        Assert.DoesNotContain(jsonAllPhase.GetProperty("explanationFeedbacks").EnumerateArray(),
            f => f.GetProperty("feedbackId").GetString() == orphanFb.Id.ToString());

        // B. CSV exports (results, surveys, feedbacks) — verify headers, per-condition values, zero PII, excluded cohorts absent
        var resCsvResp = await _client.SendAsync(AuthRequest(
            HttpMethod.Get, "/api/experiments/metrics?format=csv&dataset=results&phase=PILOT", leader.Token));
        Assert.Equal(HttpStatusCode.OK, resCsvResp.StatusCode);
        var resCsvBytes = await resCsvResp.Content.ReadAsByteArrayAsync();
        Assert.True(resCsvBytes.Length >= 3 && resCsvBytes[0] == 0xEF && resCsvBytes[1] == 0xBB && resCsvBytes[2] == 0xBF);
        string resCsvText = Encoding.UTF8.GetString(resCsvBytes);
        Assert.DoesNotContain(cleanStu.Email, resCsvText, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(cleanStu.FullName, resCsvText, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(sAborted.ToString(), resCsvText, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(sInProg.ToString(), resCsvText, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(sAdmin.ToString(), resCsvText, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(sDemo.ToString(), resCsvText, StringComparison.OrdinalIgnoreCase);

        var resRows = ParseCsvRows(resCsvText);
        var header = resRows[0];
        Assert.Equal(28, header.Length);
        int idxSession = Array.IndexOf(header, "SessionId");
        int idxCond = Array.IndexOf(header, "Condition");
        int idxShowExp = Array.IndexOf(header, "ShowExplanations");
        int idxSus = Array.IndexOf(header, "SusScore");
        int idxNasa = Array.IndexOf(header, "NasaTlxScore");
        int idxTrust = Array.IndexOf(header, "TrustScore");
        int idxStatus = Array.IndexOf(header, "SessionStatus");
        int idxFrozen = Array.IndexOf(header, "IsProfileFrozen");
        int idxInter = Array.IndexOf(header, "InteractionCount");
        int idxAcc = Array.IndexOf(header, "RecommendationAcceptedCount");
        Assert.True(idxSession >= 0 && idxCond >= 0 && idxShowExp >= 0 && idxSus >= 0 && idxNasa >= 0 &&
                    idxTrust >= 0 && idxStatus >= 0 && idxFrozen >= 0 && idxInter >= 0 && idxAcc >= 0);

        var csvCleanRows = resRows.Skip(1).Where(r => r[idxSession] == sClean.ToString()).ToList();
        Assert.Equal(4, csvCleanRows.Count);
        foreach (var cs in condSpecs)
        {
            var r = csvCleanRows.Single(row => row[idxCond] == cs.Cond);
            Assert.Equal(cs.ExpectedExp.ToString(), r[idxShowExp], ignoreCase: true);
            Assert.Equal(cs.Sus, double.Parse(r[idxSus], CultureInfo.InvariantCulture), precision: 4);
            Assert.Equal(cs.Nasa, double.Parse(r[idxNasa], CultureInfo.InvariantCulture), precision: 4);
            Assert.Equal(cs.Trust, double.Parse(r[idxTrust], CultureInfo.InvariantCulture), precision: 4);
            Assert.Equal(ExperimentSessionStatuses.Completed, r[idxStatus]);
            Assert.Equal("True", r[idxFrozen], ignoreCase: true);
        }

        // Surveys CSV & Feedbacks CSV sanity + new audit columns
        var surCsvResp = await _client.SendAsync(AuthRequest(
            HttpMethod.Get, "/api/experiments/metrics?format=csv&dataset=surveys&phase=PILOT", leader.Token));
        Assert.Equal(HttpStatusCode.OK, surCsvResp.StatusCode);
        var surCsvText = await surCsvResp.Content.ReadAsStringAsync();
        Assert.Contains("SessionStatus,D2ExplanationOrder", surCsvText);
        Assert.Contains(sClean.ToString(), surCsvText);

        var fbCsvResp = await _client.SendAsync(AuthRequest(
            HttpMethod.Get, "/api/experiments/metrics?format=csv&dataset=feedbacks&phase=PILOT", leader.Token));
        Assert.Equal(HttpStatusCode.OK, fbCsvResp.StatusCode);
        var fbCsvText = await fbCsvResp.Content.ReadAsStringAsync();
        Assert.Contains("ParticipantCode,ExperimentPhase,DashboardCondition", fbCsvText);
        Assert.Contains(cleanFb.Id.ToString(), fbCsvText);
        Assert.DoesNotContain(orphanFb.Id.ToString(), fbCsvText);
    }

    // =========================================================================
    // PP-08: Full end-to-end 4-condition synthetic walk (D0 -> D1 -> D2_OFF -> D2_ON)
    // verifying all API transitions, DB condition separation across all 4 tables,
    // profile freeze invariance, M10 CSV export, and zero PII.
    // =========================================================================
    [Fact]
    public async Task PP_08_EndToEnd_FourConditionSyntheticWalk_D0_D1_D2Off_D2On_CsvAndTelemetryContract()
    {
        var admin = await CreateAndLoginTestUserAsync(DatabaseSeeder.AdminRoleId, RoleCodes.Admin, "pp08_adm");
        var leader = await CreateAndLoginTestUserAsync(DatabaseSeeder.LeadershipRoleId, RoleCodes.Leadership, "pp08_lead");
        var stu = await CreateAndLoginTestUserAsync(DatabaseSeeder.StudentRoleId, RoleCodes.Student, "pp08_stu");

        // Provision synthetic student academic data for deterministic task answers
        var provRes = await _client!.SendAsync(AuthRequest(HttpMethod.Post, "/api/experiments/admin/provision-participant-data", admin.Token, new
        {
            userId = stu.UserId.ToString()
        }));
        Assert.Equal(HttpStatusCode.OK, provRes.StatusCode);

        // Start controlled session via real HTTP API, then pin ConditionOrder to D0->D1->D2_OFF->D2_ON deterministically
        var startRes = await _client.SendAsync(AuthRequest(HttpMethod.Post, "/api/experiments/sessions", stu.Token, new { }));
        Assert.Equal(HttpStatusCode.OK, startRes.StatusCode);
        Guid sessionId = Guid.Parse((await startRes.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("sessionId").GetString()!);

        var sess = await _db!.ExperimentSessions.FirstAsync(s => s.Id == sessionId);
        sess.ConditionOrder = "D0->D1->D2_OFF->D2_ON";
        sess.CurrentCondition = ExperimentConditions.D0;
        sess.D2ExplanationOrder = D2ExplanationOrders.OffFirst;
        sess.ShowExplanations = false;
        sess.D2Stage = ExperimentD2Stages.Learning;
        sess.IsProfileFrozen = false;
        sess.D2LearningStartedAt = null;
        await _db.SaveChangesAsync();

        var studentTasks = await _db.ExperimentTasks.AsNoTracking()
            .Where(t => t.RoleId == DatabaseSeeder.StudentRoleId && t.IsActive)
            .OrderBy(t => t.TaskCode)
            .ToListAsync();
        Assert.NotEmpty(studentTasks);

        async Task CompleteAllTasksForConditionAsync(string cond)
        {
            foreach (var t in studentTasks)
            {
                var st = await _client!.SendAsync(AuthRequest(
                    HttpMethod.Post, $"/api/experiments/sessions/{sessionId}/tasks/{t.TaskCode}/start", stu.Token,
                    new { dashboardCondition = cond }));
                Assert.Equal(HttpStatusCode.OK, st.StatusCode);

                // Log 1 genuine interaction on W15 inside the task window
                var inter = await _client.SendAsync(AuthRequest(HttpMethod.Post, "/api/interactions", stu.Token, new
                {
                    widgetCode = "W15",
                    actionType = "CLICK",
                    sessionId = Guid.NewGuid().ToString(),
                    clientSequence = 1,
                    dashboardMode = ExperimentControlService.ToLayoutDashboardMode(cond),
                    experimentTaskId = t.Id.ToString(),
                    occurredAt = DateTimeOffset.UtcNow.ToString("o")
                }));
                Assert.Equal(HttpStatusCode.OK, inter.StatusCode);

                var sub = await _client.SendAsync(AuthRequest(HttpMethod.Post, "/api/experiments/results", stu.Token, new
                {
                    sessionId = sessionId.ToString(),
                    taskCode = t.TaskCode,
                    dashboardCondition = cond,
                    durationMs = 2000,
                    clickCount = 1,
                    isCompleted = true,
                    submittedAnswer = "IT004"
                }));
                Assert.Equal(HttpStatusCode.OK, sub.StatusCode);
            }
        }

        // ---- Condition 1: D0 ----
        var d0Prev = await _client.SendAsync(AuthRequest(HttpMethod.Post, "/api/recommendations/preview", stu.Token, new { }));
        Assert.Equal(HttpStatusCode.Conflict, d0Prev.StatusCode);
        await CompleteAllTasksForConditionAsync(ExperimentConditions.D0);
        var d0Sur = await _client.SendAsync(AuthRequest(
            HttpMethod.Post, $"/api/experiments/sessions/{sessionId}/survey", stu.Token,
            BuildSurveyPayload(ExperimentConditions.D0, 3, 3, 60, 2, "D0 baseline")));
        Assert.Equal(HttpStatusCode.OK, d0Sur.StatusCode);
        var adv1 = await _client.SendAsync(AuthRequest(HttpMethod.Post, $"/api/experiments/sessions/{sessionId}/advance-condition", stu.Token));
        Assert.Equal(HttpStatusCode.OK, adv1.StatusCode);

        // ---- Condition 2: D1 ----
        var d1Fb = await _client.SendAsync(AuthRequest(HttpMethod.Post, "/api/preferences/feedback", stu.Token, new { widgetCode = "W15", feedback = "LIKE" }));
        Assert.Equal(HttpStatusCode.Conflict, d1Fb.StatusCode);
        await CompleteAllTasksForConditionAsync(ExperimentConditions.D1);
        var d1Sur = await _client.SendAsync(AuthRequest(
            HttpMethod.Post, $"/api/experiments/sessions/{sessionId}/survey", stu.Token,
            BuildSurveyPayload(ExperimentConditions.D1, 4, 3, 45, 3, "D1 role-based")));
        Assert.Equal(HttpStatusCode.OK, d1Sur.StatusCode);
        var adv2 = await _client.SendAsync(AuthRequest(HttpMethod.Post, $"/api/experiments/sessions/{sessionId}/advance-condition", stu.Token));
        Assert.Equal(HttpStatusCode.OK, adv2.StatusCode);

        // ---- Condition 3: D2_OFF (LEARNING -> FREEZE -> EVALUATION) ----
        // Learning interaction + Like before freeze
        var learnLike = await _client.SendAsync(AuthRequest(HttpMethod.Post, "/api/preferences/feedback", stu.Token, new { widgetCode = "W15", feedback = "LIKE" }));
        Assert.Equal(HttpStatusCode.OK, learnLike.StatusCode);

        var freezeRes = await _client.SendAsync(AuthRequest(HttpMethod.Post, $"/api/experiments/sessions/{sessionId}/d2-stage/freeze", stu.Token));
        Assert.Equal(HttpStatusCode.OK, freezeRes.StatusCode);

        // Snapshot frozen preferences right after freeze
        var frozenSnapshot = await _db.UserPreferences.AsNoTracking()
            .Where(p => p.UserId == stu.UserId && p.RoleId == DatabaseSeeder.StudentRoleId)
            .ToDictionaryAsync(p => p.WidgetId, p => (p.ImplicitScore, p.ExplicitScore, p.PreferenceScore));

        var offRecRes = await _client.SendAsync(AuthRequest(HttpMethod.Get, "/api/recommendations?refresh=true", stu.Token));
        Assert.Equal(HttpStatusCode.OK, offRecRes.StatusCode);
        var offRecJson = await offRecRes.Content.ReadFromJsonAsync<JsonElement>();
        Assert.False(offRecJson.GetProperty("showExplanations").GetBoolean());
        Assert.Equal(JsonValueKind.Null, offRecJson.GetProperty("recommendations")[0].GetProperty("score").ValueKind);
        string offRecId = offRecJson.GetProperty("recommendations")[0].GetProperty("recommendationId").GetString()!;

        var offAccRes = await _client.SendAsync(AuthRequest(HttpMethod.Post, $"/api/recommendations/{offRecId}/accept", stu.Token, new { }));
        Assert.Equal(HttpStatusCode.OK, offAccRes.StatusCode);

        await CompleteAllTasksForConditionAsync(ExperimentConditions.D2Off);
        var d2OffSur = await _client.SendAsync(AuthRequest(
            HttpMethod.Post, $"/api/experiments/sessions/{sessionId}/survey", stu.Token,
            BuildSurveyPayload(ExperimentConditions.D2Off, 4, 2, 35, 4, "D2_OFF without explanations")));
        Assert.Equal(HttpStatusCode.OK, d2OffSur.StatusCode);
        var adv3 = await _client.SendAsync(AuthRequest(HttpMethod.Post, $"/api/experiments/sessions/{sessionId}/advance-condition", stu.Token));
        Assert.Equal(HttpStatusCode.OK, adv3.StatusCode);

        // ---- Condition 4: D2_ON (still frozen, explanations visible) ----
        var onRecRes = await _client.SendAsync(AuthRequest(HttpMethod.Get, "/api/recommendations", stu.Token));
        Assert.Equal(HttpStatusCode.OK, onRecRes.StatusCode);
        var onRecJson = await onRecRes.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(onRecJson.GetProperty("showExplanations").GetBoolean());
        Assert.Equal(JsonValueKind.Number, onRecJson.GetProperty("recommendations")[0].GetProperty("score").ValueKind);
        string onRecId = onRecJson.GetProperty("recommendations")[0].GetProperty("recommendationId").GetString()!;

        var onP71 = await _client.SendAsync(AuthRequest(HttpMethod.Post, "/api/recommendation-feedbacks", stu.Token, new
        {
            recommendationId = onRecId,
            usefulnessScore = 5,
            trustScore = 5,
            comment = "Clear explanation in D2_ON"
        }));
        Assert.Equal(HttpStatusCode.OK, onP71.StatusCode);

        // Dislike while frozen in D2_ON -> logged with D2_ON, must NOT alter frozen preferences
        var evalDislike = await _client.SendAsync(AuthRequest(HttpMethod.Post, "/api/preferences/feedback", stu.Token, new { widgetCode = "W15", feedback = "DISLIKE" }));
        Assert.Equal(HttpStatusCode.OK, evalDislike.StatusCode);

        await CompleteAllTasksForConditionAsync(ExperimentConditions.D2On);
        var d2OnSur = await _client.SendAsync(AuthRequest(
            HttpMethod.Post, $"/api/experiments/sessions/{sessionId}/survey", stu.Token,
            BuildSurveyPayload(ExperimentConditions.D2On, 5, 1, 20, 5, "D2_ON with explanations")));
        Assert.Equal(HttpStatusCode.OK, d2OnSur.StatusCode);

        var completeRes = await _client.SendAsync(AuthRequest(HttpMethod.Post, $"/api/experiments/sessions/{sessionId}/complete", stu.Token));
        Assert.Equal(HttpStatusCode.OK, completeRes.StatusCode);

        // Verify frozen UserPreferences did NOT drift across D2_OFF & D2_ON evaluation!
        var frozenAfter = await _db.UserPreferences.AsNoTracking()
            .Where(p => p.UserId == stu.UserId && p.RoleId == DatabaseSeeder.StudentRoleId)
            .ToDictionaryAsync(p => p.WidgetId, p => (p.ImplicitScore, p.ExplicitScore, p.PreferenceScore));
        Assert.Equal(frozenSnapshot.Count, frozenAfter.Count);
        foreach (var kv in frozenSnapshot)
        {
            Assert.Equal(kv.Value.ImplicitScore, frozenAfter[kv.Key].ImplicitScore, precision: 6);
            Assert.Equal(kv.Value.ExplicitScore, frozenAfter[kv.Key].ExplicitScore);
            Assert.Equal(kv.Value.PreferenceScore, frozenAfter[kv.Key].PreferenceScore, precision: 6);
        }

        // Verify 4-table DashboardCondition separation in DB!
        var recConds = await _db.Recommendations.AsNoTracking()
            .Where(r => r.ExperimentSessionId == sessionId)
            .Select(r => r.DashboardCondition)
            .Distinct()
            .ToListAsync();
        Assert.Contains(ExperimentConditions.D2Off, recConds);
        Assert.Contains(ExperimentConditions.D2On, recConds);

        var rfConds = await _db.RecommendationFeedbacks.AsNoTracking()
            .Where(f => f.SessionId == sessionId)
            .Select(f => f.DashboardCondition)
            .Distinct()
            .ToListAsync();
        Assert.Contains(ExperimentConditions.D2Off, rfConds);
        Assert.Contains(ExperimentConditions.D2On, rfConds);

        var wfConds = await _db.WidgetFeedbacks.AsNoTracking()
            .Where(f => f.SessionId == sessionId)
            .Select(f => f.DashboardCondition)
            .Distinct()
            .ToListAsync();
        Assert.Contains(ExperimentConditions.D2Off, wfConds);
        Assert.Contains(ExperimentConditions.D2On, wfConds);

        var uiConds = await _db.UserInteractions.AsNoTracking()
            .Where(i => i.ExperimentSessionId == sessionId)
            .Select(i => i.DashboardCondition)
            .Distinct()
            .ToListAsync();
        Assert.Contains(ExperimentConditions.D0, uiConds);
        Assert.Contains(ExperimentConditions.D1, uiConds);
        Assert.Contains(ExperimentConditions.D2Off, uiConds);
        Assert.Contains(ExperimentConditions.D2On, uiConds);

        // Verify M10 CSV export contains all 4 conditions cleanly with zero PII
        var csvResp = await _client.SendAsync(AuthRequest(
            HttpMethod.Get, "/api/experiments/metrics?format=csv&dataset=results&phase=PILOT", leader.Token));
        Assert.Equal(HttpStatusCode.OK, csvResp.StatusCode);
        var csvText = await csvResp.Content.ReadAsStringAsync();
        Assert.DoesNotContain(stu.Email, csvText, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(stu.FullName, csvText, StringComparison.OrdinalIgnoreCase);

        var rows = ParseCsvRows(csvText);
        var hdr = rows[0];
        int iSess = Array.IndexOf(hdr, "SessionId");
        int iCond = Array.IndexOf(hdr, "Condition");
        int iSeq = Array.IndexOf(hdr, "ConditionSequenceIndex");
        int iExp = Array.IndexOf(hdr, "ShowExplanations");
        int iSus = Array.IndexOf(hdr, "SusScore");
        int iNasa = Array.IndexOf(hdr, "NasaTlxScore");
        int iTrust = Array.IndexOf(hdr, "TrustScore");

        var walkRows = rows.Skip(1).Where(r => r[iSess] == sessionId.ToString()).ToList();
        Assert.Equal(studentTasks.Count * 4, walkRows.Count);

        var d0Row = walkRows.First(r => r[iCond] == ExperimentConditions.D0);
        var d1Row = walkRows.First(r => r[iCond] == ExperimentConditions.D1);
        var offRow = walkRows.First(r => r[iCond] == ExperimentConditions.D2Off);
        var onRow = walkRows.First(r => r[iCond] == ExperimentConditions.D2On);

        Assert.Equal("1", d0Row[iSeq]);
        Assert.Equal("2", d1Row[iSeq]);
        Assert.Equal("3", offRow[iSeq]);
        Assert.Equal("4", onRow[iSeq]);

        Assert.Equal("False", d0Row[iExp], ignoreCase: true);
        Assert.Equal("False", d1Row[iExp], ignoreCase: true);
        Assert.Equal("False", offRow[iExp], ignoreCase: true);
        Assert.Equal("True", onRow[iExp], ignoreCase: true);

        // Distinct per-condition SUS scores (D0=50, D1=62.5, D2_OFF=75, D2_ON=100)
        Assert.Equal(50.0, double.Parse(d0Row[iSus], CultureInfo.InvariantCulture), precision: 2);
        Assert.Equal(62.5, double.Parse(d1Row[iSus], CultureInfo.InvariantCulture), precision: 2);
        Assert.Equal(75.0, double.Parse(offRow[iSus], CultureInfo.InvariantCulture), precision: 2);
        Assert.Equal(100.0, double.Parse(onRow[iSus], CultureInfo.InvariantCulture), precision: 2);

        // Distinct per-condition NASA-TLX & Trust
        Assert.Equal(60.0, double.Parse(d0Row[iNasa], CultureInfo.InvariantCulture), precision: 2);
        Assert.Equal(20.0, double.Parse(onRow[iNasa], CultureInfo.InvariantCulture), precision: 2);
        Assert.Equal(2.0, double.Parse(d0Row[iTrust], CultureInfo.InvariantCulture), precision: 2);
        Assert.Equal(5.0, double.Parse(onRow[iTrust], CultureInfo.InvariantCulture), precision: 2);
    }

    // =========================================================================
    // PP-09 (Phase 1.2 Ethics Tracking Gate): an UNCONSENTED user's interaction
    // POST must be acknowledged (200 OK + consentSkipped) but NEVER persisted —
    // no UserInteractions row and no UserPreferences mutation.
    // =========================================================================
    [Fact]
    public async Task PP_09_UnconsentedUser_InteractionsSkipped_NothingPersisted()
    {
        var (userId, token, _, _) = await CreateAndLoginTestUserAsync(
            DatabaseSeeder.StudentRoleId, RoleCodes.Student, "pp09_noconsent",
            researchConsent: false);

        var widgetCode = await (from p in _db!.WidgetRolePermissions
                                join w in _db.Widgets on p.WidgetId equals w.Id
                                where p.RoleId == DatabaseSeeder.StudentRoleId && p.IsAllowed && w.Status == WidgetStatuses.Active
                                orderby p.RolePriorityOrder
                                select w.Code).FirstAsync();

        var res = await _client!.SendAsync(AuthRequest(HttpMethod.Post, "/api/interactions", token, new
        {
            widgetCode,
            actionType = "CLICK",
            sessionId = Guid.NewGuid().ToString(),
            clientSequence = 1,
            dashboardMode = "D2",
            occurredAt = DateTimeOffset.UtcNow.ToString("o")
        }));
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var json = await res.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(json.GetProperty("consentSkipped").GetBoolean());
        Assert.Equal(0, json.GetProperty("recordedCount").GetInt32());

        Assert.False(await _db.UserInteractions.AnyAsync(i => i.UserId == userId));
        Assert.False(await _db.UserPreferences.AnyAsync(p => p.UserId == userId));
    }
}
