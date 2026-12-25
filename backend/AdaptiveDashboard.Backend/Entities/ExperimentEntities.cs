namespace AdaptiveDashboard.Backend.Entities;

/// <summary>
/// Restricted identity mapping table separating real user accounts from anonymized experiment participant codes.
/// ExperimentSessions references ParticipantCode without a direct UserId foreign key so research exports remain de-identified.
/// </summary>
public class ExperimentSubjectMapping
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string ParticipantCode { get; set; } = string.Empty;
    public Guid UserId { get; set; }
    public bool ConsentVerified { get; set; } = true;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    public ApplicationUser User { get; set; } = null!;
    public ICollection<ExperimentSession> ExperimentSessions { get; set; } = new List<ExperimentSession>();
}

/// <summary>
/// De-identified experiment session for evaluating D0, D1, and D2 conditions.
/// Does NOT store UserId directly.
/// </summary>
public class ExperimentSession
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string ParticipantCode { get; set; } = string.Empty;
    public Guid RoleId { get; set; }
    public string ConditionOrder { get; set; } = "D0->D1->D2";
    public string CurrentCondition { get; set; } = Models.DashboardModes.D0Fixed;
    public string ExperimentPhase { get; set; } = Models.ExperimentPhases.Main;
    public bool ShowExplanations { get; set; } = true;
    public string ModelEvaluated { get; set; } = Models.RecommendationModels.HybridWeightedRanking;
    public string AlgorithmVersion { get; set; } = "A3-HYBRID_WEIGHTED";
    public string D2Stage { get; set; } = Models.ExperimentD2Stages.Learning;
    // Phase 4.3B (Batch B2, ESC-04/M-5): server timestamp when the session entered its first D2
    // condition (LEARNING phase start). Nullable — legacy rows have NULL until they enter D2.
    public DateTimeOffset? D2LearningStartedAt { get; set; }
    public bool IsProfileFrozen { get; set; } = false;
    public DateTimeOffset? ProfileFrozenAt { get; set; }
    public string? D2ExplanationOrder { get; set; }
    public string WeightsVersion { get; set; } = "QD2-W_BASE-v1.0";
    public string? FrozenProfileSnapshotJson { get; set; }
    public string Status { get; set; } = Models.ExperimentSessionStatuses.InProgress;
    public double? SatisfactionScore { get; set; }
    public double? SusScore { get; set; }
    public double? NasaTlxScore { get; set; }
    public double? TrustScore { get; set; }
    public string? FeedbackNotes { get; set; }
    public DateTimeOffset StartedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? CompletedAt { get; set; }

    public ApplicationRole Role { get; set; } = null!;
    public ICollection<ExperimentResult> Results { get; set; } = new List<ExperimentResult>();
    public ICollection<ExperimentSurveyResponse> SurveyResponses { get; set; } = new List<ExperimentSurveyResponse>();
}

/// <summary>
/// P7.2 Post-Experiment Survey Response storing raw item answers and computed composite scores
/// for SUS (10 items, 0..100), NASA-TLX (6 dimensions, Raw NASA-TLX 0..100), and Trust Score (5 items, 1..5).
/// </summary>
public class ExperimentSurveyResponse
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ExperimentSessionId { get; set; }
    public Guid UserId { get; set; }
    public string ParticipantCode { get; set; } = string.Empty;
    public string EvaluatedCondition { get; set; } = Models.DashboardModes.D2RoleAndBehavior;

    // A. Standard 10-item System Usability Scale (SUS, Likert 1..5)
    public int Sus1 { get; set; }
    public int Sus2 { get; set; }
    public int Sus3 { get; set; }
    public int Sus4 { get; set; }
    public int Sus5 { get; set; }
    public int Sus6 { get; set; }
    public int Sus7 { get; set; }
    public int Sus8 { get; set; }
    public int Sus9 { get; set; }
    public int Sus10 { get; set; }
    public double SusScore { get; set; }

    // B. Standard 6-dimension NASA-TLX (0..100 scale, Raw NASA-TLX unweighted mean)
    public int NasaMentalDemand { get; set; }
    public int NasaPhysicalDemand { get; set; }
    public int NasaTemporalDemand { get; set; }
    public int NasaPerformance { get; set; }
    public int NasaEffort { get; set; }
    public int NasaFrustration { get; set; }
    public string NasaScoringMethod { get; set; } = "RAW_NASA_TLX_MEAN_0_100";
    public double NasaTlxScore { get; set; }

    // C. Trust in Recommendation & Explanation Scale (5 items, Likert 1..5)
    public int Trust1 { get; set; }
    public int Trust2 { get; set; }
    public int Trust3 { get; set; }
    public int Trust4 { get; set; }
    public int Trust5 { get; set; }
    public double TrustScore { get; set; }

    public string RawAnswersJson { get; set; } = "{}";
    public string? GeneralComment { get; set; }
    public DateTimeOffset SubmittedAt { get; set; } = DateTimeOffset.UtcNow;

    public ExperimentSession ExperimentSession { get; set; } = null!;
    public ApplicationUser User { get; set; } = null!;
}

public class ExperimentTask
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string TaskCode { get; set; } = string.Empty;
    public Guid RoleId { get; set; }
    public Guid? TargetWidgetId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Instruction { get; set; } = string.Empty;
    public int ExpectedDurationSeconds { get; set; } = 60;
    public string DifficultyLevel { get; set; } = Models.TaskDifficultyLevels.Medium;
    public string AnswerValidationType { get; set; } = Models.TaskAnswerValidationTypes.None;
    public string? CorrectAnswer { get; set; }
    public double? AnswerTolerance { get; set; }
    public string? AnswerOptionsJson { get; set; }
    public string? ValidationEvaluatorKey { get; set; }
    public string? ConditionVariantsJson { get; set; }
    public bool IsActive { get; set; } = true;

    public ApplicationRole Role { get; set; } = null!;
    public Widget? TargetWidget { get; set; }
    public ICollection<ExperimentResult> Results { get; set; } = new List<ExperimentResult>();
}

public class ExperimentResult
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ExperimentSessionId { get; set; }
    public Guid ExperimentTaskId { get; set; }
    public string DashboardCondition { get; set; } = Models.DashboardModes.D0Fixed;
    public int ConditionSequenceIndex { get; set; } = 1;
    public int DurationMs { get; set; }
    public bool IsCompleted { get; set; }
    public bool IsSuccessful { get; set; }
    public string? SubmittedAnswer { get; set; }
    public string? ExpectedAnswerSnapshot { get; set; }
    public DateTimeOffset? StartedAt { get; set; }
    public int ClickCount { get; set; }
    public int InteractionCount { get; set; }
    public int RecommendationAcceptedCount { get; set; }
    public int? UserRating { get; set; }
    public DateTimeOffset RecordedAt { get; set; } = DateTimeOffset.UtcNow;

    public ExperimentSession ExperimentSession { get; set; } = null!;
    public ExperimentTask ExperimentTask { get; set; } = null!;
}
