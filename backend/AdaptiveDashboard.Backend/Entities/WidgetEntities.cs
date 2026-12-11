namespace AdaptiveDashboard.Backend.Entities;

public class Widget
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public int DefaultPriority { get; set; } = 1;
    public string DefaultSize { get; set; } = "4x2";
    public int DefaultWidth { get; set; } = 4;
    public int DefaultHeight { get; set; } = 2;

    /// <summary>
    /// JSONB configuration for widget rendering and data endpoints.
    /// </summary>
    public string Configuration { get; set; } = "{}";
    public string Status { get; set; } = Models.WidgetStatuses.Active;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;

    public ICollection<WidgetRolePermission> RolePermissions { get; set; } = new List<WidgetRolePermission>();
    public ICollection<UserInteraction> Interactions { get; set; } = new List<UserInteraction>();
    public ICollection<UserPreference> UserPreferences { get; set; } = new List<UserPreference>();
    public ICollection<WidgetFeedback> Feedbacks { get; set; } = new List<WidgetFeedback>();
    public ICollection<DashboardLayoutItem> LayoutItems { get; set; } = new List<DashboardLayoutItem>();
    public ICollection<Recommendation> Recommendations { get; set; } = new List<Recommendation>();
}

/// <summary>
/// Single Source of Truth (SSoT) for role-based widget access, default role layout (D1),
/// and mandatory widget enforcement (IsMandatoryForRole).
/// </summary>
public class WidgetRolePermission
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid WidgetId { get; set; }
    public Guid RoleId { get; set; }
    public bool IsAllowed { get; set; } = true;
    public bool IsDefaultForRole { get; set; } = false;

    /// <summary>
    /// Single Source of Truth for mandatory widgets per role.
    /// Mandatory widgets cannot be hidden or automatically removed.
    /// </summary>
    public bool IsMandatoryForRole { get; set; } = false;
    public int RolePriorityOrder { get; set; } = 1;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    public Widget Widget { get; set; } = null!;
    public ApplicationRole Role { get; set; } = null!;
}
