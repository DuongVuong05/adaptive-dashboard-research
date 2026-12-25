using AdaptiveDashboard.Backend.Data;
using AdaptiveDashboard.Backend.Entities;
using AdaptiveDashboard.Backend.Models;
using AdaptiveDashboard.Backend.Security;
using AdaptiveDashboard.Backend.Seeding;
using AdaptiveDashboard.Backend.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AdaptiveDashboard.Backend.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Roles = "LEADERSHIP,LECTURER,STUDENT,ADMIN")]
public class PreferencesController : ControllerBase
{
    private readonly ApplicationDbContext _db;

    public PreferencesController(ApplicationDbContext db)
    {
        _db = db;
    }

    [HttpGet]
    [HttpGet("me")]
    public async Task<IActionResult> GetMyPreferences(CancellationToken ct)
    {
        var (userId, roleId, roleCode) = await User.GetVerifiedUserAndRoleAsync(_db, ct);
        var effectiveRoleId = roleCode == RoleCodes.Admin ? DatabaseSeeder.LeadershipRoleId : roleId;

        // Phase 4.4 (QD-3c / V3-04): Block M5 preference profile leakage during controlled D0/D1/D2_OFF sessions
        // for all non-ADMIN participants (including LEADERSHIP).
        if (roleCode != RoleCodes.Admin)
        {
            var participantCode = await _db.ExperimentSubjectMappings
                .AsNoTracking()
                .Where(m => m.UserId == userId)
                .Select(m => m.ParticipantCode)
                .FirstOrDefaultAsync(ct);

            if (!string.IsNullOrWhiteSpace(participantCode))
            {
                var activeSession = await _db.ExperimentSessions
                    .AsNoTracking()
                    .Where(s => s.ParticipantCode == participantCode && s.Status == ExperimentSessionStatuses.InProgress)
                    .OrderByDescending(s => s.StartedAt)
                    .Select(s => new { s.CurrentCondition, s.ShowExplanations })
                    .FirstOrDefaultAsync(ct);

                if (activeSession != null &&
                    !ExperimentControlService.ResolveShowExplanationsForCondition(
                        activeSession.CurrentCondition, activeSession.ShowExplanations))
                {
                    return StatusCode(StatusCodes.Status403Forbidden, new
                    {
                        message = $"Hồ sơ sở thích cá nhân (M5) bị ẩn trong điều kiện {activeSession.CurrentCondition} để tránh rò rỉ điểm số định lượng.",
                        currentCondition = activeSession.CurrentCondition
                    });
                }
            }
        }

        var permittedWidgets = await (from perm in _db.WidgetRolePermissions.AsNoTracking()
                                      join w in _db.Widgets.AsNoTracking() on perm.WidgetId equals w.Id
                                      where perm.RoleId == effectiveRoleId && perm.IsAllowed && w.Status == WidgetStatuses.Active
                                      orderby perm.RolePriorityOrder, w.Code
                                      select new { Widget = w, Permission = perm })
                                     .ToListAsync(ct);

        var prefRows = await _db.UserPreferences
            .AsNoTracking()
            .Where(p => p.UserId == userId && p.RoleId == effectiveRoleId)
            .ToDictionaryAsync(p => p.WidgetId, ct);

        var prefs = permittedWidgets.Select(x =>
        {
            prefRows.TryGetValue(x.Widget.Id, out var p);
            double rawImplicit = p?.ImplicitScore ?? 0.0;
            double? rawExplicit = p?.ExplicitScore;
            double roleScore = Math.Round(RecommendationEngineService.ComputeRoleScore(x.Permission.RolePriorityOrder), 4);
            double implicitNorm = Math.Round(RecommendationEngineService.NormalizeImplicitScore(rawImplicit), 4);
            double explicitNorm = Math.Round(RecommendationEngineService.NormalizeExplicitScore(rawExplicit), 4);
            double prefScore = p?.PreferenceScore ?? InteractionsController.ComputeCombinedPreferenceScore(rawImplicit, rawExplicit);

            return new
            {
                widgetId = x.Widget.Id.ToString(),
                widgetCode = x.Widget.Code,
                widgetName = x.Widget.Name,
                rolePriorityOrder = x.Permission.RolePriorityOrder,
                isMandatory = x.Permission.IsMandatoryForRole,
                roleScore,
                implicitScore = Math.Round(rawImplicit, 4),
                implicitScoreNormalized = implicitNorm,
                explicitScore = rawExplicit,
                explicitScoreNormalized = explicitNorm,
                preferenceScore = Math.Round(prefScore, 4),
                viewCount = p?.ViewCount ?? 0,
                meaningfulInteractionCount = p?.MeaningfulInteractionCount ?? 0,
                lastInteractedAt = p?.LastInteractedAt.HasValue == true ? p.LastInteractedAt.Value.ToString("o") : null
            };
        })
        .OrderByDescending(x => x.preferenceScore)
        .ThenBy(x => x.rolePriorityOrder)
        .ToList();

        return Ok(prefs);
    }

