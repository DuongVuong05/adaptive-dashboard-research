using System.Globalization;
using System.Text;
using System.Text.Json;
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
[Authorize]
public class ExperimentsController : ControllerBase
{
    private readonly ApplicationDbContext _db;
    private readonly AdaptiveDashboardDomainService _domainService;
    private readonly IConfiguration? _configuration;

    public ExperimentsController(
        ApplicationDbContext db,
        AdaptiveDashboardDomainService? domainService = null,
        IConfiguration? configuration = null)
    {
        _db = db;
        _domainService = domainService ?? new AdaptiveDashboardDomainService(db);
        _configuration = configuration;
    }

    private bool IsControlledProtocolEnforced()
        => _configuration?.GetValue<bool>("ExperimentSettings:EnforceControlledProtocol", true) ?? true;

    private string GetConfiguredActiveExperimentPhase()
    {
        var raw = _configuration?["ExperimentSettings:ActivePhase"]?.Trim();
        return string.Equals(raw, ExperimentPhases.Pilot, StringComparison.OrdinalIgnoreCase)
            ? ExperimentPhases.Pilot
            : ExperimentPhases.Main;
    }

    // Phase 4.3B (Batch B2, ESC-04/M-5): minimum LEARNING duration before D2 profile freeze.
    // Configurable via ExperimentSettings:MinLearningSeconds (GVHD-approved default: 180s = 3 phút).
    private int GetConfiguredMinLearningSeconds()
        => Math.Max(0, _configuration?.GetValue<int>("ExperimentSettings:MinLearningSeconds", 180) ?? 180);

    public record StartSessionRequest(
        string? ParticipantCode = null,
        string? ConditionOrder = null,
        string? InitialCondition = null,
        string? Mode = null,
        string? ExperimentPhase = null,
        bool? ShowExplanations = null,
        bool AllowCoordinatorOverride = false);

    public record SubmitResultRequest(
        string SessionId,
        string TaskCode,
        string? DashboardCondition = null,
        int DurationMs = 0,
        int ClickCount = 0,
        bool IsCompleted = true,
        bool IsSuccessful = true,
        int? RecommendationAcceptedCount = null,
        int? UserRating = null,
        int? CompletionTimeSeconds = null,
        int? ErrorCount = null,
        string? SubmittedAnswer = null,
        string? StartedAt = null);

    public record StartTaskRequest(
        string? DashboardCondition = null);

    public record ProvisionParticipantAcademicDataRequest(
        string UserId);

    public record SusAnswersDto(
        int Q1,
        int Q2,
        int Q3,
        int Q4,
        int Q5,
        int Q6,
        int Q7,
        int Q8,
        int Q9,
        int Q10);

    public record NasaTlxAnswersDto(
        int MentalDemand,
        int PhysicalDemand,
        int TemporalDemand,
        int Performance,
        int Effort,
        int Frustration);

    public record TrustAnswersDto(
        int Q1,
        int Q2,
        int Q3,
        int Q4,
        int Q5);

    public record SubmitExperimentSurveyRequest(
        string? EvaluatedCondition,
        SusAnswersDto Sus,
        NasaTlxAnswersDto NasaTlx,
        TrustAnswersDto Trust,
        string? GeneralComment = null);

    /// <summary>
    /// Standard John Brooke (1996) 10-item System Usability Scale (SUS) computation (0..100).
    /// Odd items (1,3,5,7,9): contribution = (Qi - 1).
    /// Even items (2,4,6,8,10): contribution = (5 - Qj).
    /// Total SUS = 2.5 * sum(contributions).
    /// </summary>
    public static double ComputeStandardSusScore(IReadOnlyList<int> tenItems)
    {
        if (tenItems == null || tenItems.Count != 10)
        {
            throw new ArgumentException("Khảo sát SUS chuẩn bắt buộc phải có đúng 10 câu trả lời (Q1..Q10).");
        }

        int sumContributions = 0;
        for (int idx = 0; idx < 10; idx++)
        {
            int val = tenItems[idx];
            if (val < 1 || val > 5)
            {
                throw new ArgumentOutOfRangeException(nameof(tenItems), $"Câu hỏi SUS Q{idx + 1} có giá trị '{val}' nằm ngoài thang đo chuẩn 1..5.");
            }

            bool isOddQuestion = ((idx + 1) % 2) == 1;
            sumContributions += isOddQuestion ? (val - 1) : (5 - val);
        }

        return Math.Round(sumContributions * 2.5, 2);
    }

    /// <summary>
    /// Standard Raw NASA-TLX (RTLX, Byers et al., 1989) unweighted mean across 6 workload dimensions (0..100).
    /// </summary>
    public static double ComputeRawNasaTlxScore(
        int mentalDemand,
        int physicalDemand,
        int temporalDemand,
        int performance,
        int effort,
        int frustration)
    {
        int[] dims = [mentalDemand, physicalDemand, temporalDemand, performance, effort, frustration];
        foreach (var d in dims)
        {
            if (d < 0 || d > 100)
            {
                throw new ArgumentOutOfRangeException(nameof(mentalDemand), $"Mọi khía cạnh NASA-TLX phải nằm trong thang đo chuẩn từ 0 đến 100 (nhận giá trị '{d}').");
            }
        }

        double mean = dims.Average();
        return Math.Round(mean, 2);
    }

    /// <summary>
    /// Computes average Trust Score (1.0 .. 5.0) across the 5 Likert items evaluating trust in Recommendations & Explanations.
    /// </summary>
    public static double ComputeTrustScore(IReadOnlyList<int> trustItems)
    {
        if (trustItems == null || trustItems.Count == 0)
        {
            throw new ArgumentException("Khảo sát Trust Score phải có ít nhất 1 câu hỏi.");
        }

        foreach (var item in trustItems)
        {
            if (item < 1 || item > 5)
            {
                throw new ArgumentOutOfRangeException(nameof(trustItems), $"Câu hỏi Trust Score có giá trị '{item}' nằm ngoài thang đo chuẩn 1..5.");
            }
        }

        return Math.Round(trustItems.Average(), 2);
    }

    private async Task<ExperimentSubjectMapping> EnsureUserSubjectMappingAsync(
        Guid userId,
        string? requestedParticipantCode,
        CancellationToken ct)
    {
        var existingByUser = await _db.ExperimentSubjectMappings
            .FirstOrDefaultAsync(m => m.UserId == userId, ct);

        if (existingByUser != null)
        {
            return existingByUser;
        }

        var user = await _db.Users.FirstOrDefaultAsync(u => u.Id == userId, ct);
        string candidateCode = !string.IsNullOrWhiteSpace(user?.AnonymizedSubjectCode)
            ? user!.AnonymizedSubjectCode!.Trim()
            : !string.IsNullOrWhiteSpace(requestedParticipantCode)
                ? requestedParticipantCode.Trim()
                : $"SUBJ_{userId.ToString("N")[..8].ToUpperInvariant()}";

        // Ensure uniqueness of ParticipantCode across different users
        bool codeTakenByOther = await _db.ExperimentSubjectMappings
            .AnyAsync(m => m.ParticipantCode == candidateCode && m.UserId != userId, ct);

        if (codeTakenByOther)
        {
            candidateCode = $"SUBJ_{userId.ToString("N")[..8].ToUpperInvariant()}";
        }

        var mapping = new ExperimentSubjectMapping
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            ParticipantCode = candidateCode,
            ConsentVerified = true,
            CreatedAt = DateTimeOffset.UtcNow
        };

        _db.ExperimentSubjectMappings.Add(mapping);
        // ĐỢT A (A1): tuyệt đối không tự cấp ResearchConsent — đồng thuận nghiên cứu chỉ được
        // ghi nhận qua PUT /api/auth/consent (ConsentModal). Chỉ gán mã ẩn danh nếu chưa có.
        if (user != null && string.IsNullOrWhiteSpace(user.AnonymizedSubjectCode))
        {
            user.AnonymizedSubjectCode = candidateCode;
        }

