using AdaptiveDashboard.Backend.Data;
using AdaptiveDashboard.Backend.Entities;
using AdaptiveDashboard.Backend.Models;
using Microsoft.EntityFrameworkCore;

namespace AdaptiveDashboard.Backend.Services;

public record LayoutItemAdaptationInput(
    Guid WidgetId,
    int PositionX,
    int PositionY,
    int Width,
    int Height,
    int DisplayOrder,
    bool IsVisible,
    bool IsPinned,
    string CustomSettings = "{}");

public record SasRecSequenceEventDto(
    string AnonymizedSubjectCode,
    Guid RoleId,
    string RoleCode,
    Guid WidgetId,
    string WidgetCode,
    string ActionType,
    DateTimeOffset OccurredAt,
    int? ClientSequence,
    long SequenceNumber);

public record DeIdentifiedExperimentExportRow(
    string ParticipantCode,
    string RoleCode,
    string ConditionOrder,
    string DashboardCondition,
    int ConditionSequenceIndex,
    string TaskCode,
    int DurationMs,
    bool IsCompleted,
    bool IsSuccessful,
    int ClickCount,
    int InteractionCount,
    int RecommendationAcceptedCount,
    int? UserRating,
    double? SessionSatisfactionScore,
    double? SessionSusScore);

/// <summary>
/// Enforces domain business rules and multi-layered integrity checks across roles, widgets,
/// behavior collection consent, layouts, academic access, and research data exports.
/// </summary>
public class AdaptiveDashboardDomainService
{
    private readonly ApplicationDbContext _db;

    public AdaptiveDashboardDomainService(ApplicationDbContext db)
    {
        _db = db;
    }

    /// <summary>
    /// Validates and switches a user's ActiveRoleId.
    /// Rejects the request if the user has not been explicitly granted that RoleId in AspNetUserRoles.
    /// </summary>
    public async Task SetActiveRoleAsync(Guid userId, Guid targetRoleId, CancellationToken ct = default)
    {
        var user = await _db.Users.FirstOrDefaultAsync(u => u.Id == userId, ct)
            ?? throw new InvalidOperationException("User not found.");

        bool hasAssignedRole = await _db.UserRoles
            .AnyAsync(ur => ur.UserId == userId && ur.RoleId == targetRoleId, ct);

        if (!hasAssignedRole)
        {
            throw new UnauthorizedAccessException(
                $"User '{user.UserName}' is not assigned to RoleId '{targetRoleId}' in AspNetUserRoles.");
        }

        user.ActiveRoleId = targetRoleId;
        user.UpdatedAt = DateTimeOffset.UtcNow;
        await _db.SaveChangesAsync(ct);
    }

    /// <summary>
    /// Updates the user's explicit research consent (opt-in / opt-out).
    /// </summary>
    public async Task UpdateResearchConsentAsync(Guid userId, bool consent, CancellationToken ct = default)
    {
        var user = await _db.Users.FirstOrDefaultAsync(u => u.Id == userId, ct)
            ?? throw new InvalidOperationException("User not found.");

        user.ResearchConsent = consent;
        user.ResearchConsentAt = DateTimeOffset.UtcNow;
        user.UpdatedAt = DateTimeOffset.UtcNow;
        await _db.SaveChangesAsync(ct);
    }

    /// <summary>
    /// Returns only active widgets that the user's verified role is permitted to access.
    /// </summary>
    public async Task<IReadOnlyList<Widget>> GetPermittedWidgetsForUserRoleAsync(
        Guid userId,
        Guid roleId,
        CancellationToken ct = default)
    {
        await EnsureUserHasRoleAsync(userId, roleId, ct);

        return await _db.WidgetRolePermissions
            .AsNoTracking()
            .Where(p => p.RoleId == roleId && p.IsAllowed && p.Widget.Status == WidgetStatuses.Active)
            .OrderBy(p => p.RolePriorityOrder)
            .Select(p => p.Widget)
            .ToListAsync(ct);
    }

    /// <summary>
    /// Records a user interaction event.
    /// Enforces:
    /// 1. User actually holds the active role in AspNetUserRoles.
    /// 2. Widget (if specified) is permitted for that role.
    /// 3. Research data eligibility (IsResearchEligible) is set true ONLY if user.ResearchConsent == true.
    /// 4. If collectForResearchOnly is true and user has not consented, throws InvalidOperationException.
    /// </summary>
    public async Task<UserInteraction> RecordInteractionAsync(
        Guid userId,
        Guid roleId,
        Guid? widgetId,
        string actionType,
        Guid sessionId,
        string dashboardMode,
        DateTimeOffset occurredAt,
        int? clientSequence = null,
        int? dwellTimeMs = null,
        string metadata = "{}",
        bool requireResearchConsent = true,
        CancellationToken ct = default,
        Guid? experimentSessionId = null,
        Guid? experimentTaskId = null,
        string? dashboardCondition = null)
    {
        var user = await _db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId, ct)
            ?? throw new InvalidOperationException("User not found.");

