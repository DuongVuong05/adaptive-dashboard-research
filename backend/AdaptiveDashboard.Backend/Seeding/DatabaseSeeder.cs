using AdaptiveDashboard.Backend.Data;
using AdaptiveDashboard.Backend.Entities;
using AdaptiveDashboard.Backend.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace AdaptiveDashboard.Backend.Seeding;

public static class DatabaseSeeder
{
    // Deterministic UUIDs for reproducible academic research & testing
    public static readonly Guid AdminRoleId = Guid.Parse("10000000-0000-0000-0000-000000000001");
    public static readonly Guid LeadershipRoleId = Guid.Parse("10000000-0000-0000-0000-000000000002");
    public static readonly Guid LecturerRoleId = Guid.Parse("10000000-0000-0000-0000-000000000003");
    public static readonly Guid StudentRoleId = Guid.Parse("10000000-0000-0000-0000-000000000004");

    public static readonly Guid AdminUserId = Guid.Parse("20000000-0000-0000-0000-000000000001");
    public static readonly Guid LeadershipUserId = Guid.Parse("20000000-0000-0000-0000-000000000002");
    public static readonly Guid Lecturer1UserId = Guid.Parse("20000000-0000-0000-0000-000000000003");
    public static readonly Guid Lecturer2UserId = Guid.Parse("20000000-0000-0000-0000-000000000004");
    public static readonly Guid Student1UserId = Guid.Parse("20000000-0000-0000-0000-000000000005");
    public static readonly Guid Student2UserId = Guid.Parse("20000000-0000-0000-0000-000000000006");

    /// <summary>
    /// Canonical D1 (Role-based) widget priority orders per role.
    /// Deliberately distinct from D0 (Fixed catalog Widget.Code ASC) so RQ1/H1 (D0 vs D1)
    /// tests a real role-prioritized layout difference rather than an identical grid.
    /// </summary>
    public static readonly IReadOnlyDictionary<(Guid RoleId, string WidgetCode), int> CanonicalD1RolePriorityOrders =
        new Dictionary<(Guid, string), int>
        {
            // Leadership D0 = [W01, W02, W03, W04, W14, W15]
            // Leadership D1 = [W02, W03, W15, W04, W01, W14] (KPIs & strategic trends first)
            [(LeadershipRoleId, "W02")] = 1,
            [(LeadershipRoleId, "W03")] = 2,
            [(LeadershipRoleId, "W15")] = 3,
            [(LeadershipRoleId, "W04")] = 4,
            [(LeadershipRoleId, "W01")] = 5,
            [(LeadershipRoleId, "W14")] = 6,

            // Lecturer D0 = [W05, W06, W07, W08, W09, W14, W15]
            // Lecturer D1 = [W08, W09, W15, W05, W06, W07, W14] (At-risk alerts, schedule & priority tasks first)
            [(LecturerRoleId, "W08")] = 1,
            [(LecturerRoleId, "W09")] = 2,
            [(LecturerRoleId, "W15")] = 3,
            [(LecturerRoleId, "W05")] = 4,
            [(LecturerRoleId, "W06")] = 5,
            [(LecturerRoleId, "W07")] = 6,
            [(LecturerRoleId, "W14")] = 7,

            // Student D0 = [W10, W11, W12, W13, W14, W15]
            // Student D1 = [W11, W13, W15, W10, W12, W14] (Deadlines, class schedule & priority tasks first)
            [(StudentRoleId, "W11")] = 1,
            [(StudentRoleId, "W13")] = 2,
            [(StudentRoleId, "W15")] = 3,
            [(StudentRoleId, "W10")] = 4,
            [(StudentRoleId, "W12")] = 5,
            [(StudentRoleId, "W14")] = 6
        };

