using AdaptiveDashboard.Backend.Data;
using AdaptiveDashboard.Backend.Entities;
using AdaptiveDashboard.Backend.Models;
using AdaptiveDashboard.Backend.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AdaptiveDashboard.Backend.Controllers;

/// <summary>
/// P7.1 – Recommendation Explanation Evaluation Controller (RQ4 / H4).
/// Collects UsefulnessScore (1..5), TrustScore (1..5), and qualitative Comment on recommendation explanations.
/// </summary>
[ApiController]
[Route("api/recommendation-feedbacks")]
[Authorize(Roles = "LEADERSHIP,LECTURER,STUDENT,ADMIN")]
public class RecommendationFeedbacksController : ControllerBase
{
    private readonly ApplicationDbContext _db;

    public RecommendationFeedbacksController(ApplicationDbContext db)
    {
        _db = db;
    }

    public record SubmitExplanationFeedbackRequest(
        string RecommendationId,
        string? SessionId,
        int UsefulnessScore,
        int TrustScore,
        string? Comment = null,
        int? InteractionLatencyMs = null);

    /// <summary>
    /// POST /api/recommendation-feedbacks
    /// Submits an explanation evaluation (UsefulnessScore 1..5, TrustScore 1..5, Comment) for a specific Recommendation.
    /// Prevents duplicate explanation evaluation per recommendation (returns 409 Conflict).
    /// </summary>
    [HttpPost]
    public async Task<IActionResult> SubmitExplanationFeedback(
        [FromBody] SubmitExplanationFeedbackRequest request,
        CancellationToken ct = default)
    {
        var (userId, _, _) = await User.GetVerifiedUserAndRoleAsync(_db, ct);

        if (request == null || !Guid.TryParse(request.RecommendationId, out var recId))
        {
            return BadRequest(new { message = "Mã gợi ý (recommendationId) không đúng định dạng UUID." });
        }

        if (request.UsefulnessScore < 1 || request.UsefulnessScore > 5)
        {
            return BadRequest(new { message = "Điểm hữu ích (UsefulnessScore) phải nằm trong thang đo chuẩn từ 1 đến 5." });
        }

        if (request.TrustScore < 1 || request.TrustScore > 5)
        {
            return BadRequest(new { message = "Điểm tin tưởng (TrustScore) phải nằm trong thang đo chuẩn từ 1 đến 5." });
        }

        var recommendation = await _db.Recommendations
            .Include(r => r.Widget)
            .Include(r => r.Feedback)
            .FirstOrDefaultAsync(r => r.Id == recId, ct);

        if (recommendation == null)
        {
            return NotFound(new { message = $"Không tìm thấy bản ghi gợi ý '{request.RecommendationId}'." });
        }

        if (recommendation.UserId != userId)
        {
            return StatusCode(StatusCodes.Status403Forbidden, new
            {
                message = "Không được phép đánh giá lời giải thích cho gợi ý của người dùng khác."
            });
        }

        Guid? parsedSessionId = null;
        string? parsedCondition = null;
        if (!string.IsNullOrWhiteSpace(request.SessionId))
        {
            if (!Guid.TryParse(request.SessionId, out var sid))
            {
                return BadRequest(new { message = "Mã phiên thực nghiệm (sessionId) không đúng định dạng UUID." });
            }

            var session = await _db.ExperimentSessions
                .AsNoTracking()
                .FirstOrDefaultAsync(s => s.Id == sid, ct);

            if (session == null)
            {
                return NotFound(new { message = $"Không tìm thấy phiên thực nghiệm '{request.SessionId}'." });
            }

            var mapping = await _db.ExperimentSubjectMappings
                .AsNoTracking()
                .FirstOrDefaultAsync(m => m.ParticipantCode == session.ParticipantCode, ct);

            if (mapping != null && mapping.UserId != userId)
            {
                return StatusCode(StatusCodes.Status403Forbidden, new
                {
                    message = "Không được phép gắn đánh giá vào phiên thực nghiệm của người dùng khác."
                });
            }

            // Phase 4.2B (Batch C & F): Block P7.1 explanation evaluation when ShowExplanations == false or CurrentCondition == D2_OFF
            if (!AdaptiveDashboard.Backend.Services.ExperimentControlService.ResolveShowExplanationsForCondition(session.CurrentCondition, session.ShowExplanations))
            {
                return Conflict(new
                {
                    message = "Phiên thực nghiệm này đang tắt lời giải thích (ShowExplanations = false / D2_OFF), không được phép gửi đánh giá giải thích P7.1."
                });
            }

            parsedSessionId = sid;
            parsedCondition = session.CurrentCondition;
        }
        else
        {
            // Automatically link to the user's currently active IN_PROGRESS experiment session if one exists
            var userMapping = await _db.ExperimentSubjectMappings
                .AsNoTracking()
                .FirstOrDefaultAsync(m => m.UserId == userId, ct);

            if (userMapping != null)
            {
                var latestInProgressSession = await _db.ExperimentSessions
                    .AsNoTracking()
                    .Where(s => s.ParticipantCode == userMapping.ParticipantCode && s.Status == ExperimentSessionStatuses.InProgress)
                    .OrderByDescending(s => s.StartedAt)
                    .FirstOrDefaultAsync(ct);

                if (latestInProgressSession != null)
                {
                    // Phase 4.2B (Batch C & F): Block P7.1 explanation evaluation when active session has ShowExplanations == false or D2_OFF
                    if (!AdaptiveDashboard.Backend.Services.ExperimentControlService.ResolveShowExplanationsForCondition(latestInProgressSession.CurrentCondition, latestInProgressSession.ShowExplanations))
                    {
                        return Conflict(new
                        {
                            message = "Phiên thực nghiệm hiện tại đang tắt lời giải thích (ShowExplanations = false / D2_OFF), không được phép gửi đánh giá giải thích P7.1."
                        });
                    }

                    parsedSessionId = latestInProgressSession.Id;
                    parsedCondition = latestInProgressSession.CurrentCondition;
                }
            }
        }

        // Duplicate prevention rule: only one explanation evaluation per RecommendationId
        if (recommendation.Feedback != null &&
            recommendation.Feedback.UsefulnessScore.HasValue &&
            recommendation.Feedback.TrustScore.HasValue)
        {
            return Conflict(new
            {
                message = "Bạn đã gửi đánh giá lời giải thích cho đề xuất này trước đó. Mỗi đề xuất chỉ được đánh giá lời giải thích một lần."
            });
        }

        var nowUtc = DateTimeOffset.UtcNow;
        var cleanComment = string.IsNullOrWhiteSpace(request.Comment)
            ? null
            : request.Comment.Trim().Length > 500
                ? request.Comment.Trim()[..500]
                : request.Comment.Trim();

        RecommendationFeedback feedbackRow;
        if (recommendation.Feedback == null)
        {
            feedbackRow = new RecommendationFeedback
            {
                Id = Guid.NewGuid(),
                RecommendationId = recommendation.Id,
                UserId = userId,
                SessionId = parsedSessionId,
                DashboardCondition = parsedCondition,
                FeedbackAction = RecommendationFeedbackActions.Evaluated,
                UsefulnessScore = request.UsefulnessScore,
                TrustScore = request.TrustScore,
                Comment = cleanComment,
                InteractionLatencyMs = request.InteractionLatencyMs != null && request.InteractionLatencyMs >= 0
                    ? request.InteractionLatencyMs
                    : null,
                CreatedAt = nowUtc,
                EvaluatedAt = nowUtc
            };
            _db.RecommendationFeedbacks.Add(feedbackRow);
        }
        else
        {
            feedbackRow = recommendation.Feedback;
            feedbackRow.SessionId ??= parsedSessionId;
            feedbackRow.DashboardCondition ??= parsedCondition;
            feedbackRow.UsefulnessScore = request.UsefulnessScore;
            feedbackRow.TrustScore = request.TrustScore;
            feedbackRow.Comment = cleanComment;
            feedbackRow.EvaluatedAt = nowUtc;
            if (request.InteractionLatencyMs != null && request.InteractionLatencyMs >= 0)
            {
                feedbackRow.InteractionLatencyMs = request.InteractionLatencyMs;
            }
        }

        await _db.SaveChangesAsync(ct);

        // Phase 4.3B (Batch B4, ESC-03): never echo explanationText when the linked session is at D2_OFF
        // (DB still stores the reason — only the API response is redacted).
        string? responseExplanationText = recommendation.RecommendationReason;
        if (feedbackRow.SessionId.HasValue)
        {
            var linkedSession = await _db.ExperimentSessions
                .AsNoTracking()
                .Where(s => s.Id == feedbackRow.SessionId.Value)
                .Select(s => new { s.CurrentCondition, s.ShowExplanations })
                .FirstOrDefaultAsync(ct);

            if (linkedSession != null &&
                !AdaptiveDashboard.Backend.Services.ExperimentControlService.ResolveShowExplanationsForCondition(
                    linkedSession.CurrentCondition, linkedSession.ShowExplanations))
            {
                responseExplanationText = null;
            }
        }

        return Ok(new
        {
            success = true,
            feedbackId = feedbackRow.Id.ToString(),
            recommendationId = recommendation.Id.ToString(),
            sessionId = feedbackRow.SessionId?.ToString(),
            widgetCode = recommendation.Widget?.Code ?? "W_UNKNOWN",
            widgetTitle = recommendation.Widget?.Name ?? string.Empty,
            explanationText = responseExplanationText ?? string.Empty,
            usefulnessScore = feedbackRow.UsefulnessScore,
            trustScore = feedbackRow.TrustScore,
            comment = feedbackRow.Comment,
            feedbackAction = feedbackRow.FeedbackAction,
            createdAt = feedbackRow.CreatedAt.ToString("o"),
            evaluatedAt = feedbackRow.EvaluatedAt?.ToString("o"),
            message = "Đã lưu đánh giá mức độ hữu ích và tin tưởng đối với lời giải thích thành công."
        });
    }

