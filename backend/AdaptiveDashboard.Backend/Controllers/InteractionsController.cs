using System.Security.Cryptography;
using System.Text;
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
public class InteractionsController : ControllerBase
{
    private static readonly HashSet<string> ValidActionTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        InteractionActionTypes.View,
        InteractionActionTypes.Click,
        InteractionActionTypes.Filter,
        InteractionActionTypes.Search,
        InteractionActionTypes.Pin,
        InteractionActionTypes.Hide,
        InteractionActionTypes.Move,
        InteractionActionTypes.Resize,
        InteractionActionTypes.Like,
        InteractionActionTypes.Dislike
    };

    private readonly ApplicationDbContext _db;
    private readonly AdaptiveDashboardDomainService _domainService;

    public InteractionsController(ApplicationDbContext db, AdaptiveDashboardDomainService domainService)
    {
        _db = db;
        _domainService = domainService;
    }

    public record LogEventRequest(
        string WidgetCode,
        string ActionType,
        string SessionId,
        int? ClientSequence,
        string OccurredAt,
        int? DwellTimeMs = null,
        object? Metadata = null,
        string? DashboardMode = null,
        string? ExperimentTaskId = null);

    public record LogBatchRequest(
        string SessionId,
        List<LogEventRequest> Events);

    /// <summary>
    /// Converts a client session identifier into a consistent Guid.
    /// If the string is already a valid UUID, returns it directly; if it is a custom string (e.g. "sess-123"),
    /// derives a deterministic UUID via MD5 so all events in the same session share the exact same SessionId.
    /// </summary>
    public static Guid ResolveConsistentSessionId(string? rawSessionId)
    {
        if (string.IsNullOrWhiteSpace(rawSessionId))
        {
            return Guid.NewGuid();
        }

        var trimmed = rawSessionId.Trim();
        if (Guid.TryParse(trimmed, out var parsedGuid))
        {
            return parsedGuid;
        }

        var hashBytes = MD5.HashData(Encoding.UTF8.GetBytes(trimmed));
        return new Guid(hashBytes);
    }

    private static bool TryNormalizeDashboardMode(string? rawMode, out string normalizedMode)
    {
        if (string.IsNullOrWhiteSpace(rawMode))
        {
            normalizedMode = DashboardModes.D2RoleAndBehavior;
            return true;
        }

        switch (rawMode.Trim().ToUpperInvariant())
        {
            case "D0":
                normalizedMode = DashboardModes.D0Fixed;
                return true;
            case "D1":
                normalizedMode = DashboardModes.D1RoleBased;
                return true;
            case "D2":
                normalizedMode = DashboardModes.D2RoleAndBehavior;
                return true;
            default:
                normalizedMode = string.Empty;
                return false;
        }
    }

    [HttpPost]
    [HttpPost("events")]
    public async Task<IActionResult> LogEvent([FromBody] LogEventRequest request, CancellationToken ct)
    {
        if (request == null || string.IsNullOrWhiteSpace(request.ActionType) || !ValidActionTypes.Contains(request.ActionType.Trim()))
        {
            return BadRequest(new
            {
                message = "ActionType không hợp lệ. Chỉ chấp nhận: VIEW, CLICK, FILTER, SEARCH, PIN, HIDE, MOVE, RESIZE, LIKE, DISLIKE."
            });
        }

        if (request.DwellTimeMs.HasValue && request.DwellTimeMs.Value < 0)
        {
            return BadRequest(new { message = "DwellTimeMs không được nhỏ hơn 0." });
        }

        if (request.ClientSequence.HasValue && request.ClientSequence.Value < 0)
        {
            return BadRequest(new { message = "ClientSequence không được nhỏ hơn 0." });
        }

        if (!TryNormalizeDashboardMode(request.DashboardMode, out var normMode))
        {
            return BadRequest(new { message = "DashboardMode không hợp lệ. Chỉ chấp nhận D0, D1 hoặc D2." });
        }

        var (userId, roleId, _) = await User.GetVerifiedUserAndRoleAsync(_db, ct);

        var normAction = request.ActionType.Trim().ToUpperInvariant();
        var widget = !string.IsNullOrWhiteSpace(request.WidgetCode)
            ? await _db.Widgets.FirstOrDefaultAsync(w => w.Code == request.WidgetCode.Trim(), ct)
            : null;
        Guid? widgetId = widget?.Id;

        if (widgetId.HasValue)
        {
            var isPermitted = await _db.WidgetRolePermissions
                .AnyAsync(p => p.RoleId == roleId && p.WidgetId == widgetId.Value && p.IsAllowed, ct);
            if (!isPermitted)
            {
                return StatusCode(StatusCodes.Status403Forbidden, new
                {
                    message = $"Vai trò hiện tại không có quyền tương tác với widget '{request.WidgetCode}'."
                });
            }
        }

        Guid sessionId = ResolveConsistentSessionId(request.SessionId);

        // Idempotency guard (BUG-P4-03): prevent duplicate event recording on client retry
        if (request.ClientSequence.HasValue)
        {
            var alreadyExists = await _db.UserInteractions
                .AsNoTracking()
                .AnyAsync(
                    i => i.UserId == userId &&
                         i.SessionId == sessionId &&
                         i.ClientSequence == request.ClientSequence.Value,
                    ct);

            if (alreadyExists)
            {
                return Ok(new
                {
                    success = true,
                    sessionId = sessionId.ToString(),
                    duplicateSkipped = true,
                    receivedAt = DateTimeOffset.UtcNow.ToString("o"),
                    recordedCount = 0
                });
            }
        }

        // Phase 1.2 Ethics Tracking Gate: never persist interactions or mutate preferences without Informed Consent
        var hasResearchConsent = await _db.Users
            .AsNoTracking()
            .Where(u => u.Id == userId)
            .Select(u => u.ResearchConsent)
            .FirstOrDefaultAsync(ct);

        if (!hasResearchConsent)
        {
            return Ok(new
            {
                success = true,
                sessionId = sessionId.ToString(),
                duplicateSkipped = false,
                consentSkipped = true,
                receivedAt = DateTimeOffset.UtcNow.ToString("o"),
                recordedCount = 0,
                message = "Người dùng chưa đồng ý thu thập dữ liệu hành vi (ResearchConsent = false)."
            });
        }

        DateTimeOffset occurredAt = DateTimeOffset.TryParse(request.OccurredAt, out var dt) ? dt : DateTimeOffset.UtcNow;
        string metadataJson = request.Metadata != null
            ? System.Text.Json.JsonSerializer.Serialize(request.Metadata)
            : "{}";

        var (activeExperimentSessionId, isProfileFrozen, currentCondition) = await ResolveActiveExperimentContextAsync(userId, ct);
        Guid? validatedTaskId = await ResolveValidatedExperimentTaskIdAsync(request.ExperimentTaskId, roleId, ct);

        // Phase 1.6 Telemetry Hygiene: cap abnormal idle-tab dwell time to 5 minutes (300,000 ms)
        var sanitizedDwellTimeMs = SanitizeDwellTimeMs(request.DwellTimeMs);

        try
        {
            await _domainService.RecordInteractionAsync(
                userId: userId,
                roleId: roleId,
                widgetId: widgetId,
                actionType: normAction,
                sessionId: sessionId,
                dashboardMode: normMode,
                occurredAt: occurredAt,
                clientSequence: request.ClientSequence,
                dwellTimeMs: sanitizedDwellTimeMs,
                metadata: metadataJson,
                requireResearchConsent: true,
                ct: ct,
                experimentSessionId: activeExperimentSessionId,
                experimentTaskId: validatedTaskId,
                dashboardCondition: currentCondition);
        }
        catch (DbUpdateException ex) when (ex.InnerException is Npgsql.PostgresException pg && pg.SqlState == "23505")
        {
            _db.ChangeTracker.Clear();
            return Ok(new
            {
                success = true,
                sessionId = sessionId.ToString(),
                duplicateSkipped = true,
                receivedAt = DateTimeOffset.UtcNow.ToString("o"),
                recordedCount = 0
            });
        }

        if (widgetId.HasValue && ShouldMutateUserPreferences(activeExperimentSessionId, isProfileFrozen, currentCondition))
        {
            await UpdatePreferenceScoreAsync(userId, roleId, widgetId.Value, normAction, sanitizedDwellTimeMs, metadataJson, ct);
        }

        return Ok(new
        {
            success = true,
            sessionId = sessionId.ToString(),
            duplicateSkipped = false,
            receivedAt = DateTimeOffset.UtcNow.ToString("o"),
            recordedCount = 1
        });
    }

    [HttpPost("batch")]
    public async Task<IActionResult> LogBatch([FromBody] LogBatchRequest request, CancellationToken ct)
    {
        if (request?.Events == null)
        {
            return BadRequest(new { message = "Danh sách sự kiện (Events) không hợp lệ." });
        }

        var (userId, roleId, _) = await User.GetVerifiedUserAndRoleAsync(_db, ct);
        Guid batchSessionId = ResolveConsistentSessionId(request.SessionId);

        // Phase 1.2 Ethics Tracking Gate: never persist batch events without Informed Consent
        var hasBatchConsent = await _db.Users
            .AsNoTracking()
            .Where(u => u.Id == userId)
            .Select(u => u.ResearchConsent)
            .FirstOrDefaultAsync(ct);

        if (!hasBatchConsent)
        {
            return Ok(new
            {
                success = true,
                sessionId = batchSessionId.ToString(),
                consentSkipped = true,
                receivedAt = DateTimeOffset.UtcNow.ToString("o"),
                recordedCount = 0,
                duplicateSkippedCount = 0,
                message = "Người dùng chưa đồng ý thu thập dữ liệu hành vi (ResearchConsent = false)."
            });
        }

        var allowedWidgetIds = await _db.WidgetRolePermissions
            .AsNoTracking()
            .Where(p => p.RoleId == roleId && p.IsAllowed)
            .Select(p => p.WidgetId)
            .ToHashSetAsync(ct);

        // Pre-validate all events in batch
        foreach (var ev in request.Events)
        {
            if (string.IsNullOrWhiteSpace(ev.ActionType) || !ValidActionTypes.Contains(ev.ActionType.Trim()))
            {
                return BadRequest(new { message = $"ActionType '{ev.ActionType}' không hợp lệ." });
            }

            if (ev.DwellTimeMs.HasValue && ev.DwellTimeMs.Value < 0)
            {
                return BadRequest(new { message = "DwellTimeMs không được nhỏ hơn 0." });
            }

            if (ev.ClientSequence.HasValue && ev.ClientSequence.Value < 0)
            {
                return BadRequest(new { message = "ClientSequence không được nhỏ hơn 0." });
            }

            if (!TryNormalizeDashboardMode(ev.DashboardMode, out _))
            {
                return BadRequest(new { message = $"DashboardMode '{ev.DashboardMode}' không hợp lệ." });
            }
        }

        var seenInBatch = new HashSet<(Guid SessionId, int ClientSequence)>();
        int recordedCount = 0;
        int duplicateSkippedCount = 0;
        var (activeExperimentSessionId, isProfileFrozen, currentCondition) = await ResolveActiveExperimentContextAsync(userId, ct);

        foreach (var ev in request.Events)
        {
            var normAction = ev.ActionType.Trim().ToUpperInvariant();
            TryNormalizeDashboardMode(ev.DashboardMode, out var normMode);

            var eventSessionId = !string.IsNullOrWhiteSpace(ev.SessionId)
                ? ResolveConsistentSessionId(ev.SessionId)
                : batchSessionId;

            var widget = !string.IsNullOrWhiteSpace(ev.WidgetCode)
                ? await _db.Widgets.FirstOrDefaultAsync(w => w.Code == ev.WidgetCode.Trim(), ct)
                : null;
            Guid? widgetId = widget?.Id;

            if (widgetId.HasValue && !allowedWidgetIds.Contains(widgetId.Value))
            {
                return StatusCode(StatusCodes.Status403Forbidden, new
                {
                    message = $"Vai trò hiện tại không có quyền tương tác với widget '{ev.WidgetCode}'."
                });
            }

            if (ev.ClientSequence.HasValue)
            {
                if (!seenInBatch.Add((eventSessionId, ev.ClientSequence.Value)))
                {
                    duplicateSkippedCount++;
                    continue;
                }

                var alreadyExists = await _db.UserInteractions
                    .AsNoTracking()
                    .AnyAsync(
                        i => i.UserId == userId &&
                             i.SessionId == eventSessionId &&
                             i.ClientSequence == ev.ClientSequence.Value,
                        ct);

                if (alreadyExists)
                {
                    duplicateSkippedCount++;
                    continue;
                }
            }

            DateTimeOffset occurredAt = DateTimeOffset.TryParse(ev.OccurredAt, out var dt) ? dt : DateTimeOffset.UtcNow;
            string evMetadataJson = ev.Metadata != null
                ? System.Text.Json.JsonSerializer.Serialize(ev.Metadata)
                : "{}";
            Guid? validatedTaskId = await ResolveValidatedExperimentTaskIdAsync(ev.ExperimentTaskId, roleId, ct);

            var sanitizedEvDwellMs = SanitizeDwellTimeMs(ev.DwellTimeMs);

            try
            {
                await _domainService.RecordInteractionAsync(
                    userId: userId,
                    roleId: roleId,
                    widgetId: widgetId,
                    actionType: normAction,
                    sessionId: eventSessionId,
                    dashboardMode: normMode,
                    occurredAt: occurredAt,
                    clientSequence: ev.ClientSequence,
                    dwellTimeMs: sanitizedEvDwellMs,
                    metadata: evMetadataJson,
                    requireResearchConsent: true,
                    ct: ct,
                    experimentSessionId: activeExperimentSessionId,
                    experimentTaskId: validatedTaskId,
                    dashboardCondition: currentCondition);
            }
            catch (DbUpdateException ex) when (ex.InnerException is Npgsql.PostgresException pg && pg.SqlState == "23505")
            {
                _db.ChangeTracker.Clear();
                duplicateSkippedCount++;
                continue;
            }

            if (widgetId.HasValue && ShouldMutateUserPreferences(activeExperimentSessionId, isProfileFrozen, currentCondition))
            {
                await UpdatePreferenceScoreAsync(userId, roleId, widgetId.Value, normAction, sanitizedEvDwellMs, evMetadataJson, ct);
            }

            recordedCount++;
        }

        return Ok(new
        {
            success = true,
            sessionId = batchSessionId.ToString(),
            receivedAt = DateTimeOffset.UtcNow.ToString("o"),
            recordedCount,
            duplicateSkippedCount
        });
    }

    [HttpGet("history")]
    public async Task<IActionResult> GetHistory([FromQuery] int limit = 20, CancellationToken ct = default)
    {
        var (userId, _, _) = await User.GetVerifiedUserAndRoleAsync(_db, ct);

        var history = await (from i in _db.UserInteractions.AsNoTracking()
                             join w in _db.Widgets.AsNoTracking() on i.WidgetId equals w.Id into wGroup
                             from w in wGroup.DefaultIfEmpty()
                             where i.UserId == userId
                             orderby i.OccurredAt descending, i.SequenceNumber descending
                             select new
                             {
                                 id = i.Id,
                                 sequenceNumber = i.SequenceNumber,
                                 clientSequence = i.ClientSequence,
                                 sessionId = i.SessionId,
                                 actionType = i.ActionType,
                                 dashboardMode = i.DashboardMode,
                                 widgetCode = w != null ? w.Code : "SYSTEM",
                                 widgetName = w != null ? w.Name : "Hệ thống",
                                 occurredAt = i.OccurredAt.ToString("o"),
                                 dwellTimeMs = i.DwellTimeMs
                             })
                            .Take(Math.Clamp(limit, 1, 200))
                            .ToListAsync(ct);

        return Ok(history);
    }

    /// <summary>
    /// GET /api/interactions/me
    /// Lịch sử hành vi tương tác của chính người dùng hiện tại kèm bộ lọc, phân trang và thống kê cá nhân.
    /// </summary>
    [HttpGet("me")]
    public async Task<IActionResult> GetMyInteractions(
        [FromQuery] string? widgetCode = null,
        [FromQuery] string? actionType = null,
        [FromQuery] string? dashboardMode = null,
        [FromQuery] string? sessionId = null,
        [FromQuery] DateTimeOffset? from = null,
        [FromQuery] DateTimeOffset? to = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken ct = default)
    {
        var (userId, _, roleCode) = await User.GetVerifiedUserAndRoleAsync(_db, ct);

        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 200);

        var query = _db.UserInteractions
            .AsNoTracking()
            .Include(i => i.Widget)
            .Where(i => i.UserId == userId);

        if (!string.IsNullOrWhiteSpace(widgetCode))
        {
            var normWidget = widgetCode.Trim().ToUpperInvariant();
            query = query.Where(i => i.Widget != null && i.Widget.Code == normWidget);
        }

        if (!string.IsNullOrWhiteSpace(actionType))
        {
            var normAction = actionType.Trim().ToUpperInvariant();
            query = query.Where(i => i.ActionType == normAction);
        }

        if (!string.IsNullOrWhiteSpace(dashboardMode))
        {
            var normMode = dashboardMode.Trim().ToUpperInvariant();
            query = query.Where(i => i.DashboardMode == normMode);
        }

        if (!string.IsNullOrWhiteSpace(sessionId))
        {
            var resolvedSessionId = ResolveConsistentSessionId(sessionId);
            query = query.Where(i => i.SessionId == resolvedSessionId);
        }

        if (from.HasValue)
        {
            var fromUtc = from.Value.ToUniversalTime();
            query = query.Where(i => i.OccurredAt >= fromUtc);
        }

        if (to.HasValue)
        {
            var toUtc = to.Value.ToUniversalTime();
            query = query.Where(i => i.OccurredAt <= toUtc);
        }

        var totalCount = await query.CountAsync(ct);

        var actionCounts = await query
            .GroupBy(i => i.ActionType)
            .Select(g => new { actionType = g.Key, count = g.Count() })
            .ToListAsync(ct);

        var totalDwellTimeMs = await query
            .Where(i => i.DwellTimeMs.HasValue)
            .SumAsync(i => (long?)i.DwellTimeMs ?? 0L, ct);

        var items = await query
            .OrderByDescending(i => i.OccurredAt)
            .ThenByDescending(i => i.SequenceNumber)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(i => new
            {
                id = i.Id.ToString(),
                sequenceNumber = i.SequenceNumber,
                clientSequence = i.ClientSequence,
                sessionId = i.SessionId.ToString(),
                userId = i.UserId.ToString(),
                roleCode,
                widgetId = i.WidgetId.HasValue ? i.WidgetId.Value.ToString() : null,
                widgetCode = i.Widget != null ? i.Widget.Code : "SYSTEM",
                widgetName = i.Widget != null ? i.Widget.Name : "Hệ thống",
                actionType = i.ActionType,
                dashboardMode = i.DashboardMode,
                dwellTimeMs = i.DwellTimeMs,
                occurredAt = i.OccurredAt.ToString("o"),
                receivedAt = i.ReceivedAt.ToString("o"),
                metadata = i.Metadata
            })
            .ToListAsync(ct);

        return Ok(new
        {
            totalCount,
            page,
            pageSize,
            summary = new
            {
                totalEvents = totalCount,
                totalDwellTimeMs,
                byActionType = actionCounts
            },
            items
        });
    }

    /// <summary>
    /// GET /api/admin/analytics/events
    /// API phân tích sự kiện hành vi toàn hệ thống dành riêng cho Admin và Researcher/Lãnh đạo.
    /// Hỗ trợ lọc theo UserId, RoleId, RoleCode, WidgetId, WidgetCode, ActionType, DashboardMode, SessionId, thời gian, phân trang và thống kê.
    /// </summary>
    [Authorize(Roles = "ADMIN,LEADERSHIP")]
    [HttpGet("/api/admin/analytics/events")]
    public async Task<IActionResult> GetAdminAnalyticsEvents(
        [FromQuery] Guid? userId = null,
        [FromQuery] Guid? roleId = null,
        [FromQuery] string? roleCode = null,
        [FromQuery] Guid? widgetId = null,
        [FromQuery] string? widgetCode = null,
        [FromQuery] string? actionType = null,
        [FromQuery] string? dashboardMode = null,
        [FromQuery] string? sessionId = null,
        [FromQuery] DateTimeOffset? from = null,
        [FromQuery] DateTimeOffset? to = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50,
        CancellationToken ct = default)
    {
        await User.GetVerifiedUserAndRoleAsync(_db, ct);

        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 200);

        var query = _db.UserInteractions
            .AsNoTracking()
            .Include(i => i.User)
            .Include(i => i.Role)
            .Include(i => i.Widget)
            .AsQueryable();

        if (userId.HasValue)
        {
            query = query.Where(i => i.UserId == userId.Value);
        }

        if (roleId.HasValue)
        {
            query = query.Where(i => i.RoleId == roleId.Value);
        }

        if (!string.IsNullOrWhiteSpace(roleCode))
        {
            var normRole = AuthClaimsExtensions.NormalizeRoleCode(roleCode.Trim());
            query = query.Where(i => i.Role.Code == normRole);
        }

        if (widgetId.HasValue)
        {
            query = query.Where(i => i.WidgetId == widgetId.Value);
        }

        if (!string.IsNullOrWhiteSpace(widgetCode))
        {
            var normWidget = widgetCode.Trim().ToUpperInvariant();
            query = query.Where(i => i.Widget != null && i.Widget.Code == normWidget);
        }

        if (!string.IsNullOrWhiteSpace(actionType))
        {
            var normAction = actionType.Trim().ToUpperInvariant();
            query = query.Where(i => i.ActionType == normAction);
        }

        if (!string.IsNullOrWhiteSpace(dashboardMode))
        {
            var normMode = dashboardMode.Trim().ToUpperInvariant();
            query = query.Where(i => i.DashboardMode == normMode);
        }

        if (!string.IsNullOrWhiteSpace(sessionId))
        {
            var resolvedSessionId = ResolveConsistentSessionId(sessionId);
            query = query.Where(i => i.SessionId == resolvedSessionId);
        }

        if (from.HasValue)
        {
            var fromUtc = from.Value.ToUniversalTime();
            query = query.Where(i => i.OccurredAt >= fromUtc);
        }

        if (to.HasValue)
        {
            var toUtc = to.Value.ToUniversalTime();
            query = query.Where(i => i.OccurredAt <= toUtc);
        }

        var totalCount = await query.CountAsync(ct);
        var uniqueUsers = await query.Select(i => i.UserId).Distinct().CountAsync(ct);
        var uniqueSessions = await query.Select(i => i.SessionId).Distinct().CountAsync(ct);
        var avgDwellTime = await query
            .Where(i => i.DwellTimeMs.HasValue)
            .Select(i => (double?)i.DwellTimeMs)
            .AverageAsync(ct) ?? 0.0;

        var byActionType = await query
            .GroupBy(i => i.ActionType)
            .Select(g => new { actionType = g.Key, count = g.Count() })
            .OrderByDescending(x => x.count)
            .ToListAsync(ct);

        var byRoleCode = await query
            .GroupBy(i => i.Role.Code)
            .Select(g => new { roleCode = g.Key, count = g.Count() })
            .OrderByDescending(x => x.count)
            .ToListAsync(ct);

        var byDashboardMode = await query
            .GroupBy(i => i.DashboardMode)
            .Select(g => new { dashboardMode = g.Key, count = g.Count() })
            .OrderBy(x => x.dashboardMode)
            .ToListAsync(ct);

        var byWidgetCode = await query
            .Where(i => i.Widget != null)
            .GroupBy(i => i.Widget!.Code)
            .Select(g => new { widgetCode = g.Key, count = g.Count() })
            .OrderByDescending(x => x.count)
            .ToListAsync(ct);

        var items = await query
            .OrderByDescending(i => i.OccurredAt)
            .ThenByDescending(i => i.SequenceNumber)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(i => new
            {
                id = i.Id.ToString(),
                sequenceNumber = i.SequenceNumber,
                clientSequence = i.ClientSequence,
                sessionId = i.SessionId.ToString(),
                userId = i.UserId.ToString(),
                userName = i.User.UserName,
                participantCode = i.User.AnonymizedSubjectCode,
                roleId = i.RoleId.ToString(),
                roleCode = i.Role.Code,
                widgetId = i.WidgetId.HasValue ? i.WidgetId.Value.ToString() : null,
                widgetCode = i.Widget != null ? i.Widget.Code : "SYSTEM",
                widgetName = i.Widget != null ? i.Widget.Name : "Hệ thống",
                actionType = i.ActionType,
                dashboardMode = i.DashboardMode,
                dwellTimeMs = i.DwellTimeMs,
                isResearchEligible = i.IsResearchEligible,
                occurredAt = i.OccurredAt.ToString("o"),
                receivedAt = i.ReceivedAt.ToString("o"),
                metadata = i.Metadata
            })
            .ToListAsync(ct);

        return Ok(new
        {
            totalCount,
            page,
            pageSize,
            statistics = new
            {
                totalEvents = totalCount,
                uniqueUsers,
                uniqueSessions,
                averageDwellTimeMs = Math.Round(avgDwellTime, 1),
                byActionType,
                byRoleCode,
                byDashboardMode,
                byWidgetCode
            },
            items
        });
    }

    public static double ComputeCombinedPreferenceScore(double rawImplicitScore, double? rawExplicitScore)
    {
        double implicitPart = Math.Clamp(rawImplicitScore / 10.0, 0.0, 1.0);
        double explicitPart = rawExplicitScore.HasValue
            ? Math.Clamp((rawExplicitScore.Value + 3.0) / 6.0, 0.0, 1.0)
            : 0.5;
        return Math.Round((0.5 * implicitPart) + (0.5 * explicitPart), 4);
    }

    private static readonly string[] MetaUiActionPrefixes =
    [
        "PREVIEW_",
        "ACCEPT_",
        "REJECT_",
        "CANCEL_",
        "EVALUATE_EXPLANATION_",
        "EXPERIMENT_TASK_"
    ];

    private static readonly HashSet<string> MetaUiExactActions = new(StringComparer.OrdinalIgnoreCase)
    {
        "UNDO_LAYOUT",
        "RESET_LAYOUT",
        "UNPIN_WIDGET",
        "EXPERIMENT_SURVEY_SUBMIT_P72"
    };

    /// <summary>
    /// Phase 4.2B (Batch B) + Phase 4.3 Pre-Pilot Patch (GAP-P1-06): Identifies recommendation-control,
    /// explanation-evaluation (P7.1), unpin-as-click, and experiment/layout meta-UI interactions.
    /// These events are logged in UserInteractions for research auditability, but MUST NOT inflate
    /// ImplicitScore in UserPreferences or primary task InteractionCount.
    /// </summary>
    public static bool IsMetaUiAction(string? metadataJson)
    {
        if (string.IsNullOrWhiteSpace(metadataJson) || metadataJson == "{}")
        {
            return false;
        }

        try
        {
            using var doc = System.Text.Json.JsonDocument.Parse(metadataJson);
            if (doc.RootElement.ValueKind != System.Text.Json.JsonValueKind.Object)
            {
                return false;
            }

            if (doc.RootElement.TryGetProperty("isMetaAction", out var flagProp) &&
                flagProp.ValueKind == System.Text.Json.JsonValueKind.True)
            {
                return true;
            }

            // GAP-P1-06: Unpin logged as CLICK with {"isPinned": false} must NEVER inflate ImplicitScore
            if (doc.RootElement.TryGetProperty("isPinned", out var pinnedProp) &&
                pinnedProp.ValueKind == System.Text.Json.JsonValueKind.False)
            {
                return true;
            }

            if (doc.RootElement.TryGetProperty("action", out var actionProp) &&
                actionProp.ValueKind == System.Text.Json.JsonValueKind.String)
            {
                var action = actionProp.GetString()?.Trim();
                if (!string.IsNullOrEmpty(action))
                {
                    if (MetaUiExactActions.Contains(action))
                    {
                        return true;
                    }

                    foreach (var prefix in MetaUiActionPrefixes)
                    {
                        if (action.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                        {
                            return true;
                        }
                    }
                }
            }
        }
        catch (System.Text.Json.JsonException)
        {
            return false;
        }

        return false;
    }

    /// <summary>
    /// Phase 4.2B (Batch C & E): Resolves the authenticated user's active IN_PROGRESS ExperimentSessionId
    /// (for telemetry linkage) and IsProfileFrozen flag (to freeze UserPreferences during D2 EVALUATION).
    /// Outside an active experiment session, returns (null, false).
    /// </summary>
    /// <summary>
    /// Phase 4.4 (QD-2): Outside controlled sessions, UserPreferences always update normally.
    /// Inside an active controlled session, UserPreferences mutate ONLY during D2 LEARNING
    /// (never in D0/D1 and never when IsProfileFrozen == true).
    /// </summary>
    private static bool ShouldMutateUserPreferences(Guid? activeExperimentSessionId, bool isProfileFrozen, string? currentCondition)
    {
        if (!activeExperimentSessionId.HasValue)
        {
            return true;
        }

        if (isProfileFrozen)
        {
            return false;
        }

        return ExperimentControlService.IsD2Condition(currentCondition);
    }

    private async Task<(Guid? ActiveExperimentSessionId, bool IsProfileFrozen, string? CurrentCondition)> ResolveActiveExperimentContextAsync(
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
            return (null, false, null);
        }

        var active = await _db.ExperimentSessions
            .AsNoTracking()
            .Where(s => s.ParticipantCode == participantCode && s.Status == ExperimentSessionStatuses.InProgress)
            .OrderByDescending(s => s.StartedAt)
            .Select(s => new { s.Id, s.IsProfileFrozen, s.CurrentCondition })
            .FirstOrDefaultAsync(ct);

        return active == null ? (null, false, null) : (active.Id, active.IsProfileFrozen, active.CurrentCondition);
    }

    private async Task<Guid?> ResolveValidatedExperimentTaskIdAsync(string? rawTaskId, Guid roleId, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(rawTaskId) || !Guid.TryParse(rawTaskId.Trim(), out var parsedTaskId))
        {
            return null;
        }

        bool validForRole = await _db.ExperimentTasks
            .AsNoTracking()
            .AnyAsync(t => t.Id == parsedTaskId && (t.RoleId == roleId || roleId == DatabaseSeeder.AdminRoleId), ct);

        return validForRole ? parsedTaskId : null;
    }

    private async Task UpdatePreferenceScoreAsync(
        Guid userId,
        Guid roleId,
        Guid widgetId,
        string actionType,
        int? dwellTimeMs,
        string? metadataJson,
        CancellationToken ct)
    {
        // Phase 4.1 (P1-13 / B-09): LIKE and DISLIKE are explicit feedback signals handled exclusively
        // via WidgetFeedbacks / ExplicitScore. Never add them to ImplicitScore (prevents double-counting).
        if (string.Equals(actionType, InteractionActionTypes.Like, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(actionType, InteractionActionTypes.Dislike, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        // Phase 4.2B (Batch B): Meta-UI evaluation & recommendation-control actions must not pollute ImplicitScore.
        if (IsMetaUiAction(metadataJson))
        {
            return;
        }

        // Implicit feedback weights aligned with the research plan (8 signals):
        // VIEW +0.1, CLICK +1.0, FILTER +2.0, SEARCH +1.5, PIN +3.0,
        // MOVE (drag to priority) +1.0, RESIZE +1.0, HIDE -2.0
        // Phase 4.3B (Batch B8, M-4): SEARCH +1.5 and RESIZE +1.0 are supplementary weights
        // awaiting advisor (GVHD) approval — they are implemented in code and documented
        // openly here so code and documentation never diverge.
        double delta = actionType switch
        {
            "VIEW" => 0.1,
            "CLICK" => 1.0,
            "FILTER" => 2.0,
            "SEARCH" => 1.5,
            "PIN" => 3.0,
            "MOVE" => 1.0,
            "RESIZE" => 1.0,
            "HIDE" => -2.0,
            _ => 0.0
        };

        // Reward genuine viewing dwell time (>= 3 seconds) up to +0.9 bonus
        if (actionType == "VIEW" && dwellTimeMs.HasValue && dwellTimeMs.Value >= 3000)
        {
            delta += Math.Min(0.9, dwellTimeMs.Value / 30000.0);
        }

        bool isView = string.Equals(actionType, "VIEW", StringComparison.OrdinalIgnoreCase);
        bool isMeaningful = !isView && delta > 0;

        var pref = await _db.UserPreferences
            .FirstOrDefaultAsync(p => p.UserId == userId && p.RoleId == roleId && p.WidgetId == widgetId, ct);

        if (pref == null)
        {
            double initialImplicit = Math.Max(0.0, delta);
            pref = new UserPreference
            {
                Id = Guid.NewGuid(),
                UserId = userId,
                RoleId = roleId,
                WidgetId = widgetId,
                ImplicitScore = initialImplicit,
                ExplicitScore = null,
                PreferenceScore = ComputeCombinedPreferenceScore(initialImplicit, null),
                ViewCount = isView ? 1 : 0,
                MeaningfulInteractionCount = isMeaningful ? 1 : 0,
                LastInteractedAt = DateTimeOffset.UtcNow,
                UpdatedAt = DateTimeOffset.UtcNow
            };
            _db.UserPreferences.Add(pref);
        }
        else
        {
            pref.ImplicitScore = Math.Max(0.0, pref.ImplicitScore + delta);
            if (isView)
            {
                pref.ViewCount += 1;
            }
            else if (isMeaningful)
            {
                pref.MeaningfulInteractionCount += 1;
            }

            pref.PreferenceScore = ComputeCombinedPreferenceScore(pref.ImplicitScore, pref.ExplicitScore);
            pref.LastInteractedAt = DateTimeOffset.UtcNow;
            pref.UpdatedAt = DateTimeOffset.UtcNow;
        }

        await _db.SaveChangesAsync(ct);
    }

    /// <summary>
    /// Upper bound for persisted DwellTimeMs (5 minutes) to prevent idle tabs from skewing analytics.
    /// </summary>
    public const int MaxDwellTimeMs = 300_000;

    public static int? SanitizeDwellTimeMs(int? rawDwellTimeMs)
    {
        if (!rawDwellTimeMs.HasValue)
        {
            return null;
        }

        if (rawDwellTimeMs.Value < 0)
        {
            return 0;
        }

        return Math.Min(rawDwellTimeMs.Value, MaxDwellTimeMs);
    }
}
