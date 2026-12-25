using AdaptiveDashboard.Backend.Data;
using AdaptiveDashboard.Backend.Entities;
using AdaptiveDashboard.Backend.Models;
using AdaptiveDashboard.Backend.Security;
using AdaptiveDashboard.Backend.Seeding;
using AdaptiveDashboard.Backend.Services;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace AdaptiveDashboard.Backend.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Roles = "LEADERSHIP,LECTURER,STUDENT,ADMIN")]
public class RecommendationsController : ControllerBase
{
    private readonly ApplicationDbContext _db;
    private readonly RecommendationEngineService _engine;

    public RecommendationsController(
        ApplicationDbContext db,
        RecommendationEngineService? engine = null)
    {
        _db = db;
        _engine = engine ?? new RecommendationEngineService(db);
    }

    public record AcceptRecommendationRequest(int? InteractionLatencyMs = null, string? Algorithm = null, Guid? EventId = null);
    public record RejectRecommendationRequest(string? RejectionReason = null, int? InteractionLatencyMs = null, Guid? EventId = null);
    public record UndoRecommendationRequest(Guid? EventId = null);
    public record PreviewRecommendationRequest(string? Algorithm = "A3", string? RecommendationId = null);

    /// <summary>
    /// Phase 4.4 (QD-3 Patch 6 FIX-04/05/06/15): 10-field impression telemetry payload.
    /// </summary>
    public record RecordImpressionRequest(
        Guid? EventId,
        Guid? ExperimentSessionId,
        string? DashboardCondition,
        Guid? CanonicalBatchId,
        Guid? RecommendationId,
        string? WidgetCode,
        int? Rank,
        double? VisibilityRatio,
        int? VisibleDurationMs,
        bool? IsResearchEligible,
        string? OccurredAt);

    public record AdaptedLayoutItemDto(
        string WidgetId,
        string WidgetCode,
        string Title,
        string Description,
        string Category,
        int PosX,
        int PosY,
        int Width,
        int Height,
        int MinWidth,
        int MinHeight,
        bool IsPinned,
        bool IsVisible,
        int DisplayOrder,
        bool IsMandatory);

    public record LayoutWidgetChangeDto(
        string WidgetId,
        string WidgetCode,
        string Title,
        string ChangeType,
        int OldPosX,
        int OldPosY,
        int OldWidth,
        int OldHeight,
        bool OldIsVisible,
        bool OldIsPinned,
        int NewPosX,
        int NewPosY,
        int NewWidth,
        int NewHeight,
        bool NewIsVisible,
        bool NewIsPinned,
        int Rank,
        double? Score,
        string Summary);

    private sealed record PreviewComputationResult(
        string CanonicalAlgorithm,
        string ModelName,
        string ModelVersion,
        Guid? TargetRecommendationId,
        Guid? TargetWidgetId,
        string? TargetWidgetCode,
        DashboardLayout? ActiveD2Layout,
        int CurrentVersion,
        bool CurrentCanUndo,
        List<AdaptedLayoutItemDto> CurrentItems,
        List<AdaptedLayoutItemDto> ProposedItems,
        List<LayoutWidgetChangeDto> Changes);

    /// <summary>
    /// Phase 4.2B (Batch C, E & F): Resolves active IN_PROGRESS ExperimentSession control flags
    /// (ActiveSessionId for phase-isolated telemetry, ShowExplanations synced with D2_OFF/D2_ON,
    /// plus AlgorithmVersion enforcement for non-researchers).
    /// </summary>
    private async Task<(Guid? ActiveSessionId, bool ShowExplanations, string? AlgorithmVersion, string? CurrentCondition, bool IsProfileFrozen, string? ExperimentPhase)> ResolveActiveSessionControlAsync(
        Guid userId,
        CancellationToken ct)
    {
        var participantCode = await _db.ExperimentSubjectMappings
            .AsNoTracking()
            .Where(m => m.UserId == userId)
            .Select(m => m.ParticipantCode)
            .FirstOrDefaultAsync(ct);

        if (string.IsNullOrWhiteSpace(participantCode))
        {
            return (null, true, null, null, false, null);
        }

        var activeSession = await _db.ExperimentSessions
            .AsNoTracking()
            .Where(s => s.ParticipantCode == participantCode && s.Status == ExperimentSessionStatuses.InProgress)
            .OrderByDescending(s => s.StartedAt)
            .Select(s => new { s.Id, s.ShowExplanations, s.CurrentCondition, s.AlgorithmVersion, s.IsProfileFrozen, s.ExperimentPhase })
            .FirstOrDefaultAsync(ct);

        if (activeSession == null)
        {
            return (null, true, null, null, false, null);
        }

        bool effectiveShow = ExperimentControlService.ResolveShowExplanationsForCondition(
            activeSession.CurrentCondition,
            activeSession.ShowExplanations);

        return (activeSession.Id, effectiveShow, activeSession.AlgorithmVersion, activeSession.CurrentCondition, activeSession.IsProfileFrozen, activeSession.ExperimentPhase);
    }

