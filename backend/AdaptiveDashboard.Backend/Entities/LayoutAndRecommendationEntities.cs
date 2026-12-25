namespace AdaptiveDashboard.Backend.Entities;

/// <summary>
/// Represents a versioned dashboard layout for a specific user, role, and dashboard mode (D0, D1, D2).
/// Supports version history and rollback via ParentLayoutId.
/// </summary>
public class DashboardLayout
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid UserId { get; set; }
    public Guid RoleId { get; set; }
    public string DashboardMode { get; set; } = Models.DashboardModes.D2RoleAndBehavior;
    public int VersionNumber { get; set; } = 1;
    public string LayoutName { get; set; } = "Default Layout";
    public bool IsActive { get; set; } = true;
    public string TriggerSource { get; set; } = Models.LayoutTriggerSources.SystemDefault;
    public Guid? ParentLayoutId { get; set; }
    public int GridColumns { get; set; } = 12;
    public string Metadata { get; set; } = "{}";
    public Guid? ExperimentSessionId { get; set; }
    public string? DashboardCondition { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    public ApplicationUser User { get; set; } = null!;
    public ApplicationRole Role { get; set; } = null!;
    public DashboardLayout? ParentLayout { get; set; }
    public ExperimentSession? ExperimentSession { get; set; }
    public ICollection<DashboardLayout> ChildLayouts { get; set; } = new List<DashboardLayout>();
    public ICollection<DashboardLayoutItem> Items { get; set; } = new List<DashboardLayoutItem>();
}

/// <summary>
/// Single Source of Truth (SSoT) for widget placement, visibility (IsVisible), and pinning (IsPinned)
/// within a specific layout version.
/// Mandatory widget status is NOT duplicated here; it is enforced from WidgetRolePermissions.IsMandatoryForRole.
/// </summary>
public class DashboardLayoutItem
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid LayoutId { get; set; }
    public Guid WidgetId { get; set; }
    public int PositionX { get; set; }
    public int PositionY { get; set; }
    public int Width { get; set; } = 4;
    public int Height { get; set; } = 2;
    public int DisplayOrder { get; set; } = 1;
    public bool IsVisible { get; set; } = true;
    public bool IsPinned { get; set; } = false;
    public string CustomSettings { get; set; } = "{}";

    public DashboardLayout Layout { get; set; } = null!;
    public Widget Widget { get; set; } = null!;
}

/// <summary>
/// Stores model predictions separately from user preferences.
/// Active models: PopularityBased, RoleBased, HybridWeightedRanking, RecencyAwareRanking
/// (legacy historical identifiers GRU4Rec, SASRec, RoleAwareSASRec remain readable in DB constraints).
/// </summary>
public class Recommendation
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid BatchId { get; set; }
    public Guid UserId { get; set; }
    public Guid RoleId { get; set; }
    public Guid WidgetId { get; set; }
    public Guid? ExperimentSessionId { get; set; }
    public string? DashboardCondition { get; set; }
    public double Score { get; set; }
    public int Rank { get; set; }
    public string ModelName { get; set; } = Models.RecommendationModels.HybridWeightedRanking;
    public string ModelVersion { get; set; } = "v1.0.0";
    public string? RecommendationReason { get; set; }
    public string Status { get; set; } = Models.RecommendationStatuses.Pending;
    public string ContextMetadata { get; set; } = "{}";
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? RespondedAt { get; set; }

    public ApplicationUser User { get; set; } = null!;
    public ApplicationRole Role { get; set; } = null!;
    public Widget Widget { get; set; } = null!;
    public ExperimentSession? ExperimentSession { get; set; }
    public RecommendationFeedback? Feedback { get; set; }
}

public class RecommendationFeedback
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid RecommendationId { get; set; }
    public Guid UserId { get; set; }
    public Guid? SessionId { get; set; }
    public string? DashboardCondition { get; set; }
    public string FeedbackAction { get; set; } = Models.RecommendationFeedbackActions.Accepted;
    public int? UsefulnessScore { get; set; }
    public int? TrustScore { get; set; }
    public string? Comment { get; set; }
    public string? RejectionReason { get; set; }
    public int? InteractionLatencyMs { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? EvaluatedAt { get; set; }

    public Recommendation Recommendation { get; set; } = null!;
    public ApplicationUser User { get; set; } = null!;
    public ExperimentSession? Session { get; set; }
}

/// <summary>
/// Phase 4.4 (QD-3 Patch 6 FIX-08/09/11/20): Append-only authoritative decision event log
/// for ACCEPT, REJECT, and UNDO actions on Recommendations.
/// </summary>
public class DecisionEventHistory
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid EventId { get; set; }
    public Guid? ExperimentSessionId { get; set; }
    public string? DashboardCondition { get; set; }
    public Guid CanonicalBatchId { get; set; }
    public Guid RecommendationId { get; set; }
    public string WidgetCode { get; set; } = string.Empty;
    public string EventType { get; set; } = string.Empty; // ACCEPT | REJECT | UNDO
    public int EventSequence { get; set; }
    public Guid ActorUserId { get; set; }
    public string ClientSemanticHash { get; set; } = string.Empty;
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;

    public Recommendation Recommendation { get; set; } = null!;
    public ExperimentSession? ExperimentSession { get; set; }
    public ApplicationUser ActorUser { get; set; } = null!;
}

/// <summary>
/// Phase 4.4 (QD-3 Patch 6 FIX-04/05/06/15): 10-field impression telemetry event emitted when a
/// recommendation card satisfies VisibilityRatio >= 0.50 and VisibleDurationMs >= 1000 ms.
/// </summary>
public class RecommendationImpressionEvent
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid EventId { get; set; }
    public Guid ExperimentSessionId { get; set; }
    public string DashboardCondition { get; set; } = string.Empty; // D2_OFF | D2_ON
    public Guid CanonicalBatchId { get; set; }
    public Guid RecommendationId { get; set; }
    public string WidgetCode { get; set; } = string.Empty;
    public int Rank { get; set; }
    public double VisibilityRatio { get; set; }
    public int VisibleDurationMs { get; set; }
    public bool IsResearchEligible { get; set; } = true;
    public DateTimeOffset OccurredAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset ReceivedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public Guid UserId { get; set; }

    public ExperimentSession ExperimentSession { get; set; } = null!;
    public Recommendation Recommendation { get; set; } = null!;
    public ApplicationUser User { get; set; } = null!;
}
