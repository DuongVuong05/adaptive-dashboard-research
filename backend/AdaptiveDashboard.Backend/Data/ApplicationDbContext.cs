using AdaptiveDashboard.Backend.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace AdaptiveDashboard.Backend.Data;

public class ApplicationDbContext : IdentityDbContext<
    ApplicationUser,
    ApplicationRole,
    Guid,
    IdentityUserClaim<Guid>,
    ApplicationUserRole,
    IdentityUserLogin<Guid>,
    IdentityRoleClaim<Guid>,
    IdentityUserToken<Guid>>
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
        : base(options)
    {
    }

    public DbSet<Widget> Widgets => Set<Widget>();
    public DbSet<WidgetRolePermission> WidgetRolePermissions => Set<WidgetRolePermission>();
    public DbSet<UserInteraction> UserInteractions => Set<UserInteraction>();
    public DbSet<UserPreference> UserPreferences => Set<UserPreference>();
    public DbSet<WidgetFeedback> WidgetFeedbacks => Set<WidgetFeedback>();
    public DbSet<DashboardLayout> DashboardLayouts => Set<DashboardLayout>();
    public DbSet<DashboardLayoutItem> DashboardLayoutItems => Set<DashboardLayoutItem>();
    public DbSet<Recommendation> Recommendations => Set<Recommendation>();
    public DbSet<RecommendationFeedback> RecommendationFeedbacks => Set<RecommendationFeedback>();
    public DbSet<DecisionEventHistory> DecisionEventHistory => Set<DecisionEventHistory>();
    public DbSet<RecommendationImpressionEvent> RecommendationImpressionEvents => Set<RecommendationImpressionEvent>();
    public DbSet<ExperimentSubjectMapping> ExperimentSubjectMappings => Set<ExperimentSubjectMapping>();
    public DbSet<ExperimentSession> ExperimentSessions => Set<ExperimentSession>();
    public DbSet<ExperimentSurveyResponse> ExperimentSurveyResponses => Set<ExperimentSurveyResponse>();
    public DbSet<ExperimentTask> ExperimentTasks => Set<ExperimentTask>();
    public DbSet<ExperimentResult> ExperimentResults => Set<ExperimentResult>();
    public DbSet<AcademicClass> AcademicClasses => Set<AcademicClass>();
    public DbSet<Student> Students => Set<Student>();
    public DbSet<Course> Courses => Set<Course>();
    public DbSet<Enrollment> Enrollments => Set<Enrollment>();
    public DbSet<Assignment> Assignments => Set<Assignment>();
    public DbSet<Grade> Grades => Set<Grade>();
    public DbSet<TeachingSchedule> TeachingSchedules => Set<TeachingSchedule>();
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<LoginOtpChallenge> LoginOtpChallenges => Set<LoginOtpChallenge>();
    public DbSet<AccountInvitation> AccountInvitations => Set<AccountInvitation>();
    public DbSet<PasswordResetToken> PasswordResetTokens => Set<PasswordResetToken>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        ConfigureIdentity(builder);
        ConfigureWidgets(builder);
        ConfigureBehaviorAndPreferences(builder);
        ConfigureLayoutsAndRecommendations(builder);
        ConfigureExperiments(builder);
        ConfigureAcademicDemo(builder);
        ConfigureAccountAndSecurity(builder);
    }

    private static void ConfigureIdentity(ModelBuilder builder)
    {
        builder.Entity<ApplicationRole>(entity =>
        {
            entity.Property(r => r.Name).HasMaxLength(50).IsRequired();
            entity.Property(r => r.NormalizedName).HasMaxLength(50);
            entity.Property(r => r.Code).HasMaxLength(30).IsRequired();
            entity.Property(r => r.Description).HasMaxLength(500);
            entity.Property(r => r.IsSystemRole).HasDefaultValue(false);

            entity.HasIndex(r => r.Code).IsUnique();
            entity.HasIndex(r => r.Name).IsUnique();

            entity.ToTable(t =>
            {
                t.HasCheckConstraint(
                    "CK_AspNetRoles_Code",
                    "\"Code\" IN ('ADMIN', 'LEADERSHIP', 'LECTURER', 'STUDENT')");
            });
        });

        builder.Entity<ApplicationUser>(entity =>
        {
            entity.Property(u => u.UserName).HasMaxLength(100).IsRequired();
            entity.Property(u => u.Email).HasMaxLength(256).IsRequired();
            entity.Property(u => u.FullName).HasMaxLength(150).IsRequired();
            entity.Property(u => u.Department).HasMaxLength(150);
            entity.Property(u => u.PreferredDashboardMode).HasMaxLength(10).HasDefaultValue("D2").IsRequired();
            entity.Property(u => u.AnonymizedSubjectCode).HasMaxLength(50);
            entity.Property(u => u.ResearchConsent).HasDefaultValue(false).IsRequired();
            entity.Property(u => u.IsActive).HasDefaultValue(true).IsRequired();
            entity.Property(u => u.AccountStatus).HasMaxLength(32).HasDefaultValue(Models.AccountStatuses.Active).IsRequired();
            entity.Property(u => u.IsDemoAccount).HasDefaultValue(false).IsRequired();

            entity.HasIndex(u => u.UserName).IsUnique();
            entity.HasIndex(u => u.Email).IsUnique();
            entity.HasIndex(u => u.AnonymizedSubjectCode).IsUnique();

            entity.HasOne(u => u.ActiveRole)
                .WithMany()
                .HasForeignKey(u => u.ActiveRoleId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.ToTable(t =>
            {
                t.HasCheckConstraint(
                    "CK_AspNetUsers_PreferredDashboardMode",
                    "\"PreferredDashboardMode\" IN ('D0', 'D1', 'D2')");
            });
        });

        builder.Entity<ApplicationUserRole>(entity =>
        {
            entity.HasKey(ur => new { ur.UserId, ur.RoleId });

            entity.HasOne(ur => ur.User)
                .WithMany(u => u.UserRoles)
                .HasForeignKey(ur => ur.UserId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(ur => ur.Role)
                .WithMany(r => r.UserRoles)
                .HasForeignKey(ur => ur.RoleId)
                .OnDelete(DeleteBehavior.Restrict);
        });
    }

    private static void ConfigureWidgets(ModelBuilder builder)
    {
        builder.Entity<Widget>(entity =>
        {
            entity.ToTable("Widgets", t =>
            {
                t.HasCheckConstraint("CK_Widgets_DefaultPriority", "\"DefaultPriority\" >= 1");
                t.HasCheckConstraint("CK_Widgets_DefaultWidth", "\"DefaultWidth\" BETWEEN 1 AND 12");
                t.HasCheckConstraint("CK_Widgets_DefaultHeight", "\"DefaultHeight\" BETWEEN 1 AND 12");
                t.HasCheckConstraint("CK_Widgets_Status", "\"Status\" IN ('ACTIVE', 'INACTIVE', 'DEPRECATED')");
            });

            entity.HasKey(w => w.Id);
            entity.Property(w => w.Code).HasMaxLength(50).IsRequired();
            entity.Property(w => w.Name).HasMaxLength(150).IsRequired();
            entity.Property(w => w.Category).HasMaxLength(50).IsRequired();
            entity.Property(w => w.DefaultSize).HasMaxLength(20).IsRequired();
            entity.Property(w => w.Status).HasMaxLength(20).HasDefaultValue("ACTIVE").IsRequired();
            entity.Property(w => w.Configuration).HasColumnType("jsonb").HasDefaultValueSql("'{}'::jsonb").IsRequired();

            entity.HasIndex(w => w.Code).IsUnique();
            entity.HasIndex(w => new { w.Category, w.Status });
        });

        builder.Entity<WidgetRolePermission>(entity =>
        {
            entity.ToTable("WidgetRolePermissions", t =>
            {
                t.HasCheckConstraint("CK_WidgetRolePermissions_RolePriorityOrder", "\"RolePriorityOrder\" >= 1");
            });

            entity.HasKey(p => p.Id);
            entity.HasIndex(p => new { p.WidgetId, p.RoleId }).IsUnique();
            entity.HasIndex(p => new { p.RoleId, p.IsAllowed, p.RolePriorityOrder });

            entity.HasOne(p => p.Widget)
                .WithMany(w => w.RolePermissions)
                .HasForeignKey(p => p.WidgetId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(p => p.Role)
                .WithMany(r => r.WidgetPermissions)
                .HasForeignKey(p => p.RoleId)
                .OnDelete(DeleteBehavior.Restrict);
        });
    }

    private static void ConfigureBehaviorAndPreferences(ModelBuilder builder)
    {
        builder.Entity<UserInteraction>(entity =>
        {
            entity.ToTable("UserInteractions", t =>
            {
                t.HasCheckConstraint(
                    "CK_UserInteractions_ActionType",
                    "\"ActionType\" IN ('VIEW', 'CLICK', 'FILTER', 'SEARCH', 'PIN', 'HIDE', 'MOVE', 'RESIZE', 'LIKE', 'DISLIKE')");
                t.HasCheckConstraint(
                    "CK_UserInteractions_DashboardMode",
                    "\"DashboardMode\" IN ('D0', 'D1', 'D2')");
                t.HasCheckConstraint(
                    "CK_UserInteractions_DashboardCondition",
                    "\"DashboardCondition\" IS NULL OR \"DashboardCondition\" IN ('D0', 'D1', 'D2', 'D2_OFF', 'D2_ON')");
                t.HasCheckConstraint(
                    "CK_UserInteractions_DwellTimeMs",
                    "\"DwellTimeMs\" IS NULL OR \"DwellTimeMs\" >= 0");
                t.HasCheckConstraint(
                    "CK_UserInteractions_ClientSequence",
                    "\"ClientSequence\" IS NULL OR \"ClientSequence\" >= 0");
                t.HasCheckConstraint(
                    "CK_UserInteractions_OccurredAt_Valid",
                    "\"OccurredAt\" <= \"ReceivedAt\" + INTERVAL '5 minutes'");
            });

            entity.HasKey(i => i.Id);
            entity.Property(i => i.SequenceNumber).UseIdentityAlwaysColumn();
            entity.Property(i => i.ActionType).HasMaxLength(30).IsRequired();
            entity.Property(i => i.DashboardMode).HasMaxLength(10).IsRequired();
            entity.Property(i => i.DashboardCondition).HasMaxLength(20);
            entity.Property(i => i.IsResearchEligible).HasDefaultValue(false).IsRequired();
            entity.Property(i => i.Metadata).HasColumnType("jsonb").HasDefaultValueSql("'{}'::jsonb").IsRequired();

            entity.HasIndex(i => i.SequenceNumber).IsUnique();

            // Primary composite index for chronological interaction sequence extraction (research pipeline)
            entity.HasIndex(i => new { i.UserId, i.OccurredAt, i.SequenceNumber })
                .HasDatabaseName("IX_UserInteractions_User_OccurredAt_Seq");

            // Filtered index specifically for consented research sequence extraction
            entity.HasIndex(i => new { i.UserId, i.RoleId, i.OccurredAt, i.SequenceNumber })
                .HasFilter("\"IsResearchEligible\" = true AND \"WidgetId\" IS NOT NULL")
                .HasDatabaseName("IX_UserInteractions_ResearchSequence");

            entity.HasIndex(i => new { i.WidgetId, i.OccurredAt })
                .HasDatabaseName("IX_UserInteractions_Widget_OccurredAt");

            entity.HasIndex(i => new { i.RoleId, i.OccurredAt })
                .HasDatabaseName("IX_UserInteractions_Role_OccurredAt");

            entity.HasIndex(i => new { i.SessionId, i.OccurredAt, i.ClientSequence })
                .HasDatabaseName("IX_UserInteractions_Session_Order");

            // Phase 4.2B (Batch E): Partial unique index preventing concurrent ClientSequence duplicate inserts
            entity.HasIndex(i => new { i.UserId, i.SessionId, i.ClientSequence })
                .IsUnique()
                .HasFilter("\"ClientSequence\" IS NOT NULL")
                .HasDatabaseName("IX_UserInteractions_User_Session_ClientSeq_Unique");

            entity.HasIndex(i => new { i.ExperimentSessionId, i.ExperimentTaskId, i.OccurredAt })
                .HasFilter("\"ExperimentSessionId\" IS NOT NULL")
                .HasDatabaseName("IX_UserInteractions_ExperimentSession_Task");

            entity.HasOne(i => i.User)
                .WithMany(u => u.Interactions)
                .HasForeignKey(i => i.UserId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(i => i.Role)
                .WithMany()
                .HasForeignKey(i => i.RoleId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(i => i.Widget)
                .WithMany(w => w.Interactions)
                .HasForeignKey(i => i.WidgetId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(i => i.ExperimentSession)
                .WithMany()
                .HasForeignKey(i => i.ExperimentSessionId)
                .OnDelete(DeleteBehavior.SetNull);

            entity.HasOne(i => i.ExperimentTask)
                .WithMany()
                .HasForeignKey(i => i.ExperimentTaskId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        builder.Entity<UserPreference>(entity =>
        {
            entity.ToTable("UserPreferences", t =>
            {
                t.HasCheckConstraint("CK_UserPreferences_ViewCount", "\"ViewCount\" >= 0");
                t.HasCheckConstraint("CK_UserPreferences_MeaningfulCount", "\"MeaningfulInteractionCount\" >= 0");
            });

            entity.HasKey(p => p.Id);
            entity.HasIndex(p => new { p.UserId, p.RoleId, p.WidgetId }).IsUnique();
            entity.HasIndex(p => new { p.UserId, p.RoleId, p.PreferenceScore });

            entity.HasOne(p => p.User)
                .WithMany(u => u.Preferences)
                .HasForeignKey(p => p.UserId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(p => p.Role)
                .WithMany()
                .HasForeignKey(p => p.RoleId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(p => p.Widget)
                .WithMany(w => w.UserPreferences)
                .HasForeignKey(p => p.WidgetId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<WidgetFeedback>(entity =>
        {
            entity.ToTable("WidgetFeedbacks", t =>
            {
                t.HasCheckConstraint(
                    "CK_WidgetFeedbacks_FeedbackType",
                    "\"FeedbackType\" IN ('LIKE', 'DISLIKE', 'RATING', 'RESET')");
                t.HasCheckConstraint(
                    "CK_WidgetFeedbacks_RatingValue",
                    "\"RatingValue\" IS NULL OR (\"RatingValue\" BETWEEN 1 AND 5)");
                t.HasCheckConstraint(
                    "CK_WidgetFeedbacks_DashboardCondition",
                    "\"DashboardCondition\" IS NULL OR \"DashboardCondition\" IN ('D0', 'D1', 'D2', 'D2_OFF', 'D2_ON')");
            });

            entity.HasKey(f => f.Id);
            entity.Property(f => f.FeedbackType).HasMaxLength(20).IsRequired();
            entity.Property(f => f.Comment).HasMaxLength(500);
            entity.Property(f => f.DashboardCondition).HasMaxLength(20);

            entity.HasIndex(f => new { f.UserId, f.WidgetId, f.CreatedAt });
            entity.HasIndex(f => f.SessionId)
                .HasFilter("\"SessionId\" IS NOT NULL")
                .HasDatabaseName("IX_WidgetFeedbacks_SessionId");

            entity.HasOne(f => f.User)
                .WithMany(u => u.WidgetFeedbacks)
                .HasForeignKey(f => f.UserId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(f => f.Role)
                .WithMany()
                .HasForeignKey(f => f.RoleId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(f => f.Widget)
                .WithMany(w => w.Feedbacks)
                .HasForeignKey(f => f.WidgetId)
                .OnDelete(DeleteBehavior.Cascade);
        });
    }

    private static void ConfigureLayoutsAndRecommendations(ModelBuilder builder)
    {
        builder.Entity<DashboardLayout>(entity =>
        {
            entity.ToTable("DashboardLayouts", t =>
            {
                t.HasCheckConstraint("CK_DashboardLayouts_DashboardMode", "\"DashboardMode\" IN ('D0', 'D1', 'D2')");
                t.HasCheckConstraint("CK_DashboardLayouts_VersionNumber", "\"VersionNumber\" >= 1");
                t.HasCheckConstraint("CK_DashboardLayouts_GridColumns", "\"GridColumns\" BETWEEN 1 AND 24");
                t.HasCheckConstraint(
                    "CK_DashboardLayouts_TriggerSource",
                    "\"TriggerSource\" IN ('SYSTEM_DEFAULT', 'ROLE_TEMPLATE', 'USER_MANUAL', 'AI_ADAPTATION', 'ROLLBACK')");
                t.HasCheckConstraint(
                    "CK_DashboardLayouts_DashboardCondition",
                    "\"DashboardCondition\" IS NULL OR \"DashboardCondition\" IN ('D0', 'D1', 'D2', 'D2_OFF', 'D2_ON')");
            });

            entity.HasKey(l => l.Id);
            entity.Property(l => l.DashboardMode).HasMaxLength(10).IsRequired();
            entity.Property(l => l.LayoutName).HasMaxLength(150).IsRequired();
            entity.Property(l => l.TriggerSource).HasMaxLength(30).IsRequired();
            entity.Property(l => l.Metadata).HasColumnType("jsonb").HasDefaultValueSql("'{}'::jsonb").IsRequired();
            entity.Property(l => l.DashboardCondition).HasMaxLength(20);

            entity.HasIndex(l => new { l.UserId, l.RoleId, l.DashboardMode, l.VersionNumber }).IsUnique();
            entity.HasIndex(l => l.ExperimentSessionId)
                .HasFilter("\"ExperimentSessionId\" IS NOT NULL")
                .HasDatabaseName("IX_DashboardLayouts_ExperimentSessionId");

            // Filtered unique index: at most ONE active layout per (UserId, RoleId, DashboardMode)
            entity.HasIndex(l => new { l.UserId, l.RoleId, l.DashboardMode })
                .IsUnique()
                .HasFilter("\"IsActive\" = true")
                .HasDatabaseName("IX_DashboardLayouts_ActiveUnique");

            entity.HasOne(l => l.User)
                .WithMany(u => u.Layouts)
                .HasForeignKey(l => l.UserId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(l => l.Role)
                .WithMany()
                .HasForeignKey(l => l.RoleId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(l => l.ParentLayout)
                .WithMany(l => l.ChildLayouts)
                .HasForeignKey(l => l.ParentLayoutId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(l => l.ExperimentSession)
                .WithMany()
                .HasForeignKey(l => l.ExperimentSessionId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        builder.Entity<DashboardLayoutItem>(entity =>
        {
            entity.ToTable("DashboardLayoutItems", t =>
            {
                t.HasCheckConstraint("CK_DashboardLayoutItems_PositionX", "\"PositionX\" >= 0");
                t.HasCheckConstraint("CK_DashboardLayoutItems_PositionY", "\"PositionY\" >= 0");
                t.HasCheckConstraint("CK_DashboardLayoutItems_Width", "\"Width\" BETWEEN 1 AND 12");
                t.HasCheckConstraint("CK_DashboardLayoutItems_Height", "\"Height\" BETWEEN 1 AND 12");
                t.HasCheckConstraint("CK_DashboardLayoutItems_DisplayOrder", "\"DisplayOrder\" >= 1");
            });

            entity.HasKey(i => i.Id);
            entity.Property(i => i.CustomSettings).HasColumnType("jsonb").HasDefaultValueSql("'{}'::jsonb").IsRequired();

            entity.HasIndex(i => new { i.LayoutId, i.WidgetId }).IsUnique();

            entity.HasOne(i => i.Layout)
                .WithMany(l => l.Items)
                .HasForeignKey(i => i.LayoutId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(i => i.Widget)
                .WithMany(w => w.LayoutItems)
                .HasForeignKey(i => i.WidgetId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<Recommendation>(entity =>
        {
            entity.ToTable("Recommendations", t =>
            {
                t.HasCheckConstraint("CK_Recommendations_Rank", "\"Rank\" > 0");
                t.HasCheckConstraint(
                    "CK_Recommendations_ModelName",
                    "\"ModelName\" IN ('PopularityBased', 'RoleBased', 'HybridWeightedRanking', 'RecencyAwareRanking', 'GRU4Rec', 'SASRec', 'RoleAwareSASRec')");
                t.HasCheckConstraint(
                    "CK_Recommendations_Status",
                    "\"Status\" IN ('PENDING', 'ACCEPTED', 'REJECTED', 'IGNORED')");
                t.HasCheckConstraint(
                    "CK_Recommendations_DashboardCondition",
                    "\"DashboardCondition\" IS NULL OR \"DashboardCondition\" IN ('D0', 'D1', 'D2', 'D2_OFF', 'D2_ON')");
            });

            entity.HasKey(r => r.Id);
            entity.Property(r => r.ModelName).HasMaxLength(100).IsRequired();
            entity.Property(r => r.ModelVersion).HasMaxLength(50).IsRequired();
            entity.Property(r => r.RecommendationReason).HasMaxLength(500);
            entity.Property(r => r.Status).HasMaxLength(30).HasDefaultValue("PENDING").IsRequired();
            entity.Property(r => r.DashboardCondition).HasMaxLength(20);
            entity.Property(r => r.ContextMetadata).HasColumnType("jsonb").HasDefaultValueSql("'{}'::jsonb").IsRequired();

            entity.HasIndex(r => new { r.UserId, r.CreatedAt });
            entity.HasIndex(r => new { r.BatchId, r.Rank }).IsUnique();
            entity.HasIndex(r => r.ExperimentSessionId)
                .HasFilter("\"ExperimentSessionId\" IS NOT NULL")
                .HasDatabaseName("IX_Recommendations_ExperimentSessionId");
            entity.HasIndex(r => new { r.ExperimentSessionId, r.DashboardCondition })
                .HasFilter("\"ExperimentSessionId\" IS NOT NULL")
                .HasDatabaseName("IX_Recommendations_Session_Condition");

            entity.HasOne(r => r.User)
                .WithMany(u => u.Recommendations)
                .HasForeignKey(r => r.UserId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(r => r.Role)
                .WithMany()
                .HasForeignKey(r => r.RoleId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(r => r.Widget)
                .WithMany(w => w.Recommendations)
                .HasForeignKey(r => r.WidgetId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(r => r.ExperimentSession)
                .WithMany()
                .HasForeignKey(r => r.ExperimentSessionId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        builder.Entity<RecommendationFeedback>(entity =>
        {
            entity.ToTable("RecommendationFeedbacks", t =>
            {
                t.HasCheckConstraint(
                    "CK_RecommendationFeedbacks_FeedbackAction",
                    "\"FeedbackAction\" IN ('ACCEPTED', 'REJECTED', 'IGNORED', 'UNDO', 'EVALUATED')");
                t.HasCheckConstraint(
                    "CK_RecommendationFeedbacks_Latency",
                    "\"InteractionLatencyMs\" IS NULL OR \"InteractionLatencyMs\" >= 0");
                t.HasCheckConstraint(
                    "CK_RecommendationFeedbacks_UsefulnessScore",
                    "\"UsefulnessScore\" IS NULL OR (\"UsefulnessScore\" BETWEEN 1 AND 5)");
                t.HasCheckConstraint(
                    "CK_RecommendationFeedbacks_TrustScore",
                    "\"TrustScore\" IS NULL OR (\"TrustScore\" BETWEEN 1 AND 5)");
                t.HasCheckConstraint(
                    "CK_RecommendationFeedbacks_DashboardCondition",
                    "\"DashboardCondition\" IS NULL OR \"DashboardCondition\" IN ('D0', 'D1', 'D2', 'D2_OFF', 'D2_ON')");
            });

            entity.HasKey(f => f.Id);
            entity.Property(f => f.FeedbackAction).HasMaxLength(30).IsRequired();
            entity.Property(f => f.RejectionReason).HasMaxLength(250);
            entity.Property(f => f.Comment).HasMaxLength(500);
            entity.Property(f => f.DashboardCondition).HasMaxLength(20);

            entity.HasIndex(f => f.RecommendationId).IsUnique();
            entity.HasIndex(f => f.SessionId);

            entity.HasOne(f => f.Recommendation)
                .WithOne(r => r.Feedback)
                .HasForeignKey<RecommendationFeedback>(f => f.RecommendationId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(f => f.User)
                .WithMany()
                .HasForeignKey(f => f.UserId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(f => f.Session)
                .WithMany()
                .HasForeignKey(f => f.SessionId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        builder.Entity<DecisionEventHistory>(entity =>
        {
            entity.ToTable("DecisionEventHistory", t =>
            {
                t.HasCheckConstraint("CK_DecisionEventHistory_EventType", "\"EventType\" IN ('ACCEPT', 'REJECT', 'UNDO')");
                t.HasCheckConstraint("CK_DecisionEventHistory_EventSequence", "\"EventSequence\" > 0");
                t.HasCheckConstraint(
                    "CK_DecisionEventHistory_DashboardCondition",
                    "\"DashboardCondition\" IS NULL OR \"DashboardCondition\" IN ('D0', 'D1', 'D2', 'D2_OFF', 'D2_ON')");
            });

            entity.HasKey(e => e.Id);
            entity.Property(e => e.DashboardCondition).HasMaxLength(20);
            entity.Property(e => e.WidgetCode).HasMaxLength(50).IsRequired();
            entity.Property(e => e.EventType).HasMaxLength(20).IsRequired();
            entity.Property(e => e.ClientSemanticHash).HasMaxLength(64).IsRequired();

            entity.HasIndex(e => e.EventId).IsUnique().HasDatabaseName("UQ_DecisionEventHistory_EventId");
            entity.HasIndex(e => new { e.RecommendationId, e.EventSequence }).IsUnique().HasDatabaseName("UQ_DecisionEventHistory_Rec_Seq");
            entity.HasIndex(e => new { e.ExperimentSessionId, e.DashboardCondition, e.RecommendationId, e.EventSequence })
                .IsUnique()
                .HasFilter("\"ExperimentSessionId\" IS NOT NULL AND \"DashboardCondition\" IS NOT NULL")
                .HasDatabaseName("UQ_DecisionEventHistory_Session_Cond_Rec_Seq");

            entity.HasOne(e => e.Recommendation)
                .WithMany()
                .HasForeignKey(e => e.RecommendationId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(e => e.ExperimentSession)
                .WithMany()
                .HasForeignKey(e => e.ExperimentSessionId)
                .OnDelete(DeleteBehavior.SetNull);

            entity.HasOne(e => e.ActorUser)
                .WithMany()
                .HasForeignKey(e => e.ActorUserId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<RecommendationImpressionEvent>(entity =>
        {
            entity.ToTable("RecommendationImpressionEvents", t =>
            {
                t.HasCheckConstraint("CK_RecImpressions_DashboardCondition", "\"DashboardCondition\" IN ('D2_OFF', 'D2_ON')");
                t.HasCheckConstraint("CK_RecImpressions_Rank", "\"Rank\" > 0");
                t.HasCheckConstraint("CK_RecImpressions_VisibilityRatio", "\"VisibilityRatio\" >= 0.0 AND \"VisibilityRatio\" <= 1.0");
                t.HasCheckConstraint("CK_RecImpressions_VisibleDurationMs", "\"VisibleDurationMs\" >= 0");
            });

            entity.HasKey(e => e.Id);
            entity.Property(e => e.DashboardCondition).HasMaxLength(20).IsRequired();
            entity.Property(e => e.WidgetCode).HasMaxLength(50).IsRequired();

            entity.HasIndex(e => e.EventId).IsUnique().HasDatabaseName("UQ_RecommendationImpressionEvents_EventId");
            entity.HasIndex(e => new { e.ExperimentSessionId, e.DashboardCondition, e.CanonicalBatchId, e.RecommendationId })
                .HasDatabaseName("IX_RecImpressions_Session_Cond_Batch_Rec");

            entity.HasOne(e => e.ExperimentSession)
                .WithMany()
                .HasForeignKey(e => e.ExperimentSessionId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(e => e.Recommendation)
                .WithMany()
                .HasForeignKey(e => e.RecommendationId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(e => e.User)
                .WithMany()
                .HasForeignKey(e => e.UserId)
                .OnDelete(DeleteBehavior.Restrict);
        });
    }

    private static void ConfigureExperiments(ModelBuilder builder)
    {
        builder.Entity<ExperimentSubjectMapping>(entity =>
        {
            entity.ToTable("ExperimentSubjectMappings", t =>
            {
                t.HasCheckConstraint("CK_ExperimentSubjectMappings_Consent", "\"ConsentVerified\" = true");
            });

            entity.HasKey(m => m.Id);
            entity.Property(m => m.ParticipantCode).HasMaxLength(50).IsRequired();

            entity.HasIndex(m => m.ParticipantCode).IsUnique();
            entity.HasIndex(m => m.UserId).IsUnique();

            entity.HasOne(m => m.User)
                .WithOne(u => u.ExperimentSubjectMapping)
                .HasForeignKey<ExperimentSubjectMapping>(m => m.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<ExperimentSession>(entity =>
        {
            entity.ToTable("ExperimentSessions", t =>
            {
                t.HasCheckConstraint(
                    "CK_ExperimentSessions_CurrentCondition",
                    "\"CurrentCondition\" IN ('D0', 'D1', 'D2', 'D2_OFF', 'D2_ON')");
                t.HasCheckConstraint("CK_ExperimentSessions_ExperimentPhase", "\"ExperimentPhase\" IN ('PILOT', 'MAIN')");
                t.HasCheckConstraint("CK_ExperimentSessions_D2Stage", "\"D2Stage\" IN ('LEARNING', 'EVALUATION')");
                t.HasCheckConstraint(
                    "CK_ExperimentSessions_D2ExplanationOrder",
                    "\"D2ExplanationOrder\" IS NULL OR \"D2ExplanationOrder\" IN ('OFF_FIRST', 'ON_FIRST')");
                t.HasCheckConstraint(
                    "CK_ExperimentSessions_Status",
                    "\"Status\" IN ('IN_PROGRESS', 'COMPLETED', 'ABORTED')");
                t.HasCheckConstraint(
                    "CK_ExperimentSessions_SatisfactionScore",
                    "\"SatisfactionScore\" IS NULL OR (\"SatisfactionScore\" BETWEEN 1.0 AND 5.0)");
                t.HasCheckConstraint(
                    "CK_ExperimentSessions_SusScore",
                    "\"SusScore\" IS NULL OR (\"SusScore\" BETWEEN 0.0 AND 100.0)");
                t.HasCheckConstraint(
                    "CK_ExperimentSessions_NasaTlxScore",
                    "\"NasaTlxScore\" IS NULL OR (\"NasaTlxScore\" BETWEEN 0.0 AND 100.0)");
                t.HasCheckConstraint(
                    "CK_ExperimentSessions_TrustScore",
                    "\"TrustScore\" IS NULL OR (\"TrustScore\" BETWEEN 1.0 AND 5.0)");
            });

            entity.HasKey(s => s.Id);
            entity.Property(s => s.ParticipantCode).HasMaxLength(50).IsRequired();
            entity.Property(s => s.ConditionOrder).HasMaxLength(50).IsRequired();
            entity.Property(s => s.CurrentCondition).HasMaxLength(10).IsRequired();
            entity.Property(s => s.ExperimentPhase).HasMaxLength(20).HasDefaultValue("MAIN").IsRequired();
            entity.Property(s => s.ShowExplanations).HasDefaultValue(true).IsRequired();
            entity.Property(s => s.ModelEvaluated).HasMaxLength(100).IsRequired();
            entity.Property(s => s.AlgorithmVersion).HasMaxLength(50).HasDefaultValue("A3-HYBRID_WEIGHTED").IsRequired();
            entity.Property(s => s.D2Stage).HasMaxLength(20).HasDefaultValue("LEARNING").IsRequired();
            entity.Property(s => s.IsProfileFrozen).HasDefaultValue(false).IsRequired();
            entity.Property(s => s.D2ExplanationOrder).HasMaxLength(20);
            entity.Property(s => s.WeightsVersion).HasMaxLength(40).HasDefaultValue("QD2-W_BASE-v1.0").IsRequired();
            entity.Property(s => s.FrozenProfileSnapshotJson).HasColumnType("jsonb");
            entity.Property(s => s.Status).HasMaxLength(30).IsRequired();

            entity.HasIndex(s => s.ParticipantCode);

            // Links to ExperimentSubjectMapping by ParticipantCode (not UserId) so ExperimentSessions has no UserId column
            entity.HasOne<ExperimentSubjectMapping>()
                .WithMany(m => m.ExperimentSessions)
                .HasForeignKey(s => s.ParticipantCode)
                .HasPrincipalKey(m => m.ParticipantCode)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(s => s.Role)
                .WithMany()
                .HasForeignKey(s => s.RoleId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<ExperimentSurveyResponse>(entity =>
        {
            entity.ToTable("ExperimentSurveyResponses", t =>
            {
                t.HasCheckConstraint(
                    "CK_ExperimentSurveyResponses_EvaluatedCondition",
                    "\"EvaluatedCondition\" IN ('D0', 'D1', 'D2', 'D2_OFF', 'D2_ON')");
                t.HasCheckConstraint("CK_ExperimentSurveyResponses_SusScore", "\"SusScore\" BETWEEN 0.0 AND 100.0");
                t.HasCheckConstraint("CK_ExperimentSurveyResponses_NasaTlxScore", "\"NasaTlxScore\" BETWEEN 0.0 AND 100.0");
                t.HasCheckConstraint("CK_ExperimentSurveyResponses_TrustScore", "\"TrustScore\" BETWEEN 1.0 AND 5.0");
            });

            entity.HasKey(sr => sr.Id);
            entity.Property(sr => sr.ParticipantCode).HasMaxLength(50).IsRequired();
            entity.Property(sr => sr.EvaluatedCondition).HasMaxLength(10).IsRequired();
            entity.Property(sr => sr.NasaScoringMethod).HasMaxLength(50).HasDefaultValue("RAW_NASA_TLX_MEAN_0_100").IsRequired();
            entity.Property(sr => sr.RawAnswersJson).HasColumnType("jsonb").HasDefaultValueSql("'{}'::jsonb").IsRequired();
            entity.Property(sr => sr.GeneralComment).HasMaxLength(1000);

            entity.HasIndex(sr => new { sr.ExperimentSessionId, sr.EvaluatedCondition })
                .IsUnique()
                .HasDatabaseName("IX_ExperimentSurveyResponses_Session_Condition");
            entity.HasIndex(sr => new { sr.UserId, sr.SubmittedAt });

            entity.HasOne(sr => sr.ExperimentSession)
                .WithMany(s => s.SurveyResponses)
                .HasForeignKey(sr => sr.ExperimentSessionId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(sr => sr.User)
                .WithMany()
                .HasForeignKey(sr => sr.UserId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<ExperimentTask>(entity =>
        {
            entity.ToTable("ExperimentTasks", t =>
            {
                t.HasCheckConstraint("CK_ExperimentTasks_ExpectedDuration", "\"ExpectedDurationSeconds\" > 0");
                t.HasCheckConstraint("CK_ExperimentTasks_DifficultyLevel", "\"DifficultyLevel\" IN ('EASY', 'MEDIUM', 'HARD')");
                t.HasCheckConstraint(
                    "CK_ExperimentTasks_AnswerValidationType",
                    "\"AnswerValidationType\" IN ('NONE', 'MULTIPLE_CHOICE', 'NUMERIC_EXACT', 'NUMERIC_TOLERANCE', 'TEXT_NORMALIZED')");
            });

            entity.HasKey(t => t.Id);
            entity.Property(t => t.TaskCode).HasMaxLength(50).IsRequired();
            entity.Property(t => t.Title).HasMaxLength(200).IsRequired();
            entity.Property(t => t.DifficultyLevel).HasMaxLength(20).IsRequired();
            entity.Property(t => t.AnswerValidationType).HasMaxLength(30).HasDefaultValue("NONE").IsRequired();
            entity.Property(t => t.CorrectAnswer).HasMaxLength(255);
            entity.Property(t => t.AnswerOptionsJson).HasColumnType("jsonb");
            entity.Property(t => t.ValidationEvaluatorKey).HasMaxLength(80);
            entity.Property(t => t.ConditionVariantsJson).HasColumnType("jsonb");

            entity.HasIndex(t => t.TaskCode).IsUnique();

            entity.HasOne(t => t.Role)
                .WithMany()
                .HasForeignKey(t => t.RoleId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(t => t.TargetWidget)
                .WithMany()
                .HasForeignKey(t => t.TargetWidgetId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        builder.Entity<ExperimentResult>(entity =>
        {
            entity.ToTable("ExperimentResults", t =>
            {
                t.HasCheckConstraint(
                    "CK_ExperimentResults_Condition",
                    "\"DashboardCondition\" IN ('D0', 'D1', 'D2', 'D2_OFF', 'D2_ON')");
                t.HasCheckConstraint("CK_ExperimentResults_SeqIndex", "\"ConditionSequenceIndex\" BETWEEN 1 AND 4");
                t.HasCheckConstraint("CK_ExperimentResults_DurationMs", "\"DurationMs\" >= 0");
                t.HasCheckConstraint("CK_ExperimentResults_ClickCount", "\"ClickCount\" >= 0");
                t.HasCheckConstraint("CK_ExperimentResults_InteractionCount", "\"InteractionCount\" >= 0");
                t.HasCheckConstraint(
                    "CK_ExperimentResults_UserRating",
                    "\"UserRating\" IS NULL OR (\"UserRating\" BETWEEN 1 AND 5)");
            });

            entity.HasKey(r => r.Id);
            entity.Property(r => r.DashboardCondition).HasMaxLength(10).IsRequired();
            entity.Property(r => r.SubmittedAnswer).HasMaxLength(500);
            entity.Property(r => r.ExpectedAnswerSnapshot).HasMaxLength(255);

            entity.HasIndex(r => new { r.ExperimentSessionId, r.ExperimentTaskId, r.DashboardCondition }).IsUnique();

            entity.HasOne(r => r.ExperimentSession)
                .WithMany(s => s.Results)
                .HasForeignKey(r => r.ExperimentSessionId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(r => r.ExperimentTask)
                .WithMany(t => t.Results)
                .HasForeignKey(r => r.ExperimentTaskId)
                .OnDelete(DeleteBehavior.Restrict);
        });
    }

    private static void ConfigureAcademicDemo(ModelBuilder builder)
    {
        builder.Entity<AcademicClass>(entity =>
        {
            entity.ToTable("AcademicClasses", t =>
            {
                t.HasCheckConstraint("CK_AcademicClasses_CohortYear", "\"CohortYear\" BETWEEN 2000 AND 2100");
            });

            entity.HasKey(c => c.Id);
            entity.Property(c => c.ClassCode).HasMaxLength(30).IsRequired();
            entity.Property(c => c.ClassName).HasMaxLength(150).IsRequired();
            entity.Property(c => c.Department).HasMaxLength(150).IsRequired();

            entity.HasIndex(c => c.ClassCode).IsUnique();

            entity.HasOne(c => c.AdvisorUser)
                .WithMany()
                .HasForeignKey(c => c.AdvisorUserId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        builder.Entity<Student>(entity =>
        {
            entity.ToTable("Students", t =>
            {
                t.HasCheckConstraint("CK_Students_CurrentGpa", "\"CurrentGpa\" BETWEEN 0.0 AND 4.0");
                t.HasCheckConstraint("CK_Students_TotalCredits", "\"TotalCredits\" >= 0");
                t.HasCheckConstraint("CK_Students_AcademicStatus", "\"AcademicStatus\" IN ('NORMAL', 'WARNING', 'HONORS')");
            });

            entity.HasKey(s => s.Id);
            entity.Property(s => s.StudentCode).HasMaxLength(30).IsRequired();
            entity.Property(s => s.Major).HasMaxLength(150).IsRequired();
            entity.Property(s => s.DateOfBirth).HasMaxLength(20).HasDefaultValue(string.Empty).IsRequired();
            entity.Property(s => s.Gender).HasMaxLength(20).HasDefaultValue("Nam").IsRequired();
            entity.Property(s => s.AcademicStatus).HasMaxLength(20).IsRequired();

            entity.HasIndex(s => s.StudentCode).IsUnique();
            entity.HasIndex(s => s.UserId).IsUnique();

            entity.HasOne(s => s.User)
                .WithOne(u => u.StudentProfile)
                .HasForeignKey<Student>(s => s.UserId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(s => s.AcademicClass)
                .WithMany(c => c.Students)
                .HasForeignKey(s => s.AcademicClassId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<Course>(entity =>
        {
            entity.ToTable("Courses", t =>
            {
                t.HasCheckConstraint("CK_Courses_Credits", "\"Credits\" BETWEEN 1 AND 15");
            });

            entity.HasKey(c => c.Id);
            entity.Property(c => c.CourseCode).HasMaxLength(30).IsRequired();
            entity.Property(c => c.CourseName).HasMaxLength(150).IsRequired();
            entity.Property(c => c.Department).HasMaxLength(150).IsRequired();
            entity.Property(c => c.Semester).HasMaxLength(20).IsRequired();
            entity.Property(c => c.ScheduleInfo).HasMaxLength(200);

            entity.HasIndex(c => c.CourseCode).IsUnique();

            entity.HasOne(c => c.LecturerUser)
                .WithMany()
                .HasForeignKey(c => c.LecturerUserId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<Enrollment>(entity =>
        {
            entity.ToTable("Enrollments", t =>
            {
                t.HasCheckConstraint("CK_Enrollments_AttendanceRate", "\"AttendanceRate\" BETWEEN 0.0 AND 100.0");
                t.HasCheckConstraint(
                    "CK_Enrollments_MidtermScore",
                    "\"MidtermScore\" IS NULL OR (\"MidtermScore\" BETWEEN 0.0 AND 10.0)");
                t.HasCheckConstraint(
                    "CK_Enrollments_FinalScore",
                    "\"FinalScore\" IS NULL OR (\"FinalScore\" BETWEEN 0.0 AND 10.0)");
                t.HasCheckConstraint(
                    "CK_Enrollments_TotalScore",
                    "\"TotalScore\" IS NULL OR (\"TotalScore\" BETWEEN 0.0 AND 10.0)");
            });

            entity.HasKey(e => e.Id);
            entity.Property(e => e.LetterGrade).HasMaxLength(5);

            entity.HasIndex(e => new { e.StudentId, e.CourseId }).IsUnique();

            // Alternate key (Id, CourseId) required for Composite FK from Grades
            entity.HasAlternateKey(e => new { e.Id, e.CourseId });

            entity.HasOne(e => e.Student)
                .WithMany(s => s.Enrollments)
                .HasForeignKey(e => e.StudentId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(e => e.Course)
                .WithMany(c => c.Enrollments)
                .HasForeignKey(e => e.CourseId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<Assignment>(entity =>
        {
            entity.ToTable("Assignments", t =>
            {
                t.HasCheckConstraint("CK_Assignments_MaxScore", "\"MaxScore\" > 0.0");
                t.HasCheckConstraint("CK_Assignments_WeightPercent", "\"WeightPercent\" BETWEEN 0.0 AND 100.0");
            });

            entity.HasKey(a => a.Id);
            entity.Property(a => a.Title).HasMaxLength(200).IsRequired();

            // Alternate key (Id, CourseId) required for Composite FK from Grades
            entity.HasAlternateKey(a => new { a.Id, a.CourseId });

            entity.HasOne(a => a.Course)
                .WithMany(c => c.Assignments)
                .HasForeignKey(a => a.CourseId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<Grade>(entity =>
        {
            entity.ToTable("Grades", t =>
            {
                t.HasCheckConstraint("CK_Grades_Score", "\"Score\" IS NULL OR \"Score\" >= 0.0");
                t.HasCheckConstraint("CK_Grades_Status", "\"Status\" IN ('PENDING', 'SUBMITTED', 'LATE', 'GRADED')");
            });

            entity.HasKey(g => g.Id);
            entity.Property(g => g.Status).HasMaxLength(20).IsRequired();

            entity.HasIndex(g => new { g.EnrollmentId, g.AssignmentId }).IsUnique();

            // Composite Foreign Key 1: (EnrollmentId, CourseId) -> Enrollments(Id, CourseId)
            entity.HasOne(g => g.Enrollment)
                .WithMany(e => e.Grades)
                .HasForeignKey(g => new { g.EnrollmentId, g.CourseId })
                .HasPrincipalKey(e => new { e.Id, e.CourseId })
                .OnDelete(DeleteBehavior.Cascade);

            // Composite Foreign Key 2: (AssignmentId, CourseId) -> Assignments(Id, CourseId)
            // Together with Composite FK 1, PostgreSQL guarantees Assignment.CourseId == Enrollment.CourseId!
            entity.HasOne(g => g.Assignment)
                .WithMany(a => a.Grades)
                .HasForeignKey(g => new { g.AssignmentId, g.CourseId })
                .HasPrincipalKey(a => new { a.Id, a.CourseId })
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<TeachingSchedule>(entity =>
        {
            entity.ToTable("TeachingSchedules", t =>
            {
                t.HasCheckConstraint(
                    "CK_TeachingSchedules_DayOfWeekCode",
                    "\"DayOfWeekCode\" IN ('T2', 'T3', 'T4', 'T5', 'T6', 'T7', 'CN')");
                t.HasCheckConstraint(
                    "CK_TeachingSchedules_DayOrder",
                    "\"DayOrder\" BETWEEN 2 AND 8");
                t.HasCheckConstraint(
                    "CK_TeachingSchedules_SessionPeriod",
                    "\"SessionPeriod\" IN ('Sáng', 'Chiều', 'Tối')");
            });

            entity.HasKey(s => s.Id);
            entity.Property(s => s.DayOfWeekCode).HasMaxLength(10).IsRequired();
            entity.Property(s => s.SessionPeriod).HasMaxLength(20).IsRequired();
            entity.Property(s => s.SessionTitle).HasMaxLength(200).IsRequired();
            entity.Property(s => s.StartTime).HasMaxLength(20).IsRequired();
            entity.Property(s => s.EndTime).HasMaxLength(20).IsRequired();
            entity.Property(s => s.Room).HasMaxLength(50).IsRequired();
            entity.Property(s => s.Semester).HasMaxLength(20).IsRequired();

            // Prevent class schedule conflicts, room conflicts, and lecturer conflicts
            entity.HasIndex(s => new { s.AcademicClassId, s.DayOfWeekCode, s.SessionPeriod, s.Semester }).IsUnique();
            entity.HasIndex(s => new { s.Room, s.DayOfWeekCode, s.SessionPeriod, s.Semester }).IsUnique();
            entity.HasIndex(s => new { s.LecturerUserId, s.DayOfWeekCode, s.SessionPeriod, s.Semester }).IsUnique();

            entity.HasOne(s => s.Course)
                .WithMany(c => c.Schedules)
                .HasForeignKey(s => s.CourseId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(s => s.AcademicClass)
                .WithMany(c => c.Schedules)
                .HasForeignKey(s => s.AcademicClassId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(s => s.LecturerUser)
                .WithMany()
                .HasForeignKey(s => s.LecturerUserId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<Notification>(entity =>
        {
            entity.ToTable("Notifications");
            entity.HasKey(n => n.Id);
            entity.Property(n => n.Title).HasMaxLength(200).IsRequired();
            entity.Property(n => n.Content).HasMaxLength(1000).IsRequired();
            entity.Property(n => n.Category).HasMaxLength(30).IsRequired();
            entity.Property(n => n.TargetRole).HasMaxLength(30).IsRequired();
            entity.Property(n => n.TargetClassCode).HasMaxLength(30);
        });
    }

    private static void ConfigureAccountAndSecurity(ModelBuilder builder)
    {
        builder.Entity<LoginOtpChallenge>(entity =>
        {
            entity.ToTable("LoginOtpChallenges");
            entity.HasKey(c => c.Id);
            entity.Property(c => c.OtpHashed).HasMaxLength(128).IsRequired();
            entity.Property(c => c.ChallengeToken).HasMaxLength(64).IsRequired();
            entity.Property(c => c.Purpose).HasMaxLength(32).HasDefaultValue("ADMIN_LOGIN").IsRequired();

            entity.HasIndex(c => c.ChallengeToken).IsUnique();
            entity.HasIndex(c => new { c.UserId, c.ExpiresAt, c.IsUsed });

            entity.HasOne(c => c.User)
                .WithMany(u => u.LoginOtpChallenges)
                .HasForeignKey(c => c.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<AccountInvitation>(entity =>
        {
            entity.ToTable("AccountInvitations");
            entity.HasKey(i => i.Id);
            entity.Property(i => i.TokenHash).HasMaxLength(128).IsRequired();

            entity.HasIndex(i => i.TokenHash).IsUnique();
            entity.HasIndex(i => new { i.UserId, i.IsAccepted, i.IsRevoked });

            entity.HasOne(i => i.User)
                .WithMany(u => u.AccountInvitations)
                .HasForeignKey(i => i.UserId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(i => i.InvitedByUser)
                .WithMany()
                .HasForeignKey(i => i.InvitedByUserId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        builder.Entity<PasswordResetToken>(entity =>
        {
            entity.ToTable("PasswordResetTokens");
            entity.HasKey(t => t.Id);
            entity.Property(t => t.TokenHash).HasMaxLength(128).IsRequired();

            entity.HasIndex(t => t.TokenHash).IsUnique();
            entity.HasIndex(t => new { t.UserId, t.IsUsed, t.ExpiresAt });

            entity.HasOne(t => t.User)
                .WithMany(u => u.PasswordResetTokens)
                .HasForeignKey(t => t.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });
    }
}