    [HttpPost("reset")]
    public async Task<IActionResult> ResetMyPreferences(CancellationToken ct)
    {
        var (userId, roleId, roleCode) = await User.GetVerifiedUserAndRoleAsync(_db, ct);
        var effectiveRoleId = roleCode == RoleCodes.Admin ? DatabaseSeeder.LeadershipRoleId : roleId;

        // Phase 4.4 (QD-2): Block preference reset when an active controlled session has IsProfileFrozen == true
        var participantCode = await _db.ExperimentSubjectMappings
            .AsNoTracking()
            .Where(m => m.UserId == userId)
            .Select(m => m.ParticipantCode)
            .FirstOrDefaultAsync(ct);

        if (!string.IsNullOrWhiteSpace(participantCode))
        {
            var hasFrozenActiveSession = await _db.ExperimentSessions
                .AsNoTracking()
                .AnyAsync(s => s.ParticipantCode == participantCode &&
                               s.Status == ExperimentSessionStatuses.InProgress &&
                               s.IsProfileFrozen, ct);

            if (hasFrozenActiveSession)
            {
                return Conflict(new
                {
                    message = "Hồ sơ sở thích đã bị đóng băng trong giai đoạn đánh giá D2 (IsProfileFrozen = true), không thể đặt lại."
                });
            }
        }

        var userPrefs = await _db.UserPreferences
            .Where(p => p.UserId == userId && p.RoleId == effectiveRoleId)
            .ToListAsync(ct);

        foreach (var pref in userPrefs)
        {
            pref.ImplicitScore = 0.0;
            pref.ExplicitScore = null;
            pref.PreferenceScore = 0.25;
            pref.ViewCount = 0;
            pref.MeaningfulInteractionCount = 0;
            pref.UpdatedAt = DateTimeOffset.UtcNow;
        }

        await _db.SaveChangesAsync(ct);

        return Ok(new
        {
            success = true,
            resetCount = userPrefs.Count,
            message = "Đã đặt lại điểm sở thích cá nhân về trạng thái trung lập."
        });
    }
}

[ApiController]
[Route("api/widgets")]
[Authorize(Roles = "LEADERSHIP,LECTURER,STUDENT,ADMIN")]
public class WidgetsController : ControllerBase
{
    private readonly ApplicationDbContext _db;

    public WidgetsController(ApplicationDbContext db)
    {
        _db = db;
    }

    public record FeedbackRequest(
        string? WidgetCode,
        string Feedback,
        int? RatingValue = null,
        string? Comment = null,
        string? DashboardMode = null);