    public static async Task SeedAsync(ApplicationDbContext db, CancellationToken ct = default)
    {
        if (await db.Roles.AnyAsync(ct))
        {
            await EnsureDistinctD1RolePrioritiesAsync(db, ct);
            return;
        }

        var baseTime = new DateTimeOffset(2026, 10, 1, 8, 0, 0, TimeSpan.Zero);

        // 1. Seed Roles (Admin separated from 3 business roles)
        var roles = new List<ApplicationRole>
        {
            new()
            {
                Id = AdminRoleId,
                Name = "Admin",
                NormalizedName = "ADMIN",
                Code = RoleCodes.Admin,
                Description = "System Administrator account (separate from Leadership business role)",
                IsSystemRole = true,
                ConcurrencyStamp = "ROLE-STAMP-ADMIN",
                CreatedAt = baseTime
            },
            new()
            {
                Id = LeadershipRoleId,
                Name = "Leadership",
                NormalizedName = "LEADERSHIP",
                Code = RoleCodes.Leadership,
                Description = "University / Faculty Leadership business role",
                IsSystemRole = false,
                ConcurrencyStamp = "ROLE-STAMP-LEADERSHIP",
                CreatedAt = baseTime
            },
            new()
            {
                Id = LecturerRoleId,
                Name = "Lecturer",
                NormalizedName = "LECTURER",
                Code = RoleCodes.Lecturer,
                Description = "University Lecturer business role",
                IsSystemRole = false,
                ConcurrencyStamp = "ROLE-STAMP-LECTURER",
                CreatedAt = baseTime
            },
            new()
            {
                Id = StudentRoleId,
                Name = "Student",
                NormalizedName = "STUDENT",
                Code = RoleCodes.Student,
                Description = "University Student business role",
                IsSystemRole = false,
                ConcurrencyStamp = "ROLE-STAMP-STUDENT",
                CreatedAt = baseTime
            }
        };
        db.Roles.AddRange(roles);
        await db.SaveChangesAsync(ct);

        // 2. Seed Users
        var hasher = new PasswordHasher<ApplicationUser>();
        ApplicationUser BuildUser(
            Guid id,
            string username,
            string email,
            string fullName,
            string dept,
            Guid activeRoleId,
            string? anonCode,
            bool researchConsent)
        {
            var u = new ApplicationUser
            {
                Id = id,
                UserName = username,
                NormalizedUserName = username.ToUpperInvariant(),
                Email = email,
                NormalizedEmail = email.ToUpperInvariant(),
                EmailConfirmed = false,
                FullName = fullName,
                Department = dept,
                ActiveRoleId = null,
                PreferredDashboardMode = DashboardModes.D2RoleAndBehavior,
                AnonymizedSubjectCode = anonCode,
                ResearchConsent = researchConsent,
                ResearchConsentAt = researchConsent ? baseTime.AddMinutes(5) : null,
                IsActive = false,
                AccountStatus = AccountStatuses.DemoDisabled,
                IsDemoAccount = true,
                LockoutEnabled = true,
                LockoutEnd = DateTimeOffset.MaxValue,
                SecurityStamp = $"SEC-{id}",
                ConcurrencyStamp = $"CONC-{id}",
                CreatedAt = baseTime,
                UpdatedAt = baseTime
            };
            u.PasswordHash = null;
            return u;
        }

        var adminUser = BuildUser(AdminUserId, "sysadmin", "sysadmin@demo.edu.vn", "System Admin Demo", "IT Center", AdminRoleId, null, false);
        var leaderUser = BuildUser(LeadershipUserId, "leader.demo", "leader@demo.edu.vn", "Dean Demo Account", "Faculty of IT", LeadershipRoleId, "SUBJ_LEAD_01", true);
        var lecturer1User = BuildUser(Lecturer1UserId, "lecturer1.demo", "lecturer1@demo.edu.vn", "Lecturer Alpha Demo", "Software Engineering", LecturerRoleId, "SUBJ_LEC_01", true);
        var lecturer2User = BuildUser(Lecturer2UserId, "lecturer2.demo", "lecturer2@demo.edu.vn", "Lecturer Beta Demo", "Information Systems", LecturerRoleId, "SUBJ_LEC_02", true);

        var users = new[] { adminUser, leaderUser, lecturer1User, lecturer2User };
        db.Users.AddRange(users);
        await db.SaveChangesAsync(ct);

        var userRoles = new List<ApplicationUserRole>
        {
            new() { UserId = AdminUserId, RoleId = AdminRoleId, AssignedAt = baseTime },
            new() { UserId = LeadershipUserId, RoleId = LeadershipRoleId, AssignedAt = baseTime },
            new() { UserId = Lecturer1UserId, RoleId = LecturerRoleId, AssignedAt = baseTime },
            new() { UserId = Lecturer2UserId, RoleId = LecturerRoleId, AssignedAt = baseTime }
        };
        db.UserRoles.AddRange(userRoles);
        await db.SaveChangesAsync(ct);

        adminUser.ActiveRoleId = AdminRoleId;
        leaderUser.ActiveRoleId = LeadershipRoleId;
        lecturer1User.ActiveRoleId = LecturerRoleId;
        lecturer2User.ActiveRoleId = LecturerRoleId;
        await db.SaveChangesAsync(ct);

        // 3. Seed 15 Widgets (W01 -> W15 per Table II.2)
        var w01 = new Widget { Id = Guid.Parse("30000000-0000-0000-0000-000000000001"), Code = "W01", Name = "Tổng số sinh viên", Description = "Thống kê tổng số sinh viên theo hệ đào tạo, khóa học và trạng thái học vụ.", Category = "Analytics", DefaultPriority = 1, DefaultSize = "4x3", DefaultWidth = 4, DefaultHeight = 3, Configuration = "{\"chartType\":\"stat\",\"endpoint\":\"/api/widgets/total-students\"}", Status = WidgetStatuses.Active, CreatedAt = baseTime, UpdatedAt = baseTime };
        var w02 = new Widget { Id = Guid.Parse("30000000-0000-0000-0000-000000000002"), Code = "W02", Name = "Tỷ lệ hoàn thành học phần", Description = "Tỷ lệ sinh viên hoàn thành đúng hạn các học phần trong học kỳ hiện tại.", Category = "Academic", DefaultPriority = 2, DefaultSize = "4x3", DefaultWidth = 4, DefaultHeight = 3, Configuration = "{\"chartType\":\"progress\",\"endpoint\":\"/api/widgets/completion-rate\"}", Status = WidgetStatuses.Active, CreatedAt = baseTime, UpdatedAt = baseTime };
        var w03 = new Widget { Id = Guid.Parse("30000000-0000-0000-0000-000000000003"), Code = "W03", Name = "Xu hướng kết quả học tập", Description = "Biểu đồ xu hướng kết quả học tập, điểm TB và biến động qua các học kỳ.", Category = "Analytics", DefaultPriority = 3, DefaultSize = "6x4", DefaultWidth = 6, DefaultHeight = 4, Configuration = "{\"chartType\":\"line\",\"endpoint\":\"/api/widgets/grade-trends\"}", Status = WidgetStatuses.Active, CreatedAt = baseTime, UpdatedAt = baseTime };
        var w04 = new Widget { Id = Guid.Parse("30000000-0000-0000-0000-000000000004"), Code = "W04", Name = "Thống kê theo khoa/lớp", Description = "Chỉ số so sánh hiệu quả đào tạo, chuẩn đầu ra giữa các khoa và chuyên ngành.", Category = "Analytics", DefaultPriority = 4, DefaultSize = "6x4", DefaultWidth = 6, DefaultHeight = 4, Configuration = "{\"chartType\":\"bar\",\"endpoint\":\"/api/widgets/faculty-stats\"}", Status = WidgetStatuses.Active, CreatedAt = baseTime, UpdatedAt = baseTime };
        
        var w05 = new Widget { Id = Guid.Parse("30000000-0000-0000-0000-000000000005"), Code = "W05", Name = "Tiến độ bài tập", Description = "Tiến độ nộp bài, tỷ lệ chấm bài và hạn chót chấm điểm bài tập học phần.", Category = "Academic", DefaultPriority = 1, DefaultSize = "6x4", DefaultWidth = 6, DefaultHeight = 4, Configuration = "{\"showOverdue\":true,\"endpoint\":\"/api/widgets/assignment-progress\"}", Status = WidgetStatuses.Active, CreatedAt = baseTime, UpdatedAt = baseTime };
        var w06 = new Widget { Id = Guid.Parse("30000000-0000-0000-0000-000000000006"), Code = "W06", Name = "Tỷ lệ nộp bài", Description = "Tỷ lệ nộp bài tập đúng hạn, nộp muộn và chưa nộp theo từng lớp học phần.", Category = "Analytics", DefaultPriority = 2, DefaultSize = "6x4", DefaultWidth = 6, DefaultHeight = 4, Configuration = "{\"chartType\":\"bar\",\"endpoint\":\"/api/widgets/submission-rate\"}", Status = WidgetStatuses.Active, CreatedAt = baseTime, UpdatedAt = baseTime };
        var w07 = new Widget { Id = Guid.Parse("30000000-0000-0000-0000-000000000007"), Code = "W07", Name = "Phân bố điểm lớp", Description = "Phổ điểm quá trình, điểm thi và tỷ lệ đạt chuẩn theo thang A/B/C/D/F.", Category = "Analytics", DefaultPriority = 3, DefaultSize = "6x4", DefaultWidth = 6, DefaultHeight = 4, Configuration = "{\"chartType\":\"histogram\",\"endpoint\":\"/api/widgets/grade-distribution\"}", Status = WidgetStatuses.Active, CreatedAt = baseTime, UpdatedAt = baseTime };
        var w08 = new Widget { Id = Guid.Parse("30000000-0000-0000-0000-000000000008"), Code = "W08", Name = "Sinh viên có nguy cơ", Description = "Cảnh báo sinh viên vắng nhiều, điểm quá trình thấp có nguy cơ rớt môn.", Category = "Academic", DefaultPriority = 1, DefaultSize = "6x4", DefaultWidth = 6, DefaultHeight = 4, Configuration = "{\"severity\":\"warning\",\"endpoint\":\"/api/widgets/at-risk-students\"}", Status = WidgetStatuses.Active, CreatedAt = baseTime, UpdatedAt = baseTime };
        var w09 = new Widget { Id = Guid.Parse("30000000-0000-0000-0000-000000000009"), Code = "W09", Name = "Lịch giảng dạy", Description = "Thời khóa biểu lịch dạy trong tuần, phòng học và ca giảng dạy của giảng viên.", Category = "Schedule", DefaultPriority = 4, DefaultSize = "6x4", DefaultWidth = 6, DefaultHeight = 4, Configuration = "{\"view\":\"weekly\",\"endpoint\":\"/api/widgets/teaching-schedule\"}", Status = WidgetStatuses.Active, CreatedAt = baseTime, UpdatedAt = baseTime };

        var w10 = new Widget { Id = Guid.Parse("30000000-0000-0000-0000-000000000010"), Code = "W10", Name = "Điểm học tập cá nhân", Description = "Bảng điểm các học phần đang học, điểm quá trình, điểm thành phần và điểm TB.", Category = "Academic", DefaultPriority = 1, DefaultSize = "6x4", DefaultWidth = 6, DefaultHeight = 4, Configuration = "{\"endpoint\":\"/api/widgets/student-grades\"}", Status = WidgetStatuses.Active, CreatedAt = baseTime, UpdatedAt = baseTime };
        var w11 = new Widget { Id = Guid.Parse("30000000-0000-0000-0000-000000000011"), Code = "W11", Name = "Bài tập sắp đến hạn", Description = "Danh sách bài tập cần nộp, đếm ngược thời gian và nút nộp bài trực tuyến.", Category = "Schedule", DefaultPriority = 2, DefaultSize = "6x4", DefaultWidth = 6, DefaultHeight = 4, Configuration = "{\"daysAhead\":7,\"endpoint\":\"/api/widgets/student-assignments\"}", Status = WidgetStatuses.Active, CreatedAt = baseTime, UpdatedAt = baseTime };
        var w12 = new Widget { Id = Guid.Parse("30000000-0000-0000-0000-000000000012"), Code = "W12", Name = "Tiến độ học tập cá nhân", Description = "Tiến độ tích lũy tín chỉ, tiến độ chuẩn đầu ra và đồ thị GPA qua các kỳ.", Category = "Academic", DefaultPriority = 3, DefaultSize = "6x4", DefaultWidth = 6, DefaultHeight = 4, Configuration = "{\"chartType\":\"gauge\",\"endpoint\":\"/api/widgets/student-progress\"}", Status = WidgetStatuses.Active, CreatedAt = baseTime, UpdatedAt = baseTime };
        var w13 = new Widget { Id = Guid.Parse("30000000-0000-0000-0000-000000000013"), Code = "W13", Name = "Lịch học", Description = "Thời khóa biểu các lớp học phần, phòng học và thông báo đổi lịch trong ngày.", Category = "Schedule", DefaultPriority = 4, DefaultSize = "6x4", DefaultWidth = 6, DefaultHeight = 4, Configuration = "{\"view\":\"calendar\",\"endpoint\":\"/api/widgets/student-schedule\"}", Status = WidgetStatuses.Active, CreatedAt = baseTime, UpdatedAt = baseTime };

        var w14 = new Widget { Id = Guid.Parse("30000000-0000-0000-0000-000000000014"), Code = "W14", Name = "Thông báo", Description = "Bảng tin thông báo chung từ nhà trường và khoa theo quyền của vai trò.", Category = "Notification", DefaultPriority = 1, DefaultSize = "6x3", DefaultWidth = 6, DefaultHeight = 3, Configuration = "{\"maxItems\":5,\"endpoint\":\"/api/dashboard/overview\"}", Status = WidgetStatuses.Active, CreatedAt = baseTime, UpdatedAt = baseTime };
        var w15 = new Widget { Id = Guid.Parse("30000000-0000-0000-0000-000000000015"), Code = "W15", Name = "Công việc ưu tiên", Description = "Danh sách tác vụ cần xử lý ngay theo vai trò (duyệt điểm, nộp bài, xem lịch).", Category = "Academic", DefaultPriority = 2, DefaultSize = "6x3", DefaultWidth = 6, DefaultHeight = 3, Configuration = "{\"maxItems\":5,\"endpoint\":\"/api/widgets/priority-tasks\"}", Status = WidgetStatuses.Active, CreatedAt = baseTime, UpdatedAt = baseTime };

        db.Widgets.AddRange(w01, w02, w03, w04, w05, w06, w07, w08, w09, w10, w11, w12, w13, w14, w15);
        await db.SaveChangesAsync(ct);

        // 4. Seed Permissions (D1 RolePriorityOrder is distinct from D0 Widget.Code ASC for all 3 roles)
        var permissions = new List<WidgetRolePermission>
        {
            // Leadership: D0 = [W01,W02,W03,W04,W14,W15] vs D1 = [W02,W03,W15,W04,W01,W14]
            new() { WidgetId = w01.Id, RoleId = LeadershipRoleId, IsAllowed = true, IsDefaultForRole = true, IsMandatoryForRole = true, RolePriorityOrder = CanonicalD1RolePriorityOrders[(LeadershipRoleId, "W01")], CreatedAt = baseTime },
            new() { WidgetId = w02.Id, RoleId = LeadershipRoleId, IsAllowed = true, IsDefaultForRole = true, IsMandatoryForRole = true, RolePriorityOrder = CanonicalD1RolePriorityOrders[(LeadershipRoleId, "W02")], CreatedAt = baseTime },
            new() { WidgetId = w03.Id, RoleId = LeadershipRoleId, IsAllowed = true, IsDefaultForRole = true, IsMandatoryForRole = false, RolePriorityOrder = CanonicalD1RolePriorityOrders[(LeadershipRoleId, "W03")], CreatedAt = baseTime },
            new() { WidgetId = w04.Id, RoleId = LeadershipRoleId, IsAllowed = true, IsDefaultForRole = true, IsMandatoryForRole = false, RolePriorityOrder = CanonicalD1RolePriorityOrders[(LeadershipRoleId, "W04")], CreatedAt = baseTime },
            new() { WidgetId = w14.Id, RoleId = LeadershipRoleId, IsAllowed = true, IsDefaultForRole = true, IsMandatoryForRole = true, RolePriorityOrder = CanonicalD1RolePriorityOrders[(LeadershipRoleId, "W14")], CreatedAt = baseTime },
            new() { WidgetId = w15.Id, RoleId = LeadershipRoleId, IsAllowed = true, IsDefaultForRole = true, IsMandatoryForRole = false, RolePriorityOrder = CanonicalD1RolePriorityOrders[(LeadershipRoleId, "W15")], CreatedAt = baseTime },

            // Lecturer: D0 = [W05,W06,W07,W08,W09,W14,W15] vs D1 = [W08,W09,W15,W05,W06,W07,W14]
            new() { WidgetId = w05.Id, RoleId = LecturerRoleId, IsAllowed = true, IsDefaultForRole = true, IsMandatoryForRole = true, RolePriorityOrder = CanonicalD1RolePriorityOrders[(LecturerRoleId, "W05")], CreatedAt = baseTime },
            new() { WidgetId = w06.Id, RoleId = LecturerRoleId, IsAllowed = true, IsDefaultForRole = true, IsMandatoryForRole = false, RolePriorityOrder = CanonicalD1RolePriorityOrders[(LecturerRoleId, "W06")], CreatedAt = baseTime },
            new() { WidgetId = w07.Id, RoleId = LecturerRoleId, IsAllowed = true, IsDefaultForRole = true, IsMandatoryForRole = false, RolePriorityOrder = CanonicalD1RolePriorityOrders[(LecturerRoleId, "W07")], CreatedAt = baseTime },
            new() { WidgetId = w08.Id, RoleId = LecturerRoleId, IsAllowed = true, IsDefaultForRole = true, IsMandatoryForRole = true, RolePriorityOrder = CanonicalD1RolePriorityOrders[(LecturerRoleId, "W08")], CreatedAt = baseTime },
            new() { WidgetId = w09.Id, RoleId = LecturerRoleId, IsAllowed = true, IsDefaultForRole = true, IsMandatoryForRole = true, RolePriorityOrder = CanonicalD1RolePriorityOrders[(LecturerRoleId, "W09")], CreatedAt = baseTime },
            new() { WidgetId = w14.Id, RoleId = LecturerRoleId, IsAllowed = true, IsDefaultForRole = true, IsMandatoryForRole = true, RolePriorityOrder = CanonicalD1RolePriorityOrders[(LecturerRoleId, "W14")], CreatedAt = baseTime },
            new() { WidgetId = w15.Id, RoleId = LecturerRoleId, IsAllowed = true, IsDefaultForRole = true, IsMandatoryForRole = false, RolePriorityOrder = CanonicalD1RolePriorityOrders[(LecturerRoleId, "W15")], CreatedAt = baseTime },

            // Student: D0 = [W10,W11,W12,W13,W14,W15] vs D1 = [W11,W13,W15,W10,W12,W14]
            new() { WidgetId = w10.Id, RoleId = StudentRoleId, IsAllowed = true, IsDefaultForRole = true, IsMandatoryForRole = true, RolePriorityOrder = CanonicalD1RolePriorityOrders[(StudentRoleId, "W10")], CreatedAt = baseTime },
            new() { WidgetId = w11.Id, RoleId = StudentRoleId, IsAllowed = true, IsDefaultForRole = true, IsMandatoryForRole = true, RolePriorityOrder = CanonicalD1RolePriorityOrders[(StudentRoleId, "W11")], CreatedAt = baseTime },
            new() { WidgetId = w12.Id, RoleId = StudentRoleId, IsAllowed = true, IsDefaultForRole = true, IsMandatoryForRole = false, RolePriorityOrder = CanonicalD1RolePriorityOrders[(StudentRoleId, "W12")], CreatedAt = baseTime },
            new() { WidgetId = w13.Id, RoleId = StudentRoleId, IsAllowed = true, IsDefaultForRole = true, IsMandatoryForRole = true, RolePriorityOrder = CanonicalD1RolePriorityOrders[(StudentRoleId, "W13")], CreatedAt = baseTime },
            new() { WidgetId = w14.Id, RoleId = StudentRoleId, IsAllowed = true, IsDefaultForRole = true, IsMandatoryForRole = true, RolePriorityOrder = CanonicalD1RolePriorityOrders[(StudentRoleId, "W14")], CreatedAt = baseTime },
            new() { WidgetId = w15.Id, RoleId = StudentRoleId, IsAllowed = true, IsDefaultForRole = true, IsMandatoryForRole = false, RolePriorityOrder = CanonicalD1RolePriorityOrders[(StudentRoleId, "W15")], CreatedAt = baseTime }
        };
        db.WidgetRolePermissions.AddRange(permissions);
        await db.SaveChangesAsync(ct);

        // 5. Seed ExperimentTasks (T1 -> T4)
        var tasks = new List<ExperimentTask>
        {
            new() { Id = Guid.Parse("72000000-0000-0000-0000-000000000001"), TaskCode = "T1", RoleId = LecturerRoleId, TargetWidgetId = w06.Id, Title = "Xác định lớp có tỷ lệ nộp bài thấp nhất", Instruction = "Khai thác Widget W06 (Tỷ lệ nộp bài) để xác định mã lớp học phần có tỷ lệ sinh viên nộp bài thấp nhất trong đợt nộp hiện tại.", ExpectedDurationSeconds = 45, DifficultyLevel = "EASY", IsActive = true },
            new() { Id = Guid.Parse("72000000-0000-0000-0000-000000000002"), TaskCode = "T2", RoleId = LecturerRoleId, TargetWidgetId = w07.Id, Title = "Tìm học phần có điểm trung bình thấp nhất", Instruction = "Khai thác Widget W07 (Phân bố điểm lớp) để tìm ra môn học có tỷ lệ điểm dưới trung bình cao nhất cần chú ý.", ExpectedDurationSeconds = 60, DifficultyLevel = "MEDIUM", IsActive = true },
            new() { Id = Guid.Parse("72000000-0000-0000-0000-000000000003"), TaskCode = "T3", RoleId = LecturerRoleId, TargetWidgetId = w08.Id, Title = "Xác định số sinh viên có nguy cơ", Instruction = "Khai thác Widget W08 (Sinh viên có nguy cơ) để thống kê chính xác số sinh viên vắng trên 20% và điểm quá trình dưới 4.0.", ExpectedDurationSeconds = 40, DifficultyLevel = "EASY", IsActive = true },
            new() { Id = Guid.Parse("72000000-0000-0000-0000-000000000004"), TaskCode = "T4", RoleId = LecturerRoleId, TargetWidgetId = w05.Id, Title = "Xác định bài tập đến hạn gần nhất", Instruction = "Khai thác Widget W05 (Tiến độ bài tập) để xác định bài tập có hạn nộp kế tiếp cần đôn đốc chấm bài.", ExpectedDurationSeconds = 30, DifficultyLevel = "EASY", IsActive = true }
        };
        db.ExperimentTasks.AddRange(tasks);
        await db.SaveChangesAsync(ct);
    }

    /// <summary>
    /// Idempotently synchronizes WidgetRolePermissions.RolePriorityOrder for existing databases
    /// so D1 (Role-based) is guaranteed to differ from D0 (Fixed catalog Widget.Code ASC).
    /// </summary>
    public static async Task EnsureDistinctD1RolePrioritiesAsync(ApplicationDbContext db, CancellationToken ct = default)
    {
        var permsWithWidgets = await (from p in db.WidgetRolePermissions
                                      join w in db.Widgets.AsNoTracking() on p.WidgetId equals w.Id
                                      select new { Permission = p, WidgetCode = w.Code })
                                     .ToListAsync(ct);

        var changed = false;
        foreach (var entry in permsWithWidgets)
        {
            if (CanonicalD1RolePriorityOrders.TryGetValue((entry.Permission.RoleId, entry.WidgetCode), out var targetOrder)
                && entry.Permission.RolePriorityOrder != targetOrder)
            {
                entry.Permission.RolePriorityOrder = targetOrder;
                changed = true;
            }
        }

        if (changed)
        {
            await db.SaveChangesAsync(ct);
        }
    }
}