        await EnsureUserHasRoleAsync(userId, roleId, ct);

        if (requireResearchConsent && !user.ResearchConsent)
        {
            throw new InvalidOperationException(
                "Cannot collect research behavior data because the user has not granted ResearchConsent (opt-in required).");
        }

        if (widgetId.HasValue)
        {
            await EnsureWidgetAllowedForRoleAsync(widgetId.Value, roleId, ct);
        }

        var interaction = new UserInteraction
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            RoleId = roleId,
            WidgetId = widgetId,
            ExperimentSessionId = experimentSessionId,
            ExperimentTaskId = experimentTaskId,
            DashboardCondition = string.IsNullOrWhiteSpace(dashboardCondition) ? null : dashboardCondition.Trim().ToUpperInvariant(),
            ActionType = actionType,
            SessionId = sessionId,
            DashboardMode = dashboardMode,
            OccurredAt = occurredAt.ToUniversalTime(),
            ReceivedAt = DateTimeOffset.UtcNow,
            ClientSequence = clientSequence,
            DwellTimeMs = dwellTimeMs,
            IsResearchEligible = user.ResearchConsent,
            Metadata = string.IsNullOrWhiteSpace(metadata) ? "{}" : metadata
        };

        _db.UserInteractions.Add(interaction);
        await _db.SaveChangesAsync(ct);
        return interaction;
    }

    /// <summary>
    /// Creates a new layout version (manual or AI adaptation) while enforcing:
    /// 1. User holds the specified RoleId.
    /// 2. Every widget in the layout is allowed for that RoleId.
    /// 3. All mandatory widgets for that RoleId (WidgetRolePermissions.IsMandatoryForRole == true) are present and IsVisible == true.
    /// 4. When TriggerSource == AI_ADAPTATION, any widget that was IsPinned == true in the previous active layout
    ///    MUST remain visible, pinned, and keep its exact PositionX, PositionY, Width, and Height.
    /// </summary>
    public async Task<DashboardLayout> SaveLayoutVersionAsync(
        Guid userId,
        Guid roleId,
        string dashboardMode,
        string layoutName,
        string triggerSource,
        IReadOnlyList<LayoutItemAdaptationInput> proposedItems,
        CancellationToken ct = default)
    {
        await EnsureUserHasRoleAsync(userId, roleId, ct);

        var permissions = await _db.WidgetRolePermissions
            .AsNoTracking()
            .Where(p => p.RoleId == roleId)
            .ToDictionaryAsync(p => p.WidgetId, ct);

        // Rule 1: No unauthorized widget can appear in the layout
        foreach (var item in proposedItems)
        {
            if (!permissions.TryGetValue(item.WidgetId, out var perm) || !perm.IsAllowed)
            {
                throw new UnauthorizedAccessException(
                    $"Widget '{item.WidgetId}' is not permitted for RoleId '{roleId}'.");
            }
        }

        // Rule 2: Mandatory widgets (SSoT: WidgetRolePermissions.IsMandatoryForRole) cannot be omitted or hidden
        var mandatoryWidgetIds = permissions.Values
            .Where(p => p.IsAllowed && p.IsMandatoryForRole)
            .Select(p => p.WidgetId)
            .ToList();

        foreach (var mandatoryId in mandatoryWidgetIds)
        {
            var match = proposedItems.FirstOrDefault(i => i.WidgetId == mandatoryId);
            if (match is null || !match.IsVisible)
            {
                throw new InvalidOperationException(
                    $"Mandatory widget '{mandatoryId}' for RoleId '{roleId}' cannot be removed or hidden.");
            }
        }

        var currentActiveLayout = await _db.DashboardLayouts
            .Include(l => l.Items)
            .FirstOrDefaultAsync(
                l => l.UserId == userId && l.RoleId == roleId && l.DashboardMode == dashboardMode && l.IsActive,
                ct);

        // Rule 3: Pinned widgets (SSoT: DashboardLayoutItems.IsPinned on active layout) must be respected during AI adaptation
        if (triggerSource == LayoutTriggerSources.AiAdaptation && currentActiveLayout is not null)
        {
            var pinnedItems = currentActiveLayout.Items.Where(i => i.IsPinned).ToList();
            foreach (var pinned in pinnedItems)
            {
                var proposed = proposedItems.FirstOrDefault(p => p.WidgetId == pinned.WidgetId);
                if (proposed is null ||
                    !proposed.IsVisible ||
                    !proposed.IsPinned ||
                    proposed.PositionX != pinned.PositionX ||
                    proposed.PositionY != pinned.PositionY ||
                    proposed.Width != pinned.Width ||
                    proposed.Height != pinned.Height)
                {
                    throw new InvalidOperationException(
                        $"AI adaptation cannot move, resize, unpin, or hide pinned widget '{pinned.WidgetId}'.");
                }
            }
        }

        int maxVersion = await _db.DashboardLayouts
            .Where(l => l.UserId == userId && l.RoleId == roleId && l.DashboardMode == dashboardMode)
            .Select(l => (int?)l.VersionNumber)
            .MaxAsync(ct) ?? 0;

        if (currentActiveLayout is not null)
        {
            currentActiveLayout.IsActive = false;
            await _db.SaveChangesAsync(ct);
        }

        var newLayout = new DashboardLayout
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            RoleId = roleId,
            DashboardMode = dashboardMode,
            VersionNumber = maxVersion + 1,
            LayoutName = layoutName,
            IsActive = true,
            TriggerSource = triggerSource,
            ParentLayoutId = currentActiveLayout?.Id,
            GridColumns = 12,
            CreatedAt = DateTimeOffset.UtcNow,
            Items = proposedItems.Select(i => new DashboardLayoutItem
            {
                Id = Guid.NewGuid(),
                WidgetId = i.WidgetId,
                PositionX = i.PositionX,
                PositionY = i.PositionY,
                Width = i.Width,
                Height = i.Height,
                DisplayOrder = i.DisplayOrder,
                IsVisible = i.IsVisible,
                IsPinned = i.IsPinned,
                CustomSettings = string.IsNullOrWhiteSpace(i.CustomSettings) ? "{}" : i.CustomSettings
            }).ToList()
        };

        _db.DashboardLayouts.Add(newLayout);
        await _db.SaveChangesAsync(ct);
        return newLayout;
    }

    /// <summary>
    /// Restores (rolls back) a previous layout version by creating a new active version with TriggerSource = ROLLBACK.
    /// </summary>
    public async Task<DashboardLayout> RollbackToLayoutVersionAsync(
        Guid userId,
        Guid targetLayoutId,
        CancellationToken ct = default)
    {
        var targetLayout = await _db.DashboardLayouts
            .AsNoTracking()
            .Include(l => l.Items)
            .FirstOrDefaultAsync(l => l.Id == targetLayoutId && l.UserId == userId, ct)
            ?? throw new InvalidOperationException("Target layout version not found for this user.");

        var snapshotItems = targetLayout.Items
            .OrderBy(i => i.DisplayOrder)
            .Select(i => new LayoutItemAdaptationInput(
                i.WidgetId,
                i.PositionX,
                i.PositionY,
                i.Width,
                i.Height,
                i.DisplayOrder,
                i.IsVisible,
                i.IsPinned,
                i.CustomSettings))
            .ToList();

        return await SaveLayoutVersionAsync(
            userId,
            targetLayout.RoleId,
            targetLayout.DashboardMode,
            $"Rollback to v{targetLayout.VersionNumber}",
            LayoutTriggerSources.Rollback,
            snapshotItems,
            ct);
    }

    /// <summary>
    /// Creates a recommendation entry only after verifying the user holds the role and the role is permitted to access the widget.
    /// Does NOT alter UserPreferences.
    /// </summary>
    public async Task<Recommendation> CreateRecommendationAsync(
        Guid batchId,
        Guid userId,
        Guid roleId,
        Guid widgetId,
        double score,
        int rank,
        string modelName,
        string modelVersion,
        string? reason,
        CancellationToken ct = default)
    {
        await EnsureUserHasRoleAsync(userId, roleId, ct);
        await EnsureWidgetAllowedForRoleAsync(widgetId, roleId, ct);

        var rec = new Recommendation
        {
            Id = Guid.NewGuid(),
            BatchId = batchId,
            UserId = userId,
            RoleId = roleId,
            WidgetId = widgetId,
            Score = score,
            Rank = rank,
            ModelName = modelName,
            ModelVersion = modelVersion,
            RecommendationReason = reason,
            Status = RecommendationStatuses.Pending,
            CreatedAt = DateTimeOffset.UtcNow
        };

        _db.Recommendations.Add(rec);
        await _db.SaveChangesAsync(ct);
        return rec;
    }

    /// <summary>
    /// Extracts ordered, anonymized interaction sequences for the research data pipeline.
    /// (Named after the legacy SASRec sequence format; the SASRec model itself is NOT implemented —
    /// the extracted sequences feed analysis and future sequence-model research.)
    /// Strictly filters by IsResearchEligible == true and user.ResearchConsent == true,
    /// and orders by OccurredAt ASC, ClientSequence ASC, ReceivedAt ASC, SequenceNumber ASC.
    /// Uses AnonymizedSubjectCode so no PII is exposed to research pipelines.
    /// </summary>
    public async Task<IReadOnlyList<SasRecSequenceEventDto>> ExtractConsentedSasRecSequenceAsync(
        Guid? specificUserId = null,
        CancellationToken ct = default)
    {
        var query = _db.UserInteractions
            .AsNoTracking()
            .Where(i => i.IsResearchEligible && i.User.ResearchConsent && i.WidgetId != null);

        if (specificUserId.HasValue)
        {
            query = query.Where(i => i.UserId == specificUserId.Value);
        }

        return await query
            .OrderBy(i => i.UserId)
            .ThenBy(i => i.OccurredAt)
            .ThenBy(i => i.ClientSequence ?? 0)
            .ThenBy(i => i.ReceivedAt)
            .ThenBy(i => i.SequenceNumber)
            .Select(i => new SasRecSequenceEventDto(
                i.User.AnonymizedSubjectCode ?? "ANON_UNASSIGNED",
                i.RoleId,
                i.Role.Code,
                i.WidgetId!.Value,
                i.Widget!.Code,
                i.ActionType,
                i.OccurredAt,
                i.ClientSequence,
                i.SequenceNumber))
            .ToListAsync(ct);
    }

    /// <summary>
    /// Exports de-identified experiment results for CSV analysis without joining or exposing UserId/Email/UserName.
    /// </summary>
    public async Task<IReadOnlyList<DeIdentifiedExperimentExportRow>> ExportDeIdentifiedExperimentResultsAsync(
        CancellationToken ct = default)
    {
        return await _db.ExperimentResults
            .AsNoTracking()
            .OrderBy(r => r.ExperimentSession.ParticipantCode)
            .ThenBy(r => r.ConditionSequenceIndex)
            .Select(r => new DeIdentifiedExperimentExportRow(
                r.ExperimentSession.ParticipantCode,
                r.ExperimentSession.Role.Code,
                r.ExperimentSession.ConditionOrder,
                r.DashboardCondition,
                r.ConditionSequenceIndex,
                r.ExperimentTask.TaskCode,
                r.DurationMs,
                r.IsCompleted,
                r.IsSuccessful,
                r.ClickCount,
                r.InteractionCount,
                r.RecommendationAcceptedCount,
                r.UserRating,
                r.ExperimentSession.SatisfactionScore,
                r.ExperimentSession.SusScore))
            .ToListAsync(ct);
    }

    /// <summary>
    /// Enforces academic data isolation: a Student can ONLY view their own Enrollments and Grades.
    /// </summary>
    public async Task<IReadOnlyList<Enrollment>> GetStudentEnrollmentsForUserAsync(
        Guid requestingUserId,
        Guid targetStudentId,
        CancellationToken ct = default)
    {
        var student = await _db.Students
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.Id == targetStudentId, ct)
            ?? throw new InvalidOperationException("Student profile not found.");

        if (student.UserId != requestingUserId)
        {
            throw new UnauthorizedAccessException("Students are only permitted to access their own academic grades.");
        }

        return await _db.Enrollments
            .AsNoTracking()
            .Include(e => e.Course)
            .Include(e => e.Grades)
            .Where(e => e.StudentId == targetStudentId)
            .ToListAsync(ct);
    }

    /// <summary>
    /// Enforces academic data isolation: a Lecturer can ONLY view Courses assigned to them.
    /// </summary>
    public async Task<Course> GetCourseForLecturerAsync(
        Guid requestingLecturerUserId,
        Guid courseId,
        CancellationToken ct = default)
    {
        var course = await _db.Courses
            .AsNoTracking()
            .Include(c => c.Enrollments)
            .Include(c => c.Assignments)
            .FirstOrDefaultAsync(c => c.Id == courseId, ct)
            ?? throw new InvalidOperationException("Course not found.");

        if (course.LecturerUserId != requestingLecturerUserId)
        {
            throw new UnauthorizedAccessException("Lecturers are only permitted to access courses assigned to them.");
        }

        return course;
    }

    private async Task EnsureUserHasRoleAsync(Guid userId, Guid roleId, CancellationToken ct)
    {
        bool assigned = await _db.UserRoles
            .AnyAsync(ur => ur.UserId == userId && ur.RoleId == roleId, ct);

        if (!assigned)
        {
            throw new UnauthorizedAccessException(
                $"User '{userId}' does not hold RoleId '{roleId}' in AspNetUserRoles.");
        }
    }

    private async Task EnsureWidgetAllowedForRoleAsync(Guid widgetId, Guid roleId, CancellationToken ct)
    {
        bool allowed = await _db.WidgetRolePermissions
            .AnyAsync(p => p.WidgetId == widgetId && p.RoleId == roleId && p.IsAllowed, ct);

        if (!allowed)
        {
            throw new UnauthorizedAccessException(
                $"Widget '{widgetId}' is not permitted for RoleId '{roleId}'.");
        }
    }
}
