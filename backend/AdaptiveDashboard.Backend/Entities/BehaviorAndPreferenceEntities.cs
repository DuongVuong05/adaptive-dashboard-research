namespace AdaptiveDashboard.Backend.Entities;

/// <summary>
/// Stores chronological user interaction events feeding the role-aware Hybrid Weighted Ranking (A3).
/// (Sequence models such as SASRec / Role-aware SASRec are future research directions, NOT implemented.)
/// Distinguishes OccurredAt (actual event time), ReceivedAt (backend ingest time),
/// ClientSequence (in-session event counter), and SequenceNumber (DB identity tie-breaker).
/// </summary>
public class UserInteraction
{
    public Guid Id { get; set; } = Guid.NewGuid();

    /// <summary>
    /// Auto-incrementing database sequence number for deterministic tie-breaking.
    /// </summary>
    public long SequenceNumber { get; set; }

    public Guid UserId { get; set; }
    public Guid RoleId { get; set; }
    public Guid? WidgetId { get; set; }
    public Guid? ExperimentSessionId { get; set; }
    public Guid? ExperimentTaskId { get; set; }
    public string? DashboardCondition { get; set; }
    public string ActionType { get; set; } = Models.InteractionActionTypes.View;
    public Guid SessionId { get; set; }
    public string DashboardMode { get; set; } = Models.DashboardModes.D2RoleAndBehavior;
    public int? DwellTimeMs { get; set; }

    /// <summary>
    /// Optional client-side monotonic counter within a SessionId to preserve exact client causal order.
    /// </summary>
    public int? ClientSequence { get; set; }

    /// <summary>
    /// True only if the user had ResearchConsent = true at the time of the event.
    /// Only events with IsResearchEligible = true are exported for research data analysis
    /// (anonymized sequence extraction; deep-learning models are not implemented).
    /// </summary>
    public bool IsResearchEligible { get; set; } = false;

    /// <summary>
    /// JSONB non-sensitive contextual metadata.
    /// </summary>
    public string Metadata { get; set; } = "{}";

    /// <summary>
    /// UTC timestamp when the interaction actually occurred on the client/UI.
    /// </summary>
    public DateTimeOffset OccurredAt { get; set; } = DateTimeOffset.UtcNow;

    /// <summary>
    /// UTC timestamp when the backend received and persisted the event.
    /// </summary>
    public DateTimeOffset ReceivedAt { get; set; } = DateTimeOffset.UtcNow;

    public ApplicationUser User { get; set; } = null!;
    public ApplicationRole Role { get; set; } = null!;
    public Widget? Widget { get; set; }
    public ExperimentSession? ExperimentSession { get; set; }
    public ExperimentTask? ExperimentTask { get; set; }
}

/// <summary>
/// Single Source of Truth (SSoT) for computed user-role-widget preference scores.
/// Does NOT duplicate layout state (IsPinned/IsHidden) to avoid conflict with DashboardLayoutItems.
/// </summary>
public class UserPreference
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid UserId { get; set; }
    public Guid RoleId { get; set; }
    public Guid WidgetId { get; set; }

    /// <summary>
    /// Aggregated implicit score from meaningful interactions (not assuming every short VIEW is positive).
    /// </summary>
    public double ImplicitScore { get; set; } = 0.0;

    /// <summary>
    /// Nullable explicit score. Null means no explicit feedback given yet (never treated as negative).
    /// </summary>
    public double? ExplicitScore { get; set; }

    /// <summary>
    /// Combined preference score used for personalized ranking.
    /// </summary>
    public double PreferenceScore { get; set; } = 0.0;
    public int ViewCount { get; set; } = 0;
    public int MeaningfulInteractionCount { get; set; } = 0;
    public DateTimeOffset? LastInteractedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;

    public ApplicationUser User { get; set; } = null!;
    public ApplicationRole Role { get; set; } = null!;
    public Widget Widget { get; set; } = null!;
}

/// <summary>
/// Stores explicit user feedback (LIKE, DISLIKE, RATING, RESET) on widgets.
/// </summary>
public class WidgetFeedback
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid UserId { get; set; }
    public Guid RoleId { get; set; }
    public Guid WidgetId { get; set; }
    public string FeedbackType { get; set; } = Models.WidgetFeedbackTypes.Like;
    public int? RatingValue { get; set; }
    public string? Comment { get; set; }
    public Guid? SessionId { get; set; }
    public string? DashboardCondition { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    public ApplicationUser User { get; set; } = null!;
    public ApplicationRole Role { get; set; } = null!;
    public Widget Widget { get; set; } = null!;
}
