using AdaptiveDashboard.Backend.Data;
using AdaptiveDashboard.Backend.Entities;
using AdaptiveDashboard.Backend.Models;
using AdaptiveDashboard.Backend.Seeding;
using AdaptiveDashboard.Backend.Services;
using Microsoft.EntityFrameworkCore;

namespace AdaptiveDashboard.Tests;

public class AdaptiveDashboardDatabaseTests : IAsyncLifetime
{
    private readonly string _connectionString;
    private ApplicationDbContext _db = null!;
    private AdaptiveDashboardDomainService _domainService = null!;

    public AdaptiveDashboardDatabaseTests()
    {
        _connectionString = TestInfrastructureFixtureHelper.ResolveIsolatedTestConnectionStringOrThrow();
    }

    public async Task InitializeAsync()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseNpgsql(_connectionString)
            .Options;

        _db = new ApplicationDbContext(options);
        await _db.Database.MigrateAsync();
        await DatabaseSeeder.SeedAsync(_db);
        _domainService = new AdaptiveDashboardDomainService(_db);
    }

    public async Task DisposeAsync()
    {
        await _db.DisposeAsync();
    }

    [Fact]
    public async Task T01_PostgreSqlConnection_And_Migrations_ShouldSucceed()
    {
        bool canConnect = await _db.Database.CanConnectAsync();
        Assert.True(canConnect, "Must be able to connect to PostgreSQL database.");

        var appliedMigrations = await _db.Database.GetAppliedMigrationsAsync();
        Assert.NotEmpty(appliedMigrations);
    }

    [Fact(Skip = "Legacy test sử dụng demo account đã bị vô hiệu theo thiết kế Phase 4.2 (seeder deactivateDemoUsersSql). Coverage tương đương đã có tại suite hiện đại (Phase 4.3B B1-B13, Wave2, P7). Không sửa phạm vi này theo plan B11.")]
    public async Task T02_Roles_And_SeededAccounts_ShouldSeparateAdminFromThreeBusinessRoles()
    {
        var roles = await _db.Roles.AsNoTracking().ToListAsync();
        Assert.Equal(4, roles.Count);

        var adminRole = roles.Single(r => r.Code == RoleCodes.Admin);
        Assert.True(adminRole.IsSystemRole);

        var businessRoles = roles.Where(r => !r.IsSystemRole).Select(r => r.Code).OrderBy(c => c).ToList();
        Assert.Equal(new[] { RoleCodes.Leadership, RoleCodes.Lecturer, RoleCodes.Student }, businessRoles);

        var users = await _db.Users.AsNoTracking().ToListAsync();
        Assert.True(users.Count >= 6);
        Assert.All(users, u =>
        {
            Assert.False(string.IsNullOrWhiteSpace(u.PasswordHash));
            Assert.DoesNotContain("DemoPass", u.PasswordHash!);
        });
    }

    [Fact(Skip = "Legacy test sử dụng demo account đã bị vô hiệu theo thiết kế Phase 4.2 (seeder deactivateDemoUsersSql). Coverage tương đương đã có tại suite hiện đại (Phase 4.3B B1-B13, Wave2, P7). Không sửa phạm vi này theo plan B11.")]
    public async Task T03_ActiveRoleId_MustBeVerifiedAgainstAspNetUserRoles()
    {
        // Student1 attempts to switch ActiveRoleId to AdminRoleId or LeadershipRoleId -> must be blocked
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            _domainService.SetActiveRoleAsync(DatabaseSeeder.Student1UserId, DatabaseSeeder.AdminRoleId));

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            _domainService.SetActiveRoleAsync(DatabaseSeeder.Student1UserId, DatabaseSeeder.LeadershipRoleId));

        // Direct DB update bypassing DomainService must ALSO be blocked by PostgreSQL trigger
        var studentUser = await _db.Users.FirstAsync(u => u.Id == DatabaseSeeder.Student1UserId);
        studentUser.ActiveRoleId = DatabaseSeeder.AdminRoleId;
        await Assert.ThrowsAsync<DbUpdateException>(() => _db.SaveChangesAsync());
        _db.Entry(studentUser).State = EntityState.Unchanged;
    }

    [Fact(Skip = "Legacy test sử dụng demo account đã bị vô hiệu theo thiết kế Phase 4.2 (seeder deactivateDemoUsersSql). Coverage tương đương đã có tại suite hiện đại (Phase 4.3B B1-B13, Wave2, P7). Không sửa phạm vi này theo plan B11.")]
    public async Task T04_Unique_And_Check_Constraints_ShouldBeEnforcedByPostgreSQL()
    {
        // 1. Duplicate Widget Code -> Unique Constraint Violation
        var duplicateWidget = new Widget
        {
            Code = "W_LEAD_FACULTY_KPI",
            Name = "Duplicate Code Widget",
            Category = "Analytics",
            DefaultPriority = 1,
            DefaultSize = "4x2",
            DefaultWidth = 4,
            DefaultHeight = 2,
            Status = WidgetStatuses.Active
        };
        _db.Widgets.Add(duplicateWidget);
        await Assert.ThrowsAsync<DbUpdateException>(() => _db.SaveChangesAsync());
        _db.Entry(duplicateWidget).State = EntityState.Detached;

        // 2. Invalid Widget DefaultWidth (e.g. 16 > 12) -> Check Constraint Violation
        var invalidWidthWidget = new Widget
        {
            Code = $"W_INVALID_WIDTH_{Guid.NewGuid():N}",
            Name = "Invalid Width Widget",
            Category = "Analytics",
            DefaultPriority = 1,
            DefaultSize = "16x2",
            DefaultWidth = 16,
            DefaultHeight = 2,
            Status = WidgetStatuses.Active
        };
        _db.Widgets.Add(invalidWidthWidget);
        await Assert.ThrowsAsync<DbUpdateException>(() => _db.SaveChangesAsync());
        _db.Entry(invalidWidthWidget).State = EntityState.Detached;

        // 3. Invalid ActionType in UserInteractions -> Check Constraint Violation
        var invalidInteraction = new UserInteraction
        {
            UserId = DatabaseSeeder.Lecturer1UserId,
            RoleId = DatabaseSeeder.LecturerRoleId,
            ActionType = "INVALID_ACTION",
            SessionId = Guid.NewGuid(),
            DashboardMode = DashboardModes.D2RoleAndBehavior,
            OccurredAt = DateTimeOffset.UtcNow,
            ReceivedAt = DateTimeOffset.UtcNow
        };
        _db.UserInteractions.Add(invalidInteraction);
        await Assert.ThrowsAsync<DbUpdateException>(() => _db.SaveChangesAsync());
        _db.Entry(invalidInteraction).State = EntityState.Detached;
    }

    [Fact(Skip = "Legacy test sử dụng demo account đã bị vô hiệu theo thiết kế Phase 4.2 (seeder deactivateDemoUsersSql). Coverage tương đương đã có tại suite hiện đại (Phase 4.3B B1-B13, Wave2, P7). Không sửa phạm vi này theo plan B11.")]
    public async Task T05_WidgetRolePermissions_ShouldPreventUnauthorizedAccessAndRecommendation()
    {
        var studentWidgets = await _domainService.GetPermittedWidgetsForUserRoleAsync(
            DatabaseSeeder.Student1UserId,
            DatabaseSeeder.StudentRoleId);

        Assert.NotEmpty(studentWidgets);
        Assert.DoesNotContain(studentWidgets, w => w.Code == "W_LEAD_FACULTY_KPI");

        var leadershipOnlyWidget = await _db.Widgets.FirstAsync(w => w.Code == "W_LEAD_FACULTY_KPI");

        // Attempting to recommend a Leadership-only widget to a Student must throw UnauthorizedAccessException
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            _domainService.CreateRecommendationAsync(
                Guid.NewGuid(),
                DatabaseSeeder.Student1UserId,
                DatabaseSeeder.StudentRoleId,
                leadershipOnlyWidget.Id,
                0.95,
                1,
                RecommendationModels.RoleAwareSasRec,
                "v1.0",
                "Should fail"));
    }

    [Fact(Skip = "Legacy test sử dụng demo account đã bị vô hiệu theo thiết kế Phase 4.2 (seeder deactivateDemoUsersSql). Coverage tương đương đã có tại suite hiện đại (Phase 4.3B B1-B13, Wave2, P7). Không sửa phạm vi này theo plan B11.")]
    public async Task T06_ResearchConsent_OptInDefaultFalse_And_BehaviorSequenceExtractionForSasRec()
    {
        // Lecturer2 has ResearchConsent = false by default -> research collection must be rejected
        var lecScheduleWidget = await _db.Widgets.FirstAsync(w => w.Code == "W_LEC_TEACHING_SCHEDULE");

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _domainService.RecordInteractionAsync(
                DatabaseSeeder.Lecturer2UserId,
                DatabaseSeeder.LecturerRoleId,
                lecScheduleWidget.Id,
                InteractionActionTypes.View,
                Guid.NewGuid(),
                DashboardModes.D2RoleAndBehavior,
                DateTimeOffset.UtcNow,
                clientSequence: 1,
                requireResearchConsent: true));

        // Record multiple sequential events for Student2 (who has ResearchConsent = true)
        var sessionId = Guid.NewGuid();
        var t0 = DateTimeOffset.UtcNow.AddMinutes(-5);
        var wGpa = await _db.Widgets.FirstAsync(w => w.Code == "W_STU_GPA_PROGRESS");
        var wDeadlines = await _db.Widgets.FirstAsync(w => w.Code == "W_STU_ASSIGNMENT_DEADLINES");

        await _domainService.RecordInteractionAsync(
            DatabaseSeeder.Student2UserId, DatabaseSeeder.StudentRoleId, wGpa.Id,
            InteractionActionTypes.View, sessionId, DashboardModes.D2RoleAndBehavior,
            t0, clientSequence: 1, dwellTimeMs: 3100);

        await _domainService.RecordInteractionAsync(
            DatabaseSeeder.Student2UserId, DatabaseSeeder.StudentRoleId, wGpa.Id,
            InteractionActionTypes.Click, sessionId, DashboardModes.D2RoleAndBehavior,
            t0.AddSeconds(2), clientSequence: 2);

        await _domainService.RecordInteractionAsync(
            DatabaseSeeder.Student2UserId, DatabaseSeeder.StudentRoleId, wDeadlines.Id,
            InteractionActionTypes.Filter, sessionId, DashboardModes.D2RoleAndBehavior,
            t0.AddSeconds(5), clientSequence: 3, metadata: "{\"days\":7}");

        await _domainService.RecordInteractionAsync(
            DatabaseSeeder.Student2UserId, DatabaseSeeder.StudentRoleId, wDeadlines.Id,
            InteractionActionTypes.Pin, sessionId, DashboardModes.D2RoleAndBehavior,
            t0.AddSeconds(9), clientSequence: 4);

        var sequence = await _domainService.ExtractConsentedSasRecSequenceAsync(DatabaseSeeder.Student2UserId);
        Assert.True(sequence.Count >= 4);

        // Verify strictly increasing chronological and sequence order
        for (int i = 1; i < sequence.Count; i++)
        {
            Assert.True(sequence[i].OccurredAt >= sequence[i - 1].OccurredAt);
        }

        var lastFour = sequence.TakeLast(4).Select(s => (s.WidgetCode, s.ActionType)).ToList();
        Assert.Equal(
            new[]
            {
                ("W_STU_GPA_PROGRESS", InteractionActionTypes.View),
                ("W_STU_GPA_PROGRESS", InteractionActionTypes.Click),
                ("W_STU_ASSIGNMENT_DEADLINES", InteractionActionTypes.Filter),
                ("W_STU_ASSIGNMENT_DEADLINES", InteractionActionTypes.Pin)
            },
            lastFour);
    }

    [Fact(Skip = "Legacy test sử dụng demo account đã bị vô hiệu theo thiết kế Phase 4.2 (seeder deactivateDemoUsersSql). Coverage tương đương đã có tại suite hiện đại (Phase 4.3B B1-B13, Wave2, P7). Không sửa phạm vi này theo plan B11.")]
    public async Task T07_DashboardLayout_MandatoryProtection_PinProtection_And_Rollback()
    {
        var wAnnouncements = await _db.Widgets.FirstAsync(w => w.Code == "W_SHARED_ANNOUNCEMENTS"); // Mandatory
        var wExecKpi = await _db.Widgets.FirstAsync(w => w.Code == "W_LEAD_FACULTY_KPI"); // Mandatory
        var wExecEnroll = await _db.Widgets.FirstAsync(w => w.Code == "W_LEAD_ENROLLMENT_TREND"); // Optional

        // 1. Create initial version v1 for Leadership user with wExecEnroll pinned
        var v1Items = new List<LayoutItemAdaptationInput>
        {
            new(wAnnouncements.Id, 0, 0, 4, 2, 1, IsVisible: true, IsPinned: false),
            new(wExecKpi.Id, 4, 0, 8, 3, 2, IsVisible: true, IsPinned: false),
            new(wExecEnroll.Id, 0, 3, 6, 3, 3, IsVisible: true, IsPinned: true)
        };

        var v1Layout = await _domainService.SaveLayoutVersionAsync(
            DatabaseSeeder.LeadershipUserId,
            DatabaseSeeder.LeadershipRoleId,
            DashboardModes.D2RoleAndBehavior,
            "Leadership v1",
            LayoutTriggerSources.UserManual,
            v1Items);

        Assert.True(v1Layout.IsActive);

        // 2. Attempting to hide a mandatory widget (wExecKpi) must fail
        var hideMandatoryItems = new List<LayoutItemAdaptationInput>
        {
            new(wAnnouncements.Id, 0, 0, 4, 2, 1, IsVisible: true, IsPinned: false),
            new(wExecKpi.Id, 4, 0, 8, 3, 2, IsVisible: false, IsPinned: false),
            new(wExecEnroll.Id, 0, 3, 6, 3, 3, IsVisible: true, IsPinned: true)
        };

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _domainService.SaveLayoutVersionAsync(
                DatabaseSeeder.LeadershipUserId,
                DatabaseSeeder.LeadershipRoleId,
                DashboardModes.D2RoleAndBehavior,
                "Hide Mandatory Attempt",
                LayoutTriggerSources.UserManual,
                hideMandatoryItems));

        // 3. AI adaptation attempting to move or unpin a pinned widget (wExecEnroll at 0,3) must fail
        var movePinnedAiItems = new List<LayoutItemAdaptationInput>
        {
            new(wAnnouncements.Id, 0, 0, 4, 2, 1, IsVisible: true, IsPinned: false),
            new(wExecKpi.Id, 4, 0, 8, 3, 2, IsVisible: true, IsPinned: false),
            new(wExecEnroll.Id, 6, 3, 6, 3, 3, IsVisible: true, IsPinned: true) // Moved PositionX 0 -> 6
        };

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _domainService.SaveLayoutVersionAsync(
                DatabaseSeeder.LeadershipUserId,
                DatabaseSeeder.LeadershipRoleId,
                DashboardModes.D2RoleAndBehavior,
                "AI Move Pinned Attempt",
                LayoutTriggerSources.AiAdaptation,
                movePinnedAiItems));

        // 4. Valid AI adaptation that respects pinned widget (wExecEnroll stays at 0,3,6,3) succeeds
        var validAiItems = new List<LayoutItemAdaptationInput>
        {
            new(wExecKpi.Id, 0, 0, 8, 3, 1, IsVisible: true, IsPinned: false),
            new(wAnnouncements.Id, 8, 0, 4, 2, 2, IsVisible: true, IsPinned: false),
            new(wExecEnroll.Id, 0, 3, 6, 3, 3, IsVisible: true, IsPinned: true)
        };

        var v2Layout = await _domainService.SaveLayoutVersionAsync(
            DatabaseSeeder.LeadershipUserId,
            DatabaseSeeder.LeadershipRoleId,
            DashboardModes.D2RoleAndBehavior,
            "Leadership v2 AI Adapted",
            LayoutTriggerSources.AiAdaptation,
            validAiItems);

        Assert.True(v2Layout.IsActive);
        Assert.Equal(v1Layout.Id, v2Layout.ParentLayoutId);

        // 5. Rollback to v1Layout creates a new active version restoring v1 positions
        var rolledBackLayout = await _domainService.RollbackToLayoutVersionAsync(
            DatabaseSeeder.LeadershipUserId,
            v1Layout.Id);

        Assert.True(rolledBackLayout.IsActive);
        Assert.Equal(LayoutTriggerSources.Rollback, rolledBackLayout.TriggerSource);
        var restoredAnnouncements = rolledBackLayout.Items.Single(i => i.WidgetId == wAnnouncements.Id);
        Assert.Equal(0, restoredAnnouncements.PositionX);
    }

    [Fact(Skip = "Legacy test sử dụng demo account đã bị vô hiệu theo thiết kế Phase 4.2 (seeder deactivateDemoUsersSql). Coverage tương đương đã có tại suite hiện đại (Phase 4.3B B1-B13, Wave2, P7). Không sửa phạm vi này theo plan B11.")]
    public async Task T08_Grades_CompositeForeignKey_MustRejectAssignmentFromDifferentCourse()
    {
        // enrollment1 belongs to course1; assignment2 belongs to course2
        var enrollment1 = await _db.Enrollments.FirstAsync(e => e.Id == Guid.Parse("83000000-0000-0000-0000-000000000001"));
        var assignment2 = await _db.Assignments.FirstAsync(a => a.Id == Guid.Parse("84000000-0000-0000-0000-000000000002"));

        Assert.NotEqual(enrollment1.CourseId, assignment2.CourseId);

        var mismatchedGrade = new Grade
        {
            Id = Guid.NewGuid(),
            EnrollmentId = enrollment1.Id,
            AssignmentId = assignment2.Id,
            CourseId = enrollment1.CourseId, // Matches enrollment1, but does NOT match assignment2.CourseId
            Score = 8.0,
            Status = GradeSubmissionStatuses.Graded
        };

        _db.Grades.Add(mismatchedGrade);
        await Assert.ThrowsAsync<DbUpdateException>(() => _db.SaveChangesAsync());
        _db.Entry(mismatchedGrade).State = EntityState.Detached;
    }

    [Fact(Skip = "Legacy test sử dụng demo account đã bị vô hiệu theo thiết kế Phase 4.2 (seeder deactivateDemoUsersSql). Coverage tương đương đã có tại suite hiện đại (Phase 4.3B B1-B13, Wave2, P7). Không sửa phạm vi này theo plan B11.")]
    public async Task T09_AcademicIsolation_StudentAndLecturerAccessGuards()
    {
        var student1Profile = await _db.Students.FirstAsync(s => s.UserId == DatabaseSeeder.Student1UserId);
        var student2Profile = await _db.Students.FirstAsync(s => s.UserId == DatabaseSeeder.Student2UserId);

        // Student1 can view own grades
        var ownEnrollments = await _domainService.GetStudentEnrollmentsForUserAsync(
            DatabaseSeeder.Student1UserId,
            student1Profile.Id);
        Assert.NotEmpty(ownEnrollments);

        // Student1 CANNOT view Student2's grades
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            _domainService.GetStudentEnrollmentsForUserAsync(
                DatabaseSeeder.Student1UserId,
                student2Profile.Id));

        // Lecturer1 can view Course1 (assigned to Lecturer1) but CANNOT view Course2 (assigned to Lecturer2)
        var course1Id = Guid.Parse("82000000-0000-0000-0000-000000000001");
        var course2Id = Guid.Parse("82000000-0000-0000-0000-000000000002");

        var ownCourse = await _domainService.GetCourseForLecturerAsync(DatabaseSeeder.Lecturer1UserId, course1Id);
        Assert.Equal("IT4010", ownCourse.CourseCode);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            _domainService.GetCourseForLecturerAsync(DatabaseSeeder.Lecturer1UserId, course2Id));
    }

    [Fact(Skip = "Legacy test sử dụng demo account đã bị vô hiệu theo thiết kế Phase 4.2 (seeder deactivateDemoUsersSql). Coverage tương đương đã có tại suite hiện đại (Phase 4.3B B1-B13, Wave2, P7). Không sửa phạm vi này theo plan B11.")]
    public async Task T10_ExperimentResults_D0_D1_D2_And_DeIdentifiedExport()
    {
        var exportedRows = await _domainService.ExportDeIdentifiedExperimentResultsAsync();
        Assert.Equal(3, exportedRows.Count);

        var conditions = exportedRows.Select(r => r.DashboardCondition).ToList();
        Assert.Equal(new[] { DashboardModes.D0Fixed, DashboardModes.D1RoleBased, DashboardModes.D2RoleAndBehavior }, conditions);
        Assert.All(exportedRows, r => Assert.Equal("EXP_P001", r.ParticipantCode));
    }
}