    /// <summary>
    /// GET /api/recommendation-feedbacks/me
    /// Returns all explanation feedback records submitted by the current authenticated user.
    /// </summary>
    [HttpGet("me")]
    public async Task<IActionResult> GetMyExplanationFeedbacks(
        [FromQuery] string? sessionId = null,
        CancellationToken ct = default)
    {
        var (userId, _, _) = await User.GetVerifiedUserAndRoleAsync(_db, ct);

        var query = _db.RecommendationFeedbacks
            .AsNoTracking()
            .Include(f => f.Recommendation)
            .ThenInclude(r => r.Widget)
            .Where(f => f.UserId == userId && f.UsefulnessScore != null && f.TrustScore != null);

        if (!string.IsNullOrWhiteSpace(sessionId) && Guid.TryParse(sessionId, out var parsedSid))
        {
            query = query.Where(f => f.SessionId == parsedSid);
        }

        var rows = await query
            .OrderByDescending(f => f.EvaluatedAt ?? f.CreatedAt)
            .Select(f => new
            {
                f.Id,
                f.RecommendationId,
                f.SessionId,
                f.Recommendation.WidgetId,
                WidgetCode = f.Recommendation.Widget != null ? f.Recommendation.Widget.Code : "W_UNKNOWN",
                WidgetTitle = f.Recommendation.Widget != null ? f.Recommendation.Widget.Name : string.Empty,
                f.Recommendation.ModelName,
                f.Recommendation.ModelVersion,
                Reason = f.Recommendation.RecommendationReason,
                f.FeedbackAction,
                f.UsefulnessScore,
                f.TrustScore,
                f.Comment,
                f.CreatedAt,
                f.EvaluatedAt
            })
            .ToListAsync(ct);

        // Phase 4.3B (Batch B4, ESC-03): resolve ShowExplanations per linked session — feedback rows
        // whose session is currently at D2_OFF must have explanationText hidden; rows without a
        // linked session keep the current behavior. The DB still stores the reason.
        var linkedSessionIds = rows.Where(r => r.SessionId.HasValue).Select(r => r.SessionId!.Value).Distinct().ToList();
        Dictionary<Guid, bool> showBySession = new();
        if (linkedSessionIds.Count > 0)
        {
            showBySession = await _db.ExperimentSessions
                .AsNoTracking()
                .Where(s => linkedSessionIds.Contains(s.Id))
                .Select(s => new { s.Id, s.CurrentCondition, s.ShowExplanations })
                .ToDictionaryAsync(
                    s => s.Id,
                    s => AdaptiveDashboard.Backend.Services.ExperimentControlService.ResolveShowExplanationsForCondition(
                        s.CurrentCondition, s.ShowExplanations),
                    ct);
        }

        var items = rows.Select(r => new
        {
            feedbackId = r.Id.ToString(),
            recommendationId = r.RecommendationId.ToString(),
            sessionId = r.SessionId != null ? r.SessionId.Value.ToString() : null,
            widgetId = r.WidgetId.ToString(),
            widgetCode = r.WidgetCode,
            widgetTitle = r.WidgetTitle,
            modelName = r.ModelName,
            modelVersion = r.ModelVersion,
            explanationText = r.SessionId.HasValue && showBySession.TryGetValue(r.SessionId.Value, out var show) && !show
                ? (string?)null
                : (r.Reason ?? string.Empty),
            feedbackAction = r.FeedbackAction,
            usefulnessScore = r.UsefulnessScore!.Value,
            trustScore = r.TrustScore!.Value,
            comment = r.Comment,
            createdAt = r.CreatedAt.ToString("o"),
            evaluatedAt = (r.EvaluatedAt ?? r.CreatedAt).ToString("o")
        }).ToList();

        double avgUsefulness = items.Count > 0 ? Math.Round(items.Average(x => x.usefulnessScore), 2) : 0.0;
        double avgTrust = items.Count > 0 ? Math.Round(items.Average(x => x.trustScore), 2) : 0.0;

        return Ok(new
        {
            totalCount = items.Count,
            averageUsefulnessScore = avgUsefulness,
            averageTrustScore = avgTrust,
            items
        });
    }
}