    private static bool IsAdaptationBlockedInCurrentCondition(Guid? activeSessionId, string roleCode, string? currentCondition)
    {
        // Phase 4.4 (B5 / F3-08): Only ADMIN bypasses controlled-session adaptation lock.
        return activeSessionId.HasValue &&
               roleCode != RoleCodes.Admin &&
               (string.Equals(currentCondition, ExperimentConditions.D0, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(currentCondition, ExperimentConditions.D1, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// Phase 4.3B (Batch B3, ESC-02): during a controlled IN_PROGRESS session the ranking
    /// algorithm is pinned to the session's configured AlgorithmVersion (default A3) —
    /// client-supplied algorithms are ignored. Shared by GET feed / Preview / Accept so the
    /// three entry points behave identically. researcher/coordinator (ADMIN, LEADERSHIP)
    /// bypass the pin at the call sites.
    /// </summary>
    private static string PinAlgorithmForControlledSession(string? sessionAlgVersion)
    {
        var pinnedAlg = sessionAlgVersion?.Split('-', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
        if (!string.IsNullOrWhiteSpace(pinnedAlg) &&
            RecommendationEngineService.TryNormalizeAlgorithm(pinnedAlg, out var normalizedPinned, out _, out _))
        {
            return normalizedPinned;
        }
        return "A3";
    }

    [HttpGet]
    public async Task<IActionResult> GetRecommendations(
        [FromQuery] string? algorithm = "A3",
        [FromQuery] bool refresh = false,
        CancellationToken ct = default)
    {
        if (!RecommendationEngineService.TryNormalizeAlgorithm(algorithm, out var canonicalAlg, out _, out _))
        {
            return BadRequest(new
            {
                message = $"Thuật toán '{algorithm}' không hợp lệ. Chỉ chấp nhận: POPULARITY, A0, A1, A2, A3, RECENCY_AWARE."
            });
        }

        var (userId, roleId, roleCode) = await User.GetVerifiedUserAndRoleAsync(_db, ct);
        var effectiveRoleId = roleCode == RoleCodes.Admin
            ? DatabaseSeeder.LeadershipRoleId
            : roleId;

        var (activeSessionId, showExplanations, sessionAlgVersion, sessionCurrentCondition, isProfileFrozen, sessionExperimentPhase) = await ResolveActiveSessionControlAsync(userId, ct);

        // Batch C + Phase 4.3B + Phase 4.4 (B5 / F3-08): Lock ranking algorithm to the session's
        // configured AlgorithmVersion (A3) for ALL non-ADMIN participants (including LEADERSHIP).
        if (activeSessionId.HasValue && roleCode != RoleCodes.Admin)
        {
            canonicalAlg = PinAlgorithmForControlledSession(sessionAlgVersion);
        }

        // Phase 4.3B + Phase 4.4 (B5 / F3-08): In D0/D1 controlled sessions, recommendations are
        // blocked at the backend for ALL non-ADMIN participants (including LEADERSHIP).
        if (activeSessionId.HasValue &&
            roleCode != RoleCodes.Admin &&
            (string.Equals(sessionCurrentCondition, ExperimentConditions.D0, StringComparison.OrdinalIgnoreCase) ||
             string.Equals(sessionCurrentCondition, ExperimentConditions.D1, StringComparison.OrdinalIgnoreCase)))
        {
            return Ok(new
            {
                batchId = (string?)null,
                mode = DashboardModes.D2RoleAndBehavior,
                algorithm = canonicalAlg,
                modelName = (string?)null,
                modelVersion = (string?)null,
                showExplanations,
                supportedAlgorithms = new[] { "A3", "A0", "A1", "A2", "POPULARITY", "RECENCY_AWARE" },
                recommendationsBlockedByExperiment = true,
                currentCondition = sessionCurrentCondition,
                recommendations = Array.Empty<object>(),
                message = $"Đề xuất chỉ khả dụng ở giai đoạn D2 của phiên thực nghiệm (điều kiện hiện hành: {sessionCurrentCondition})."
            });
        }

        // Phase 4.4 (QD3-07): In MAIN Study controlled sessions, forceRefresh CANNOT bypass cold-start guard;
        // in PILOT, existing forceRefresh behavior is preserved (W3-4 diagnostic).
        bool enforceMainColdStart = activeSessionId.HasValue &&
            roleCode != RoleCodes.Admin &&
            string.Equals(sessionExperimentPhase, ExperimentPhases.Main, StringComparison.OrdinalIgnoreCase);

        var batchResult = await _engine.GetOrGenerateRecommendationsAsync(
            userId: userId,
            roleId: effectiveRoleId,
            rawAlgorithm: canonicalAlg,
            forceRefresh: refresh,
            ct: ct,
            experimentSessionId: activeSessionId,
            dashboardCondition: sessionCurrentCondition,
            isProfileFrozen: isProfileFrozen,
            enforceControlledColdStart: enforceMainColdStart);

        return Ok(new
        {
            batchId = batchResult.BatchId.ToString(),
            mode = batchResult.Mode,
            algorithm = batchResult.AlgorithmCode,
            modelName = batchResult.ModelName,
            modelVersion = batchResult.ModelVersion,
            showExplanations,
            currentCondition = sessionCurrentCondition,
            supportedAlgorithms = new[] { "A3", "A0", "A1", "A2", "POPULARITY", "RECENCY_AWARE" },
            recommendations = batchResult.Recommendations.Select(r => new
            {
                recommendationId = r.RecommendationId.ToString(),
                batchId = r.BatchId.ToString(),
                widgetId = r.WidgetId.ToString(),
                widgetCode = r.WidgetCode,
                widgetTitle = r.WidgetTitle,
                widgetCategory = r.WidgetCategory,
                rank = r.Rank,
                // GAP-P1-05: In D2_OFF (showExplanations == false), redact quantitative score/match
                // breakdown alongside natural-language reason so RQ4 contrast stays clean (DB keeps full data).
                score = showExplanations ? (double?)r.Score : null,
                roleScore = showExplanations ? (double?)r.RoleScore : null,
                implicitScore = showExplanations ? (double?)r.ImplicitScoreNormalized : null,
                explicitScore = showExplanations ? (double?)r.ExplicitScoreNormalized : null,
                matchPercentage = showExplanations ? (int?)r.MatchPercentage : null,
                algorithm = r.AlgorithmCode,
                modelName = r.ModelName,
                modelVersion = r.ModelVersion,
                status = r.Status,
                reason = showExplanations ? r.Reason : (string?)null
            }).ToList()
        });
    }

    [HttpGet("history")]
    public async Task<IActionResult> GetRecommendationHistory(
        [FromQuery] string? status = null,
        [FromQuery] int limit = 30,
        CancellationToken ct = default)
    {
        var (userId, roleId, roleCode) = await User.GetVerifiedUserAndRoleAsync(_db, ct);
        var effectiveRoleId = roleCode == RoleCodes.Admin
            ? DatabaseSeeder.LeadershipRoleId
            : roleId;

        var (_, showExplanations, _, _, _, _) = await ResolveActiveSessionControlAsync(userId, ct);

        var query = _db.Recommendations
            .AsNoTracking()
            .Include(r => r.Widget)
            .Include(r => r.Feedback)
            .Where(r => r.UserId == userId && r.RoleId == effectiveRoleId);

        if (!string.IsNullOrWhiteSpace(status))
        {
            var normStatus = status.Trim().ToUpperInvariant();
            query = query.Where(r => r.Status == normStatus);
        }

        var items = await query
            .OrderByDescending(r => r.CreatedAt)
            .ThenBy(r => r.Rank)
            .Take(Math.Clamp(limit, 1, 200))
            .Select(r => new
            {
                recommendationId = r.Id.ToString(),
                batchId = r.BatchId.ToString(),
                widgetId = r.WidgetId.ToString(),
                widgetCode = r.Widget != null ? r.Widget.Code : "W_UNKNOWN",
                widgetTitle = r.Widget != null ? r.Widget.Name : string.Empty,
                rank = r.Rank,
                score = showExplanations ? (double?)r.Score : null,
                modelName = r.ModelName,
                modelVersion = r.ModelVersion,
                status = r.Status,
                reason = showExplanations ? r.RecommendationReason : null,
                createdAt = r.CreatedAt.ToString("o"),
                respondedAt = r.RespondedAt.HasValue ? r.RespondedAt.Value.ToString("o") : null,
                feedbackAction = r.Feedback != null ? r.Feedback.FeedbackAction : null,
                rejectionReason = r.Feedback != null ? r.Feedback.RejectionReason : null
            })
            .ToListAsync(ct);

        return Ok(new
        {
            totalCount = items.Count,
            items
        });
    }

    /// <summary>
    /// POST /api/recommendations/preview
    /// Tính toán bố cục D2 đề xuất (Current Layout vs Proposed D2 Layout) mà KHÔNG ghi đè layout hiện tại và KHÔNG tăng VersionNumber trong PostgreSQL.
    /// </summary>
    [HttpPost("preview")]
    public async Task<IActionResult> PreviewRecommendationLayout(
        [FromBody] PreviewRecommendationRequest? request = null,
        CancellationToken ct = default)
    {
        var (userId, roleId, roleCode) = await User.GetVerifiedUserAndRoleAsync(_db, ct);
        var effectiveRoleId = roleCode == RoleCodes.Admin ? DatabaseSeeder.LeadershipRoleId : roleId;

        var rawAlg = request?.Algorithm ?? "A3";
        if (!RecommendationEngineService.TryNormalizeAlgorithm(rawAlg, out var canonicalAlg, out _, out _))
        {
            return BadRequest(new
            {
                message = $"Thuật toán '{rawAlg}' không hợp lệ. Chỉ chấp nhận: POPULARITY, A0, A1, A2, A3, RECENCY_AWARE."
            });
        }

        var (activeSessionId, showExplanations, sessionAlgVersion, sessionCurrentCondition, _, _) = await ResolveActiveSessionControlAsync(userId, ct);

        // GAP-P1-04: Block Preview in D0/D1 during controlled experiment sessions
        if (IsAdaptationBlockedInCurrentCondition(activeSessionId, roleCode, sessionCurrentCondition))
        {
            return Conflict(new
            {
                message = $"Đề xuất thích ứng (Preview) bị khóa ở điều kiện {sessionCurrentCondition} trong phiên thực nghiệm kiểm soát.",
                currentCondition = sessionCurrentCondition
            });
        }

        // Phase 4.3B + Phase 4.4 (B5 / F3-08): Preview obeys the same controlled-session algorithm
        // lock as GET feed — only ADMIN bypasses.
        if (activeSessionId.HasValue && roleCode != RoleCodes.Admin)
        {
            canonicalAlg = PinAlgorithmForControlledSession(sessionAlgVersion);
        }

        Guid? targetRecId = null;
        Guid? targetWidgetId = null;

        if (!string.IsNullOrWhiteSpace(request?.RecommendationId))
        {
            if (!Guid.TryParse(request.RecommendationId, out var parsedRecId))
            {
                return BadRequest(new { message = "Mã gợi ý (recommendationId) không đúng định dạng UUID." });
            }

            var recRow = await _db.Recommendations
                .AsNoTracking()
                .FirstOrDefaultAsync(r => r.Id == parsedRecId, ct);

            if (recRow == null)
            {
                return NotFound(new { message = $"Không tìm thấy bản ghi gợi ý '{request.RecommendationId}'." });
            }

            if (recRow.UserId != userId)
            {
                return StatusCode(StatusCodes.Status403Forbidden, new
                {
                    message = "Không được phép xem trước gợi ý của người dùng khác."
                });
            }

            targetRecId = recRow.Id;
            targetWidgetId = recRow.WidgetId;
        }

        var preview = await ComputeD2AdaptationPreviewAsync(
            userId: userId,
            effectiveRoleId: effectiveRoleId,
            canonicalAlg: canonicalAlg,
            targetRecommendationId: targetRecId,
            targetWidgetId: targetWidgetId,
            experimentSessionId: activeSessionId,
            dashboardCondition: sessionCurrentCondition,
            showExplanations: showExplanations,
            ct: ct);

        string currentLayoutId = preview.ActiveD2Layout?.Id.ToString() ?? $"preview-base-d2-{roleCode.ToLowerInvariant()}";

        return Ok(new
        {
            success = true,
            isPreview = true,
            persisted = false,
            algorithm = preview.CanonicalAlgorithm,
            modelName = preview.ModelName,
            modelVersion = preview.ModelVersion,
            showExplanations,
            recommendationId = preview.TargetRecommendationId?.ToString(),
            targetWidgetCode = preview.TargetWidgetCode,
            currentVersion = preview.CurrentVersion,
            proposedVersion = preview.CurrentVersion, // Preview MUST NOT increment version number
            currentLayout = new
            {
                layoutId = currentLayoutId,
                role = roleCode,
                mode = DashboardModes.D2RoleAndBehavior,
                version = preview.CurrentVersion,
                isLocked = false,
                isDraggable = true,
                isResizable = true,
                canUndo = preview.CurrentCanUndo,
                items = preview.CurrentItems
            },
            proposedLayout = new
            {
                layoutId = $"preview-proposed-d2-{roleCode.ToLowerInvariant()}",
                role = roleCode,
                mode = DashboardModes.D2RoleAndBehavior,
                version = preview.CurrentVersion,
                isLocked = false,
                isDraggable = true,
                isResizable = true,
                canUndo = preview.CurrentCanUndo,
                items = preview.ProposedItems
            },
            changes = preview.Changes,
            message = "Đã tạo bản xem trước bố cục D2 thích ứng (chưa ghi vào cơ sở dữ liệu)."
        });
    }

    [HttpPost("{id}/accept")]
    public async Task<IActionResult> AcceptRecommendation(
        [FromRoute] string id,
        [FromBody] AcceptRecommendationRequest? body = null,
        CancellationToken ct = default)
    {
        var (userId, roleId, roleCode) = await User.GetVerifiedUserAndRoleAsync(_db, ct);
        var effectiveRoleId = roleCode == RoleCodes.Admin ? DatabaseSeeder.LeadershipRoleId : roleId;

        if (!Guid.TryParse(id, out var recId))
        {
            return BadRequest(new { message = "Mã gợi ý (recommendationId) không đúng định dạng UUID." });
        }

        // Phase 4.4 (B4 / FIX-11 / FIX-20): Serialize decision mutation per Recommendation with FOR UPDATE
        await using var tx = await BeginRecommendationSerializedTransactionAsync(recId, ct);

        var existing = await _db.Recommendations
            .Include(r => r.Widget)
            .Include(r => r.Feedback)
            .FirstOrDefaultAsync(r => r.Id == recId, ct);

        if (existing == null)
        {
            return NotFound(new { message = $"Không tìm thấy bản ghi gợi ý '{id}'." });
        }

        if (existing.UserId != userId)
        {
            return StatusCode(StatusCodes.Status403Forbidden, new
            {
                message = "Không được phép thao tác trên gợi ý của người dùng khác."
            });
        }

        var rawAlg = body?.Algorithm;
        if (string.IsNullOrWhiteSpace(rawAlg))
        {
            rawAlg = existing.ModelVersion switch
            {
                "A0-ROLE_ONLY" => "A0",
                "A1-ROLE_IMPLICIT" => "A1",
                "A2-ROLE_EXPLICIT" => "A2",
                "POPULARITY-v1" => "POPULARITY",
                "RECENCY_AWARE-v1" => "RECENCY_AWARE",
                _ => "A3"
            };
        }

        RecommendationEngineService.TryNormalizeAlgorithm(rawAlg, out var canonicalAlg, out _, out _);

        var (activeSessionId, showExplanations, sessionAlgVersion, sessionCurrentCondition, isProfileFrozen, _) = await ResolveActiveSessionControlAsync(userId, ct);

        // GAP-P1-04: Block Accept in D0/D1 during controlled experiment sessions
        if (IsAdaptationBlockedInCurrentCondition(activeSessionId, roleCode, sessionCurrentCondition))
        {
            return Conflict(new
            {
                message = $"Chấp nhận đề xuất thích ứng (Accept) bị khóa ở điều kiện {sessionCurrentCondition} trong phiên thực nghiệm kiểm soát.",
                currentCondition = sessionCurrentCondition
            });
        }

        // Phase 4.4 (B5 / F3-08): Only ADMIN bypasses controlled-session algorithm pin.
        if (activeSessionId.HasValue && roleCode != RoleCodes.Admin)
        {
            canonicalAlg = PinAlgorithmForControlledSession(sessionAlgVersion);
        }

        // Phase 4.4 (FIX-11 / FIX-20): Pre-check EventId idempotency before mutating state
        var decisionEventId = body?.EventId ?? Guid.NewGuid();
        var effectiveSessionId = existing.ExperimentSessionId ?? activeSessionId;
        var effectiveCondition = existing.DashboardCondition ?? sessionCurrentCondition;
        var widgetCodeForHash = existing.Widget?.Code ?? "W_UNKNOWN";
        var semanticHash = ComputeDecisionSemanticHash(
            effectiveSessionId, effectiveCondition, existing.BatchId, existing.Id, widgetCodeForHash, "ACCEPT");

        if (body?.EventId.HasValue == true)
        {
            var dupCheck = await CheckExistingDecisionEventIdAsync(body.EventId.Value, semanticHash, ct);
            if (dupCheck.Found)
            {
                if (!dupCheck.PayloadMatches)
                {
                    return Conflict(new
                    {
                        message = "EventId đã tồn tại với nội dung nghiệp vụ khác (ClientSemanticPayload conflict).",
                        eventId = body.EventId.Value.ToString()
                    });
                }

                return Ok(new
                {
                    success = true,
                    idempotentReplay = true,
                    eventId = body.EventId.Value.ToString(),
                    recommendationId = existing.Id.ToString(),
                    batchId = existing.BatchId.ToString(),
                    widgetId = existing.WidgetId.ToString(),
                    widgetCode = existing.Widget?.Code,
                    status = existing.Status,
                    algorithm = canonicalAlg,
                    respondedAt = existing.RespondedAt?.ToString("o"),
                    message = "Yêu cầu Accept trùng EventId (idempotent replay)."
                });
            }
        }

        // BUG-P6-02 Fix: Compute and apply the adapted D2 layout into PostgreSQL with TriggerSource = AI_ADAPTATION
        var preview = await ComputeD2AdaptationPreviewAsync(
            userId: userId,
            effectiveRoleId: effectiveRoleId,
            canonicalAlg: canonicalAlg,
            targetRecommendationId: existing.Id,
            targetWidgetId: existing.WidgetId,
            experimentSessionId: activeSessionId,
            dashboardCondition: sessionCurrentCondition,
            showExplanations: showExplanations,
            ct: ct);

        var nowUtc = DateTimeOffset.UtcNow;
        bool wasAlreadyAccepted = string.Equals(existing.Status, RecommendationStatuses.Accepted, StringComparison.OrdinalIgnoreCase);

        // Phase 4.3B (Batch B6, ESC-06/B-12): accept is idempotent — when this recommendation was
        // already accepted and its AI_ADAPTATION layout is still active, return the current state
        // WITHOUT creating a new layout version (layout history must not bloat on retry).
        if (wasAlreadyAccepted)
        {
            var adaptedForThisRec = await FindActiveAdaptedLayoutForRecommendationAsync(
                userId, effectiveRoleId, existing.Id, ct);

            if (adaptedForThisRec != null)
            {
                return Ok(new
                {
                    success = true,
                    recommendationId = existing.Id.ToString(),
                    batchId = existing.BatchId.ToString(),
                    widgetId = existing.WidgetId.ToString(),
                    widgetCode = existing.Widget?.Code,
                    status = existing.Status,
                    algorithm = canonicalAlg,
                    respondedAt = existing.RespondedAt?.ToString("o"),
                    layout = new
                    {
                        layoutId = adaptedForThisRec.Id.ToString(),
                        role = roleCode,
                        mode = adaptedForThisRec.DashboardMode,
                        version = adaptedForThisRec.VersionNumber,
                        triggerSource = adaptedForThisRec.TriggerSource,
                        parentLayoutId = adaptedForThisRec.ParentLayoutId?.ToString(),
                        isLocked = false,
                        isDraggable = true,
                        isResizable = true,
                        canUndo = adaptedForThisRec.ParentLayoutId.HasValue,
                        items = preview.CurrentItems
                    },
                    changes = preview.Changes,
                    message = "Đề xuất đã được chấp nhận trước đó — giữ nguyên bố cục thích ứng hiện tại (không tạo phiên bản mới)."
                });
            }
        }

        existing.Status = RecommendationStatuses.Accepted;
        existing.RespondedAt = nowUtc;
        existing.ExperimentSessionId ??= activeSessionId;
        existing.DashboardCondition ??= sessionCurrentCondition;

        // GAP-P0-04: Never mutate UserPreferences.ExplicitScore when IsProfileFrozen == true (D2 EVALUATION)
        if (!wasAlreadyAccepted && !isProfileFrozen)
        {
            await ApplyRecommendationExplicitFeedbackAsync(userId, effectiveRoleId, existing.WidgetId, +1.5, nowUtc, ct);
        }

        if (existing.Feedback == null)
        {
            _db.RecommendationFeedbacks.Add(new RecommendationFeedback
            {
                Id = Guid.NewGuid(),
                RecommendationId = existing.Id,
                UserId = userId,
                // Phase 4.3B (Batch B5, ESC-05) + Pre-Pilot Patch (GAP-P1-02): link session & condition
                SessionId = activeSessionId,
                DashboardCondition = sessionCurrentCondition,
                FeedbackAction = RecommendationFeedbackActions.Accepted,
                InteractionLatencyMs = body?.InteractionLatencyMs != null && body.InteractionLatencyMs >= 0
                    ? body.InteractionLatencyMs
                    : null,
                CreatedAt = nowUtc
            });
        }
        else
        {
            existing.Feedback.FeedbackAction = RecommendationFeedbackActions.Accepted;
            existing.Feedback.RejectionReason = null;
            // Phase 4.3B (Batch B5, ESC-05) + Pre-Pilot Patch (GAP-P1-02): backfill session & condition
            existing.Feedback.SessionId ??= activeSessionId;
            existing.Feedback.DashboardCondition ??= sessionCurrentCondition;
            if (body?.InteractionLatencyMs != null && body.InteractionLatencyMs >= 0)
            {
                existing.Feedback.InteractionLatencyMs = body.InteractionLatencyMs;
            }
        }

        // Ensure baseline v1 exists if the user had no D2 layout in DB yet, so Undo (ParentLayoutId) always restores the exact pre-adaptation state
        var activeD2Layouts = await _db.DashboardLayouts
            .Include(l => l.Items)
            .Where(l => l.UserId == userId &&
                        l.RoleId == effectiveRoleId &&
                        l.DashboardMode == DashboardModes.D2RoleAndBehavior &&
                        l.IsActive)
            .OrderByDescending(l => l.VersionNumber)
            .ToListAsync(ct);

        DashboardLayout? parentActiveLayout = activeD2Layouts.FirstOrDefault();

        var maxVersion = await _db.DashboardLayouts
            .Where(l => l.UserId == userId &&
                        l.RoleId == effectiveRoleId &&
                        l.DashboardMode == DashboardModes.D2RoleAndBehavior)
            .Select(l => (int?)l.VersionNumber)
            .MaxAsync(ct) ?? 0;

        if (parentActiveLayout == null)
        {
            int baseVersion = maxVersion + 1;
            parentActiveLayout = new DashboardLayout
            {
                Id = Guid.NewGuid(),
                UserId = userId,
                RoleId = effectiveRoleId,
                DashboardMode = DashboardModes.D2RoleAndBehavior,
                VersionNumber = baseVersion,
                LayoutName = "D2 Default Role Layout",
                IsActive = false,
                TriggerSource = LayoutTriggerSources.RoleTemplate,
                ParentLayoutId = null,
                GridColumns = 12,
                CreatedAt = nowUtc.AddMilliseconds(-10),
                Items = preview.CurrentItems.Select(ci => new DashboardLayoutItem
                {
                    Id = Guid.NewGuid(),
                    WidgetId = Guid.Parse(ci.WidgetId),
                    PositionX = ci.PosX,
                    PositionY = ci.PosY,
                    Width = ci.Width,
                    Height = ci.Height,
                    DisplayOrder = ci.DisplayOrder,
                    IsVisible = ci.IsVisible,
                    IsPinned = ci.IsPinned
                }).ToList()
            };
            _db.DashboardLayouts.Add(parentActiveLayout);
            await _db.SaveChangesAsync(ct);
            maxVersion = baseVersion;
        }
        else
        {
            foreach (var old in activeD2Layouts)
            {
                old.IsActive = false;
            }
            await _db.SaveChangesAsync(ct);
        }

        int nextVersion = maxVersion + 1;
        var adaptedLayout = new DashboardLayout
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            RoleId = effectiveRoleId,
            DashboardMode = DashboardModes.D2RoleAndBehavior,
            VersionNumber = nextVersion,
            LayoutName = $"D2 AI Adapted Layout v{nextVersion} ({canonicalAlg})",
            // Phase 4.3B (Batch B6) + Phase 4.4 (Source Contract #3 / FIX-18):
            // Track source recommendation in Metadata + ExperimentSessionId/DashboardCondition columns.
            Metadata = BuildAdaptationLayoutMetadata(existing.Id),
            ExperimentSessionId = effectiveSessionId,
            DashboardCondition = effectiveCondition,
            IsActive = true,
            TriggerSource = LayoutTriggerSources.AiAdaptation,
            ParentLayoutId = parentActiveLayout.Id,
            GridColumns = 12,
            CreatedAt = nowUtc,
            Items = preview.ProposedItems.Select(pi => new DashboardLayoutItem
            {
                Id = Guid.NewGuid(),
                WidgetId = Guid.Parse(pi.WidgetId),
                PositionX = pi.PosX,
                PositionY = pi.PosY,
                Width = pi.Width,
                Height = pi.Height,
                DisplayOrder = pi.DisplayOrder,
                IsVisible = pi.IsVisible,
                IsPinned = pi.IsPinned
            }).ToList()
        };

        _db.DashboardLayouts.Add(adaptedLayout);

        // Phase 4.4 (B3 / FIX-08 / FIX-09 / FIX-11): Append ACCEPT event to DecisionEventHistory
        await AppendDecisionEventAsync(
            eventId: decisionEventId,
            experimentSessionId: effectiveSessionId,
            dashboardCondition: effectiveCondition,
            canonicalBatchId: existing.BatchId,
            recommendationId: existing.Id,
            widgetCode: widgetCodeForHash,
            eventType: "ACCEPT",
            actorUserId: userId,
            clientSemanticHash: semanticHash,
            createdAtUtc: nowUtc,
            ct: ct);

        try
        {
            await _db.SaveChangesAsync(ct);
            if (tx != null)
            {
                await tx.CommitAsync(ct);
            }
        }
        catch (DbUpdateException ex) when (ex.InnerException is Npgsql.PostgresException pg && pg.SqlState == "23505")
        {
            if (tx != null)
            {
                await tx.RollbackAsync(ct);
            }
            _db.ChangeTracker.Clear();

            var recovered = await CheckExistingDecisionEventIdAsync(decisionEventId, semanticHash, ct);
            if (recovered.Found && recovered.PayloadMatches)
            {
                return Ok(new
                {
                    success = true,
                    idempotentReplay = true,
                    eventId = decisionEventId.ToString(),
                    recommendationId = existing.Id.ToString(),
                    status = RecommendationStatuses.Accepted,
                    message = "Yêu cầu Accept trùng EventId (khôi phục sau 23505)."
                });
            }

            return Conflict(new
            {
                message = "Xung đột đồng thời hoặc trùng EventId với payload khác khi chấp nhận đề xuất.",
                eventId = decisionEventId.ToString()
            });
        }

        var updatedLayoutDto = new
        {
            layoutId = adaptedLayout.Id.ToString(),
            role = roleCode,
            mode = adaptedLayout.DashboardMode,
            version = adaptedLayout.VersionNumber,
            triggerSource = adaptedLayout.TriggerSource,
            parentLayoutId = adaptedLayout.ParentLayoutId?.ToString(),
            isLocked = false,
            isDraggable = true,
            isResizable = true,
            canUndo = adaptedLayout.ParentLayoutId.HasValue,
            items = preview.ProposedItems
        };

        return Ok(new
        {
            success = true,
            recommendationId = existing.Id.ToString(),
            batchId = existing.BatchId.ToString(),
            widgetId = existing.WidgetId.ToString(),
            widgetCode = existing.Widget?.Code,
            status = existing.Status,
            algorithm = canonicalAlg,
            respondedAt = nowUtc.ToString("o"),
            layout = updatedLayoutDto,
            changes = preview.Changes,
            message = $"Đã chấp nhận đề xuất '{existing.Widget?.Code}' và áp dụng bố cục thích ứng D2 (v{adaptedLayout.VersionNumber})."
        });
    }

    /// <summary>
    /// Phase 4.3B (Batch B6, ESC-06/ESC-12): undoes a previous Accept or Reject decision exactly once.
    /// - Deactivates the AI_ADAPTATION layout created by this recommendation's Accept and
    ///   reactivates its parent (layout returns to the pre-adaptation state).
    /// - Records FeedbackAction = UNDO and reverses the ExplicitScore delta symmetrically
    ///   (-1.5 for a previous Accept, +1.5 for a previous Reject, clamped to [-3, 3]).
    /// - Repeated undo is a no-op.
    /// </summary>
    [HttpPost("{id}/undo")]
    public async Task<IActionResult> UndoRecommendationDecision(
        [FromRoute] string id,
        [FromBody] UndoRecommendationRequest? body = null,
        CancellationToken ct = default)
    {
        var (userId, roleId, roleCode) = await User.GetVerifiedUserAndRoleAsync(_db, ct);
        var effectiveRoleId = roleCode == RoleCodes.Admin ? DatabaseSeeder.LeadershipRoleId : roleId;

        if (!Guid.TryParse(id, out var recId))
        {
            return BadRequest(new { message = "Mã gợi ý (recommendationId) không đúng định dạng UUID." });
        }

        await using var tx = await BeginRecommendationSerializedTransactionAsync(recId, ct);

        var existing = await _db.Recommendations
            .Include(r => r.Widget)
            .Include(r => r.Feedback)
            .FirstOrDefaultAsync(r => r.Id == recId, ct);

        if (existing == null)
        {
            return NotFound(new { message = $"Không tìm thấy bản ghi gợi ý '{id}'." });
        }

        if (existing.UserId != userId)
        {
            return StatusCode(StatusCodes.Status403Forbidden, new
            {
                message = "Không được phép thao tác trên gợi ý của người dùng khác."
            });
        }

        var (activeSessionId, _, _, sessionCurrentCondition, isProfileFrozen, _) = await ResolveActiveSessionControlAsync(userId, ct);

        if (IsAdaptationBlockedInCurrentCondition(activeSessionId, roleCode, sessionCurrentCondition))
        {
            return Conflict(new
            {
                message = $"Hoàn tác quyết định đề xuất (Undo) bị khóa ở điều kiện {sessionCurrentCondition} trong phiên thực nghiệm kiểm soát.",
                currentCondition = sessionCurrentCondition
            });
        }

        var undoEventId = body?.EventId ?? Guid.NewGuid();
        var effectiveSessionId = existing.ExperimentSessionId ?? activeSessionId;
        var effectiveCondition = existing.DashboardCondition ?? sessionCurrentCondition;
        var widgetCodeForHash = existing.Widget?.Code ?? "W_UNKNOWN";
        var semanticHash = ComputeDecisionSemanticHash(
            effectiveSessionId, effectiveCondition, existing.BatchId, existing.Id, widgetCodeForHash, "UNDO");

        if (body?.EventId.HasValue == true)
        {
            var dupCheck = await CheckExistingDecisionEventIdAsync(body.EventId.Value, semanticHash, ct);
            if (dupCheck.Found)
            {
                if (!dupCheck.PayloadMatches)
                {
                    return Conflict(new
                    {
                        message = "EventId đã tồn tại với nội dung nghiệp vụ khác (ClientSemanticPayload conflict).",
                        eventId = body.EventId.Value.ToString()
                    });
                }

                return Ok(new
                {
                    success = true,
                    idempotentReplay = true,
                    undone = true,
                    eventId = body.EventId.Value.ToString(),
                    recommendationId = existing.Id.ToString(),
                    status = existing.Status,
                    message = "Yêu cầu Undo trùng EventId (idempotent replay)."
                });
            }
        }

        var feedback = existing.Feedback;
        var previousAction = feedback?.FeedbackAction;

        if (feedback == null || previousAction == RecommendationFeedbackActions.Undo)
        {
            return Ok(new
            {
                success = true,
                undone = false,
                recommendationId = existing.Id.ToString(),
                message = "Không có quyết định nào để hoàn tác (undo lặp là no-op)."
            });
        }

        if (previousAction is not (RecommendationFeedbackActions.Accepted or RecommendationFeedbackActions.Rejected))
        {
            return Ok(new
            {
                success = true,
                undone = false,
                recommendationId = existing.Id.ToString(),
                message = "Phản hồi hiện tại không phải quyết định Accept/Reject — không thể hoàn tác."
            });
        }

        var nowUtc = DateTimeOffset.UtcNow;

        // 1. Roll back the AI_ADAPTATION layout created by this recommendation's Accept (if any).
        // Two separate SaveChanges calls guarantee the statement order so the partial unique
        // index IX_DashboardLayouts_ActiveUnique never sees two active D2 layouts at once.
        var adaptedLayout = await FindActiveAdaptedLayoutForRecommendationAsync(
            userId, effectiveRoleId, existing.Id, ct);
        string? restoredLayoutId = null;

        if (adaptedLayout != null)
        {
            adaptedLayout.IsActive = false;
            await _db.SaveChangesAsync(ct);

            if (adaptedLayout.ParentLayoutId.HasValue)
            {
                var parent = await _db.DashboardLayouts.FirstOrDefaultAsync(
                    l => l.Id == adaptedLayout.ParentLayoutId.Value, ct);
                if (parent != null)
                {
                    parent.IsActive = true;
                    restoredLayoutId = parent.Id.ToString();
                    await _db.SaveChangesAsync(ct);
                }
            }
        }

        // 2. Reverse the explicit feedback delta exactly once ONLY when !isProfileFrozen (GAP-P0-04)
        if (!isProfileFrozen)
        {
            if (previousAction == RecommendationFeedbackActions.Accepted)
            {
                await ApplyRecommendationExplicitFeedbackAsync(userId, effectiveRoleId, existing.WidgetId, -1.5, nowUtc, ct);
            }
            else if (previousAction == RecommendationFeedbackActions.Rejected)
            {
                await ApplyRecommendationExplicitFeedbackAsync(userId, effectiveRoleId, existing.WidgetId, +1.5, nowUtc, ct);
            }
        }

        // 3. Record the undo while preserving previousAction metadata (GAP-P1-03) and reset status
        feedback!.FeedbackAction = RecommendationFeedbackActions.Undo;
        feedback.SessionId ??= activeSessionId ?? existing.ExperimentSessionId;
        feedback.DashboardCondition ??= sessionCurrentCondition ?? existing.DashboardCondition;
        if (string.IsNullOrWhiteSpace(feedback.Comment))
        {
            feedback.Comment = JsonSerializer.Serialize(new
            {
                previousAction,
                undoneVia = "RECOMMENDATION_UNDO",
                undoneAtUtc = nowUtc.ToString("o")
            });
        }
        existing.Status = RecommendationStatuses.Pending;

        // Phase 4.4 (B3 / FIX-08 / FIX-09 / FIX-11): Append UNDO event to DecisionEventHistory
        await AppendDecisionEventAsync(
            eventId: undoEventId,
            experimentSessionId: effectiveSessionId,
            dashboardCondition: effectiveCondition,
            canonicalBatchId: existing.BatchId,
            recommendationId: existing.Id,
            widgetCode: widgetCodeForHash,
            eventType: "UNDO",
            actorUserId: userId,
            clientSemanticHash: semanticHash,
            createdAtUtc: nowUtc,
            ct: ct);

        try
        {
            await _db.SaveChangesAsync(ct);
            if (tx != null)
            {
                await tx.CommitAsync(ct);
            }
        }
        catch (DbUpdateException ex) when (ex.InnerException is Npgsql.PostgresException pg && pg.SqlState == "23505")
        {
            if (tx != null)
            {
                await tx.RollbackAsync(ct);
            }
            _db.ChangeTracker.Clear();

            var recovered = await CheckExistingDecisionEventIdAsync(undoEventId, semanticHash, ct);
            if (recovered.Found && recovered.PayloadMatches)
            {
                return Ok(new
                {
                    success = true,
                    idempotentReplay = true,
                    undone = true,
                    eventId = undoEventId.ToString(),
                    recommendationId = existing.Id.ToString(),
                    status = RecommendationStatuses.Pending,
                    message = "Yêu cầu Undo trùng EventId (khôi phục sau 23505)."
                });
            }

            return Conflict(new
            {
                message = "Xung đột đồng thời hoặc trùng EventId với payload khác khi hoàn tác đề xuất.",
                eventId = undoEventId.ToString()
            });
        }

        return Ok(new
        {
            success = true,
            undone = true,
            recommendationId = existing.Id.ToString(),
            status = existing.Status,
            feedbackAction = feedback.FeedbackAction,
            previousAction,
            profileFrozen = isProfileFrozen,
            restoredLayoutId,
            message = "Đã hoàn tác quyết định trước đó và khôi phục bố cục gốc."
        });
    }

    [HttpPost("{id}/reject")]
    public async Task<IActionResult> RejectRecommendation(
        [FromRoute] string id,
        [FromBody] RejectRecommendationRequest? body = null,
        CancellationToken ct = default)
    {
        var (userId, roleId, roleCode) = await User.GetVerifiedUserAndRoleAsync(_db, ct);

        if (!Guid.TryParse(id, out var recId))
        {
            return BadRequest(new { message = "Mã gợi ý (recommendationId) không đúng định dạng UUID." });
        }

        await using var tx = await BeginRecommendationSerializedTransactionAsync(recId, ct);

        var existing = await _db.Recommendations
            .Include(r => r.Widget)
            .Include(r => r.Feedback)
            .FirstOrDefaultAsync(r => r.Id == recId, ct);

        if (existing == null)
        {
            return NotFound(new { message = $"Không tìm thấy bản ghi gợi ý '{id}'." });
        }

        if (existing.UserId != userId)
        {
            return StatusCode(StatusCodes.Status403Forbidden, new
            {
                message = "Không được phép thao tác trên gợi ý của người dùng khác."
            });
        }

        var (activeSessionId, _, _, sessionCurrentCondition, isProfileFrozen, _) = await ResolveActiveSessionControlAsync(userId, ct);

        // GAP-P1-04: Block Reject in D0/D1 during controlled experiment sessions
        if (IsAdaptationBlockedInCurrentCondition(activeSessionId, roleCode, sessionCurrentCondition))
        {
            return Conflict(new
            {
                message = $"Từ chối đề xuất thích ứng (Reject) bị khóa ở điều kiện {sessionCurrentCondition} trong phiên thực nghiệm kiểm soát.",
                currentCondition = sessionCurrentCondition
            });
        }

        var rejectEventId = body?.EventId ?? Guid.NewGuid();
        var effectiveSessionId = existing.ExperimentSessionId ?? activeSessionId;
        var effectiveCondition = existing.DashboardCondition ?? sessionCurrentCondition;
        var widgetCodeForHash = existing.Widget?.Code ?? "W_UNKNOWN";
        var semanticHash = ComputeDecisionSemanticHash(
            effectiveSessionId, effectiveCondition, existing.BatchId, existing.Id, widgetCodeForHash, "REJECT");

        if (body?.EventId.HasValue == true)
        {
            var dupCheck = await CheckExistingDecisionEventIdAsync(body.EventId.Value, semanticHash, ct);
            if (dupCheck.Found)
            {
                if (!dupCheck.PayloadMatches)
                {
                    return Conflict(new
                    {
                        message = "EventId đã tồn tại với nội dung nghiệp vụ khác (ClientSemanticPayload conflict).",
                        eventId = body.EventId.Value.ToString()
                    });
                }

                return Ok(new
                {
                    success = true,
                    idempotentReplay = true,
                    eventId = body.EventId.Value.ToString(),
                    recommendationId = existing.Id.ToString(),
                    batchId = existing.BatchId.ToString(),
                    widgetId = existing.WidgetId.ToString(),
                    widgetCode = existing.Widget?.Code,
                    status = existing.Status,
                    sessionId = activeSessionId?.ToString(),
                    dashboardCondition = sessionCurrentCondition,
                    profileFrozen = isProfileFrozen,
                    respondedAt = existing.RespondedAt?.ToString("o"),
                    message = "Yêu cầu Reject trùng EventId (idempotent replay)."
                });
            }
        }

        var nowUtc = DateTimeOffset.UtcNow;
        bool wasAlreadyRejected = string.Equals(existing.Status, RecommendationStatuses.Rejected, StringComparison.OrdinalIgnoreCase);
        existing.Status = RecommendationStatuses.Rejected;
        existing.RespondedAt = nowUtc;
        existing.ExperimentSessionId ??= activeSessionId;
        existing.DashboardCondition ??= sessionCurrentCondition;

        // GAP-P0-04: Never mutate UserPreferences.ExplicitScore when IsProfileFrozen == true (D2 EVALUATION)
        if (!wasAlreadyRejected && !isProfileFrozen)
        {
            var effectiveRoleId = roleCode == RoleCodes.Admin ? DatabaseSeeder.LeadershipRoleId : roleId;
            await ApplyRecommendationExplicitFeedbackAsync(userId, effectiveRoleId, existing.WidgetId, -1.5, nowUtc, ct);
        }

        if (existing.Feedback == null)
        {
            _db.RecommendationFeedbacks.Add(new RecommendationFeedback
            {
                Id = Guid.NewGuid(),
                RecommendationId = existing.Id,
                UserId = userId,
                // GAP-P1-01 & GAP-P1-02: Always link SessionId and DashboardCondition on Reject
                SessionId = activeSessionId,
                DashboardCondition = sessionCurrentCondition,
                FeedbackAction = RecommendationFeedbackActions.Rejected,
                RejectionReason = body?.RejectionReason,
                InteractionLatencyMs = body?.InteractionLatencyMs != null && body.InteractionLatencyMs >= 0
                    ? body.InteractionLatencyMs
                    : null,
                CreatedAt = nowUtc
            });
        }
        else
        {
            existing.Feedback.FeedbackAction = RecommendationFeedbackActions.Rejected;
            existing.Feedback.RejectionReason = body?.RejectionReason;
            existing.Feedback.SessionId ??= activeSessionId;
            existing.Feedback.DashboardCondition ??= sessionCurrentCondition;
            if (body?.InteractionLatencyMs != null && body.InteractionLatencyMs >= 0)
            {
                existing.Feedback.InteractionLatencyMs = body.InteractionLatencyMs;
            }
        }

        // Phase 4.4 (B3 / FIX-08 / FIX-09 / FIX-11): Append REJECT event to DecisionEventHistory
        await AppendDecisionEventAsync(
            eventId: rejectEventId,
            experimentSessionId: effectiveSessionId,
            dashboardCondition: effectiveCondition,
            canonicalBatchId: existing.BatchId,
            recommendationId: existing.Id,
            widgetCode: widgetCodeForHash,
            eventType: "REJECT",
            actorUserId: userId,
            clientSemanticHash: semanticHash,
            createdAtUtc: nowUtc,
            ct: ct);

        try
        {
            await _db.SaveChangesAsync(ct);
            if (tx != null)
            {
                await tx.CommitAsync(ct);
            }
        }
        catch (DbUpdateException ex) when (ex.InnerException is Npgsql.PostgresException pg && pg.SqlState == "23505")
        {
            if (tx != null)
            {
                await tx.RollbackAsync(ct);
            }
            _db.ChangeTracker.Clear();

            var recovered = await CheckExistingDecisionEventIdAsync(rejectEventId, semanticHash, ct);
            if (recovered.Found && recovered.PayloadMatches)
            {
                return Ok(new
                {
                    success = true,
                    idempotentReplay = true,
                    eventId = rejectEventId.ToString(),
                    recommendationId = existing.Id.ToString(),
                    status = RecommendationStatuses.Rejected,
                    message = "Yêu cầu Reject trùng EventId (khôi phục sau 23505)."
                });
            }

            return Conflict(new
            {
                message = "Xung đột đồng thời hoặc trùng EventId với payload khác khi từ chối đề xuất.",
                eventId = rejectEventId.ToString()
            });
        }

        return Ok(new
        {
            success = true,
            recommendationId = existing.Id.ToString(),
            batchId = existing.BatchId.ToString(),
            widgetId = existing.WidgetId.ToString(),
            widgetCode = existing.Widget?.Code,
            status = existing.Status,
            sessionId = activeSessionId?.ToString(),
            dashboardCondition = sessionCurrentCondition,
            profileFrozen = isProfileFrozen,
            respondedAt = nowUtc.ToString("o"),
            message = "Đã từ chối đề xuất và lưu phản hồi vào cơ sở dữ liệu."
        });
    }

    /// <summary>
    /// Phase 4.4 (QD-3 Patch 6 FIX-04/05/06/15): POST /api/recommendations/impressions
    /// Persists a 10-field RecommendationImpressionEvent with global EventId idempotency.
    /// </summary>
    [HttpPost("impressions")]
    public async Task<IActionResult> RecordImpressionEvent(
        [FromBody] RecordImpressionRequest? request,
        CancellationToken ct = default)
    {
        var (userId, _, _) = await User.GetVerifiedUserAndRoleAsync(_db, ct);

        if (request == null ||
            !request.EventId.HasValue || request.EventId.Value == Guid.Empty ||
            !request.ExperimentSessionId.HasValue || request.ExperimentSessionId.Value == Guid.Empty ||
            string.IsNullOrWhiteSpace(request.DashboardCondition) ||
            !request.CanonicalBatchId.HasValue || request.CanonicalBatchId.Value == Guid.Empty ||
            !request.RecommendationId.HasValue || request.RecommendationId.Value == Guid.Empty ||
            string.IsNullOrWhiteSpace(request.WidgetCode) ||
            !request.Rank.HasValue || request.Rank.Value <= 0 ||
            !request.VisibilityRatio.HasValue || request.VisibilityRatio.Value < 0.0 || request.VisibilityRatio.Value > 1.0 ||
            !request.VisibleDurationMs.HasValue || request.VisibleDurationMs.Value < 0 ||
            !request.IsResearchEligible.HasValue ||
            string.IsNullOrWhiteSpace(request.OccurredAt) ||
            !DateTimeOffset.TryParse(request.OccurredAt, out var occurredAtUtc))
        {
            return BadRequest(new
            {
                message = "Thiếu hoặc sai định dạng một trong 10 trường bắt buộc của Impression Event (EventId, ExperimentSessionId, DashboardCondition, CanonicalBatchId, RecommendationId, WidgetCode, Rank, VisibilityRatio [0..1], VisibleDurationMs >= 0, IsResearchEligible, OccurredAt)."
            });
        }

        var normCondition = request.DashboardCondition.Trim().ToUpperInvariant();
        if (normCondition is not (ExperimentConditions.D2Off or ExperimentConditions.D2On))
        {
            return BadRequest(new
            {
                message = "DashboardCondition của Impression Event phải là D2_OFF hoặc D2_ON."
            });
        }

        var normWidgetCode = request.WidgetCode.Trim().ToUpperInvariant();

        // Check global EventId idempotency BEFORE inserting
        var existingEvent = await _db.RecommendationImpressionEvents
            .AsNoTracking()
            .FirstOrDefaultAsync(e => e.EventId == request.EventId.Value, ct);

        if (existingEvent != null)
        {
            bool payloadMatches =
                existingEvent.ExperimentSessionId == request.ExperimentSessionId.Value &&
                string.Equals(existingEvent.DashboardCondition, normCondition, StringComparison.OrdinalIgnoreCase) &&
                existingEvent.CanonicalBatchId == request.CanonicalBatchId.Value &&
                existingEvent.RecommendationId == request.RecommendationId.Value &&
                string.Equals(existingEvent.WidgetCode, normWidgetCode, StringComparison.OrdinalIgnoreCase) &&
                existingEvent.Rank == request.Rank.Value;

            if (!payloadMatches)
            {
                return Conflict(new
                {
                    message = "Impression EventId đã tồn tại với payload khác (DATA QUALITY ISSUE / conflict).",
                    eventId = request.EventId.Value.ToString()
                });
            }

            return Ok(new
            {
                success = true,
                idempotentReplay = true,
                eventId = existingEvent.EventId.ToString(),
                recommendationId = existingEvent.RecommendationId.ToString(),
                receivedAtUtc = existingEvent.ReceivedAtUtc.ToString("o")
            });
        }

        var recommendation = await _db.Recommendations
            .AsNoTracking()
            .Include(r => r.Widget)
            .FirstOrDefaultAsync(r => r.Id == request.RecommendationId.Value, ct);

        if (recommendation == null)
        {
            return NotFound(new { message = $"Không tìm thấy recommendation '{request.RecommendationId.Value}'." });
        }

        if (recommendation.UserId != userId)
        {
            return StatusCode(StatusCodes.Status403Forbidden, new
            {
                message = "Không được phép ghi nhận impression cho recommendation của người dùng khác."
            });
        }

        var entity = new RecommendationImpressionEvent
        {
            Id = Guid.NewGuid(),
            EventId = request.EventId.Value,
            ExperimentSessionId = request.ExperimentSessionId.Value,
            DashboardCondition = normCondition,
            CanonicalBatchId = request.CanonicalBatchId.Value,
            RecommendationId = request.RecommendationId.Value,
            WidgetCode = normWidgetCode,
            Rank = request.Rank.Value,
            VisibilityRatio = request.VisibilityRatio.Value,
            VisibleDurationMs = request.VisibleDurationMs.Value,
            IsResearchEligible = request.IsResearchEligible.Value,
            OccurredAtUtc = occurredAtUtc.ToUniversalTime(),
            ReceivedAtUtc = DateTimeOffset.UtcNow,
            UserId = userId
        };

        _db.RecommendationImpressionEvents.Add(entity);
        try
        {
            await _db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException is Npgsql.PostgresException pg && pg.SqlState == "23505")
        {
            _db.ChangeTracker.Clear();
            var concurrent = await _db.RecommendationImpressionEvents
                .AsNoTracking()
                .FirstOrDefaultAsync(e => e.EventId == request.EventId.Value, ct);
            if (concurrent != null &&
                concurrent.RecommendationId == request.RecommendationId.Value &&
                concurrent.CanonicalBatchId == request.CanonicalBatchId.Value &&
                string.Equals(concurrent.WidgetCode, normWidgetCode, StringComparison.OrdinalIgnoreCase))
            {
                return Ok(new
                {
                    success = true,
                    idempotentReplay = true,
                    eventId = concurrent.EventId.ToString(),
                    recommendationId = concurrent.RecommendationId.ToString(),
                    receivedAtUtc = concurrent.ReceivedAtUtc.ToString("o")
                });
            }

            return Conflict(new
            {
                message = "Impression EventId xung đột (23505).",
                eventId = request.EventId.Value.ToString()
            });
        }

        return Ok(new
        {
            success = true,
            idempotentReplay = false,
            eventId = entity.EventId.ToString(),
            recommendationId = entity.RecommendationId.ToString(),
            receivedAtUtc = entity.ReceivedAtUtc.ToString("o")
        });
    }

    /// <summary>
    /// Phase 4.3B (Batch B6): builds the jsonb Metadata that links an AI_ADAPTATION layout to the
    /// recommendation whose Accept created it (no schema change needed).
    /// </summary>
    private static string BuildAdaptationLayoutMetadata(Guid recommendationId) =>
        $"{{\"sourceRecommendationId\":\"{recommendationId}\"}}";

    /// <summary>
    /// Phase 4.3B (Batch B6): finds the ACTIVE AI_ADAPTATION layout created by a previous Accept
    /// of the given recommendation (tracked via Metadata.sourceRecommendationId).
    /// </summary>
    private async Task<DashboardLayout?> FindActiveAdaptedLayoutForRecommendationAsync(
        Guid userId,
        Guid roleId,
        Guid recommendationId,
        CancellationToken ct)
    {
        var candidates = await _db.DashboardLayouts
            .Include(l => l.Items)
            .Where(l => l.UserId == userId &&
                        l.RoleId == roleId &&
                        l.DashboardMode == DashboardModes.D2RoleAndBehavior &&
                        l.TriggerSource == LayoutTriggerSources.AiAdaptation &&
                        l.IsActive)
            .OrderByDescending(l => l.VersionNumber)
            .ToListAsync(ct);

        foreach (var layout in candidates)
        {
            try
            {
                using var doc = JsonDocument.Parse(
                    string.IsNullOrWhiteSpace(layout.Metadata) ? "{}" : layout.Metadata);
                if (doc.RootElement.TryGetProperty("sourceRecommendationId", out var src))
                {
                    var srcText = src.GetString();
                    if (!string.IsNullOrWhiteSpace(srcText) &&
                        Guid.TryParse(srcText, out var srcId) &&
                        srcId == recommendationId)
                    {
                        return layout;
                    }
                }
            }
            catch
            {
                // Ignore malformed metadata
            }
        }

        return null;
    }

    /// <summary>
    /// Phase 4.1 (P1-13 / B-11): Updates UserPreferences.ExplicitScore once per Accept (+1.5)
    /// or Reject (-1.5) decision, clamped to [-3.0, 3.0], without mutating ImplicitScore.
    /// Phase 4.3B (Batch B8, ESC-11): Accept/Reject/Undo decisions do NOT touch LastInteractedAt —
    /// RECENCY semantics belong to genuine dashboard interaction events only.
    /// </summary>
    private async Task ApplyRecommendationExplicitFeedbackAsync(
        Guid userId,
        Guid roleId,
        Guid widgetId,
        double explicitDelta,
        DateTimeOffset nowUtc,
        CancellationToken ct)
    {
        var pref = await _db.UserPreferences.FirstOrDefaultAsync(
            p => p.UserId == userId && p.RoleId == roleId && p.WidgetId == widgetId,
            ct);

        if (pref == null)
        {
            double clamped = Math.Clamp(explicitDelta, -3.0, 3.0);
            pref = new UserPreference
            {
                Id = Guid.NewGuid(),
                UserId = userId,
                RoleId = roleId,
                WidgetId = widgetId,
                ImplicitScore = 0.0,
                ExplicitScore = clamped,
                PreferenceScore = InteractionsController.ComputeCombinedPreferenceScore(0.0, clamped),
                UpdatedAt = nowUtc
            };
            _db.UserPreferences.Add(pref);
        }
        else
        {
            pref.ExplicitScore = Math.Clamp((pref.ExplicitScore ?? 0.0) + explicitDelta, -3.0, 3.0);
            pref.PreferenceScore = InteractionsController.ComputeCombinedPreferenceScore(pref.ImplicitScore, pref.ExplicitScore);
            pref.UpdatedAt = nowUtc;
        }
    }

    /// <summary>
    /// Pure in-memory computation of Current vs Proposed D2 layout based on P5 ranking scores.
    /// Enforces:
    /// 1. Pinned widgets (IsPinned == true) keep their EXACT (PosX, PosY, Width, Height), IsPinned = true, IsVisible = true.
    /// 2. Mandatory widgets (IsMandatoryForRole == true) always have IsVisible = true.
    /// 3. Non-pinned widgets are sorted by P5 recommendation score (prioritizing TargetWidgetId if specified) and placed into open 12-column grid slots without colliding with pinned widgets.
    /// </summary>
    private async Task<PreviewComputationResult> ComputeD2AdaptationPreviewAsync(
        Guid userId,
        Guid effectiveRoleId,
        string canonicalAlg,
        Guid? targetRecommendationId,
        Guid? targetWidgetId,
        Guid? experimentSessionId,
        CancellationToken ct,
        string? dashboardCondition = null,
        bool showExplanations = true)
    {
        RecommendationEngineService.TryNormalizeAlgorithm(canonicalAlg, out var algCode, out var modelName, out var modelVersion);

        var roleWidgetsRaw = await (from p in _db.WidgetRolePermissions.AsNoTracking()
                                    join w in _db.Widgets.AsNoTracking() on p.WidgetId equals w.Id
                                    where p.RoleId == effectiveRoleId && p.IsAllowed && w.Status == WidgetStatuses.Active
                                    orderby p.RolePriorityOrder, w.Code
                                    select new { Widget = w, Permission = p })
                                   .ToListAsync(ct);

        var mandatoryMap = roleWidgetsRaw.ToDictionary(x => x.Widget.Id, x => x.Permission.IsMandatoryForRole);
        var widgetMetaMap = roleWidgetsRaw.ToDictionary(x => x.Widget.Id, x => x.Widget);
        var priorityMap = roleWidgetsRaw.ToDictionary(x => x.Widget.Id, x => x.Permission.RolePriorityOrder);

        // Compute P5 scores without creating spam batches if we already have one
        // Phase 4.3B (Batch B5, ESC-05) + Pre-Pilot Patch (GAP-P1-02): thread session & condition
        var batchResult = await _engine.GetOrGenerateRecommendationsAsync(
            userId: userId,
            roleId: effectiveRoleId,
            rawAlgorithm: algCode,
            forceRefresh: false,
            ct: ct,
            experimentSessionId: experimentSessionId,
            dashboardCondition: dashboardCondition);

        var scoreByWidgetId = batchResult.Recommendations.ToDictionary(r => r.WidgetId, r => r.Score);
        var rankByWidgetId = batchResult.Recommendations.ToDictionary(r => r.WidgetId, r => r.Rank);

        // Load active D2 layout (or fallback to active D1 layout or role baseline if user has no D2 layout yet)
        var activeD2Layout = await _db.DashboardLayouts
            .AsNoTracking()
            .Include(l => l.Items)
            .ThenInclude(i => i.Widget)
            .Where(l => l.UserId == userId &&
                        l.RoleId == effectiveRoleId &&
                        l.DashboardMode == DashboardModes.D2RoleAndBehavior &&
                        l.IsActive)
            .OrderByDescending(l => l.VersionNumber)
            .FirstOrDefaultAsync(ct);

        var sourceLayout = activeD2Layout;
        if (sourceLayout == null)
        {
            sourceLayout = await _db.DashboardLayouts
                .AsNoTracking()
                .Include(l => l.Items)
                .ThenInclude(i => i.Widget)
                .Where(l => l.UserId == userId &&
                            l.RoleId == effectiveRoleId &&
                            l.DashboardMode == DashboardModes.D1RoleBased &&
                            l.IsActive)
                .OrderByDescending(l => l.VersionNumber)
                .FirstOrDefaultAsync(ct);
        }

        var currentItems = new List<AdaptedLayoutItemDto>();
        if (sourceLayout != null && sourceLayout.Items.Count > 0)
        {
            var seenIds = new HashSet<Guid>();
            foreach (var item in sourceLayout.Items.OrderBy(i => i.PositionY).ThenBy(i => i.PositionX).ThenBy(i => i.DisplayOrder))
            {
                if (!widgetMetaMap.TryGetValue(item.WidgetId, out var wMeta))
                {
                    continue;
                }
                seenIds.Add(item.WidgetId);
                bool isMand = mandatoryMap.TryGetValue(item.WidgetId, out var m) && m;
                currentItems.Add(new AdaptedLayoutItemDto(
                    WidgetId: item.WidgetId.ToString(),
                    WidgetCode: wMeta.Code,
                    Title: wMeta.Name,
                    Description: wMeta.Description ?? string.Empty,
                    Category: (wMeta.Category ?? "ACADEMIC").ToUpperInvariant(),
                    PosX: item.PositionX,
                    PosY: item.PositionY,
                    Width: Math.Clamp(item.Width, 3, 12),
                    Height: Math.Clamp(item.Height, 2, 12),
                    MinWidth: 3,
                    MinHeight: 2,
                    IsPinned: item.IsPinned,
                    IsVisible: isMand || item.IsVisible,
                    DisplayOrder: item.DisplayOrder,
                    IsMandatory: isMand));
            }

            // Ensure any missing permitted widget is appended
            int maxY = currentItems.Count > 0 ? currentItems.Max(i => i.PosY + i.Height) : 0;
            int nextOrder = currentItems.Count + 1;
            foreach (var rw in roleWidgetsRaw)
            {
                if (seenIds.Contains(rw.Widget.Id)) continue;
                bool isMand = rw.Permission.IsMandatoryForRole;
                int w = Math.Clamp(rw.Widget.DefaultWidth, 3, 12);
                int h = Math.Clamp(rw.Widget.DefaultHeight, 2, 12);
                currentItems.Add(new AdaptedLayoutItemDto(
                    WidgetId: rw.Widget.Id.ToString(),
                    WidgetCode: rw.Widget.Code,
                    Title: rw.Widget.Name,
                    Description: rw.Widget.Description ?? string.Empty,
                    Category: (rw.Widget.Category ?? "ACADEMIC").ToUpperInvariant(),
                    PosX: 0,
                    PosY: maxY,
                    Width: w,
                    Height: h,
                    MinWidth: 3,
                    MinHeight: 2,
                    IsPinned: false,
                    IsVisible: isMand || rw.Permission.IsDefaultForRole,
                    DisplayOrder: nextOrder++,
                    IsMandatory: isMand));
                maxY += h;
            }
        }
        else
        {
            // Build baseline items in-memory
            int curX = 0;
            int curY = 0;
            int rowMaxH = 0;
            int order = 1;
            foreach (var rw in roleWidgetsRaw)
            {
                int w = Math.Clamp(rw.Widget.DefaultWidth, 3, 12);
                int h = Math.Clamp(rw.Widget.DefaultHeight, 2, 12);
                if (curX + w > 12)
                {
                    curX = 0;
                    curY += Math.Max(3, rowMaxH);
                    rowMaxH = 0;
                }

                currentItems.Add(new AdaptedLayoutItemDto(
                    WidgetId: rw.Widget.Id.ToString(),
                    WidgetCode: rw.Widget.Code,
                    Title: rw.Widget.Name,
                    Description: rw.Widget.Description ?? string.Empty,
                    Category: (rw.Widget.Category ?? "ACADEMIC").ToUpperInvariant(),
                    PosX: curX,
                    PosY: curY,
                    Width: w,
                    Height: h,
                    MinWidth: 3,
                    MinHeight: 2,
                    // GAP-P1-06: Consistent with DashboardController.GetLayout (B8), D2 baseline does NOT auto-pin mandatory widgets
                    IsPinned: false,
                    IsVisible: true,
                    DisplayOrder: order++,
                    IsMandatory: rw.Permission.IsMandatoryForRole));

                curX += w;
                if (h > rowMaxH) rowMaxH = h;
            }
        }

        // 1. Separate Pinned vs Unpinned items
        var pinnedItems = currentItems.Where(i => i.IsPinned).ToList();
        var unpinnedItems = currentItems.Where(i => !i.IsPinned).ToList();

        // Build 2D occupancy grid for 12 columns to protect pinned widget rectangles
        var occupiedRects = new List<(int X, int Y, int W, int H)>();
        var proposedById = new Dictionary<Guid, AdaptedLayoutItemDto>();

        foreach (var pItem in pinnedItems)
        {
            var wid = Guid.Parse(pItem.WidgetId);
            bool isMand = mandatoryMap.TryGetValue(wid, out var m) && m;
            // Domain Rule: Pinned widgets in AI_ADAPTATION MUST stay visible, pinned, and keep exact (PosX, PosY, Width, Height)
            var lockedItem = pItem with
            {
                IsVisible = true,
                IsPinned = true,
                IsMandatory = isMand
            };
            proposedById[wid] = lockedItem;
            occupiedRects.Add((lockedItem.PosX, lockedItem.PosY, lockedItem.Width, lockedItem.Height));
        }

        // 2. Sort unpinned widgets by:
        //    a) Whether it is the explicitly accepted/previewed TargetWidgetId
        //    b) P5 Recommendation Score descending
        //    c) RolePriorityOrder ascending
        var sortedUnpinned = unpinnedItems
            .OrderByDescending(i =>
            {
                var wid = Guid.Parse(i.WidgetId);
                return targetWidgetId.HasValue && wid == targetWidgetId.Value ? 1 : 0;
            })
            .ThenByDescending(i =>
            {
                var wid = Guid.Parse(i.WidgetId);
                return scoreByWidgetId.TryGetValue(wid, out var s) ? Math.Round(s, 6) : 0.0;
            })
            .ThenBy(i =>
            {
                var wid = Guid.Parse(i.WidgetId);
                return priorityMap.TryGetValue(wid, out var p) ? p : 99;
            })
            .ThenBy(i => i.WidgetCode)
            .ToList();

        foreach (var uItem in sortedUnpinned)
        {
            var wid = Guid.Parse(uItem.WidgetId);
            bool isMand = mandatoryMap.TryGetValue(wid, out var m) && m;
            bool isTarget = targetWidgetId.HasValue && wid == targetWidgetId.Value;

            // Mandatory widgets or the target accepted widget are guaranteed to be visible
            bool nextVisible = isMand || isTarget || uItem.IsVisible;

            int w = Math.Clamp(uItem.Width, 3, 12);
            int h = Math.Clamp(uItem.Height, 2, 12);

            var (placedX, placedY) = FindFirstAvailableGridSlot(occupiedRects, w, h);
            if (nextVisible)
            {
                occupiedRects.Add((placedX, placedY, w, h));
            }

            proposedById[wid] = uItem with
            {
                PosX = placedX,
                PosY = placedY,
                Width = w,
                Height = h,
                IsVisible = nextVisible,
                IsPinned = uItem.IsPinned,
                IsMandatory = isMand
            };
        }

        // Order proposed items top-to-bottom, left-to-right and assign sequential DisplayOrder
        var proposedOrdered = proposedById.Values
            .OrderBy(i => i.PosY)
            .ThenBy(i => i.PosX)
            .ThenBy(i => i.WidgetCode)
            .Select((item, idx) => item with { DisplayOrder = idx + 1 })
            .ToList();

        // Build diff summary for each widget
        var currentById = currentItems.ToDictionary(i => Guid.Parse(i.WidgetId), i => i);
        var changes = new List<LayoutWidgetChangeDto>();

        foreach (var prop in proposedOrdered)
        {
            var wid = Guid.Parse(prop.WidgetId);
            var cur = currentById[wid];
            double score = scoreByWidgetId.TryGetValue(wid, out var s) ? s : 0.5;
            int rank = rankByWidgetId.TryGetValue(wid, out var rk) ? rk : 99;

            string changeType;
            string summary;

            if (cur.IsPinned)
            {
                changeType = "LOCKED_PINNED";
                summary = $"Giữ nguyên vị trí đã ghim ({cur.PosX}, {cur.PosY}, {cur.Width}x{cur.Height}).";
            }
            else if (!cur.IsVisible && prop.IsVisible)
            {
                changeType = "SHOWN";
                summary = showExplanations
                    ? $"Hiển thị widget đề xuất tại vị trí ({prop.PosX}, {prop.PosY}) theo xếp hạng #{rank} (S={score:0.00})."
                    : $"Hiển thị widget tại vị trí ({prop.PosX}, {prop.PosY}).";
            }
            else if (cur.PosX != prop.PosX || cur.PosY != prop.PosY)
            {
                bool movedUp = prop.PosY < cur.PosY || (prop.PosY == cur.PosY && prop.PosX < cur.PosX);
                changeType = movedUp ? "PROMOTED" : "REORDERED";
                if (showExplanations)
                {
                    summary = movedUp
                        ? $"Đưa lên vị trí ưu tiên ({prop.PosX}, {prop.PosY}) từ ({cur.PosX}, {cur.PosY}) theo xếp hạng #{rank} (S={score:0.00})."
                        : $"Sắp xếp lại sang vị trí ({prop.PosX}, {prop.PosY}) từ ({cur.PosX}, {cur.PosY}) theo xếp hạng #{rank} (S={score:0.00}).";
                }
                else
                {
                    summary = $"Cập nhật vị trí hiển thị sang ({prop.PosX}, {prop.PosY}) từ ({cur.PosX}, {cur.PosY}).";
                }
            }
            else
            {
                changeType = prop.IsMandatory ? "MANDATORY_KEPT" : "UNCHANGED";
                summary = prop.IsMandatory
                    ? $"Widget bắt buộc theo vai trò tại ({prop.PosX}, {prop.PosY})."
                    : showExplanations
                        ? $"Giữ nguyên vị trí ({prop.PosX}, {prop.PosY}) theo xếp hạng #{rank} (S={score:0.00})."
                        : $"Giữ nguyên vị trí ({prop.PosX}, {prop.PosY}).";
            }

            changes.Add(new LayoutWidgetChangeDto(
                WidgetId: prop.WidgetId,
                WidgetCode: prop.WidgetCode,
                Title: prop.Title,
                ChangeType: changeType,
                OldPosX: cur.PosX,
                OldPosY: cur.PosY,
                OldWidth: cur.Width,
                OldHeight: cur.Height,
                OldIsVisible: cur.IsVisible,
                OldIsPinned: cur.IsPinned,
                NewPosX: prop.PosX,
                NewPosY: prop.PosY,
                NewWidth: prop.Width,
                NewHeight: prop.Height,
                NewIsVisible: prop.IsVisible,
                NewIsPinned: prop.IsPinned,
                Rank: rank,
                Score: showExplanations ? (double?)score : null,
                Summary: summary));
        }

        string? targetWidgetCode = targetWidgetId.HasValue && widgetMetaMap.TryGetValue(targetWidgetId.Value, out var tw)
            ? tw.Code
            : null;

        return new PreviewComputationResult(
            CanonicalAlgorithm: algCode,
            ModelName: modelName,
            ModelVersion: modelVersion,
            TargetRecommendationId: targetRecommendationId,
            TargetWidgetId: targetWidgetId,
            TargetWidgetCode: targetWidgetCode,
            ActiveD2Layout: activeD2Layout,
            CurrentVersion: activeD2Layout?.VersionNumber ?? 1,
            CurrentCanUndo: activeD2Layout?.ParentLayoutId.HasValue ?? false,
            CurrentItems: currentItems,
            ProposedItems: proposedOrdered,
            Changes: changes);
    }

    private static (int X, int Y) FindFirstAvailableGridSlot(
        List<(int X, int Y, int W, int H)> occupiedRects,
        int width,
        int height)
    {
        for (int y = 0; y < 200; y++)
        {
            for (int x = 0; x <= 12 - width; x++)
            {
                bool collides = false;
                foreach (var rect in occupiedRects)
                {
                    bool overlapX = x < rect.X + rect.W && x + width > rect.X;
                    bool overlapY = y < rect.Y + rect.H && y + height > rect.Y;
                    if (overlapX && overlapY)
                    {
                        collides = true;
                        break;
                    }
                }

                if (!collides)
                {
                    return (x, y);
                }
            }
        }

        int fallbackY = occupiedRects.Count > 0 ? occupiedRects.Max(r => r.Y + r.H) : 0;
        return (0, fallbackY);
    }

    private async Task<IDbContextTransaction?> BeginRecommendationSerializedTransactionAsync(Guid recommendationId, CancellationToken ct)
    {
        if (!_db.Database.IsRelational())
        {
            return null;
        }

        var tx = await _db.Database.BeginTransactionAsync(ct);
        await _db.Database.ExecuteSqlRawAsync(
            "SELECT \"Id\" FROM \"Recommendations\" WHERE \"Id\" = {0} FOR UPDATE",
            new object[] { recommendationId },
            ct);
        return tx;
    }

    private static string ComputeDecisionSemanticHash(
        Guid? experimentSessionId,
        string? dashboardCondition,
        Guid canonicalBatchId,
        Guid recommendationId,
        string widgetCode,
        string eventType)
    {
        var canonical = $"{experimentSessionId?.ToString() ?? "NULL"}|{(dashboardCondition ?? "NULL").Trim().ToUpperInvariant()}|{canonicalBatchId}|{recommendationId}|{widgetCode.Trim().ToUpperInvariant()}|{eventType.Trim().ToUpperInvariant()}";
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(canonical));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }

    private async Task<(bool Found, bool PayloadMatches)> CheckExistingDecisionEventIdAsync(
        Guid eventId,
        string expectedSemanticHash,
        CancellationToken ct)
    {
        var existing = await _db.DecisionEventHistory
            .AsNoTracking()
            .Where(e => e.EventId == eventId)
            .Select(e => new { e.ClientSemanticHash })
            .FirstOrDefaultAsync(ct);

        if (existing == null)
        {
            return (false, false);
        }

        return (true, string.Equals(existing.ClientSemanticHash, expectedSemanticHash, StringComparison.OrdinalIgnoreCase));
    }

    private async Task AppendDecisionEventAsync(
        Guid eventId,
        Guid? experimentSessionId,
        string? dashboardCondition,
        Guid canonicalBatchId,
        Guid recommendationId,
        string widgetCode,
        string eventType,
        Guid actorUserId,
        string clientSemanticHash,
        DateTimeOffset createdAtUtc,
        CancellationToken ct)
    {
        var maxSeq = await _db.DecisionEventHistory
            .Where(e => e.RecommendationId == recommendationId)
            .Select(e => (int?)e.EventSequence)
            .MaxAsync(ct) ?? 0;

        _db.DecisionEventHistory.Add(new DecisionEventHistory
        {
            Id = Guid.NewGuid(),
            EventId = eventId,
            ExperimentSessionId = experimentSessionId,
            DashboardCondition = dashboardCondition,
            CanonicalBatchId = canonicalBatchId,
            RecommendationId = recommendationId,
            WidgetCode = widgetCode,
            EventType = eventType,
            EventSequence = maxSeq + 1,
            ActorUserId = actorUserId,
            ClientSemanticHash = clientSemanticHash,
            CreatedAtUtc = createdAtUtc
        });
    }
}
