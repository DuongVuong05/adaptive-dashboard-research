using Microsoft.AspNetCore.Identity;

namespace AdaptiveDashboard.Backend.Entities;

public class ApplicationRole : IdentityRole<Guid>
{
    public string Code { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public bool IsSystemRole { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    public ICollection<ApplicationUserRole> UserRoles { get; set; } = new List<ApplicationUserRole>();
    public ICollection<WidgetRolePermission> WidgetPermissions { get; set; } = new List<WidgetRolePermission>();
}

public class ApplicationUserRole : IdentityUserRole<Guid>
{
    public DateTimeOffset AssignedAt { get; set; } = DateTimeOffset.UtcNow;

    public ApplicationUser User { get; set; } = null!;
    public ApplicationRole Role { get; set; } = null!;
}

public class ApplicationUser : IdentityUser<Guid>
{
    public string FullName { get; set; } = string.Empty;
    public string Department { get; set; } = string.Empty;
    public Guid? ActiveRoleId { get; set; }
    public string PreferredDashboardMode { get; set; } = Models.DashboardModes.D2RoleAndBehavior;
    public string? AnonymizedSubjectCode { get; set; }

    /// <summary>
    /// Opt-in consent for research behavior collection. Defaults to FALSE.
    /// </summary>
    public bool ResearchConsent { get; set; } = false;
    public DateTimeOffset? ResearchConsentAt { get; set; }
    public bool IsActive { get; set; } = true;
    public string AccountStatus { get; set; } = Models.AccountStatuses.Active;
    public bool IsDemoAccount { get; set; } = false;
    public DateTimeOffset? InvitedAt { get; set; }
    public DateTimeOffset? ActivatedAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;

    public ApplicationRole? ActiveRole { get; set; }
    public ICollection<ApplicationUserRole> UserRoles { get; set; } = new List<ApplicationUserRole>();
    public ICollection<UserInteraction> Interactions { get; set; } = new List<UserInteraction>();
    public ICollection<UserPreference> Preferences { get; set; } = new List<UserPreference>();
    public ICollection<WidgetFeedback> WidgetFeedbacks { get; set; } = new List<WidgetFeedback>();
    public ICollection<DashboardLayout> Layouts { get; set; } = new List<DashboardLayout>();
    public ICollection<Recommendation> Recommendations { get; set; } = new List<Recommendation>();
    public ICollection<LoginOtpChallenge> LoginOtpChallenges { get; set; } = new List<LoginOtpChallenge>();
    public ICollection<AccountInvitation> AccountInvitations { get; set; } = new List<AccountInvitation>();
    public ICollection<PasswordResetToken> PasswordResetTokens { get; set; } = new List<PasswordResetToken>();
    public Student? StudentProfile { get; set; }
    public ExperimentSubjectMapping? ExperimentSubjectMapping { get; set; }
}