    [HttpPost("{widgetCode}/feedback")]
    [HttpPost("/api/preferences/feedback")]
    public async Task<IActionResult> SubmitFeedback(
        [FromRoute] string? widgetCode,
        [FromBody] FeedbackRequest request,
        CancellationToken ct)
    {
        var (userId, roleId, roleCode) = await User.GetVerifiedUserAndRoleAsync(_db, ct);

        if (!string.IsNullOrWhiteSpace(request?.DashboardMode))
        {
            var normMode = request.DashboardMode.Trim().ToUpperInvariant();
            if (normMode == DashboardModes.D0Fixed || normMode == DashboardModes.D1RoleBased)
            {
                return BadRequest(new
                {
                    message = "Chế độ D0 và D1 không cho phép gửi phản hồi cá nhân hóa (Like/Dislike). Chỉ chế độ D2 hỗ trợ cá nhân hóa."
                });
            }
        }

        // Phase 4.3 Pre-Pilot Patch (GAP-P0-04, GAP-P1-01, GAP-P1-02, GAP-P1-04):
        // Resolve active IN_PROGRESS session server-side so D0/D1 guard cannot be bypassed by
        // omitting DashboardMode, WidgetFeedbacks always capture SessionId + DashboardCondition,
        // and IsProfileFrozen blocks UserPreferences mutation during D2 EVALUATION.
        Guid? activeSessionId = null;
        string? activeCondition = null;
        bool isProfileFrozen = false;

        var participantCode = await _db.ExperimentSubjectMappings
            .AsNoTracking()
            .Where(m => m.UserId == userId)
            .Select(m => m.ParticipantCode)
            .FirstOrDefaultAsync(ct);

        if (!string.IsNullOrWhiteSpace(participantCode))
        {
            var activeSession = await _db.ExperimentSessions
                .AsNoTracking()
                .Where(s => s.ParticipantCode == participantCode && s.Status == ExperimentSessionStatuses.InProgress)
                .OrderByDescending(s => s.StartedAt)
                .Select(s => new { s.Id, s.CurrentCondition, s.IsProfileFrozen })
                .FirstOrDefaultAsync(ct);

            if (activeSession != null)
            {
                activeSessionId = activeSession.Id;
                activeCondition = activeSession.CurrentCondition;
                isProfileFrozen = activeSession.IsProfileFrozen;

                if (roleCode != RoleCodes.Admin &&
                    (string.Equals(activeCondition, ExperimentConditions.D0, StringComparison.OrdinalIgnoreCase) ||
                     string.Equals(activeCondition, ExperimentConditions.D1, StringComparison.OrdinalIgnoreCase)))
                {
                    return Conflict(new
                    {
                        message = $"Chế độ {activeCondition} đã khóa phản hồi cá nhân hóa (Like/Dislike) trong phiên thực nghiệm kiểm soát.",
                        currentCondition = activeCondition
                    });
                }
            }
        }

        var targetCode = !string.IsNullOrWhiteSpace(widgetCode)
            ? widgetCode.Trim()
            : request?.WidgetCode?.Trim();

        if (string.IsNullOrWhiteSpace(targetCode))
        {
            return BadRequest(new { message = "Mã widget (widgetCode) không được để trống." });
        }

        var widget = await _db.Widgets.FirstOrDefaultAsync(
            w => w.Code == targetCode || w.Id.ToString() == targetCode,
            ct);
        if (widget == null)
        {
            return NotFound(new { message = "Không tìm thấy widget." });
        }

        var isAllowed = await _db.WidgetRolePermissions
            .AnyAsync(p => p.RoleId == roleId && p.WidgetId == widget.Id && p.IsAllowed, ct);

        if (!isAllowed)
        {
            return StatusCode(StatusCodes.Status403Forbidden, new
            {
                message = "Bạn không có quyền đánh giá widget không thuộc vai trò của mình."
            });
        }

        string feedbackType = (request?.Feedback ?? WidgetFeedbackTypes.Like).Trim().ToUpperInvariant();
        if (feedbackType is not (WidgetFeedbackTypes.Like or WidgetFeedbackTypes.Dislike or WidgetFeedbackTypes.Rating or WidgetFeedbackTypes.Reset))
        {
            return BadRequest(new { message = "FeedbackType không hợp lệ. Chỉ chấp nhận LIKE, DISLIKE, RATING, RESET." });
        }

        int? ratingValue = feedbackType switch
        {
            WidgetFeedbackTypes.Like => 5,
            WidgetFeedbackTypes.Dislike => 1,
            WidgetFeedbackTypes.Rating => Math.Clamp(request?.RatingValue ?? 3, 1, 5),
            _ => null
        };

        double explicitDelta = feedbackType switch
        {
            WidgetFeedbackTypes.Like => 3.0,
            WidgetFeedbackTypes.Dislike => -3.0,
            WidgetFeedbackTypes.Rating => ((ratingValue!.Value - 3) * 1.5), // 1->-3.0, 3->0.0, 5->+3.0
            _ => 0.0
        };

        var nowUtc = DateTimeOffset.UtcNow;

        // GAP-P1-01: Rapid API retry deduplication (within 2 seconds, identical feedback & widget)
        var dedupCutoff = nowUtc.AddSeconds(-2);
        var recentDuplicate = await _db.WidgetFeedbacks
            .AsNoTracking()
            .Where(f => f.UserId == userId &&
                        f.RoleId == roleId &&
                        f.WidgetId == widget.Id &&
                        f.SessionId == activeSessionId &&
                        f.FeedbackType == feedbackType &&
                        f.RatingValue == ratingValue &&
                        f.CreatedAt >= dedupCutoff)
            .OrderByDescending(f => f.CreatedAt)
            .FirstOrDefaultAsync(ct);

        if (recentDuplicate != null)
        {
            var currentPref = await _db.UserPreferences
                .AsNoTracking()
                .FirstOrDefaultAsync(p => p.UserId == userId && p.RoleId == roleId && p.WidgetId == widget.Id, ct);

            return Ok(new
            {
                success = true,
                duplicateSkipped = true,
                profileFrozen = isProfileFrozen,
                sessionId = activeSessionId?.ToString(),
                dashboardCondition = activeCondition,
                widgetCode = widget.Code,
                feedback = feedbackType,
                explicitScore = currentPref?.ExplicitScore,
                preferenceScore = currentPref?.PreferenceScore ?? 0.25
            });
        }

        var fb = new WidgetFeedback
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            RoleId = roleId,
            WidgetId = widget.Id,
            SessionId = activeSessionId,
            DashboardCondition = activeCondition,
            RatingValue = ratingValue,
            FeedbackType = feedbackType,
            Comment = request?.Comment,
            CreatedAt = nowUtc
        };
        _db.WidgetFeedbacks.Add(fb);