        await _db.SaveChangesAsync(ct);
        return mapping;
    }

    private async Task<(bool IsAllowed, Guid? OwnerUserId)> VerifySessionAccessAsync(
        ExperimentSession session,
        Guid currentUserId,
        string currentRoleCode,
        bool requireStrictOwnerForWrite,
        CancellationToken ct)
    {
        var mapping = await _db.ExperimentSubjectMappings
            .AsNoTracking()
            .FirstOrDefaultAsync(m => m.ParticipantCode == session.ParticipantCode, ct);

        Guid? ownerUserId = mapping?.UserId;
        bool isOwner = ownerUserId.HasValue && ownerUserId.Value == currentUserId;

        if (isOwner)
        {
            return (true, ownerUserId);
        }

        if (!requireStrictOwnerForWrite &&
            (currentRoleCode == RoleCodes.Admin || currentRoleCode == RoleCodes.Leadership))
        {
            return (true, ownerUserId);
        }

        return (false, ownerUserId);
    }

    [Authorize(Roles = "LEADERSHIP,LECTURER,STUDENT,ADMIN")]
    [HttpPost("sessions")]
    public async Task<IActionResult> StartSession([FromBody] StartSessionRequest? request, CancellationToken ct)
    {
        var (userId, roleId, roleCode) = await User.GetVerifiedUserAndRoleAsync(_db, ct);
        var effectiveRoleId = roleCode == RoleCodes.Admin ? DatabaseSeeder.LeadershipRoleId : roleId;

        // ĐỢT A (A1): fail-closed — chặn tạo phiên khi người tham gia chưa đồng ý nghiên cứu
        // (ResearchConsent chỉ được bật qua PUT /api/auth/consent từ phiếu Informed Consent).
        var consentingUser = await _db.Users.AsNoTracking()
            .FirstOrDefaultAsync(u => u.Id == userId, ct);
        if (consentingUser == null || !consentingUser.ResearchConsent)
        {
            return StatusCode(StatusCodes.Status403Forbidden, new
            {
                message = "Bạn chưa đồng ý tham gia nghiên cứu (Informed Consent). Vui lòng đọc và xác nhận phiếu đồng thuận trước khi bắt đầu phiên thực nghiệm.",
                researchConsent = consentingUser?.ResearchConsent ?? false
            });
        }

        var mapping = await EnsureUserSubjectMappingAsync(userId, request?.ParticipantCode, ct);

        // Phase 4.3B (Batch B13, D-13a — phương án khuyến nghị (i)): mỗi participant chỉ có tối đa
        // 1 phiên IN_PROGRESS tại một thời điểm — session kép bị chặn 409 (hoàn tất hoặc hủy
        // phiên hiện tại trước khi tạo phiên mới).
        var hasInProgressSession = await _db.ExperimentSessions
            .AsNoTracking()
            .AnyAsync(s => s.ParticipantCode == mapping.ParticipantCode &&
                           s.Status == ExperimentSessionStatuses.InProgress, ct);

        if (hasInProgressSession)
        {
            return Conflict(new
            {
                message = "Bạn đang có một phiên thực nghiệm IN_PROGRESS. Hãy hoàn tất (hoặc hủy) phiên hiện tại trước khi tạo phiên mới.",
                participantCode = mapping.ParticipantCode,
                sessionStatus = ExperimentSessionStatuses.InProgress
            });
        }

        bool enforceControlled = IsControlledProtocolEnforced();
        bool isCoordinator = roleCode is RoleCodes.Admin or RoleCodes.Leadership;
        bool allowClientConfig = !enforceControlled || (isCoordinator && request?.AllowCoordinatorOverride == true);

        string conditionOrder;
        string currentCondition;
        string experimentPhase;
        bool showExplanations;
        string? d2ExplanationOrder = null;
        string algorithmVersion = "A3-HYBRID_WEIGHTED";

        ExperimentSession session;

        if (!allowClientConfig)
        {
            // DEC-04 & DEC-05: Server assigns 12-block balanced 4-condition order (6 permutations x 2 ON/OFF),
            // locks ExperimentPhase to server campaign config, locks AlgorithmVersion to A3-HYBRID_WEIGHTED.
            experimentPhase = GetConfiguredActiveExperimentPhase();

            await using var tx = _db.Database.IsRelational()
                ? await _db.Database.BeginTransactionAsync(ct)
                : null;

            var block = await ExperimentControlService.AssignNextBalancedBlockAsync(
                _db,
                effectiveRoleId,
                experimentPhase,
                ct);

            conditionOrder = block.ConditionOrder;
            currentCondition = block.FirstCondition;
            d2ExplanationOrder = block.D2ExplanationOrder;
            showExplanations = ExperimentControlService.ResolveShowExplanationsForCondition(currentCondition, fallbackSessionFlag: true);

            var sessionNow = DateTimeOffset.UtcNow;
            session = new ExperimentSession
            {
                Id = Guid.NewGuid(),
                ParticipantCode = mapping.ParticipantCode,
                RoleId = effectiveRoleId,
                ConditionOrder = conditionOrder,
                CurrentCondition = currentCondition,
                ExperimentPhase = experimentPhase,
                ShowExplanations = showExplanations,
                ModelEvaluated = RecommendationModels.HybridWeightedRanking,
                AlgorithmVersion = algorithmVersion,
                D2Stage = ExperimentD2Stages.Learning,
                IsProfileFrozen = false,
                D2ExplanationOrder = d2ExplanationOrder,
                // Phase 4.3B (Batch B2, ESC-04/M-5): sessions starting directly at a D2 condition
                // begin the LEARNING clock immediately.
                D2LearningStartedAt = ExperimentControlService.IsD2Condition(currentCondition)
                    ? sessionNow
                    : null,
                Status = ExperimentSessionStatuses.InProgress,
                StartedAt = sessionNow
            };

            _db.ExperimentSessions.Add(session);
            await _db.SaveChangesAsync(ct);

            if (tx != null)
            {
                await tx.CommitAsync(ct);
            }
        }
        else
        {
            conditionOrder = string.IsNullOrWhiteSpace(request?.ConditionOrder)
                ? "D0->D1->D2"
                : request!.ConditionOrder!.Trim();

            string rawCondition = request?.InitialCondition ?? request?.Mode ?? DashboardModes.D2RoleAndBehavior;
            currentCondition = rawCondition.Trim().ToUpperInvariant() switch
            {
                "D0" => ExperimentConditions.D0,
                "D1" => ExperimentConditions.D1,
                "D2_OFF" => ExperimentConditions.D2Off,
                "D2_ON" => ExperimentConditions.D2On,
                _ => ExperimentConditions.D2
            };

            experimentPhase = string.Equals(request?.ExperimentPhase?.Trim(), ExperimentPhases.Pilot, StringComparison.OrdinalIgnoreCase)
                ? ExperimentPhases.Pilot
                : ExperimentPhases.Main;

            showExplanations = request?.ShowExplanations ??
                ExperimentControlService.ResolveShowExplanationsForCondition(currentCondition, true);

            if (ExperimentControlService.TryParseConditionSequence(conditionOrder, out var parsedSeq, out var isFour, out _) && isFour)
            {
                int offIdx = parsedSeq.ToList().FindIndex(c => c == ExperimentConditions.D2Off);
                int onIdx = parsedSeq.ToList().FindIndex(c => c == ExperimentConditions.D2On);
                d2ExplanationOrder = offIdx < onIdx ? D2ExplanationOrders.OffFirst : D2ExplanationOrders.OnFirst;
            }

            var sessionNow = DateTimeOffset.UtcNow;
            session = new ExperimentSession
            {
                Id = Guid.NewGuid(),
                ParticipantCode = mapping.ParticipantCode,
                RoleId = effectiveRoleId,
                ConditionOrder = conditionOrder,
                CurrentCondition = currentCondition,
                ExperimentPhase = experimentPhase,
                ShowExplanations = showExplanations,
                ModelEvaluated = RecommendationModels.HybridWeightedRanking,
                AlgorithmVersion = algorithmVersion,
                D2Stage = ExperimentD2Stages.Learning,
                IsProfileFrozen = false,
                D2ExplanationOrder = d2ExplanationOrder,
                // Phase 4.3B (Batch B2, ESC-04/M-5): sessions starting directly at a D2 condition
                // begin the LEARNING clock immediately.
                D2LearningStartedAt = ExperimentControlService.IsD2Condition(currentCondition)
                    ? sessionNow
                    : null,
                Status = ExperimentSessionStatuses.InProgress,
                StartedAt = sessionNow
            };

            _db.ExperimentSessions.Add(session);
            await _db.SaveChangesAsync(ct);
        }

        return Ok(new
        {
            sessionId = session.Id.ToString(),
            participantCode = session.ParticipantCode,
            assignedMode = session.CurrentCondition,
            layoutMode = ExperimentControlService.ToLayoutDashboardMode(session.CurrentCondition),
            conditionOrder = session.ConditionOrder,
            experimentPhase = session.ExperimentPhase,
            showExplanations = session.ShowExplanations,
            algorithmVersion = session.AlgorithmVersion,
            d2Stage = session.D2Stage,
            isProfileFrozen = session.IsProfileFrozen,
            d2ExplanationOrder = session.D2ExplanationOrder,
            controlledProtocolActive = !allowClientConfig,
            status = session.Status,
            startedAt = session.StartedAt.ToString("o"),
            isCompleted = false
        });
    }

    private static readonly Dictionary<string, string> LegacyTaskCodeAliases = new(StringComparer.OrdinalIgnoreCase)
    {
        ["LEAD_T1"] = "LEA-T1",
        ["LEAD_T2"] = "LEA-T4",
        ["STU_T1"] = "STU-T1",
        ["STU_T2"] = "STU-T2"
    };

    private async Task<ExperimentTask?> ResolveTaskByCodeOrAliasAsync(string? rawTaskCode, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(rawTaskCode)) return null;
        var trimmed = rawTaskCode.Trim();
        var task = await _db.ExperimentTasks.FirstOrDefaultAsync(t => t.TaskCode == trimmed, ct);
        if (task != null) return task;

        if (LegacyTaskCodeAliases.TryGetValue(trimmed, out var canonical))
        {
            return await _db.ExperimentTasks.FirstOrDefaultAsync(t => t.TaskCode == canonical, ct);
        }

        // Reverse alias fallback if DB still holds legacy code
        foreach (var kv in LegacyTaskCodeAliases)
        {
            if (string.Equals(kv.Value, trimmed, StringComparison.OrdinalIgnoreCase))
            {
                return await _db.ExperimentTasks.FirstOrDefaultAsync(t => t.TaskCode == kv.Key, ct);
            }
        }

        return null;
    }

    /// <summary>
    /// GET /api/experiments/tasks?condition=D0|D1|D2|D2_OFF|D2_ON
    /// Returns active tasks for the user's role with resolved M1 condition variant instruction & answer options.
    /// NEVER returns CorrectAnswer, ValidationEvaluatorKey, or AnswerTolerance to clients.
    /// </summary>
    [Authorize(Roles = "LEADERSHIP,LECTURER,STUDENT,ADMIN")]
    [HttpGet("tasks")]
    public async Task<IActionResult> GetTasks([FromQuery] string? condition = null, CancellationToken ct = default)
    {
        var (userId, roleId, roleCode) = await User.GetVerifiedUserAndRoleAsync(_db, ct);
        var effectiveRoleId = roleCode == RoleCodes.Admin ? DatabaseSeeder.LeadershipRoleId : roleId;

        // P0-6: For LECTURER accounts with assigned/provisioned courses (e.g. isolated L<tag>_01..05),
        // dynamically resolve course multiple-choice options so Widget UI, Modal options, and
        // ExperimentAnswerValidationService stay 100% aligned.
        List<ExperimentAnswerValidationService.AnswerOptionDto>? lecturerCourseOptions = null;
        if (roleCode == RoleCodes.Lecturer)
        {
            var lecCourses = await _db.Courses.AsNoTracking()
                .Where(c => c.LecturerUserId == userId)
                .OrderBy(c => c.CourseCode)
                .Select(c => new { c.CourseCode, c.CourseName })
                .ToListAsync(ct);

            if (lecCourses.Count > 0)
            {
                lecturerCourseOptions = lecCourses
                    .Select(c => new ExperimentAnswerValidationService.AnswerOptionDto(
                        c.CourseCode,
                        $"{c.CourseCode} - {c.CourseName}"))
                    .ToList();
            }
        }

        var rawTasks = await (from t in _db.ExperimentTasks.AsNoTracking()
                              join w in _db.Widgets.AsNoTracking() on t.TargetWidgetId equals w.Id into wGroup
                              from w in wGroup.DefaultIfEmpty()
                              where t.RoleId == effectiveRoleId && t.IsActive
                              orderby t.TaskCode
                              select new
                              {
                                  Task = t,
                                  WidgetCode = w != null ? w.Code : "W_UNKNOWN",
                                  WidgetName = w != null ? w.Name : "Widget"
                              })
                             .ToListAsync(ct);

        var tasks = rawTasks.Select(x =>
        {
            var presentation = ExperimentAnswerValidationService.ResolvePresentationForCondition(x.Task, condition);
            var resolvedOptions = lecturerCourseOptions != null
                && string.Equals(presentation.AnswerValidationType, TaskAnswerValidationTypes.MultipleChoice, StringComparison.OrdinalIgnoreCase)
                && presentation.AnswerOptions.Count > 0
                    ? lecturerCourseOptions
                    : presentation.AnswerOptions;

            return new
            {
                id = x.Task.Id.ToString(),
                taskCode = x.Task.TaskCode,
                title = x.Task.Title,
                instruction = presentation.Instruction,
                targetWidgetCode = x.WidgetCode,
                targetWidgetName = x.WidgetName,
                expectedDurationSeconds = x.Task.ExpectedDurationSeconds,
                difficultyLevel = x.Task.DifficultyLevel,
                answerValidationType = presentation.AnswerValidationType,
                answerOptions = resolvedOptions.Select(o => new { value = o.Value, label = o.Label }).ToList()
            };
        }).ToList();

        return Ok(tasks);
    }

    /// <summary>
    /// Phase 4.2B (Batch D / DEC-03): Records authoritative server-side StartedAt timestamp for a task in a condition.
    /// Returns 409 Conflict if the task is already completed & locked for that condition.
    /// </summary>
    [Authorize(Roles = "LEADERSHIP,LECTURER,STUDENT,ADMIN")]
    [HttpPost("sessions/{sessionId}/tasks/{taskCode}/start")]
    public async Task<IActionResult> StartTask(
        [FromRoute] string sessionId,
        [FromRoute] string taskCode,
        [FromBody] StartTaskRequest? request = null,
        CancellationToken ct = default)
    {
        var (userId, roleId, roleCode) = await User.GetVerifiedUserAndRoleAsync(_db, ct);
        var effectiveRoleId = roleCode == RoleCodes.Admin ? DatabaseSeeder.LeadershipRoleId : roleId;

        if (!Guid.TryParse(sessionId, out var parsedSessionId))
        {
            return BadRequest(new { message = "Mã phiên thực nghiệm (sessionId) không đúng định dạng UUID." });
        }

        await using var tx = await BeginSessionSerializedTransactionAsync(parsedSessionId, ct);

        var session = await _db.ExperimentSessions.FirstOrDefaultAsync(s => s.Id == parsedSessionId, ct);
        if (session == null)
        {
            return NotFound(new { message = $"Không tìm thấy phiên thực nghiệm '{sessionId}'." });
        }

        var (isOwnerAllowed, _) = await VerifySessionAccessAsync(session, userId, roleCode, requireStrictOwnerForWrite: true, ct);
        if (!isOwnerAllowed || session.RoleId != effectiveRoleId)
        {
            return StatusCode(StatusCodes.Status403Forbidden, new
            {
                message = "Không được phép bắt đầu tác vụ trên phiên của người dùng hoặc vai trò khác."
            });
        }

        if (string.Equals(session.Status, ExperimentSessionStatuses.Aborted, StringComparison.OrdinalIgnoreCase))
        {
            return Conflict(new { message = "Phiên thực nghiệm đã bị hủy (ABORTED)." });
        }

        var task = await ResolveTaskByCodeOrAliasAsync(taskCode, ct);
        if (task == null || task.RoleId != effectiveRoleId)
        {
            return NotFound(new { message = $"Không tìm thấy tác vụ thực nghiệm '{taskCode}'." });
        }

        // Phase 4.3B (Batch B1, ESC-01/F10): trong phiên controlled, participant không được
        // chọn điều kiện — server luôn dùng session.CurrentCondition; giá trị client khác → 409.
        // Ngoại lệ researcher/coordinator (ADMIN/LEADERSHIP) giữ quyền override có chủ đích.
        bool enforceControlled = IsControlledProtocolEnforced();
        bool isCoordinator = roleCode is RoleCodes.Admin or RoleCodes.Leadership;

        string condition;
        if (enforceControlled && !isCoordinator)
        {
            var clientCondition = string.IsNullOrWhiteSpace(request?.DashboardCondition)
                ? null
                : request.DashboardCondition.Trim().ToUpperInvariant();

            if (clientCondition != null &&
                !string.Equals(clientCondition, session.CurrentCondition, StringComparison.OrdinalIgnoreCase))
            {
                return Conflict(new
                {
                    message = $"Điều kiện '{clientCondition}' không khớp điều kiện hiện hành của phiên thực nghiệm ('{session.CurrentCondition}'). Chế độ do thực nghiệm kiểm soát — không thể bắt đầu tác vụ ở điều kiện khác.",
                    currentCondition = session.CurrentCondition,
                    requestedCondition = clientCondition
                });
            }

            condition = (session.CurrentCondition ?? "D2").Trim().ToUpperInvariant();
        }
        else
        {
            condition = (request?.DashboardCondition ?? session.CurrentCondition ?? "D2").Trim().ToUpperInvariant();
        }

        if (!TryResolveConditionSequenceIndex(session.ConditionOrder, condition, out var sequenceIndex, out var seqError))
        {
            return BadRequest(new { message = seqError });
        }

        var existingResult = await _db.ExperimentResults
            .FirstOrDefaultAsync(r => r.ExperimentSessionId == parsedSessionId &&
                                      r.ExperimentTaskId == task.Id &&
                                      r.DashboardCondition == condition, ct);

        if (existingResult != null && existingResult.IsCompleted)
        {
            return Conflict(new
            {
                message = $"Tác vụ '{task.TaskCode}' ở điều kiện '{condition}' đã hoàn thành và bị khóa.",
                taskCode = task.TaskCode,
                dashboardCondition = condition,
                isLocked = true
            });
        }

        var nowUtc = DateTimeOffset.UtcNow;
        if (existingResult == null)
        {
            existingResult = new ExperimentResult
            {
                Id = Guid.NewGuid(),
                ExperimentSessionId = parsedSessionId,
                ExperimentTaskId = task.Id,
                DashboardCondition = condition,
                ConditionSequenceIndex = sequenceIndex,
                DurationMs = 0,
                IsCompleted = false,
                IsSuccessful = false,
                StartedAt = nowUtc,
                ClickCount = 0,
                InteractionCount = 0,
                RecommendationAcceptedCount = 0,
                RecordedAt = nowUtc
            };
            _db.ExperimentResults.Add(existingResult);
        }
        else
        {
            existingResult.StartedAt ??= nowUtc;
        }

        await _db.SaveChangesAsync(ct);
        if (tx != null)
        {
            await tx.CommitAsync(ct);
        }

        return Ok(new
        {
            success = true,
            resultId = existingResult.Id.ToString(),
            sessionId = session.Id.ToString(),
            taskCode = task.TaskCode,
            dashboardCondition = condition,
            startedAt = existingResult.StartedAt?.ToString("o")
        });
    }

    [Authorize(Roles = "LEADERSHIP,LECTURER,STUDENT,ADMIN")]
    [HttpPost("results")]
    public async Task<IActionResult> SubmitResult([FromBody] SubmitResultRequest request, CancellationToken ct)
    {
        var (userId, roleId, roleCode) = await User.GetVerifiedUserAndRoleAsync(_db, ct);
        var effectiveRoleId = roleCode == RoleCodes.Admin ? DatabaseSeeder.LeadershipRoleId : roleId;

        if (request == null || !Guid.TryParse(request.SessionId, out var sessionId))
        {
            return BadRequest(new { message = "Mã phiên thực nghiệm (sessionId) không đúng định dạng UUID." });
        }

        await using var tx = await BeginSessionSerializedTransactionAsync(sessionId, ct);

        var session = await _db.ExperimentSessions
            .Include(s => s.Results)
            .Include(s => s.SurveyResponses)
            .FirstOrDefaultAsync(s => s.Id == sessionId, ct);
        if (session == null)
        {
            return NotFound(new { message = $"Không tìm thấy phiên thực nghiệm '{request.SessionId}'." });
        }

        var (isOwnerAllowed, _) = await VerifySessionAccessAsync(
            session,
            userId,
            roleCode,
            requireStrictOwnerForWrite: true,
            ct);

        if (!isOwnerAllowed || session.RoleId != effectiveRoleId)
        {
            return StatusCode(StatusCodes.Status403Forbidden, new
            {
                message = "Không được phép nộp kết quả thực nghiệm cho phiên của người dùng hoặc vai trò khác."
            });
        }

        if (string.Equals(session.Status, ExperimentSessionStatuses.Aborted, StringComparison.OrdinalIgnoreCase))
        {
            return Conflict(new
            {
                message = "Phiên thực nghiệm đã bị hủy (ABORTED), không thể ghi nhận thêm kết quả tác vụ.",
                sessionId = session.Id.ToString(),
                sessionStatus = session.Status
            });
        }

        var task = await ResolveTaskByCodeOrAliasAsync(request.TaskCode, ct);
        // Phase 4.3B (Batch B7, ESC-14): sync with StartTask — submitting a task of another
        // role MUST return 404 NotFound (no existence leak, no cross-role submission).
        if (task == null || task.RoleId != effectiveRoleId)
        {
            return NotFound(new { message = $"Không tìm thấy tác vụ thực nghiệm '{request.TaskCode}'." });
        }

        string condition = (request.DashboardCondition ?? session.CurrentCondition ?? "D2").Trim().ToUpperInvariant();
        if (!ExperimentConditions.AllValid.Contains(condition, StringComparer.OrdinalIgnoreCase))
        {
            return BadRequest(new
            {
                message = $"Điều kiện Dashboard '{request.DashboardCondition}' không hợp lệ. Chỉ chấp nhận D0, D1, D2, D2_OFF hoặc D2_ON."
            });
        }

        if (!TryResolveConditionSequenceIndex(session.ConditionOrder, condition, out var sequenceIndex, out var seqError))
        {
            return BadRequest(new { message = seqError });
        }

        ExperimentControlService.TryParseConditionSequence(session.ConditionOrder, out var sessionConditions, out var isFourConditionSession, out _);

        if (isFourConditionSession && IsControlledProtocolEnforced())
        {
            if (!string.Equals(condition, session.CurrentCondition, StringComparison.OrdinalIgnoreCase))
            {
                return Conflict(new
                {
                    message = $"Không được phép bỏ qua hoặc tự đổi điều kiện. Điều kiện hiện hành là '{session.CurrentCondition}', không phải '{condition}'.",
                    currentCondition = session.CurrentCondition,
                    requestedCondition = condition
                });
            }

            if (ExperimentControlService.IsD2Condition(condition) &&
                (!session.IsProfileFrozen || !string.Equals(session.D2Stage, ExperimentD2Stages.Evaluation, StringComparison.OrdinalIgnoreCase)))
            {
                return Conflict(new
                {
                    message = "Phiên đang ở giai đoạn làm quen D2 (LEARNING). Vui lòng khóa hồ sơ sở thích (Freeze Profile) để chuyển sang giai đoạn đánh giá (EVALUATION) trước khi nộp kết quả tác vụ.",
                    d2Stage = session.D2Stage,
                    isProfileFrozen = session.IsProfileFrozen
                });
            }
        }

        var existingResult = await _db.ExperimentResults
            .FirstOrDefaultAsync(r => r.ExperimentSessionId == sessionId &&
                                      r.ExperimentTaskId == task.Id &&
                                      r.DashboardCondition == condition, ct);

        // DEC-03: Completed task is permanently locked — re-submitting MUST return HTTP 409 Conflict
        if (existingResult != null && existingResult.IsCompleted)
        {
            return Conflict(new
            {
                message = $"Tác vụ '{task.TaskCode}' ở điều kiện '{condition}' đã được hoàn thành và khóa. Không được phép nộp lại.",
                sessionId = session.Id.ToString(),
                taskCode = task.TaskCode,
                dashboardCondition = condition,
                isLocked = true
            });
        }

        var nowUtc = DateTimeOffset.UtcNow;

        // DEC-03: Server-side objective CorrectAnswer evaluation — NEVER trust client IsSuccessful
        bool taskRequiresAnswer = !string.Equals(task.AnswerValidationType, TaskAnswerValidationTypes.None, StringComparison.OrdinalIgnoreCase);
        bool enforceServerAnswer = taskRequiresAnswer && (IsControlledProtocolEnforced() || request.SubmittedAnswer != null);

        bool isSuccess;
        string? cleanSubmittedAnswer = string.IsNullOrWhiteSpace(request.SubmittedAnswer)
            ? null
            : request.SubmittedAnswer.Trim().Length > 500
                ? request.SubmittedAnswer.Trim()[..500]
                : request.SubmittedAnswer.Trim();
        string? expectedSnapshot = null;

        if (enforceServerAnswer)
        {
            if (string.IsNullOrWhiteSpace(cleanSubmittedAnswer))
            {
                return BadRequest(new
                {
                    message = "Vui lòng nhập hoặc chọn đáp án trước khi hoàn thành tác vụ.",
                    taskCode = task.TaskCode,
                    dashboardCondition = condition
                });
            }

            var evalOutcome = await ExperimentAnswerValidationService.EvaluateAsync(
                _db,
                task,
                userId,
                effectiveRoleId,
                roleCode,
                condition,
                cleanSubmittedAnswer,
                ct);

            isSuccess = evalOutcome.IsSuccessful;
            expectedSnapshot = evalOutcome.ExpectedAnswerSnapshot.Length > 255
                ? evalOutcome.ExpectedAnswerSnapshot[..255]
                : evalOutcome.ExpectedAnswerSnapshot;
        }
        else
        {
            isSuccess = request.ErrorCount.HasValue
                ? request.ErrorCount.Value == 0
                : request.IsSuccessful;
        }

        // Phase 4.3B (Batch B7, ESC-07): a submit without the authoritative server-side
        // StartedAt (StartTask was never called) is rejected — no client timing fallback.
        if (existingResult?.StartedAt == null)
        {
            return Conflict(new
            {
                message = "Chưa ghi nhận thời điểm bắt đầu tác vụ từ máy chủ. Vui lòng gọi StartTask trước khi nộp kết quả.",
                sessionId = session.Id.ToString(),
                taskCode = task.TaskCode,
                dashboardCondition = condition
            });
        }

        var parsedStartedAt = existingResult!.StartedAt!.Value;
        int durationMs = (int)Math.Max(0, (nowUtc - parsedStartedAt).TotalMilliseconds);

        // Phase 4.3B (Batch B7, ESC-07) + Phase 4.3 Pre-Pilot Patch (GAP-P1-06):
        // InteractionCount & RecommendationAcceptedCount are computed by the server from real data —
        // client values are ignored. Meta-UI actions (PREVIEW_*, ACCEPT_*, UNDO_LAYOUT, UNPIN_WIDGET,
        // EXPERIMENT_SURVEY_SUBMIT_P72, etc.) and widget-less auto-VIEW events (WidgetId == null) are
        // excluded from primary task InteractionCount.
        var taskWindowInteractions = await _db.UserInteractions
            .AsNoTracking()
            .Where(i => i.ExperimentSessionId == sessionId &&
                        i.ExperimentTaskId == task.Id &&
                        i.WidgetId != null &&
                        i.ReceivedAt >= parsedStartedAt &&
                        i.ReceivedAt <= nowUtc)
            .Select(i => i.Metadata)
            .ToListAsync(ct);

        var interactionCount = taskWindowInteractions.Count(m => !InteractionsController.IsMetaUiAction(m));

        // GAP-P1-06: Scope RecommendationAcceptedCount to the current DashboardCondition so D0/D1
        // never inherit D2 accepts and D2_OFF / D2_ON remain strictly separated.
        var acceptedCount = await _db.RecommendationFeedbacks
            .AsNoTracking()
            .CountAsync(f => f.SessionId == sessionId &&
                             f.FeedbackAction == RecommendationFeedbackActions.Accepted &&
                             (f.DashboardCondition == condition ||
                              (f.DashboardCondition == null &&
                               (condition == ExperimentConditions.D2 ||
                                (f.Recommendation != null && f.Recommendation.DashboardCondition == condition)))), ct);

        ExperimentResult result;
        if (existingResult == null)
        {
            result = new ExperimentResult
            {
                Id = Guid.NewGuid(),
                ExperimentSessionId = sessionId,
                ExperimentTaskId = task.Id,
                DashboardCondition = condition,
                ConditionSequenceIndex = sequenceIndex,
                DurationMs = Math.Max(0, durationMs),
                // Phase 4.3B (Batch B7, ESC-07): completion is decided by the submit action itself
                IsCompleted = true,
                IsSuccessful = isSuccess,
                SubmittedAnswer = cleanSubmittedAnswer,
                ExpectedAnswerSnapshot = expectedSnapshot,
                StartedAt = parsedStartedAt,
                ClickCount = Math.Max(0, request.ClickCount),
                InteractionCount = interactionCount,
                RecommendationAcceptedCount = acceptedCount,
                UserRating = request.UserRating is >= 1 and <= 5 ? request.UserRating : null,
                RecordedAt = nowUtc
            };
            _db.ExperimentResults.Add(result);
        }
        else
        {
            result = existingResult;
            result.ConditionSequenceIndex = sequenceIndex;
            result.DurationMs = Math.Max(0, durationMs);
            result.IsCompleted = true;
            result.IsSuccessful = isSuccess;
            result.SubmittedAnswer = cleanSubmittedAnswer;
            result.ExpectedAnswerSnapshot = expectedSnapshot;
            result.StartedAt = parsedStartedAt;
            result.ClickCount = Math.Max(0, request.ClickCount);
            result.InteractionCount = interactionCount;
            result.RecommendationAcceptedCount = acceptedCount;
            if (request.UserRating is >= 1 and <= 5)
            {
                result.UserRating = request.UserRating;
            }
            result.RecordedAt = nowUtc;
        }

        if (!isFourConditionSession || !IsControlledProtocolEnforced())
        {
            session.CurrentCondition = condition;
        }

        // Two-way lifecycle evaluation (Level A):
        // Supports both 3-condition legacy (D0, D1, D2) and 4-condition controlled within-subjects (D0, D1, D2_OFF, D2_ON).
        var effectiveResults = session.Results
            .Where(r => r.Id != result.Id)
            .Select(r => new TaskResultDescriptor(r.ExperimentTaskId, r.DashboardCondition, r.IsCompleted))
            .Append(new TaskResultDescriptor(result.ExperimentTaskId, result.DashboardCondition, result.IsCompleted))
            .ToList();

        var requiredTasks = await GetActiveRequiredTasksForRoleAsync(session.RoleId, ct);
        var requiredCondsForSession = sessionConditions.Count > 0 ? sessionConditions : RequiredExperimentConditions;
        var readiness = EvaluateSessionCompletionReadiness(
            session.Status,
            requiredTasks,
            effectiveResults,
            session.SurveyResponses.Select(sr => sr.EvaluatedCondition),
            requiredCondsForSession);

        string nextStatus = DetermineSessionStatusAfterActivity(readiness, session.Status);
        session.Status = nextStatus;
        if (nextStatus == ExperimentSessionStatuses.Completed)
        {
            session.CompletedAt ??= nowUtc;
        }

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
            return Conflict(new
            {
                message = $"Tác vụ '{task.TaskCode}' ở điều kiện '{condition}' đã được nộp đồng thời và khóa.",
                taskCode = task.TaskCode,
                dashboardCondition = condition,
                isLocked = true
            });
        }

        // W2-Q2 = V1: Never leak ExpectedAnswerSnapshot or CorrectAnswer in participant API response.
        return Ok(new
        {
            success = true,
            resultId = result.Id.ToString(),
            sessionId = session.Id.ToString(),
            taskCode = task.TaskCode,
            dashboardCondition = result.DashboardCondition,
            conditionSequenceIndex = result.ConditionSequenceIndex,
            durationMs = result.DurationMs,
            isCompleted = result.IsCompleted,
            answerRecorded = true,
            isLocked = result.IsCompleted,
            sessionStatus = session.Status,
            allTasksCompleted = readiness.AllTasksCompletedAcrossAllConditions,
            allConditionsSubmitted = readiness.AllSurveysSubmitted,
            message = "Đã ghi nhận kết quả và khóa tác vụ."
        });
    }

    /// <summary>
    /// Phase 4.2B (Batch D / W2-Q3): Admin-only idempotent provisioning of standardized synthetic
    /// academic benchmark data for real LECTURER (isolated benchmark class preserving 100% RBAC)
    /// or STUDENT (5 distinct-score courses + 2 PENDING assignments in CNTTK23M) experiment accounts.
    /// </summary>
    [Authorize(Roles = "ADMIN")]
    [HttpPost("admin/provision-participant-data")]
    public async Task<IActionResult> ProvisionParticipantAcademicData(
        [FromBody] ProvisionParticipantAcademicDataRequest request,
        CancellationToken ct = default)
    {
        if (request == null || !Guid.TryParse(request.UserId, out var targetUserId))
        {
            return BadRequest(new { message = "Mã người dùng (userId) không đúng định dạng UUID." });
        }

        var targetUser = await _db.Users
            .Include(u => u.UserRoles).ThenInclude(ur => ur.Role)
            .FirstOrDefaultAsync(u => u.Id == targetUserId, ct);

        if (targetUser == null)
        {
            return NotFound(new { message = "Không tìm thấy tài khoản người dùng." });
        }

        var roleCode = targetUser.UserRoles.Select(ur => ur.Role.Code).FirstOrDefault() ?? string.Empty;
        if (roleCode == RoleCodes.Student)
        {
            var cnttClass = await _db.AcademicClasses.FirstOrDefaultAsync(c => c.ClassCode == AcademicP2Seeder.PrimaryClassCode, ct);
            if (cnttClass == null)
            {
                return BadRequest(new { message = "Chưa có lớp chuẩn CNTTK23M trong cơ sở dữ liệu." });
            }

            var student = await _db.Students.FirstOrDefaultAsync(s => s.UserId == targetUserId, ct);
            var distinctScores = new Dictionary<string, (double Score, double Att)>(StringComparer.OrdinalIgnoreCase)
            {
                ["IT004"] = (9.2, 98.0),
                ["IT001"] = (8.4, 96.0),
                ["IT002"] = (7.8, 94.0),
                ["IT005"] = (7.2, 92.0),
                ["IT003"] = (6.5, 90.0)
            };
            double gpa4 = Math.Round(distinctScores.Values.Average(v => AcademicP2Seeder.ConvertScore10ToGradePoint4(v.Score)), 2);

            if (student == null)
            {
                student = new Student
                {
                    Id = Guid.NewGuid(),
                    UserId = targetUserId,
                    StudentCode = $"EXP_{targetUserId.ToString("N")[..8].ToUpperInvariant()}",
                    AcademicClassId = cnttClass.Id,
                    Major = AcademicP2Seeder.DefaultMajor,
                    DateOfBirth = "01/01/2005",
                    Gender = "Khác",
                    CurrentGpa = gpa4,
                    TotalCredits = 15,
                    AcademicStatus = AcademicP2Seeder.DetermineAcademicStatus(gpa4)
                };
                _db.Students.Add(student);
                await _db.SaveChangesAsync(ct);
            }

            var courses = await _db.Courses.Include(c => c.Assignments)
                .Where(c => distinctScores.Keys.Contains(c.CourseCode))
                .ToListAsync(ct);

            var pendingCourses = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "IT004", "IT005" };

            foreach (var course in courses)
            {
                var (score, att) = distinctScores[course.CourseCode];
                var enr = await _db.Enrollments.FirstOrDefaultAsync(e => e.StudentId == student.Id && e.CourseId == course.Id, ct);
                if (enr == null)
                {
                    enr = new Enrollment
                    {
                        Id = Guid.NewGuid(),
                        StudentId = student.Id,
                        CourseId = course.Id,
                        MidtermScore = score,
                        FinalScore = score,
                        TotalScore = score,
                        LetterGrade = AcademicP2Seeder.ConvertScore10ToLetterGrade(score),
                        AttendanceRate = att,
                        IsPassed = true
                    };
                    _db.Enrollments.Add(enr);
                    await _db.SaveChangesAsync(ct);
                }

                foreach (var asg in course.Assignments)
                {
                    if (!await _db.Grades.AnyAsync(g => g.EnrollmentId == enr.Id && g.AssignmentId == asg.Id, ct))
                    {
                        bool isPending = asg.WeightPercent == 60 && pendingCourses.Contains(course.CourseCode);
                        _db.Grades.Add(new Grade
                        {
                            Id = Guid.NewGuid(),
                            EnrollmentId = enr.Id,
                            AssignmentId = asg.Id,
                            CourseId = course.Id,
                            Score = isPending ? null : score,
                            Status = isPending ? GradeSubmissionStatuses.Pending : GradeSubmissionStatuses.Graded,
                            SubmittedAt = isPending ? null : asg.DueDate.AddHours(-6),
                            GradedAt = isPending ? null : asg.DueDate.AddHours(12)
                        });
                    }
                }
            }

            // Keep Student summary metrics synchronized with provisioned enrollments (even if Student existed from CreateMember)
            if (courses.Count > 0)
            {
                var (calcGpa4, _, calcCredits, calcStatus) = AcademicP2Seeder.CalculateStudentGpa(
                    courses.Select(c => (distinctScores[c.CourseCode].Score, c.Credits)));
                student.CurrentGpa = calcGpa4;
                student.TotalCredits = calcCredits;
                student.AcademicStatus = calcStatus;
            }

            await _db.SaveChangesAsync(ct);
            return Ok(new
            {
                success = true,
                role = roleCode,
                studentCode = student.StudentCode,
                classCode = cnttClass.ClassCode,
                currentGpa = student.CurrentGpa,
                message = "Đã cấp phát dữ liệu học vụ mẫu chuẩn cho tài khoản thí sinh STUDENT."
            });
        }

        if (roleCode == RoleCodes.Lecturer)
        {
            string tag = targetUserId.ToString("N")[..6].ToUpperInvariant();
            string benchClassCode = $"LEC_{tag}";
            var benchClass = await _db.AcademicClasses.FirstOrDefaultAsync(c => c.ClassCode == benchClassCode, ct);
            if (benchClass == null)
            {
                benchClass = new AcademicClass
                {
                    Id = Guid.NewGuid(),
                    ClassCode = benchClassCode,
                    ClassName = $"Lớp Benchmark GV {tag}",
                    Department = AcademicP2Seeder.DefaultDepartment,
                    CohortYear = 2024,
                    AdvisorUserId = targetUserId
                };
                _db.AcademicClasses.Add(benchClass);
                await _db.SaveChangesAsync(ct);
            }

            // Create 5 isolated benchmark courses taught by this lecturer (preserving 100% RBAC isolation across lecturers)
            var baseDue = new DateTimeOffset(2026, 12, 18, 17, 0, 0, TimeSpan.Zero);
            var courseDefs = new[]
            {
                (Code: $"L{tag}_01", Name: "Lập trình hướng đối tượng", Offset: 6, PendingCount: 0),
                (Code: $"L{tag}_02", Name: "Cơ sở dữ liệu", Offset: 8, PendingCount: 0),
                (Code: $"L{tag}_03", Name: "Mạng máy tính", Offset: 2, PendingCount: 2),
                (Code: $"L{tag}_04", Name: "Phát triển ứng dụng Web", Offset: 0, PendingCount: 3),
                (Code: $"L{tag}_05", Name: "Phân tích thiết kế hệ thống", Offset: 4, PendingCount: 1)
            };

            var createdCourses = new List<(Course Course, Assignment Asg, int PendingCount)>();
            foreach (var cd in courseDefs)
            {
                var c = await _db.Courses.FirstOrDefaultAsync(x => x.CourseCode == cd.Code, ct);
                if (c == null)
                {
                    c = new Course
                    {
                        Id = Guid.NewGuid(),
                        CourseCode = cd.Code,
                        CourseName = cd.Name,
                        Department = AcademicP2Seeder.DefaultDepartment,
                        Credits = 3,
                        Semester = AcademicP2Seeder.DefaultSemester,
                        LecturerUserId = targetUserId,
                        ScheduleInfo = "T2 Sáng (07:30-11:00) - Phòng A201"
                    };
                    _db.Courses.Add(c);
                    await _db.SaveChangesAsync(ct);
                }

                var asg = await _db.Assignments.FirstOrDefaultAsync(a => a.CourseId == c.Id, ct);
                if (asg == null)
                {
                    asg = new Assignment
                    {
                        Id = Guid.NewGuid(),
                        CourseId = c.Id,
                        Title = $"[{cd.Code}] Bài tập lớn - {cd.Name}",
                        WeightPercent = 60,
                        MaxScore = 10.0,
                        DueDate = baseDue.AddDays(cd.Offset)
                    };
                    _db.Assignments.Add(asg);
                    await _db.SaveChangesAsync(ct);
                }

                createdCourses.Add((c, asg, cd.PendingCount));
            }

            // Provision 5 synthetic students in this lecturer's isolated class (3 at-risk WARNING + 2 normal)
            for (int i = 1; i <= 5; i++)
            {
                string stCode = $"SYN_{tag}_{i:D2}";
                var st = await _db.Students.FirstOrDefaultAsync(s => s.StudentCode == stCode, ct);
                if (st == null)
                {
                    bool highRisk = i <= 3;
                    var synUser = new ApplicationUser
                    {
                        Id = Guid.NewGuid(),
                        UserName = stCode,
                        NormalizedUserName = stCode.ToUpperInvariant(),
                        Email = $"{stCode.ToLowerInvariant()}@synthetic.adaptivedashboard.local",
                        NormalizedEmail = $"{stCode.ToUpperInvariant()}@SYNTHETIC.ADAPTIVEDASHBOARD.LOCAL",
                        EmailConfirmed = false,
                        FullName = highRisk ? $"SV Nguy cơ {tag} #{i}" : $"SV Ổn định {tag} #{i}",
                        Department = AcademicP2Seeder.DefaultDepartment,
                        IsActive = false,
                        IsDemoAccount = true,
                        AccountStatus = AccountStatuses.DemoDisabled,
                        SecurityStamp = Guid.NewGuid().ToString(),
                        ConcurrencyStamp = Guid.NewGuid().ToString(),
                        LockoutEnabled = true,
                        LockoutEnd = new DateTimeOffset(9999, 12, 31, 23, 59, 59, TimeSpan.Zero),
                        CreatedAt = DateTimeOffset.UtcNow,
                        UpdatedAt = DateTimeOffset.UtcNow
                    };
                    _db.Users.Add(synUser);
                    await _db.SaveChangesAsync(ct);

                    st = new Student
                    {
                        Id = Guid.NewGuid(),
                        UserId = synUser.Id,
                        StudentCode = stCode,
                        AcademicClassId = benchClass.Id,
                        Major = AcademicP2Seeder.DefaultMajor,
                        DateOfBirth = "01/01/2005",
                        Gender = "Nam",
                        CurrentGpa = highRisk ? 0.80 : 3.40,
                        TotalCredits = highRisk ? 6 : 15,
                        AcademicStatus = highRisk ? AcademicStatuses.Warning : AcademicStatuses.Normal
                    };
                    _db.Students.Add(st);
                    await _db.SaveChangesAsync(ct);

                    for (int cIdx = 0; cIdx < createdCourses.Count; cIdx++)
                    {
                        var (course, asg, pendingCnt) = createdCourses[cIdx];
                        double sc = highRisk
                            ? (cIdx == 2 ? 2.8 : cIdx == 3 ? 3.2 : 4.5)
                            : (cIdx == 2 ? 7.0 : 8.5);
                        double att = highRisk && (cIdx == 2 || cIdx == 3) ? 70.0 : 95.0;

                        var enr = new Enrollment
                        {
                            Id = Guid.NewGuid(),
                            StudentId = st.Id,
                            CourseId = course.Id,
                            MidtermScore = sc,
                            FinalScore = sc,
                            TotalScore = sc,
                            LetterGrade = AcademicP2Seeder.ConvertScore10ToLetterGrade(sc),
                            AttendanceRate = att,
                            IsPassed = sc >= 4.0
                        };
                        _db.Enrollments.Add(enr);
                        await _db.SaveChangesAsync(ct);

                        bool isPending = i <= pendingCnt;
                        _db.Grades.Add(new Grade
                        {
                            Id = Guid.NewGuid(),
                            EnrollmentId = enr.Id,
                            AssignmentId = asg.Id,
                            CourseId = course.Id,
                            Score = isPending ? null : sc,
                            Status = isPending ? GradeSubmissionStatuses.Pending : GradeSubmissionStatuses.Graded,
                            SubmittedAt = isPending ? null : asg.DueDate.AddHours(-4),
                            GradedAt = isPending ? null : asg.DueDate.AddHours(8)
                        });
                    }
                    await _db.SaveChangesAsync(ct);
                }
            }

            // Idempotently provision TeachingSchedules for W09 (Lịch giảng dạy)
            if (createdCourses.Count >= 4 &&
                !await _db.TeachingSchedules.AnyAsync(ts => ts.AcademicClassId == benchClass.Id && ts.LecturerUserId == targetUserId, ct))
            {
                var scheduleSpecs = new[]
                {
                    (Idx: 0, Day: "T2", Order: 2, Period: "Sáng", Start: "07:30", End: "11:00", Room: $"Phòng A201-{tag}"),
                    (Idx: 2, Day: "T4", Order: 4, Period: "Sáng", Start: "07:30", End: "11:00", Room: $"Phòng C202-{tag}"),
                    (Idx: 3, Day: "T6", Order: 6, Period: "Chiều", Start: "13:30", End: "17:00", Room: $"Lab B104-{tag}")
                };

                foreach (var sc in scheduleSpecs)
                {
                    var course = createdCourses[sc.Idx].Course;
                    _db.TeachingSchedules.Add(new TeachingSchedule
                    {
                        Id = Guid.NewGuid(),
                        CourseId = course.Id,
                        AcademicClassId = benchClass.Id,
                        LecturerUserId = targetUserId,
                        DayOfWeekCode = sc.Day,
                        DayOrder = sc.Order,
                        SessionPeriod = sc.Period,
                        SessionTitle = course.CourseName,
                        StartTime = sc.Start,
                        EndTime = sc.End,
                        Room = sc.Room,
                        Semester = AcademicP2Seeder.DefaultSemester
                    });
                }
                await _db.SaveChangesAsync(ct);
            }

            return Ok(new
            {
                success = true,
                role = roleCode,
                classCode = benchClassCode,
                courseCount = createdCourses.Count,
                atRiskStudentCount = 3,
                scheduleCount = 3,
                message = "Đã cấp phát lớp benchmark cô lập (5 học phần + 3 SV nguy cơ + 3 buổi lịch giảng dạy W09) cho tài khoản thí sinh LECTURER."
            });
        }

        return Ok(new
        {
            success = true,
            role = roleCode,
            message = "Vai trò LEADERSHIP/ADMIN đọc trực tiếp toàn bộ dữ liệu toàn khoa, không cần cấp phát riêng."
        });
    }

    /// <summary>
    /// P7.1 – GET /api/experiments/sessions/{sessionId}/recommendation-feedbacks
    /// Returns all explanation feedback records linked to a specific experiment session (or submitted by the session owner during the session).
    /// Protected by RBAC & session ownership check.
    /// </summary>
    [Authorize(Roles = "LEADERSHIP,LECTURER,STUDENT,ADMIN")]
    [HttpGet("sessions/{sessionId}/recommendation-feedbacks")]
    public async Task<IActionResult> GetSessionRecommendationFeedbacks(
        [FromRoute] string sessionId,
        CancellationToken ct = default)
    {
        var (userId, _, roleCode) = await User.GetVerifiedUserAndRoleAsync(_db, ct);

        if (!Guid.TryParse(sessionId, out var parsedSessionId))
        {
            return BadRequest(new { message = "Mã phiên thực nghiệm (sessionId) không đúng định dạng UUID." });
        }

        var session = await _db.ExperimentSessions
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.Id == parsedSessionId, ct);

        if (session == null)
        {
            return NotFound(new { message = $"Không tìm thấy phiên thực nghiệm '{sessionId}'." });
        }

        var (isAllowed, ownerUserId) = await VerifySessionAccessAsync(
            session,
            userId,
            roleCode,
            requireStrictOwnerForWrite: false,
            ct);

        if (!isAllowed)
        {
            return StatusCode(StatusCodes.Status403Forbidden, new
            {
                message = "Không được phép xem dữ liệu đánh giá lời giải thích của phiên thực nghiệm thuộc về người dùng khác."
            });
        }

        // Phase 4.3B (Batch B4, ESC-03): never expose explanationText while the session is at D2_OFF
        // (participant AND researcher views alike). The DB still stores the reason.
        bool explanationsVisible = ExperimentControlService.ResolveShowExplanationsForCondition(
            session.CurrentCondition,
            session.ShowExplanations);

        var items = await _db.RecommendationFeedbacks
            .AsNoTracking()
            .Include(f => f.Recommendation)
            .ThenInclude(r => r.Widget)
            .Where(f => f.SessionId == parsedSessionId && f.UsefulnessScore != null && f.TrustScore != null)
            .OrderByDescending(f => f.EvaluatedAt ?? f.CreatedAt)
            .Select(f => new
            {
                feedbackId = f.Id.ToString(),
                recommendationId = f.RecommendationId.ToString(),
                sessionId = f.SessionId != null ? f.SessionId.Value.ToString() : null,
                widgetId = f.Recommendation.WidgetId.ToString(),
                widgetCode = f.Recommendation.Widget != null ? f.Recommendation.Widget.Code : "W_UNKNOWN",
                widgetTitle = f.Recommendation.Widget != null ? f.Recommendation.Widget.Name : string.Empty,
                modelName = f.Recommendation.ModelName,
                modelVersion = f.Recommendation.ModelVersion,
                explanationText = explanationsVisible ? f.Recommendation.RecommendationReason : null,
                feedbackAction = f.FeedbackAction,
                usefulnessScore = f.UsefulnessScore!.Value,
                trustScore = f.TrustScore!.Value,
                comment = f.Comment,
                createdAt = f.CreatedAt.ToString("o"),
                evaluatedAt = (f.EvaluatedAt ?? f.CreatedAt).ToString("o")
            })
            .ToListAsync(ct);

        double avgUsefulness = items.Count > 0 ? Math.Round(items.Average(x => x.usefulnessScore), 2) : 0.0;
        double avgTrust = items.Count > 0 ? Math.Round(items.Average(x => x.trustScore), 2) : 0.0;

        return Ok(new
        {
            sessionId = session.Id.ToString(),
            participantCode = session.ParticipantCode,
            totalCount = items.Count,
            averageUsefulnessScore = avgUsefulness,
            averageTrustScore = avgTrust,
            items
        });
    }

    public static readonly string[] RequiredExperimentConditions = [DashboardModes.D0Fixed, DashboardModes.D1RoleBased, DashboardModes.D2RoleAndBehavior];

    /// <summary>
    /// Resolves 1-based ConditionSequenceIndex strictly from ExperimentSession.ConditionOrder.
    /// Supports both legacy 3-condition orders (D0, D1, D2 -> 1..3) and Phase 4.2 within-subjects
    /// 4-condition orders (D0, D1, D2_OFF, D2_ON -> 1..4). Rejects malformed/duplicate/incomplete orders.
    /// </summary>
    public static bool TryResolveConditionSequenceIndex(
        string? conditionOrder,
        string? condition,
        out int sequenceIndex,
        out string? errorMessage)
    {
        sequenceIndex = 0;
        errorMessage = null;

        if (!ExperimentControlService.TryParseConditionSequence(conditionOrder, out var tokens, out _, out var parseError))
        {
            errorMessage = parseError;
            return false;
        }

        var normalizedCondition = (condition ?? string.Empty).Trim().ToUpperInvariant();
        if (string.IsNullOrWhiteSpace(normalizedCondition) ||
            !ExperimentConditions.AllValid.Contains(normalizedCondition, StringComparer.OrdinalIgnoreCase))
        {
            errorMessage = $"Điều kiện '{condition}' không hợp lệ (chỉ chấp nhận D0, D1, D2, D2_OFF, D2_ON).";
            return false;
        }

        int idx = -1;
        for (int i = 0; i < tokens.Count; i++)
        {
            if (string.Equals(tokens[i], normalizedCondition, StringComparison.OrdinalIgnoreCase))
            {
                idx = i;
                break;
            }
        }

        if (idx < 0)
        {
            errorMessage = $"Điều kiện '{normalizedCondition}' không nằm trong ConditionOrder '{conditionOrder}'.";
            return false;
        }

        sequenceIndex = idx + 1;
        return true;
    }

    public static bool TryNormalizeSurveyCondition(string? rawCondition, string? fallbackCondition, out string normalizedCondition)
    {
        if (string.IsNullOrWhiteSpace(rawCondition))
        {
            var fb = (fallbackCondition ?? DashboardModes.D2RoleAndBehavior).Trim().ToUpperInvariant();
            normalizedCondition = ExperimentConditions.AllValid.Contains(fb, StringComparer.OrdinalIgnoreCase)
                ? fb
                : DashboardModes.D2RoleAndBehavior;
            return true;
        }

        var candidate = rawCondition.Trim().ToUpperInvariant();
        if (ExperimentConditions.AllValid.Contains(candidate, StringComparer.OrdinalIgnoreCase))
        {
            normalizedCondition = candidate;
            return true;
        }

        normalizedCondition = string.Empty;
        return false;
    }

    public sealed record RequiredTaskDescriptor(Guid TaskId, string TaskCode);

    public sealed record TaskResultDescriptor(Guid ExperimentTaskId, string DashboardCondition, bool IsCompleted);

    public sealed record SessionCompletionReadiness(
        bool IsAborted,
        bool HasRequiredTasks,
        bool AllTasksCompletedAcrossAllConditions,
        bool AllSurveysSubmitted,
        bool CanComplete,
        IReadOnlyList<string> MissingTasks,
        IReadOnlyList<string> MissingSurveyConditions,
        IReadOnlyList<string> SubmittedSurveyConditions);

    private async Task<List<RequiredTaskDescriptor>> GetActiveRequiredTasksForRoleAsync(Guid roleId, CancellationToken ct)
    {
        return await _db.ExperimentTasks
            .AsNoTracking()
            .Where(t => t.RoleId == roleId && t.IsActive)
            .OrderBy(t => t.TaskCode)
            .Select(t => new RequiredTaskDescriptor(t.Id, t.TaskCode))
            .ToListAsync(ct);
    }

    /// <summary>
    /// Acquires a PostgreSQL transaction and row-level lock (SELECT ... FOR UPDATE) on the target ExperimentSession
    /// BEFORE loading Results and SurveyResponses, serializing concurrent SubmitResult / SubmitPostExperimentSurvey / CompleteExperimentSession
    /// calls on the same session so two-way COMPLETED evaluation never misses a concurrently committed result or survey.
    /// </summary>
    private async Task<Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction?> BeginSessionSerializedTransactionAsync(
        Guid sessionId,
        CancellationToken ct)
    {
        if (!_db.Database.IsRelational())
        {
            return null;
        }

        var tx = await _db.Database.BeginTransactionAsync(ct);
        await _db.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT \"Id\" FROM \"ExperimentSessions\" WHERE \"Id\" = {sessionId} FOR UPDATE",
            ct);
        return tx;
    }

    /// <summary>
    /// Level A within-subject completion readiness evaluator:
    /// - Required tasks list for the session's RoleId (IsActive = true) must be non-empty.
    /// - EVERY required task must have an ExperimentResult with IsCompleted = true in ALL THREE conditions (D0, D1, D2).
    /// - ALL THREE surveys (D0, D1, D2) must be submitted.
    /// - Session must NOT be ABORTED.
    /// </summary>
    public static SessionCompletionReadiness EvaluateSessionCompletionReadiness(
        string? currentStatus,
        IReadOnlyList<RequiredTaskDescriptor> requiredTasks,
        IReadOnlyList<TaskResultDescriptor> sessionResults,
        IEnumerable<string> distinctSubmittedSurveyConditions,
        IReadOnlyList<string>? requiredConditions = null)
    {
        var activeRequiredConditions = requiredConditions != null && requiredConditions.Count > 0
            ? requiredConditions
            : RequiredExperimentConditions;

        bool isAborted = string.Equals(currentStatus, ExperimentSessionStatuses.Aborted, StringComparison.OrdinalIgnoreCase);
        bool hasRequiredTasks = requiredTasks != null && requiredTasks.Count > 0;

        var missingTasks = new List<string>();
        if (hasRequiredTasks)
        {
            foreach (var task in requiredTasks!)
            {
                foreach (var condition in activeRequiredConditions)
                {
                    bool completedInCondition = sessionResults.Any(r =>
                        r.ExperimentTaskId == task.TaskId &&
                        string.Equals(r.DashboardCondition, condition, StringComparison.OrdinalIgnoreCase) &&
                        r.IsCompleted);

                    if (!completedInCondition)
                    {
                        missingTasks.Add($"{task.TaskCode}:{condition}");
                    }
                }
            }
        }

        bool allTasksCompleted = hasRequiredTasks && missingTasks.Count == 0;

        var submittedConditions = distinctSubmittedSurveyConditions
            .Where(c => !string.IsNullOrWhiteSpace(c))
            .Select(c => c.Trim().ToUpperInvariant())
            .Where(c => activeRequiredConditions.Contains(c, StringComparer.OrdinalIgnoreCase))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(c => c, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var missingSurveyConditions = activeRequiredConditions
            .Where(c => !submittedConditions.Contains(c, StringComparer.OrdinalIgnoreCase))
            .ToList();

        bool allSurveysSubmitted = missingSurveyConditions.Count == 0;
        bool canComplete = !isAborted && allTasksCompleted && allSurveysSubmitted;

        return new SessionCompletionReadiness(
            IsAborted: isAborted,
            HasRequiredTasks: hasRequiredTasks,
            AllTasksCompletedAcrossAllConditions: allTasksCompleted,
            AllSurveysSubmitted: allSurveysSubmitted,
            CanComplete: canComplete,
            MissingTasks: missingTasks,
            MissingSurveyConditions: missingSurveyConditions,
            SubmittedSurveyConditions: submittedConditions);
    }

    /// <summary>
    /// Determines the next ExperimentSession status after submitting a task result or survey:
    /// - ABORTED always remains ABORTED.
    /// - Transitions to COMPLETED only when both Level-A tasks (all active tasks across D0, D1, D2)
    ///   and all 3 surveys (D0, D1, D2) are satisfied.
    /// - Preserves an existing COMPLETED status (historical/idempotent safety).
    /// - Otherwise keeps IN_PROGRESS.
    /// </summary>
    public static string DetermineSessionStatusAfterActivity(
        SessionCompletionReadiness readiness,
        string? currentStatus = null)
    {
        if (readiness.IsAborted ||
            string.Equals(currentStatus, ExperimentSessionStatuses.Aborted, StringComparison.OrdinalIgnoreCase))
        {
            return ExperimentSessionStatuses.Aborted;
        }

        if (readiness.CanComplete)
        {
            return ExperimentSessionStatuses.Completed;
        }

        if (string.Equals(currentStatus, ExperimentSessionStatuses.Completed, StringComparison.OrdinalIgnoreCase))
        {
            return ExperimentSessionStatuses.Completed;
        }

        return ExperimentSessionStatuses.InProgress;
    }

    /// <summary>
    /// P7.2 + Group A – POST /api/experiments/sessions/{sessionId}/survey
    /// Submits a condition-scoped Post-Experiment Survey (D0, D1, or D2) with 10-item SUS, 6-dimension NASA-TLX, and 5-item Trust Score.
    /// Allows separate surveys for D0, D1, and D2 within the same ExperimentSession while blocking duplicate submissions for the same condition (409).
    /// Does NOT prematurely mark the session COMPLETED after the first condition survey.
    /// </summary>
    [Authorize(Roles = "LEADERSHIP,LECTURER,STUDENT,ADMIN")]
    [HttpPost("sessions/{sessionId}/survey")]
    public async Task<IActionResult> SubmitPostExperimentSurvey(
        [FromRoute] string sessionId,
        [FromBody] SubmitExperimentSurveyRequest? request,
        CancellationToken ct = default)
    {
        var (userId, _, roleCode) = await User.GetVerifiedUserAndRoleAsync(_db, ct);

        if (!Guid.TryParse(sessionId, out var parsedSessionId))
        {
            return BadRequest(new { message = "Mã phiên thực nghiệm (sessionId) không đúng định dạng UUID." });
        }

        if (request == null || request.Sus == null || request.NasaTlx == null || request.Trust == null)
        {
            return BadRequest(new { message = "Dữ liệu khảo sát bắt buộc phải bao gồm đầy đủ 3 phần: SUS (10 câu), NASA-TLX (6 khía cạnh) và Trust Score (5 câu)." });
        }

        await using var tx = await BeginSessionSerializedTransactionAsync(parsedSessionId, ct);

        var session = await _db.ExperimentSessions
            .Include(s => s.Results)
            .Include(s => s.SurveyResponses)
            .FirstOrDefaultAsync(s => s.Id == parsedSessionId, ct);

        if (session == null)
        {
            return NotFound(new { message = $"Không tìm thấy phiên thực nghiệm '{sessionId}'." });
        }

        var (isOwnerAllowed, _) = await VerifySessionAccessAsync(
            session,
            userId,
            roleCode,
            requireStrictOwnerForWrite: true,
            ct);

        if (!isOwnerAllowed)
        {
            return StatusCode(StatusCodes.Status403Forbidden, new
            {
                message = "Không được phép nộp hoặc chỉnh sửa khảo sát của người tham gia khác."
            });
        }

        if (string.Equals(session.Status, ExperimentSessionStatuses.Aborted, StringComparison.OrdinalIgnoreCase))
        {
            return Conflict(new
            {
                message = "Phiên thực nghiệm đã bị hủy (ABORTED). Không thể nộp khảo sát hoặc thay đổi trạng thái phiên.",
                sessionId = session.Id.ToString(),
                sessionStatus = session.Status
            });
        }

        if (!TryNormalizeSurveyCondition(request.EvaluatedCondition, session.CurrentCondition, out var evalCond))
        {
            return BadRequest(new
            {
                message = $"Điều kiện đánh giá '{request.EvaluatedCondition}' không hợp lệ. Chỉ chấp nhận D0, D1, D2, D2_OFF hoặc D2_ON."
            });
        }

        ExperimentControlService.TryParseConditionSequence(session.ConditionOrder, out var surveySessionConditions, out var isFourConditionSurveySession, out _);
        if (isFourConditionSurveySession && IsControlledProtocolEnforced())
        {
            if (!string.Equals(evalCond, session.CurrentCondition, StringComparison.OrdinalIgnoreCase))
            {
                return Conflict(new
                {
                    message = $"Không được phép nộp khảo sát cho điều kiện '{evalCond}' khi điều kiện hiện hành là '{session.CurrentCondition}'.",
                    currentCondition = session.CurrentCondition,
                    requestedCondition = evalCond
                });
            }
        }

        bool duplicateForCondition = session.SurveyResponses.Any(sr =>
            string.Equals(sr.EvaluatedCondition, evalCond, StringComparison.OrdinalIgnoreCase));

        if (duplicateForCondition)
        {
            return Conflict(new
            {
                message = $"Phiên thực nghiệm này đã nộp khảo sát cho điều kiện '{evalCond}'. Không được phép gửi trùng lặp cho cùng một điều kiện."
            });
        }

        int[] susItems =
        [
            request.Sus.Q1,
            request.Sus.Q2,
            request.Sus.Q3,
            request.Sus.Q4,
            request.Sus.Q5,
            request.Sus.Q6,
            request.Sus.Q7,
            request.Sus.Q8,
            request.Sus.Q9,
            request.Sus.Q10
        ];

        int[] trustItems =
        [
            request.Trust.Q1,
            request.Trust.Q2,
            request.Trust.Q3,
            request.Trust.Q4,
            request.Trust.Q5
        ];

        double computedSus;
        double computedNasaTlx;
        double computedTrust;

        try
        {
            computedSus = ComputeStandardSusScore(susItems);
            computedNasaTlx = ComputeRawNasaTlxScore(
                request.NasaTlx.MentalDemand,
                request.NasaTlx.PhysicalDemand,
                request.NasaTlx.TemporalDemand,
                request.NasaTlx.Performance,
                request.NasaTlx.Effort,
                request.NasaTlx.Frustration);
            computedTrust = ComputeTrustScore(trustItems);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { message = ex.Message });
        }

        var nowUtc = DateTimeOffset.UtcNow;
        var cleanComment = string.IsNullOrWhiteSpace(request.GeneralComment)
            ? null
            : request.GeneralComment.Trim().Length > 1000
                ? request.GeneralComment.Trim()[..1000]
                : request.GeneralComment.Trim();

        var rawJsonPayload = JsonSerializer.Serialize(new
        {
            evaluatedCondition = evalCond,
            sus = request.Sus,
            nasaTlx = request.NasaTlx,
            nasaScoringMethod = "RAW_NASA_TLX_MEAN_0_100",
            trust = request.Trust,
            computed = new
            {
                susScore = computedSus,
                nasaTlxScore = computedNasaTlx,
                trustScore = computedTrust
            },
            generalComment = cleanComment,
            submittedAt = nowUtc.ToString("o")
        });

        var surveyRow = new ExperimentSurveyResponse
        {
            Id = Guid.NewGuid(),
            ExperimentSessionId = session.Id,
            UserId = userId,
            ParticipantCode = session.ParticipantCode,
            EvaluatedCondition = evalCond,
            Sus1 = request.Sus.Q1,
            Sus2 = request.Sus.Q2,
            Sus3 = request.Sus.Q3,
            Sus4 = request.Sus.Q4,
            Sus5 = request.Sus.Q5,
            Sus6 = request.Sus.Q6,
            Sus7 = request.Sus.Q7,
            Sus8 = request.Sus.Q8,
            Sus9 = request.Sus.Q9,
            Sus10 = request.Sus.Q10,
            SusScore = computedSus,
            NasaMentalDemand = request.NasaTlx.MentalDemand,
            NasaPhysicalDemand = request.NasaTlx.PhysicalDemand,
            NasaTemporalDemand = request.NasaTlx.TemporalDemand,
            NasaPerformance = request.NasaTlx.Performance,
            NasaEffort = request.NasaTlx.Effort,
            NasaFrustration = request.NasaTlx.Frustration,
            NasaScoringMethod = "RAW_NASA_TLX_MEAN_0_100",
            NasaTlxScore = computedNasaTlx,
            Trust1 = request.Trust.Q1,
            Trust2 = request.Trust.Q2,
            Trust3 = request.Trust.Q3,
            Trust4 = request.Trust.Q4,
            Trust5 = request.Trust.Q5,
            TrustScore = computedTrust,
            RawAnswersJson = rawJsonPayload,
            GeneralComment = cleanComment,
            SubmittedAt = nowUtc
        };

        _db.ExperimentSurveyResponses.Add(surveyRow);

        var submittedConditions = session.SurveyResponses
            .Select(sr => sr.EvaluatedCondition)
            .Append(evalCond)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(c => c)
            .ToList();

        var requiredTasks = await GetActiveRequiredTasksForRoleAsync(session.RoleId, ct);
        var sessionResults = session.Results
            .Select(r => new TaskResultDescriptor(r.ExperimentTaskId, r.DashboardCondition, r.IsCompleted))
            .ToList();

        var requiredCondsForSurvey = surveySessionConditions.Count > 0 ? surveySessionConditions : RequiredExperimentConditions;
        var readiness = EvaluateSessionCompletionReadiness(
            session.Status,
            requiredTasks,
            sessionResults,
            submittedConditions,
            requiredCondsForSurvey);

        string nextStatus = DetermineSessionStatusAfterActivity(readiness, session.Status);

        // Synchronize latest composite scores onto ExperimentSession
        // DEC-02: NEVER copy computedTrust into SatisfactionScore (keep SatisfactionScore distinct/null).
        session.SusScore = computedSus;
        session.NasaTlxScore = computedNasaTlx;
        session.TrustScore = computedTrust;
        session.FeedbackNotes = cleanComment ?? session.FeedbackNotes;
        if (!isFourConditionSurveySession || !IsControlledProtocolEnforced())
        {
            session.CurrentCondition = evalCond;
        }
        session.Status = nextStatus;
        if (nextStatus == ExperimentSessionStatuses.Completed)
        {
            session.CompletedAt ??= nowUtc;
        }

        await _db.SaveChangesAsync(ct);
        if (tx != null)
        {
            await tx.CommitAsync(ct);
        }

        return Ok(new
        {
            success = true,
            surveyId = surveyRow.Id.ToString(),
            sessionId = session.Id.ToString(),
            participantCode = session.ParticipantCode,
            evaluatedCondition = surveyRow.EvaluatedCondition,
            susScore = surveyRow.SusScore,
            nasaTlxScore = surveyRow.NasaTlxScore,
            nasaScoringMethod = surveyRow.NasaScoringMethod,
            trustScore = surveyRow.TrustScore,
            satisfactionScore = session.SatisfactionScore,
            sessionStatus = session.Status,
            submittedConditions = readiness.SubmittedSurveyConditions,
            remainingConditions = readiness.MissingSurveyConditions,
            submittedSurveyCount = readiness.SubmittedSurveyConditions.Count,
            allConditionsSubmitted = readiness.AllSurveysSubmitted,
            allTasksCompleted = readiness.AllTasksCompletedAcrossAllConditions,
            missingTasks = readiness.MissingTasks,
            submittedAt = surveyRow.SubmittedAt.ToString("o"),
            message = $"Đã lưu khảo sát điều kiện {evalCond} (SUS, NASA-TLX, Trust Score) thành công."
        });
    }

    /// <summary>
    /// Group A – POST /api/experiments/sessions/{sessionId}/complete
    /// Explicitly completes an experiment session after verifying strict participant ownership.
    /// </summary>
    /// <summary>
    /// Phase 4.2B (Batch C): Transitions D2 from LEARNING -> EVALUATION by freezing UserPreferences
    /// (IsProfileFrozen = true) so D2_OFF and D2_ON evaluate the exact same frozen preference profile & A3 ranking.
    /// </summary>
    [Authorize(Roles = "LEADERSHIP,LECTURER,STUDENT,ADMIN")]
    [HttpPost("sessions/{sessionId}/d2-stage/freeze")]
    public async Task<IActionResult> FreezeD2Profile(
        [FromRoute] string sessionId,
        CancellationToken ct = default)
    {
        var (userId, _, roleCode) = await User.GetVerifiedUserAndRoleAsync(_db, ct);

        if (!Guid.TryParse(sessionId, out var parsedSessionId))
        {
            return BadRequest(new { message = "Mã phiên thực nghiệm (sessionId) không đúng định dạng UUID." });
        }

        await using var tx = await BeginSessionSerializedTransactionAsync(parsedSessionId, ct);

        var session = await _db.ExperimentSessions.FirstOrDefaultAsync(s => s.Id == parsedSessionId, ct);
        if (session == null)
        {
            return NotFound(new { message = $"Không tìm thấy phiên thực nghiệm '{sessionId}'." });
        }

        var (isOwnerAllowed, _) = await VerifySessionAccessAsync(session, userId, roleCode, requireStrictOwnerForWrite: true, ct);
        if (!isOwnerAllowed)
        {
            return StatusCode(StatusCodes.Status403Forbidden, new
            {
                message = "Không được phép thay đổi giai đoạn D2 của phiên thực nghiệm khác."
            });
        }

        if (string.Equals(session.Status, ExperimentSessionStatuses.Aborted, StringComparison.OrdinalIgnoreCase))
        {
            return Conflict(new
            {
                message = "Phiên thực nghiệm đã bị hủy (ABORTED), không thể khóa hồ sơ D2."
            });
        }

        // Phase 4.3B (Batch B2, ESC-04/M-5): the D2 profile can only be frozen after the LEARNING
        // phase — (1) current condition must be a D2 condition, (2) stage must still be LEARNING,
        // (3) the configured minimum learning duration must have elapsed. Server is the source of truth.
        if (!ExperimentControlService.IsD2Condition(session.CurrentCondition))
        {
            return Conflict(new
            {
                message = $"Chỉ được khóa hồ sơ D2 khi phiên đang ở điều kiện D2 (D2_OFF/D2_ON). Điều kiện hiện hành: '{session.CurrentCondition}'.",
                currentCondition = session.CurrentCondition,
                d2Stage = session.D2Stage
            });
        }

        if (!string.Equals(session.D2Stage, ExperimentD2Stages.Learning, StringComparison.OrdinalIgnoreCase))
        {
            return Conflict(new
            {
                message = "Hồ sơ D2 đã được khóa trước đó (giai đoạn EVALUATION). Không thể khóa lại.",
                d2Stage = session.D2Stage,
                isProfileFrozen = session.IsProfileFrozen
            });
        }

        var now = DateTimeOffset.UtcNow;
        var minLearningSeconds = GetConfiguredMinLearningSeconds();
        // Legacy rows (created before migration 005) have D2LearningStartedAt == null.
        // Persist the initial server timestamp once inside the FOR UPDATE transaction before
        // enforcing minLearningSeconds so the clock genuinely starts on the first freeze
        // attempt, concurrent requests observe the exact same persisted timestamp, and
        // early freeze / bypassing minLearningSeconds remains impossible.
        bool initializedLegacyLearningClock = false;
        if (session.D2LearningStartedAt == null)
        {
            session.D2LearningStartedAt = now;
            initializedLegacyLearningClock = true;
        }

        var learningStartedAt = session.D2LearningStartedAt.Value;
        var elapsedSeconds = (now - learningStartedAt).TotalSeconds;
        if (elapsedSeconds < minLearningSeconds)
        {
            if (initializedLegacyLearningClock)
            {
                await _db.SaveChangesAsync(ct);
                if (tx != null)
                {
                    await tx.CommitAsync(ct);
                }
            }

            return Conflict(new
            {
                message = $"Chưa đủ thời gian làm quen D2 (LEARNING). Yêu cầu tối thiểu {minLearningSeconds} giây, đã trải qua {Math.Max(0, (int)elapsedSeconds)} giây. Hãy tiếp tục tương tác với dashboard trước khi khóa hồ sơ.",
                d2Stage = session.D2Stage,
                minLearningSeconds,
                elapsedSeconds = Math.Max(0, (int)elapsedSeconds),
                remainingSeconds = Math.Max(0, minLearningSeconds - (int)elapsedSeconds)
            });
        }

        session.D2Stage = ExperimentD2Stages.Evaluation;
        session.IsProfileFrozen = true;
        session.ProfileFrozenAt ??= now;
        session.WeightsVersion = RecommendationEngineService.DefaultWeightsVersion;

        // Phase 4.4 (B3 / QD-2 PA-D): Persist immutable FrozenProfileSnapshotJson (R_E_snapshot + WeightsVersion)
        var rolePermissions = await _db.WidgetRolePermissions
            .AsNoTracking()
            .Include(p => p.Widget)
            .Where(p => p.RoleId == session.RoleId && p.IsAllowed)
            .OrderBy(p => p.RolePriorityOrder)
            .ToListAsync(ct);

        var userPrefs = await _db.UserPreferences
            .AsNoTracking()
            .Where(p => p.UserId == userId && p.RoleId == session.RoleId)
            .ToDictionaryAsync(p => p.WidgetId, ct);

        session.FrozenProfileSnapshotJson = JsonSerializer.Serialize(new
        {
            schemaVersion = "qd2-frozen-snapshot-v1.0",
            weightsVersion = session.WeightsVersion,
            profileFrozenAtUtc = session.ProfileFrozenAt.Value.ToString("o"),
            sessionId = session.Id.ToString(),
            participantCode = session.ParticipantCode,
            roleId = session.RoleId.ToString(),
            widgets = rolePermissions.Select(perm =>
            {
                userPrefs.TryGetValue(perm.WidgetId, out var pref);
                return new
                {
                    widgetId = perm.WidgetId.ToString(),
                    widgetCode = perm.Widget.Code,
                    rolePriorityOrder = perm.RolePriorityOrder,
                    roleScore = Math.Round(RecommendationEngineService.ComputeRoleScore(perm.RolePriorityOrder), 4, MidpointRounding.ToEven),
                    rawImplicitScore = pref?.ImplicitScore ?? 0.0,
                    rawExplicitScore = pref?.ExplicitScore,
                    viewCount = pref?.ViewCount ?? 0,
                    meaningfulInteractionCount = pref?.MeaningfulInteractionCount ?? 0
                };
            }).ToList()
        });

        await _db.SaveChangesAsync(ct);
        if (tx != null)
        {
            await tx.CommitAsync(ct);
        }

        return Ok(new
        {
            success = true,
            sessionId = session.Id.ToString(),
            d2Stage = session.D2Stage,
            isProfileFrozen = session.IsProfileFrozen,
            profileFrozenAt = session.ProfileFrozenAt?.ToString("o"),
            currentCondition = session.CurrentCondition,
            showExplanations = session.ShowExplanations,
            message = "Đã khóa hồ sơ sở thích người dùng (IsProfileFrozen = true) và chuyển D2 sang giai đoạn đánh giá (EVALUATION)."
        });
    }

    /// <summary>
    /// Phase 4.2B (Batch C / DEC-04 & DEC-05): Advances session.CurrentCondition strictly to the next
    /// condition in ConditionOrder ONLY after all required tasks and the survey for the current condition are complete.
    /// Automatically synchronizes ShowExplanations when entering D2_OFF or D2_ON.
    /// </summary>
    /// <summary>
    /// Phase 4.3B — Pilot readiness (B11): abort an IN_PROGRESS session (e.g., technical failure
    /// mid-run). Without this, D-13a (no double IN_PROGRESS sessions) would block the participant
    /// from ever starting a new session after abandoning one. Owner-only, idempotent.
    /// </summary>
    [Authorize(Roles = "LEADERSHIP,LECTURER,STUDENT,ADMIN")]
    [HttpPost("sessions/{sessionId}/abort")]
    public async Task<IActionResult> AbortSession(
        [FromRoute] string sessionId,
        CancellationToken ct = default)
    {
        var (userId, _, roleCode) = await User.GetVerifiedUserAndRoleAsync(_db, ct);

        if (!Guid.TryParse(sessionId, out var parsedSessionId))
        {
            return BadRequest(new { message = "Mã phiên thực nghiệm (sessionId) không đúng định dạng UUID." });
        }

        await using var tx = await BeginSessionSerializedTransactionAsync(parsedSessionId, ct);

        var session = await _db.ExperimentSessions.FirstOrDefaultAsync(s => s.Id == parsedSessionId, ct);
        if (session == null)
        {
            return NotFound(new { message = $"Không tìm thấy phiên thực nghiệm '{sessionId}'." });
        }

        var (isOwnerAllowed, _) = await VerifySessionAccessAsync(session, userId, roleCode, requireStrictOwnerForWrite: true, ct);
        if (!isOwnerAllowed)
        {
            return StatusCode(StatusCodes.Status403Forbidden, new
            {
                message = "Không được phép hủy phiên thực nghiệm của người khác."
            });
        }

        if (string.Equals(session.Status, ExperimentSessionStatuses.Aborted, StringComparison.OrdinalIgnoreCase))
        {
            // Idempotent abort
            return Ok(new
            {
                success = true,
                sessionId = session.Id.ToString(),
                sessionStatus = session.Status,
                message = "Phiên thực nghiệm đã được hủy trước đó."
            });
        }

        if (string.Equals(session.Status, ExperimentSessionStatuses.Completed, StringComparison.OrdinalIgnoreCase))
        {
            return Conflict(new
            {
                message = "Phiên thực nghiệm đã hoàn tất (COMPLETED), không thể hủy.",
                sessionId = session.Id.ToString(),
                sessionStatus = session.Status
            });
        }

        session.Status = ExperimentSessionStatuses.Aborted;
        await _db.SaveChangesAsync(ct);
        if (tx != null)
        {
            await tx.CommitAsync(ct);
        }

        return Ok(new
        {
            success = true,
            sessionId = session.Id.ToString(),
            sessionStatus = session.Status,
            message = "Đã hủy phiên thực nghiệm (ABORTED). Bạn có thể tạo phiên mới."
        });
    }

    [Authorize(Roles = "LEADERSHIP,LECTURER,STUDENT,ADMIN")]
    [HttpPost("sessions/{sessionId}/advance-condition")]
    public async Task<IActionResult> AdvanceCondition(
        [FromRoute] string sessionId,
        CancellationToken ct = default)
    {
        var (userId, _, roleCode) = await User.GetVerifiedUserAndRoleAsync(_db, ct);

        if (!Guid.TryParse(sessionId, out var parsedSessionId))
        {
            return BadRequest(new { message = "Mã phiên thực nghiệm (sessionId) không đúng định dạng UUID." });
        }

        await using var tx = await BeginSessionSerializedTransactionAsync(parsedSessionId, ct);

        var session = await _db.ExperimentSessions
            .Include(s => s.Results)
            .Include(s => s.SurveyResponses)
            .FirstOrDefaultAsync(s => s.Id == parsedSessionId, ct);

        if (session == null)
        {
            return NotFound(new { message = $"Không tìm thấy phiên thực nghiệm '{sessionId}'." });
        }

        var (isOwnerAllowed, _) = await VerifySessionAccessAsync(session, userId, roleCode, requireStrictOwnerForWrite: true, ct);
        if (!isOwnerAllowed)
        {
            return StatusCode(StatusCodes.Status403Forbidden, new
            {
                message = "Không được phép chuyển điều kiện phiên thực nghiệm của người khác."
            });
        }

        if (string.Equals(session.Status, ExperimentSessionStatuses.Aborted, StringComparison.OrdinalIgnoreCase))
        {
            return Conflict(new { message = "Phiên thực nghiệm đã bị hủy (ABORTED)." });
        }

        var currentCond = session.CurrentCondition.Trim().ToUpperInvariant();
        var nextCond = ExperimentControlService.GetNextCondition(session.ConditionOrder, currentCond);
        if (nextCond == null)
        {
            return Conflict(new
            {
                message = $"Điều kiện hiện hành '{currentCond}' đã là bước cuối cùng trong ConditionOrder '{session.ConditionOrder}'.",
                currentCondition = currentCond
            });
        }

        var requiredTasks = await GetActiveRequiredTasksForRoleAsync(session.RoleId, ct);
        var missingTasksInCurrent = requiredTasks
            .Where(t => !session.Results.Any(r =>
                r.ExperimentTaskId == t.TaskId &&
                string.Equals(r.DashboardCondition, currentCond, StringComparison.OrdinalIgnoreCase) &&
                r.IsCompleted))
            .Select(t => $"{t.TaskCode}:{currentCond}")
            .ToList();

        bool surveyDoneInCurrent = session.SurveyResponses.Any(sr =>
            string.Equals(sr.EvaluatedCondition, currentCond, StringComparison.OrdinalIgnoreCase));

        if (missingTasksInCurrent.Count > 0 || !surveyDoneInCurrent)
        {
            return Conflict(new
            {
                message = $"Chưa thể chuyển sang '{nextCond}' vì điều kiện hiện hành '{currentCond}' chưa hoàn tất đủ tác vụ và khảo sát.",
                currentCondition = currentCond,
                nextCondition = nextCond,
                missingTasks = missingTasksInCurrent,
                surveyCompletedForCurrent = surveyDoneInCurrent
            });
        }

        session.CurrentCondition = nextCond;
        session.ShowExplanations = ExperimentControlService.ResolveShowExplanationsForCondition(nextCond, session.ShowExplanations);

        // Phase 4.3B (Batch B2, ESC-04/M-5): entering the FIRST D2 condition starts a fresh
        // LEARNING phase — stage resets to LEARNING, profile unfreezes, and the learning clock
        // restarts. Moving between D2_OFF/D2_ON keeps the phase (already inside D2).
        if (ExperimentControlService.IsD2Condition(nextCond) &&
            !ExperimentControlService.IsD2Condition(currentCond))
        {
            session.D2Stage = ExperimentD2Stages.Learning;
            session.IsProfileFrozen = false;
            session.D2LearningStartedAt = DateTimeOffset.UtcNow;
        }

        await _db.SaveChangesAsync(ct);
        if (tx != null)
        {
            await tx.CommitAsync(ct);
        }

        return Ok(new
        {
            success = true,
            sessionId = session.Id.ToString(),
            previousCondition = currentCond,
            currentCondition = session.CurrentCondition,
            layoutMode = ExperimentControlService.ToLayoutDashboardMode(session.CurrentCondition),
            showExplanations = session.ShowExplanations,
            d2Stage = session.D2Stage,
            isProfileFrozen = session.IsProfileFrozen,
            nextCondition = ExperimentControlService.GetNextCondition(session.ConditionOrder, session.CurrentCondition),
            message = $"Đã chuyển sang điều kiện kế tiếp '{session.CurrentCondition}' theo thứ tự thực nghiệm."
        });
    }

    [Authorize(Roles = "LEADERSHIP,LECTURER,STUDENT,ADMIN")]
    [HttpPost("sessions/{sessionId}/complete")]
    public async Task<IActionResult> CompleteExperimentSession(
        [FromRoute] string sessionId,
        CancellationToken ct = default)
    {
        var (userId, _, roleCode) = await User.GetVerifiedUserAndRoleAsync(_db, ct);

        if (!Guid.TryParse(sessionId, out var parsedSessionId))
        {
            return BadRequest(new { message = "Mã phiên thực nghiệm (sessionId) không đúng định dạng UUID." });
        }

        await using var tx = await BeginSessionSerializedTransactionAsync(parsedSessionId, ct);

        var session = await _db.ExperimentSessions
            .Include(s => s.Results)
            .Include(s => s.SurveyResponses)
            .FirstOrDefaultAsync(s => s.Id == parsedSessionId, ct);

        if (session == null)
        {
            return NotFound(new { message = $"Không tìm thấy phiên thực nghiệm '{sessionId}'." });
        }

        var (isOwnerAllowed, _) = await VerifySessionAccessAsync(
            session,
            userId,
            roleCode,
            requireStrictOwnerForWrite: true,
            ct);

        if (!isOwnerAllowed)
        {
            return StatusCode(StatusCodes.Status403Forbidden, new
            {
                message = "Không được phép hoàn tất phiên thực nghiệm của người tham gia khác."
            });
        }

        if (string.Equals(session.Status, ExperimentSessionStatuses.Aborted, StringComparison.OrdinalIgnoreCase))
        {
            return Conflict(new
            {
                message = "Phiên thực nghiệm đã bị hủy (ABORTED) và không thể hoàn tất.",
                sessionId = session.Id.ToString(),
                sessionStatus = session.Status
            });
        }

        ExperimentControlService.TryParseConditionSequence(session.ConditionOrder, out var completeReqConds, out _, out _);
        var requiredTasks = await GetActiveRequiredTasksForRoleAsync(session.RoleId, ct);
        var sessionResults = session.Results
            .Select(r => new TaskResultDescriptor(r.ExperimentTaskId, r.DashboardCondition, r.IsCompleted))
            .ToList();

        var readiness = EvaluateSessionCompletionReadiness(
            session.Status,
            requiredTasks,
            sessionResults,
            session.SurveyResponses.Select(sr => sr.EvaluatedCondition),
            completeReqConds.Count > 0 ? completeReqConds : RequiredExperimentConditions);

        if (string.Equals(session.Status, ExperimentSessionStatuses.Completed, StringComparison.OrdinalIgnoreCase))
        {
            // Idempotent completion: return 200 OK without modifying CompletedAt
            return Ok(new
            {
                success = true,
                sessionId = session.Id.ToString(),
                participantCode = session.ParticipantCode,
                status = session.Status,
                completedAt = session.CompletedAt?.ToString("o"),
                completedTaskCount = session.Results.Count(r => r.IsCompleted),
                submittedConditions = readiness.SubmittedSurveyConditions,
                submittedSurveyCount = readiness.SubmittedSurveyConditions.Count,
                allConditionsSubmitted = readiness.AllSurveysSubmitted,
                allTasksCompleted = readiness.AllTasksCompletedAcrossAllConditions,
                message = "Phiên thực nghiệm đã được hoàn tất trước đó."
            });
        }

        if (!readiness.CanComplete)
        {
            // Phase 4.3B (Batch B9, ESC-10): message reflects the session's actual ConditionOrder
            // (3-condition legacy vs 4-condition controlled) instead of a hardcoded "3 điều kiện".
            var requiredCondsForMessage = completeReqConds.Count > 0 ? completeReqConds : RequiredExperimentConditions;
            var condListText = string.Join(", ", requiredCondsForMessage);

            return Conflict(new
            {
                message = !readiness.HasRequiredTasks
                    ? "Không thể hoàn tất phiên thực nghiệm vì vai trò này chưa có tác vụ bắt buộc đang kích hoạt."
                    : $"Phiên thực nghiệm chưa đủ điều kiện hoàn tất (bắt buộc hoàn thành mọi tác vụ ở đủ {requiredCondsForMessage.Count} điều kiện {condListText} và nộp đủ khảo sát tương ứng).",
                sessionId = session.Id.ToString(),
                sessionStatus = session.Status,
                hasRequiredTasks = readiness.HasRequiredTasks,
                allTasksCompleted = readiness.AllTasksCompletedAcrossAllConditions,
                allConditionsSubmitted = readiness.AllSurveysSubmitted,
                missingTasks = readiness.MissingTasks,
                missingSurveyConditions = readiness.MissingSurveyConditions,
                submittedConditions = readiness.SubmittedSurveyConditions
            });
        }

        var nowUtc = DateTimeOffset.UtcNow;
        session.Status = ExperimentSessionStatuses.Completed;
        session.CompletedAt ??= nowUtc;
        await _db.SaveChangesAsync(ct);
        if (tx != null)
        {
            await tx.CommitAsync(ct);
        }

        return Ok(new
        {
            success = true,
            sessionId = session.Id.ToString(),
            participantCode = session.ParticipantCode,
            status = session.Status,
            completedAt = session.CompletedAt.Value.ToString("o"),
            completedTaskCount = session.Results.Count(r => r.IsCompleted),
            submittedConditions = readiness.SubmittedSurveyConditions,
            submittedSurveyCount = readiness.SubmittedSurveyConditions.Count,
            allConditionsSubmitted = readiness.AllSurveysSubmitted,
            allTasksCompleted = readiness.AllTasksCompletedAcrossAllConditions,
            message = "Đã hoàn tất phiên thực nghiệm thành công."
        });
    }

    private static object MapSurveyDetail(ExperimentSurveyResponse sr) => new
    {
        surveyId = sr.Id.ToString(),
        sessionId = sr.ExperimentSessionId.ToString(),
        participantCode = sr.ParticipantCode,
        evaluatedCondition = sr.EvaluatedCondition,
        sus = new
        {
            q1 = sr.Sus1,
            q2 = sr.Sus2,
            q3 = sr.Sus3,
            q4 = sr.Sus4,
            q5 = sr.Sus5,
            q6 = sr.Sus6,
            q7 = sr.Sus7,
            q8 = sr.Sus8,
            q9 = sr.Sus9,
            q10 = sr.Sus10,
            susScore = sr.SusScore
        },
        nasaTlx = new
        {
            mentalDemand = sr.NasaMentalDemand,
            physicalDemand = sr.NasaPhysicalDemand,
            temporalDemand = sr.NasaTemporalDemand,
            performance = sr.NasaPerformance,
            effort = sr.NasaEffort,
            frustration = sr.NasaFrustration,
            scoringMethod = sr.NasaScoringMethod,
            nasaTlxScore = sr.NasaTlxScore
        },
        trust = new
        {
            q1 = sr.Trust1,
            q2 = sr.Trust2,
            q3 = sr.Trust3,
            q4 = sr.Trust4,
            q5 = sr.Trust5,
            trustScore = sr.TrustScore
        },
        generalComment = sr.GeneralComment,
        submittedAt = sr.SubmittedAt.ToString("o")
    };

    /// <summary>
    /// P7.2 + Group A – GET /api/experiments/sessions/{sessionId}/survey?condition=D0|D1|D2
    /// Retrieves raw answers and computed SUS, NASA-TLX, and Trust Score for a specific condition (or latest + full list when condition is omitted for backward compatibility).
    /// Accessible only to the session owner or LEADERSHIP / ADMIN.
    /// </summary>
    [Authorize(Roles = "LEADERSHIP,LECTURER,STUDENT,ADMIN")]
    [HttpGet("sessions/{sessionId}/survey")]
    public async Task<IActionResult> GetPostExperimentSurvey(
        [FromRoute] string sessionId,
        [FromQuery] string? condition = null,
        CancellationToken ct = default)
    {
        var (userId, _, roleCode) = await User.GetVerifiedUserAndRoleAsync(_db, ct);

        if (!Guid.TryParse(sessionId, out var parsedSessionId))
        {
            return BadRequest(new { message = "Mã phiên thực nghiệm (sessionId) không đúng định dạng UUID." });
        }

        string? normalizedCondition = null;
        if (!string.IsNullOrWhiteSpace(condition))
        {
            if (!TryNormalizeSurveyCondition(condition, null, out var parsedCond))
            {
                return BadRequest(new { message = $"Tham số condition '{condition}' không hợp lệ. Chỉ chấp nhận D0, D1 hoặc D2." });
            }
            normalizedCondition = parsedCond;
        }

        var session = await _db.ExperimentSessions
            .AsNoTracking()
            .Include(s => s.SurveyResponses)
            .FirstOrDefaultAsync(s => s.Id == parsedSessionId, ct);

        if (session == null)
        {
            return NotFound(new { message = $"Không tìm thấy phiên thực nghiệm '{sessionId}'." });
        }

        var (isAllowed, _) = await VerifySessionAccessAsync(
            session,
            userId,
            roleCode,
            requireStrictOwnerForWrite: false,
            ct);

        if (!isAllowed)
        {
            return StatusCode(StatusCodes.Status403Forbidden, new
            {
                message = "Không được phép đọc dữ liệu khảo sát của người tham gia khác."
            });
        }

        var orderedSurveys = session.SurveyResponses
            .OrderByDescending(sr => sr.SubmittedAt)
            .ToList();

        var targetSurvey = normalizedCondition != null
            ? orderedSurveys.FirstOrDefault(sr => string.Equals(sr.EvaluatedCondition, normalizedCondition, StringComparison.OrdinalIgnoreCase))
            : orderedSurveys.FirstOrDefault();

        if (targetSurvey == null)
        {
            return NotFound(new
            {
                message = normalizedCondition != null
                    ? $"Phiên thực nghiệm này chưa có dữ liệu khảo sát cho điều kiện '{normalizedCondition}'."
                    : "Phiên thực nghiệm này chưa có dữ liệu khảo sát được nộp."
            });
        }

        var submittedConditions = orderedSurveys
            .Select(sr => sr.EvaluatedCondition)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(c => c)
            .ToList();

        return Ok(new
        {
            surveyId = targetSurvey.Id.ToString(),
            sessionId = targetSurvey.ExperimentSessionId.ToString(),
            participantCode = targetSurvey.ParticipantCode,
            evaluatedCondition = targetSurvey.EvaluatedCondition,
            sus = new
            {
                q1 = targetSurvey.Sus1,
                q2 = targetSurvey.Sus2,
                q3 = targetSurvey.Sus3,
                q4 = targetSurvey.Sus4,
                q5 = targetSurvey.Sus5,
                q6 = targetSurvey.Sus6,
                q7 = targetSurvey.Sus7,
                q8 = targetSurvey.Sus8,
                q9 = targetSurvey.Sus9,
                q10 = targetSurvey.Sus10,
                susScore = targetSurvey.SusScore
            },
            nasaTlx = new
            {
                mentalDemand = targetSurvey.NasaMentalDemand,
                physicalDemand = targetSurvey.NasaPhysicalDemand,
                temporalDemand = targetSurvey.NasaTemporalDemand,
                performance = targetSurvey.NasaPerformance,
                effort = targetSurvey.NasaEffort,
                frustration = targetSurvey.NasaFrustration,
                scoringMethod = targetSurvey.NasaScoringMethod,
                nasaTlxScore = targetSurvey.NasaTlxScore
            },
            trust = new
            {
                q1 = targetSurvey.Trust1,
                q2 = targetSurvey.Trust2,
                q3 = targetSurvey.Trust3,
                q4 = targetSurvey.Trust4,
                q5 = targetSurvey.Trust5,
                trustScore = targetSurvey.TrustScore
            },
            generalComment = targetSurvey.GeneralComment,
            submittedAt = targetSurvey.SubmittedAt.ToString("o"),
            submittedConditions,
            surveys = orderedSurveys.Select(MapSurveyDetail).ToList()
        });
    }

    /// <summary>
    /// P7.2 + Group A – GET /api/experiments/sessions/me/survey-status?condition=D0|D1|D2
    /// Returns the current authenticated user's latest experiment session, completed tasks count, explanation feedback count,
    /// backward-compatible survey completion status, and multi-condition submittedConditions list.
    /// </summary>
    [Authorize(Roles = "LEADERSHIP,LECTURER,STUDENT,ADMIN")]
    [HttpGet("sessions/me/survey-status")]
    public async Task<IActionResult> GetMySurveyStatus(
        [FromQuery] string? condition = null,
        CancellationToken ct = default)
    {
        var (userId, roleId, roleCode) = await User.GetVerifiedUserAndRoleAsync(_db, ct);
        var effectiveRoleId = roleCode == RoleCodes.Admin ? DatabaseSeeder.LeadershipRoleId : roleId;

        string? normalizedCondition = null;
        if (!string.IsNullOrWhiteSpace(condition))
        {
            if (!TryNormalizeSurveyCondition(condition, null, out var parsedCond))
            {
                return BadRequest(new { message = $"Tham số condition '{condition}' không hợp lệ. Chỉ chấp nhận D0, D1 hoặc D2." });
            }
            normalizedCondition = parsedCond;
        }

        // ĐỢT A (A1): endpoint GET phải 100% read-only — tuyệt đối không tạo ExperimentSubjectMapping
        // và không tự cấp ResearchConsent (mapping chỉ được tạo từ StartSession sau khi đã đồng ý).
        var mapping = await _db.ExperimentSubjectMappings.AsNoTracking()
            .FirstOrDefaultAsync(m => m.UserId == userId, ct);
        var participantCode = mapping?.ParticipantCode
            ?? await _db.Users.AsNoTracking()
                .Where(u => u.Id == userId)
                .Select(u => u.AnonymizedSubjectCode)
                .FirstOrDefaultAsync(ct);

        var latestSession = await _db.ExperimentSessions
            .AsNoTracking()
            .Include(s => s.Results)
                .ThenInclude(r => r.ExperimentTask)
            .Include(s => s.SurveyResponses)
            .Where(s => s.ParticipantCode == participantCode && s.RoleId == effectiveRoleId)
            .OrderByDescending(s => s.StartedAt)
            .FirstOrDefaultAsync(ct);

        int explanationFeedbackCount = latestSession != null
            ? await _db.RecommendationFeedbacks
                .AsNoTracking()
                .CountAsync(f => f.UserId == userId && f.SessionId == latestSession.Id && f.UsefulnessScore != null && f.TrustScore != null, ct)
            : 0;

        if (latestSession == null)
        {
            return Ok(new
            {
                hasSession = false,
                sessionId = (string?)null,
                participantCode,
                conditionOrder = (string?)null,
                currentCondition = "D2",
                experimentPhase = ExperimentPhases.Main,
                showExplanations = true,
                // Phase 4.3B (Batch B2): no session -> no D2 learning clock, but expose the
                // configured minimum so the UI can prepare the countdown.
                d2LearningStartedAt = (string?)null,
                minLearningSeconds = GetConfiguredMinLearningSeconds(),
                sessionStatus = "NONE",
                completedTaskCount = 0,
                completedTaskResults = Array.Empty<object>(),
                allTasksCompleted = false,
                missingTasks = Array.Empty<string>(),
                explanationFeedbackCount,
                hasSubmittedSurvey = false,
                submittedConditions = Array.Empty<string>(),
                remainingConditions = RequiredExperimentConditions,
                submittedSurveyCount = 0,
                allConditionsSubmitted = false,
                susScore = (double?)null,
                nasaTlxScore = (double?)null,
                trustScore = (double?)null,
                submittedAt = (string?)null
            });
        }

        ExperimentControlService.TryParseConditionSequence(latestSession.ConditionOrder, out var parsedOrderConds, out var isFourCond, out _);
        var activeReqConds = parsedOrderConds.Count > 0 ? parsedOrderConds : RequiredExperimentConditions;

        var orderedSurveys = latestSession.SurveyResponses
            .OrderByDescending(sr => sr.SubmittedAt)
            .ToList();

        var submittedConditions = orderedSurveys
            .Select(sr => sr.EvaluatedCondition)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(c => c)
            .ToList();

        var remainingConditions = activeReqConds
            .Where(c => !submittedConditions.Contains(c, StringComparer.OrdinalIgnoreCase))
            .ToList();

        var relevantSurvey = normalizedCondition != null
            ? orderedSurveys.FirstOrDefault(sr => string.Equals(sr.EvaluatedCondition, normalizedCondition, StringComparison.OrdinalIgnoreCase))
            : orderedSurveys.FirstOrDefault();

        var requiredTasks = await GetActiveRequiredTasksForRoleAsync(latestSession.RoleId, ct);
        var taskResultDescriptors = latestSession.Results
            .Select(r => new TaskResultDescriptor(r.ExperimentTaskId, r.DashboardCondition, r.IsCompleted))
            .ToList();

        var readiness = EvaluateSessionCompletionReadiness(
            latestSession.Status,
            requiredTasks,
            taskResultDescriptors,
            submittedConditions,
            activeReqConds);

        var currentCond = latestSession.CurrentCondition;
        var nextCond = ExperimentControlService.GetNextCondition(latestSession.ConditionOrder, currentCond);
        bool currentCondTasksDone = requiredTasks.Count > 0 && requiredTasks.All(t =>
            latestSession.Results.Any(r =>
                r.ExperimentTaskId == t.TaskId &&
                string.Equals(r.DashboardCondition, currentCond, StringComparison.OrdinalIgnoreCase) &&
                r.IsCompleted));
        bool currentCondSurveyDone = submittedConditions.Contains(currentCond, StringComparer.OrdinalIgnoreCase);
        bool canAdvanceCondition = nextCond != null && currentCondTasksDone && currentCondSurveyDone &&
            string.Equals(latestSession.Status, ExperimentSessionStatuses.InProgress, StringComparison.OrdinalIgnoreCase);

        var completedTaskResults = latestSession.Results
            .OrderBy(r => r.DashboardCondition)
            .ThenBy(r => r.ExperimentTask?.TaskCode ?? string.Empty)
            .Select(r => new
            {
                taskCode = r.ExperimentTask?.TaskCode ?? string.Empty,
                dashboardCondition = r.DashboardCondition,
                isCompleted = r.IsCompleted,
                isSuccessful = r.IsSuccessful,
                durationMs = r.DurationMs,
                recordedAt = r.RecordedAt.ToString("o")
            })
            .ToList();

        return Ok(new
        {
            hasSession = true,
            sessionId = latestSession.Id.ToString(),
            participantCode = latestSession.ParticipantCode,
            conditionOrder = latestSession.ConditionOrder,
            currentCondition = latestSession.CurrentCondition,
            layoutMode = ExperimentControlService.ToLayoutDashboardMode(latestSession.CurrentCondition),
            requiredConditions = activeReqConds,
            experimentPhase = latestSession.ExperimentPhase,
            showExplanations = ExperimentControlService.ResolveShowExplanationsForCondition(latestSession.CurrentCondition, latestSession.ShowExplanations),
            algorithmVersion = latestSession.AlgorithmVersion,
            d2Stage = latestSession.D2Stage,
            isProfileFrozen = latestSession.IsProfileFrozen,
            profileFrozenAt = latestSession.ProfileFrozenAt?.ToString("o"),
            // Phase 4.3B (Batch B2, ESC-04/M-5): expose the learning clock so the UI can show
            // the LEARNING countdown and enable the freeze button only when the time is up.
            d2LearningStartedAt = latestSession.D2LearningStartedAt?.ToString("o"),
            minLearningSeconds = GetConfiguredMinLearningSeconds(),
            d2ExplanationOrder = latestSession.D2ExplanationOrder,
            controlledProtocolActive = isFourCond && IsControlledProtocolEnforced(),
            canAdvanceCondition,
            nextCondition = nextCond,
            sessionStatus = latestSession.Status,
            completedTaskCount = latestSession.Results.Count(r => r.IsCompleted),
            completedTaskResults,
            allTasksCompleted = readiness.AllTasksCompletedAcrossAllConditions,
            missingTasks = readiness.MissingTasks,
            explanationFeedbackCount,
            hasSubmittedSurvey = relevantSurvey != null,
            submittedConditions,
            remainingConditions,
            submittedSurveyCount = submittedConditions.Count,
            allConditionsSubmitted = remainingConditions.Count == 0,
            susScore = relevantSurvey?.SusScore ?? latestSession.SusScore,
            nasaTlxScore = relevantSurvey?.NasaTlxScore ?? latestSession.NasaTlxScore,
            trustScore = relevantSurvey?.TrustScore ?? latestSession.TrustScore,
            submittedAt = relevantSurvey?.SubmittedAt.ToString("o")
        });
    }

    public static string EscapeCsv(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return string.Empty;
        }

        // Phase 4.4 (Đợt C): Neutralize CSV Formula Injection (OWASP) for leading =, +, -, @, \t, \r
        string sanitized = value;
        char firstChar = sanitized[0];
        if (firstChar is '=' or '+' or '-' or '@' or '\t' or '\r')
        {
            sanitized = "'" + sanitized;
        }

        if (sanitized.Contains(',') || sanitized.Contains('"') || sanitized.Contains('\n') || sanitized.Contains('\r'))
        {
            return $"\"{sanitized.Replace("\"", "\"\"")}\"";
        }

        return sanitized;
    }

    private static bool ResolveExportShowExplanationsForCondition(string? condition, bool sessionShowExplanations)
    {
        var norm = (condition ?? string.Empty).Trim().ToUpperInvariant();
        return norm switch
        {
            ExperimentConditions.D0 => false,
            ExperimentConditions.D1 => false,
            ExperimentConditions.D2Off => false,
            ExperimentConditions.D2On => true,
            _ => ExperimentControlService.ResolveShowExplanationsForCondition(norm, sessionShowExplanations)
        };
    }

    private static string FormatCsvDouble(double? value)
        => value.HasValue ? value.Value.ToString(CultureInfo.InvariantCulture) : string.Empty;

    private static string FormatCsvInt(int? value)
        => value.HasValue ? value.Value.ToString(CultureInfo.InvariantCulture) : string.Empty;

    /// <summary>
    /// M10 – Xuất số liệu tổng hợp thực nghiệm toàn hệ thống (ẩn danh ParticipantCode, không lộ PII):
    /// Hỗ trợ lọc theo phase (PILOT|MAIN), dataset (results|surveys|feedbacks), format (json|csv),
    /// và các cờ an toàn nghiên cứu mặc định (includeIncomplete, includeAborted, includeAdmin, includeDemo).
    /// Chỉ dành cho Lãnh đạo và Admin.
    /// </summary>
    [Authorize(Roles = "LEADERSHIP,ADMIN")]
    [HttpGet("metrics")]
    public async Task<IActionResult> GetMetrics(
        [FromQuery] string? format = "json",
        [FromQuery] string? phase = null,
        [FromQuery] string? dataset = "results",
        [FromQuery] bool includeIncomplete = false,
        [FromQuery] bool includeAborted = false,
        [FromQuery] bool includeAdmin = false,
        [FromQuery] bool includeDemo = false,
        CancellationToken ct = default)
    {
        string? normPhase = string.IsNullOrWhiteSpace(phase)
            ? null
            : phase.Trim().ToUpperInvariant();

        if (normPhase != null && normPhase is not (ExperimentPhases.Pilot or ExperimentPhases.Main))
        {
            return BadRequest(new { message = "Tham số phase chỉ chấp nhận PILOT hoặc MAIN." });
        }

        var sessionsQuery = _db.ExperimentSessions
            .AsNoTracking()
            .Include(s => s.Role)
            .AsQueryable();
        if (normPhase != null)
        {
            sessionsQuery = sessionsQuery.Where(s => s.ExperimentPhase == normPhase);
        }

        var allPhaseSessions = await sessionsQuery.ToListAsync(ct);

        // GAP-P0-06: Identify ADMIN and demo participant codes strictly server-side (zero PII exported)
        // so primary research exports exclude ADMIN/demo/ABORTED/IN_PROGRESS sessions by default.
        var allParticipantCodes = allPhaseSessions
            .Select(s => s.ParticipantCode)
            .Where(c => !string.IsNullOrWhiteSpace(c))
            .Distinct()
            .ToList();

        var subjectAccountFlags = allParticipantCodes.Count == 0
            ? []
            : await (from m in _db.ExperimentSubjectMappings.AsNoTracking()
                     join u in _db.Users.AsNoTracking() on m.UserId equals u.Id
                     where allParticipantCodes.Contains(m.ParticipantCode)
                     select new
                     {
                         m.ParticipantCode,
                         u.IsDemoAccount,
                         HasAdminRole = _db.UserRoles.Any(ur => ur.UserId == u.Id && ur.RoleId == DatabaseSeeder.AdminRoleId)
                     })
                .ToListAsync(ct);

        var demoParticipantCodes = subjectAccountFlags
            .Where(x => x.IsDemoAccount)
            .Select(x => x.ParticipantCode)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var adminParticipantCodes = subjectAccountFlags
            .Where(x => x.HasAdminRole)
            .Select(x => x.ParticipantCode)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        int excludedIncompleteCount = 0;
        int excludedAbortedCount = 0;
        int excludedAdminCount = 0;
        int excludedDemoCount = 0;

        var sessions = new List<ExperimentSession>(allPhaseSessions.Count);
        foreach (var s in allPhaseSessions)
        {
            bool isIncomplete = s.Status == ExperimentSessionStatuses.InProgress;
            bool isAborted = s.Status == ExperimentSessionStatuses.Aborted;
            bool isAdmin = string.Equals(s.Role?.Code, RoleCodes.Admin, StringComparison.OrdinalIgnoreCase) ||
                           adminParticipantCodes.Contains(s.ParticipantCode);
            bool isDemo = demoParticipantCodes.Contains(s.ParticipantCode);

            bool exclude = false;
            if (!includeIncomplete && isIncomplete) { excludedIncompleteCount++; exclude = true; }
            if (!includeAborted && isAborted) { excludedAbortedCount++; exclude = true; }
            if (!includeAdmin && isAdmin) { excludedAdminCount++; exclude = true; }
            if (!includeDemo && isDemo) { excludedDemoCount++; exclude = true; }

            if (!exclude)
            {
                sessions.Add(s);
            }
        }

        var sessionIds = sessions.Select(s => s.Id).ToHashSet();
        var sessionMap = sessions.ToDictionary(s => s.Id);

        // GAP-P0-06: Load condition-specific surveys for included sessions BEFORE projecting results
        // so each result row receives ONLY the SUS/NASA-TLX/TrustScore of its own DashboardCondition.
        var surveysRaw = sessionIds.Count == 0
            ? new List<ExperimentSurveyResponse>()
            : await _db.ExperimentSurveyResponses
                .AsNoTracking()
                .Where(sr => sessionIds.Contains(sr.ExperimentSessionId))
                .OrderByDescending(sr => sr.SubmittedAt)
                .ToListAsync(ct);

        var surveyBySessionCondition = surveysRaw
            .GroupBy(sr => (sr.ExperimentSessionId, Condition: (sr.EvaluatedCondition ?? string.Empty).Trim().ToUpperInvariant()))
            .ToDictionary(g => g.Key, g => g.OrderByDescending(x => x.SubmittedAt).First());

        var rawResultRows = sessionIds.Count == 0
            ? []
            : await (from r in _db.ExperimentResults.AsNoTracking()
                     join t in _db.ExperimentTasks.AsNoTracking() on r.ExperimentTaskId equals t.Id
                     where sessionIds.Contains(r.ExperimentSessionId)
                     orderby r.RecordedAt descending
                     select new
                     {
                         r.Id,
                         r.ExperimentSessionId,
                         r.DashboardCondition,
                         r.ConditionSequenceIndex,
                         t.TaskCode,
                         t.Title,
                         r.DurationMs,
                         r.ClickCount,
                         r.InteractionCount,
                         r.RecommendationAcceptedCount,
                         r.StartedAt,
                         r.UserRating,
                         r.IsCompleted,
                         r.IsSuccessful,
                         r.RecordedAt
                     })
                .ToListAsync(ct);

        var rawResults = rawResultRows.Select(r =>
        {
            var sess = sessionMap[r.ExperimentSessionId];
            var normCond = (r.DashboardCondition ?? string.Empty).Trim().ToUpperInvariant();
            surveyBySessionCondition.TryGetValue((r.ExperimentSessionId, normCond), out var condSurvey);

            return new
            {
                resultId = r.Id,
                sessionId = sess.Id,
                participantCode = sess.ParticipantCode,
                roleCode = sess.Role != null ? sess.Role.Code : string.Empty,
                conditionOrder = sess.ConditionOrder,
                experimentPhase = sess.ExperimentPhase,
                showExplanations = ResolveExportShowExplanationsForCondition(r.DashboardCondition, sess.ShowExplanations),
                condition = r.DashboardCondition,
                conditionSequenceIndex = r.ConditionSequenceIndex,
                taskCode = r.TaskCode,
                taskTitle = r.Title,
                durationMs = r.DurationMs,
                durationSeconds = Math.Round(r.DurationMs / 1000.0, 2),
                clickCount = r.ClickCount,
                isCompleted = r.IsCompleted,
                isSuccessful = r.IsSuccessful,
                susScore = condSurvey != null ? (double?)condSurvey.SusScore : null,
                nasaTlxScore = condSurvey != null ? (double?)condSurvey.NasaTlxScore : null,
                trustScore = condSurvey != null ? (double?)condSurvey.TrustScore : null,
                recordedAt = r.RecordedAt.ToString("o"),
                sessionStatus = sess.Status,
                algorithmVersion = sess.AlgorithmVersion,
                d2Stage = sess.D2Stage,
                isProfileFrozen = sess.IsProfileFrozen,
                d2ExplanationOrder = sess.D2ExplanationOrder,
                interactionCount = r.InteractionCount,
                recommendationAcceptedCount = r.RecommendationAcceptedCount,
                startedAt = r.StartedAt?.ToString("o"),
                userRating = r.UserRating
            };
        }).ToList();

        var surveys = surveysRaw.Select(sr =>
        {
            sessionMap.TryGetValue(sr.ExperimentSessionId, out var sess);
            return new
            {
                surveyId = sr.Id.ToString(),
                sessionId = sr.ExperimentSessionId.ToString(),
                participantCode = sr.ParticipantCode,
                roleCode = sess?.Role?.Code ?? string.Empty,
                conditionOrder = sess?.ConditionOrder ?? string.Empty,
                experimentPhase = sess?.ExperimentPhase ?? ExperimentPhases.Main,
                showExplanations = ResolveExportShowExplanationsForCondition(sr.EvaluatedCondition, sess?.ShowExplanations ?? true),
                evaluatedCondition = sr.EvaluatedCondition,
                sus1 = sr.Sus1,
                sus2 = sr.Sus2,
                sus3 = sr.Sus3,
                sus4 = sr.Sus4,
                sus5 = sr.Sus5,
                sus6 = sr.Sus6,
                sus7 = sr.Sus7,
                sus8 = sr.Sus8,
                sus9 = sr.Sus9,
                sus10 = sr.Sus10,
                susScore = sr.SusScore,
                nasaMentalDemand = sr.NasaMentalDemand,
                nasaPhysicalDemand = sr.NasaPhysicalDemand,
                nasaTemporalDemand = sr.NasaTemporalDemand,
                nasaPerformance = sr.NasaPerformance,
                nasaEffort = sr.NasaEffort,
                nasaFrustration = sr.NasaFrustration,
                nasaTlxScore = sr.NasaTlxScore,
                nasaScoringMethod = sr.NasaScoringMethod,
                trust1 = sr.Trust1,
                trust2 = sr.Trust2,
                trust3 = sr.Trust3,
                trust4 = sr.Trust4,
                trust5 = sr.Trust5,
                trustScore = sr.TrustScore,
                generalComment = sr.GeneralComment,
                submittedAt = sr.SubmittedAt.ToString("o"),
                sessionStatus = sess?.Status ?? string.Empty,
                d2ExplanationOrder = sess?.D2ExplanationOrder
            };
        }).ToList();

        // GAP-P0-06: ALWAYS enforce f.SessionId != null && sessionIds.Contains(f.SessionId.Value)
        // even when normPhase == null so out-of-experiment / excluded-session feedbacks never leak.
        var explanationFeedbackRows = sessionIds.Count == 0
            ? []
            : await _db.RecommendationFeedbacks
                .AsNoTracking()
                .Include(f => f.Recommendation)
                .ThenInclude(r => r.Widget)
                .Where(f => f.UsefulnessScore != null && f.TrustScore != null &&
                            f.SessionId != null && sessionIds.Contains(f.SessionId.Value))
                .OrderByDescending(f => f.EvaluatedAt ?? f.CreatedAt)
                .Select(f => new
                {
                    f.Id,
                    f.RecommendationId,
                    SessionId = f.SessionId!.Value,
                    WidgetCode = f.Recommendation.Widget != null ? f.Recommendation.Widget.Code : "W_UNKNOWN",
                    f.Recommendation.ModelName,
                    f.Recommendation.ModelVersion,
                    DashboardCondition = f.DashboardCondition ?? f.Recommendation.DashboardCondition,
                    UsefulnessScore = f.UsefulnessScore!.Value,
                    TrustScore = f.TrustScore!.Value,
                    f.Comment,
                    EvaluatedAt = f.EvaluatedAt ?? f.CreatedAt
                })
                .ToListAsync(ct);

        var explanationFeedbacks = explanationFeedbackRows.Select(f =>
        {
            sessionMap.TryGetValue(f.SessionId, out var sess);
            return new
            {
                feedbackId = f.Id.ToString(),
                recommendationId = f.RecommendationId.ToString(),
                sessionId = f.SessionId.ToString(),
                participantCode = sess?.ParticipantCode,
                experimentPhase = sess?.ExperimentPhase,
                dashboardCondition = f.DashboardCondition,
                widgetCode = f.WidgetCode,
                modelName = f.ModelName,
                modelVersion = f.ModelVersion,
                usefulnessScore = f.UsefulnessScore,
                trustScore = f.TrustScore,
                comment = f.Comment,
                evaluatedAt = f.EvaluatedAt.ToString("o")
            };
        }).ToList();

        if (string.Equals(format, "csv", StringComparison.OrdinalIgnoreCase))
        {
            var sb = new StringBuilder();
            var normDataset = (dataset ?? "results").Trim().ToLowerInvariant();

            if (normDataset == "surveys")
            {
                sb.AppendLine("SurveyId,SessionId,ParticipantCode,RoleCode,ConditionOrder,ExperimentPhase,ShowExplanations,EvaluatedCondition,Sus1,Sus2,Sus3,Sus4,Sus5,Sus6,Sus7,Sus8,Sus9,Sus10,SusScore,NasaMental,NasaPhysical,NasaTemporal,NasaPerformance,NasaEffort,NasaFrustration,NasaTlxScore,Trust1,Trust2,Trust3,Trust4,Trust5,TrustScore,GeneralComment,SubmittedAt,SessionStatus,D2ExplanationOrder");
                foreach (var s in surveys)
                {
                    sb.AppendLine(string.Join(",",
                        EscapeCsv(s.surveyId),
                        EscapeCsv(s.sessionId),
                        EscapeCsv(s.participantCode),
                        EscapeCsv(s.roleCode),
                        EscapeCsv(s.conditionOrder),
                        EscapeCsv(s.experimentPhase),
                        s.showExplanations,
                        EscapeCsv(s.evaluatedCondition),
                        s.sus1, s.sus2, s.sus3, s.sus4, s.sus5, s.sus6, s.sus7, s.sus8, s.sus9, s.sus10,
                        FormatCsvDouble(s.susScore),
                        s.nasaMentalDemand, s.nasaPhysicalDemand, s.nasaTemporalDemand, s.nasaPerformance, s.nasaEffort, s.nasaFrustration,
                        FormatCsvDouble(s.nasaTlxScore),
                        s.trust1, s.trust2, s.trust3, s.trust4, s.trust5,
                        FormatCsvDouble(s.trustScore),
                        EscapeCsv(s.generalComment),
                        EscapeCsv(s.submittedAt),
                        EscapeCsv(s.sessionStatus),
                        EscapeCsv(s.d2ExplanationOrder)));
                }
                var surveyBytes = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(sb.ToString())).ToArray();
                return File(surveyBytes, "text/csv; charset=utf-8", $"adaptive_experiment_surveys_{DateTime.UtcNow:yyyyMMdd_HHmmss}.csv");
            }

            if (normDataset == "feedbacks")
            {
                sb.AppendLine("FeedbackId,RecommendationId,SessionId,WidgetCode,ModelName,ModelVersion,UsefulnessScore,TrustScore,Comment,EvaluatedAt,ParticipantCode,ExperimentPhase,DashboardCondition");
                foreach (var f in explanationFeedbacks)
                {
                    sb.AppendLine(string.Join(",",
                        EscapeCsv(f.feedbackId),
                        EscapeCsv(f.recommendationId),
                        EscapeCsv(f.sessionId),
                        EscapeCsv(f.widgetCode),
                        EscapeCsv(f.modelName),
                        EscapeCsv(f.modelVersion),
                        f.usefulnessScore,
                        f.trustScore,
                        EscapeCsv(f.comment),
                        EscapeCsv(f.evaluatedAt),
                        EscapeCsv(f.participantCode),
                        EscapeCsv(f.experimentPhase),
                        EscapeCsv(f.dashboardCondition)));
                }
                var feedbackBytes = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(sb.ToString())).ToArray();
                return File(feedbackBytes, "text/csv; charset=utf-8", $"adaptive_explanation_feedbacks_{DateTime.UtcNow:yyyyMMdd_HHmmss}.csv");
            }

            // Phase 4.2B (Batch E) + Phase 4.3 Pre-Pilot Patch (GAP-P0-06):
            // Keep all 19 original columns intact first, followed by 9 scientific audit columns (UTF-8 BOM, Excel-safe, zero PII).
            sb.AppendLine("ResultId,SessionId,ParticipantCode,RoleCode,ConditionOrder,ExperimentPhase,ShowExplanations,Condition,ConditionSequenceIndex,TaskCode,DurationMs,DurationSeconds,ClickCount,IsCompleted,IsSuccessful,SusScore,NasaTlxScore,TrustScore,RecordedAt,SessionStatus,AlgorithmVersion,D2Stage,IsProfileFrozen,D2ExplanationOrder,InteractionCount,RecommendationAcceptedCount,StartedAt,UserRating");
            foreach (var item in rawResults)
            {
                sb.AppendLine(string.Join(",",
                    item.resultId,
                    item.sessionId,
                    EscapeCsv(item.participantCode),
                    EscapeCsv(item.roleCode),
                    EscapeCsv(item.conditionOrder),
                    EscapeCsv(item.experimentPhase),
                    item.showExplanations,
                    EscapeCsv(item.condition),
                    item.conditionSequenceIndex,
                    EscapeCsv(item.taskCode),
                    item.durationMs,
                    FormatCsvDouble(item.durationSeconds),
                    item.clickCount,
                    item.isCompleted,
                    item.isSuccessful,
                    FormatCsvDouble(item.susScore),
                    FormatCsvDouble(item.nasaTlxScore),
                    FormatCsvDouble(item.trustScore),
                    EscapeCsv(item.recordedAt),
                    EscapeCsv(item.sessionStatus),
                    EscapeCsv(item.algorithmVersion),
                    EscapeCsv(item.d2Stage),
                    item.isProfileFrozen,
                    EscapeCsv(item.d2ExplanationOrder),
                    item.interactionCount,
                    item.recommendationAcceptedCount,
                    EscapeCsv(item.startedAt),
                    FormatCsvInt(item.userRating)));
            }
            var resultBytes = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(sb.ToString())).ToArray();
            return File(resultBytes, "text/csv; charset=utf-8", $"adaptive_experiment_metrics_{DateTime.UtcNow:yyyyMMdd_HHmmss}.csv");
        }

        // Real DB-backed M10 summary aggregations scoped strictly to included sessionIds.
        // Phase 4.3B (Batch B9, G-1/ESC-09) + Phase 4.3 Pre-Pilot Patch (GAP-P0-06):
        // Out-of-experiment rows (ExperimentSessionId == null) AND excluded sessions are NEVER mixed in.
        var recommendations = sessionIds.Count == 0
            ? []
            : await _db.Recommendations.AsNoTracking()
                .Where(r => r.ExperimentSessionId != null && sessionIds.Contains(r.ExperimentSessionId.Value))
                .Select(r => new { r.ModelVersion, r.ModelName, r.Status, r.Score })
                .ToListAsync(ct);

        int acceptedRecs = recommendations.Count(r => r.Status == RecommendationStatuses.Accepted);
        int rejectedRecs = recommendations.Count(r => r.Status == RecommendationStatuses.Rejected);
        int decidedRecs = acceptedRecs + rejectedRecs;

        var recByAlgorithm = recommendations
            .GroupBy(r => r.ModelVersion)
            .Select(g =>
            {
                int acc = g.Count(x => x.Status == RecommendationStatuses.Accepted);
                int rej = g.Count(x => x.Status == RecommendationStatuses.Rejected);
                return new
                {
                    algorithmVersion = g.Key,
                    modelName = g.First().ModelName,
                    totalCount = g.Count(),
                    acceptedCount = acc,
                    rejectedCount = rej,
                    decisionAcceptanceRatePercent = (acc + rej) > 0 ? Math.Round(acc * 100.0 / (acc + rej), 1) : (double?)null,
                    avgScore = Math.Round(g.Average(x => x.Score), 4)
                };
            })
            .OrderByDescending(x => x.totalCount)
            .ToList();

        // GAP-P1-06: Separate meta-UI / widget-less auto-VIEW events from behavioral interactionStats.
        var rawInteractions = sessionIds.Count == 0
            ? []
            : await _db.UserInteractions.AsNoTracking()
                .Where(i => i.ExperimentSessionId != null && sessionIds.Contains(i.ExperimentSessionId.Value))
                .Select(i => new
                {
                    i.ActionType,
                    i.WidgetId,
                    WidgetCode = i.Widget != null ? i.Widget.Code : null,
                    WidgetName = i.Widget != null ? i.Widget.Name : null,
                    i.Metadata
                })
                .ToListAsync(ct);

        var nonMetaInteractions = rawInteractions
            .Where(i => i.WidgetId != null && !InteractionsController.IsMetaUiAction(i.Metadata))
            .ToList();

        int totalRawInteractions = rawInteractions.Count;
        int totalInteractions = nonMetaInteractions.Count;
        int metaEventsCount = totalRawInteractions - totalInteractions;

        var interactionsByAction = nonMetaInteractions
            .GroupBy(i => i.ActionType)
            .Select(g => new { actionType = g.Key, count = g.Count() })
            .OrderByDescending(x => x.count)
            .ToList();

        var topWidgetInteractions = nonMetaInteractions
            .Where(i => i.WidgetCode != null)
            .GroupBy(i => new { Code = i.WidgetCode!, Name = i.WidgetName ?? string.Empty })
            .Select(g => new { widgetCode = g.Key.Code, widgetName = g.Key.Name, count = g.Count() })
            .OrderByDescending(x => x.count)
            .Take(10)
            .ToList();

        var byCondition = ExperimentConditions.AllValid.Select(cond =>
        {
            var condResults = rawResults.Where(r => r.condition == cond).ToList();
            var condSurveys = surveys.Where(s => s.evaluatedCondition == cond).ToList();
            return new
            {
                condition = cond,
                taskResultCount = condResults.Count,
                completedCount = condResults.Count(r => r.isCompleted),
                successRatePercent = condResults.Count > 0 ? Math.Round(condResults.Count(r => r.isSuccessful) * 100.0 / condResults.Count, 1) : (double?)null,
                avgDurationMs = condResults.Count > 0 ? Math.Round(condResults.Average(r => (double)r.durationMs), 1) : (double?)null,
                avgClickCount = condResults.Count > 0 ? Math.Round(condResults.Average(r => (double)r.clickCount), 2) : (double?)null,
                surveyCount = condSurveys.Count,
                avgSusScore = condSurveys.Count > 0 ? Math.Round(condSurveys.Average(s => s.susScore), 2) : (double?)null,
                avgNasaTlxScore = condSurveys.Count > 0 ? Math.Round(condSurveys.Average(s => s.nasaTlxScore), 2) : (double?)null,
                avgTrustScore = condSurveys.Count > 0 ? Math.Round(condSurveys.Average(s => s.trustScore), 2) : (double?)null
            };
        }).ToList();

        int completedSessions = sessions.Count(s => s.Status == ExperimentSessionStatuses.Completed);

        return Ok(new
        {
            appliedPhaseFilter = normPhase ?? "ALL",
            appliedFilters = new
            {
                phase = normPhase ?? "ALL",
                includeIncomplete,
                includeAborted,
                includeAdmin,
                includeDemo
            },
            excludedSessionsSummary = new
            {
                totalRawSessions = allPhaseSessions.Count,
                includedSessions = sessions.Count,
                excludedTotalCount = allPhaseSessions.Count - sessions.Count,
                excludedIncompleteCount,
                excludedAbortedCount,
                excludedAdminCount,
                excludedDemoCount
            },
            totalRecords = rawResults.Count,
            results = rawResults,
            totalSurveys = surveys.Count,
            surveys,
            totalExplanationFeedbacks = explanationFeedbacks.Count,
            explanationFeedbacks,
            summary = new
            {
                totalParticipants = sessions.Select(s => s.ParticipantCode).Distinct().Count(),
                totalSessions = sessions.Count,
                completedSessions,
                completionRatePercent = sessions.Count > 0 ? Math.Round(completedSessions * 100.0 / sessions.Count, 1) : 0.0,
                pilotSessions = sessions.Count(s => s.ExperimentPhase == ExperimentPhases.Pilot),
                mainSessions = sessions.Count(s => s.ExperimentPhase == ExperimentPhases.Main),
                explanationEnabledSessions = sessions.Count(s => s.ShowExplanations),
                explanationDisabledSessions = sessions.Count(s => !s.ShowExplanations),
                byCondition,
                recommendationStats = new
                {
                    totalRecommendations = recommendations.Count,
                    acceptedCount = acceptedRecs,
                    rejectedCount = rejectedRecs,
                    decisionAcceptanceRatePercent = decidedRecs > 0 ? Math.Round(acceptedRecs * 100.0 / decidedRecs, 1) : (double?)null,
                    byAlgorithm = recByAlgorithm
                },
                interactionStats = new
                {
                    totalEvents = totalInteractions,
                    metaEventsCount,
                    totalRawEvents = totalRawInteractions,
                    byActionType = interactionsByAction,
                    topWidgets = topWidgetInteractions
                }
            }
        });
    }
}