        // BUG-P5-03 Fix: Include RoleId in UserPreferences lookup to match unique index (UserId, RoleId, WidgetId)
        var pref = await _db.UserPreferences.FirstOrDefaultAsync(
            p => p.UserId == userId && p.RoleId == roleId && p.WidgetId == widget.Id,
            ct);

        // GAP-P0-04: Never mutate UserPreferences.ExplicitScore when IsProfileFrozen == true (D2 EVALUATION)
        if (!isProfileFrozen)
        {
            if (pref == null)
            {
                double? initialExplicit = feedbackType == WidgetFeedbackTypes.Reset ? null : explicitDelta;
                double explicitPart = initialExplicit.HasValue
                    ? Math.Clamp((initialExplicit.Value + 3.0) / 6.0, 0.0, 1.0)
                    : 0.5;

                // GAP-P1-06: Do NOT set LastInteractedAt on explicit feedback (consistent with B8 ESC-11)
                pref = new UserPreference
                {
                    Id = Guid.NewGuid(),
                    UserId = userId,
                    RoleId = roleId,
                    WidgetId = widget.Id,
                    ImplicitScore = 0.0,
                    ExplicitScore = initialExplicit,
                    PreferenceScore = 0.5 * explicitPart,
                    LastInteractedAt = null,
                    UpdatedAt = nowUtc
                };
                _db.UserPreferences.Add(pref);
            }
            else
            {
                if (feedbackType == WidgetFeedbackTypes.Reset)
                {
                    pref.ExplicitScore = null;
                }
                else
                {
                    // Phase 4.1 (P1-13): Idempotent explicit state update — repeated LIKE/DISLIKE/RATING
                    // sets the normalized explicit preference signal cleanly within [-3.0, 3.0] without
                    // double-counting or mutating ImplicitScore.
                    pref.ExplicitScore = Math.Clamp(explicitDelta, -3.0, 3.0);
                }

                pref.PreferenceScore = InteractionsController.ComputeCombinedPreferenceScore(pref.ImplicitScore, pref.ExplicitScore);
                // GAP-P1-06: preserve LastInteractedAt (implicit-only recency clock for RECENCY_AWARE)
                pref.UpdatedAt = nowUtc;
            }
        }

        await _db.SaveChangesAsync(ct);

        return Ok(new
        {
            success = true,
            duplicateSkipped = false,
            profileFrozen = isProfileFrozen,
            sessionId = activeSessionId?.ToString(),
            dashboardCondition = activeCondition,
            widgetCode = widget.Code,
            feedback = feedbackType,
            explicitScore = pref?.ExplicitScore,
            preferenceScore = pref?.PreferenceScore ?? 0.25
        });
    }
}
