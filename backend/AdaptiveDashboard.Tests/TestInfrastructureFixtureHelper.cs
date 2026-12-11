using System.Security.Claims;
using AdaptiveDashboard.Backend.Data;
using AdaptiveDashboard.Backend.Entities;
using AdaptiveDashboard.Backend.Models;
using AdaptiveDashboard.Backend.Seeding;
using AdaptiveDashboard.Backend.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AdaptiveDashboard.Tests;

/// <summary>
/// No-op IEmailService for isolated integration test hosts (satisfies AuthController DI without sending real SMTP mail).
/// </summary>
public sealed class NoOpEmailService : IEmailService
{
    public Task<bool> SendAdminLoginOtpAsync(string toEmail, string adminName, string otpCode, int expiryMinutes, CancellationToken ct = default)
        => Task.FromResult(true);

    public Task<bool> SendMemberInvitationAsync(string toEmail, string memberName, string roleName, string invitationUrl, int expiryHours, CancellationToken ct = default)
        => Task.FromResult(true);

    public Task<bool> SendPasswordResetAsync(string toEmail, string memberName, string resetUrl, int expiryHours, CancellationToken ct = default)
        => Task.FromResult(true);

    public Task<bool> SendAccountStatusNoticeAsync(string toEmail, string memberName, string statusTitle, string message, CancellationToken ct = default)
        => Task.FromResult(true);

    public Task<(bool Success, string Message)> SendTestEmailAsync(string toEmail, CancellationToken ct = default)
        => Task.FromResult((true, "NoOp test email"));
}

/// <summary>
/// Shared isolated-DB test infrastructure helper.
/// Provisions independent, active, email-verified test accounts and scoped academic test fixtures
/// strictly on an isolated test database (NEVER on adaptive_dashboard_db).
/// </summary>
public static class TestInfrastructureFixtureHelper
{
    public const string TestPassword = "IsoTestAccount_Pass_2026!#";

    /// <summary>
    /// Phase 4.1 (P1-01): Dedicated non-production JWT signing key for isolated test hosts only.
    /// Distinct from the compromised legacy key in JwtSigningKeyResolver.CompromisedSigningKeys.
    /// </summary>
    public const string TestOnlyJwtKey = "IsolatedTestHostOnly_NotForProduction_JwtKey_Phase41_2026_Secure64B!";

    private static readonly HashSet<string> AllowedTestHosts = new(StringComparer.OrdinalIgnoreCase)
    {
        "localhost",
        "127.0.0.1",
        "::1"
    };

    private static readonly HashSet<string> ForbiddenDatabaseNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "adaptive_dashboard_db",
        "postgres",
        "template0",
        "template1"
    };

    /// <summary>
    /// Phase 4.1 (P1-10 / B-10): Centralized fail-closed validator for PostgreSQL test connection strings.
    /// Never falls back to any default/live database and never exposes credentials in error messages.
    /// </summary>
    public static bool TryValidateTestConnectionString(
        string? rawConnectionString,
        out string? validatedConnectionString,
        out string? errorReason)
    {
        validatedConnectionString = null;
        errorReason = null;

        if (string.IsNullOrWhiteSpace(rawConnectionString))
        {
            errorReason = "Isolated test PostgreSQL connection string is required via ADAPTIVE_DASHBOARD_TEST_DB_CONNECTION " +
                          "(or ADAPTIVE_DASHBOARD_ISOLATED_TEST_DB_CONNECTION). Fallback to live/default database is disabled (fail-closed).";
            return false;
        }

        Npgsql.NpgsqlConnectionStringBuilder csb;
        try
        {
            csb = new Npgsql.NpgsqlConnectionStringBuilder(rawConnectionString);
        }
        catch (Exception)
        {
            errorReason = "Invalid PostgreSQL test connection string format (credentials redacted).";
            return false;
        }

        var host = (csb.Host ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(host) || !AllowedTestHosts.Contains(host))
        {
            errorReason = $"Safety abort: Test database host '{host}' is not in the local allowlist (localhost, 127.0.0.1, ::1).";
            return false;
        }

        var dbName = (csb.Database ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(dbName) || ForbiddenDatabaseNames.Contains(dbName))
        {
            errorReason = $"Safety abort: Refused to run tests against forbidden/live database '{dbName}'.";
            return false;
        }

        if (!dbName.Contains("test", StringComparison.OrdinalIgnoreCase))
        {
            errorReason = $"Safety abort: Test database name '{dbName}' must contain 'test' (e.g., adaptive_dashboard_test_isolated).";
            return false;
        }

        validatedConnectionString = rawConnectionString;
        return true;
    }

    /// <summary>
    /// Resolves and strictly validates the isolated test database connection string from environment variables.
    /// Throws InvalidOperationException (fail-closed) when missing or pointing to an unsafe database.
    /// </summary>
    public static string ResolveIsolatedTestConnectionStringOrThrow()
    {
        var raw = Environment.GetEnvironmentVariable("ADAPTIVE_DASHBOARD_TEST_DB_CONNECTION")
                  ?? Environment.GetEnvironmentVariable("ADAPTIVE_DASHBOARD_ISOLATED_TEST_DB_CONNECTION");

        if (!TryValidateTestConnectionString(raw, out var validated, out var errorReason))
        {
            throw new InvalidOperationException(errorReason);
        }

        return validated!;
    }

    public static readonly Guid TestLeadershipUserId = Guid.Parse("99000000-0000-0000-0000-000000000001");
    public static readonly Guid TestLecturer1UserId = Guid.Parse("99000000-0000-0000-0000-000000000002");
    public static readonly Guid TestLecturer2UserId = Guid.Parse("99000000-0000-0000-0000-000000000003");
    public static readonly Guid TestStudent1UserId = Guid.Parse("99000000-0000-0000-0000-000000000011");
    public static readonly Guid TestStudent2UserId = Guid.Parse("99000000-0000-0000-0000-000000000012");
    public static readonly Guid TestStudent3UserId = Guid.Parse("99000000-0000-0000-0000-000000000013");

    public const string TestLeadershipUserName = "iso.leader.test";
    public const string TestLecturer1UserName = "iso.lecturer1.test";
    public const string TestLecturer2UserName = "iso.lecturer2.test";
    public const string TestStudent1UserName = "ISO_STU_001";
    public const string TestStudent2UserName = "ISO_STU_002";
    public const string TestStudent3UserName = "ISO_STU_003";

    public const string TestAssignedClassCode = "TESTCLASS_A";
    public const string TestForeignClassCode = "KTPMK23A";

    public static readonly Guid TestAssignedClassId = Guid.Parse("99100000-0000-0000-0000-000000000001");
    public static readonly Guid TestStudent1EntityId = Guid.Parse("99200000-0000-0000-0000-000000000001");
    public static readonly Guid TestStudent2EntityId = Guid.Parse("99200000-0000-0000-0000-000000000002");
    public static readonly Guid TestStudent3EntityId = Guid.Parse("99200000-0000-0000-0000-000000000003");

    /// <summary>
    /// Safety guard: refuses to write test fixtures unless the active connection targets an isolated test database.
    /// </summary>
    public static void AssertTargetingIsolatedTestDatabase(ApplicationDbContext db)
    {
        var dbName = db.Database.GetDbConnection().Database?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(dbName) ||
            string.Equals(dbName, "adaptive_dashboard_db", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(dbName, "postgres", StringComparison.OrdinalIgnoreCase) ||
            (!dbName.Contains("test", StringComparison.OrdinalIgnoreCase) &&
             !dbName.Contains("isolated", StringComparison.OrdinalIgnoreCase)))
        {
            throw new InvalidOperationException(
                $"Safety abort: Refused to seed test accounts against non-isolated database '{dbName}'.");
        }
    }

    /// <summary>
    /// Attaches the same active/verified/non-demo JWT validation event used in production Program.cs.
    /// </summary>
    public static JwtBearerEvents CreateProductionParityJwtEvents()
    {
        return new JwtBearerEvents
        {
            OnTokenValidated = async context =>
            {
                var db = context.HttpContext.RequestServices.GetRequiredService<ApplicationDbContext>();
                var subClaim = context.Principal?.FindFirst(ClaimTypes.NameIdentifier)?.Value;
                var roleClaim = context.Principal?.FindFirst(ClaimTypes.Role)?.Value
                    ?? context.Principal?.FindFirst("role")?.Value;

                if (!Guid.TryParse(subClaim, out var userId) || string.IsNullOrWhiteSpace(roleClaim))
                {
                    context.Fail("Invalid token claims.");
                    return;
                }

                var userRecord = await (from u in db.Users.AsNoTracking()
                                        join ur in db.UserRoles.AsNoTracking() on u.Id equals ur.UserId
                                        join r in db.Roles.AsNoTracking() on ur.RoleId equals r.Id
                                        where u.Id == userId && r.Code == roleClaim
                                        select new { u.IsActive, u.EmailConfirmed, u.AccountStatus, u.IsDemoAccount })
                                       .FirstOrDefaultAsync(context.HttpContext.RequestAborted);

                if (userRecord == null ||
                    userRecord.IsDemoAccount ||
                    userRecord.AccountStatus == AccountStatuses.DemoDisabled ||
                    !userRecord.EmailConfirmed ||
                    !userRecord.IsActive ||
                    userRecord.AccountStatus != AccountStatuses.Active)
                {
                    context.Fail("Account is not active, verified, or permitted.");
                }
            }
        };
    }

    /// <summary>
    /// G1 STEP 1 (test isolation): serializes concurrent fixture seeding across test classes
    /// that share the same fixed-GUID fixture users (7 classes call this helper). Prevents the
    /// check-then-insert duplicate-key race (PK_AspNetUsers 23505) under parallel collections.
    /// </summary>
    private static readonly SemaphoreSlim FixtureSeedGate = new(1, 1);

    /// <summary>
    /// Idempotently creates independent, active, email-verified test users, roles, class, students,
    /// courses, enrollments, and grades strictly on the isolated test database.
    /// </summary>
    public static async Task EnsureIndependentTestAccountsAndFixturesAsync(
        ApplicationDbContext db,
        IPasswordHasher<ApplicationUser> hasher,
        CancellationToken ct = default)
    {
        AssertTargetingIsolatedTestDatabase(db);

        await FixtureSeedGate.WaitAsync(ct);
        try
        {

        // 1. Independent active, verified, non-demo test users
        await EnsureTestUserAsync(db, hasher, TestLeadershipUserId, TestLeadershipUserName, "iso.leader@test.adaptivedashboard.local", "Test Leadership User", DatabaseSeeder.LeadershipRoleId, "SUBJ_TEST_LEAD_01", ct);
        await EnsureTestUserAsync(db, hasher, TestLecturer1UserId, TestLecturer1UserName, "iso.lecturer1@test.adaptivedashboard.local", "Test Lecturer 1", DatabaseSeeder.LecturerRoleId, "SUBJ_TEST_LEC_01", ct);
        await EnsureTestUserAsync(db, hasher, TestLecturer2UserId, TestLecturer2UserName, "iso.lecturer2@test.adaptivedashboard.local", "Test Lecturer 2", DatabaseSeeder.LecturerRoleId, "SUBJ_TEST_LEC_02", ct);
        await EnsureTestUserAsync(db, hasher, TestStudent1UserId, TestStudent1UserName, "iso.stu001@test.adaptivedashboard.local", "Test Student 1", DatabaseSeeder.StudentRoleId, "SUBJ_TEST_STU_01", ct);
        await EnsureTestUserAsync(db, hasher, TestStudent2UserId, TestStudent2UserName, "iso.stu002@test.adaptivedashboard.local", "Test Student 2", DatabaseSeeder.StudentRoleId, "SUBJ_TEST_STU_02", ct);
        await EnsureTestUserAsync(db, hasher, TestStudent3UserId, TestStudent3UserName, "iso.stu003@test.adaptivedashboard.local", "Test Student 3", DatabaseSeeder.StudentRoleId, "SUBJ_TEST_STU_03", ct);

        await db.SaveChangesAsync(ct);

        // 2. Independent AcademicClass TESTCLASS_A assigned to TestLecturer1UserId
        var testClass = await db.AcademicClasses.FirstOrDefaultAsync(c => c.ClassCode == TestAssignedClassCode, ct);
        if (testClass == null)
        {
            testClass = new AcademicClass
            {
                Id = TestAssignedClassId,
                ClassCode = TestAssignedClassCode,
                ClassName = "Isolated Test Class A",
                Department = "Khoa Công nghệ Thông tin",
                CohortYear = 2024,
                AdvisorUserId = TestLecturer1UserId
            };
            db.AcademicClasses.Add(testClass);
            await db.SaveChangesAsync(ct);
        }

        // 3. Independent Students in TESTCLASS_A (3 students -> 10 enrollments for stu1+stu2, 5 per student)
        await EnsureTestStudentEntityAsync(db, TestStudent1EntityId, TestStudent1UserId, TestStudent1UserName, testClass.Id, 3.60, 15, AcademicStatuses.Honors, ct);
        await EnsureTestStudentEntityAsync(db, TestStudent2EntityId, TestStudent2UserId, TestStudent2UserName, testClass.Id, 2.80, 15, AcademicStatuses.Normal, ct);
        await EnsureTestStudentEntityAsync(db, TestStudent3EntityId, TestStudent3UserId, TestStudent3UserName, testClass.Id, 3.10, 15, AcademicStatuses.Normal, ct);
        await db.SaveChangesAsync(ct);

        // 4. Five independent test courses taught by TestLecturer1UserId (TST001..TST005)
        var testCourseIds = new List<Guid>();
        for (int i = 1; i <= 5; i++)
        {
            var courseId = Guid.Parse($"99300000-0000-0000-0000-00000000000{i}");
            var courseCode = $"TST00{i}";
            var course = await db.Courses.FirstOrDefaultAsync(c => c.CourseCode == courseCode, ct);
            if (course == null)
            {
                course = new Course
                {
                    Id = courseId,
                    CourseCode = courseCode,
                    CourseName = $"Isolated Test Course {i}",
                    Department = "Khoa Công nghệ Thông tin",
                    Credits = 3,
                    Semester = "2024-2",
                    LecturerUserId = TestLecturer1UserId,
                    ScheduleInfo = "T2 (07:30-11:00)"
                };
                db.Courses.Add(course);
            }
            testCourseIds.Add(course.Id);
        }
        await db.SaveChangesAsync(ct);

        // 5. Ensure 5 personal enrollments + grades for TestStudent1 and TestStudent2
        await EnsureStudentEnrollmentsAsync(db, TestStudent1EntityId, testCourseIds, baseScore: 8.6, ct);
        await EnsureStudentEnrollmentsAsync(db, TestStudent2EntityId, testCourseIds, baseScore: 7.2, ct);
        await db.SaveChangesAsync(ct);
        }
        finally
        {
            FixtureSeedGate.Release();
        }
    }

    private static async Task EnsureTestUserAsync(
        ApplicationDbContext db,
        IPasswordHasher<ApplicationUser> hasher,
        Guid userId,
        string userName,
        string email,
        string fullName,
        Guid roleId,
        string anonymizedCode,
        CancellationToken ct)
    {
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == userId, ct);
        if (user == null)
        {
            user = new ApplicationUser
            {
                Id = userId,
                UserName = userName,
                NormalizedUserName = userName.ToUpperInvariant(),
                Email = email,
                NormalizedEmail = email.ToUpperInvariant(),
                EmailConfirmed = true,
                SecurityStamp = Guid.NewGuid().ToString("N"),
                ConcurrencyStamp = Guid.NewGuid().ToString("N"),
                FullName = fullName,
                Department = "Khoa Công nghệ Thông tin",
                IsActive = true,
                AccountStatus = AccountStatuses.Active,
                IsDemoAccount = false,
                LockoutEnabled = false,
                LockoutEnd = null,
                ResearchConsent = true,
                ResearchConsentAt = DateTimeOffset.UtcNow,
                AnonymizedSubjectCode = anonymizedCode,
                ActivatedAt = DateTimeOffset.UtcNow,
                CreatedAt = DateTimeOffset.UtcNow,
                UpdatedAt = DateTimeOffset.UtcNow
            };
            user.PasswordHash = hasher.HashPassword(user, TestPassword);
            db.Users.Add(user);
        }
        else
        {
            user.IsActive = true;
            user.EmailConfirmed = true;
            user.AccountStatus = AccountStatuses.Active;
            user.IsDemoAccount = false;
            user.LockoutEnabled = false;
            user.LockoutEnd = null;
            if (string.IsNullOrWhiteSpace(user.PasswordHash))
            {
                user.PasswordHash = hasher.HashPassword(user, TestPassword);
            }
        }

        bool hasRole = await db.UserRoles.AnyAsync(ur => ur.UserId == userId && ur.RoleId == roleId, ct);
        if (!hasRole)
        {
            db.UserRoles.Add(new ApplicationUserRole { UserId = userId, RoleId = roleId });
        }
    }

    private static async Task EnsureTestStudentEntityAsync(
        ApplicationDbContext db,
        Guid studentId,
        Guid userId,
        string studentCode,
        Guid classId,
        double currentGpa,
        int credits,
        string academicStatus,
        CancellationToken ct)
    {
        var exists = await db.Students.AnyAsync(s => s.StudentCode == studentCode, ct);
        if (!exists)
        {
            db.Students.Add(new Student
            {
                Id = studentId,
                UserId = userId,
                StudentCode = studentCode,
                AcademicClassId = classId,
                Major = "Công nghệ Thông tin",
                DateOfBirth = "2005-01-15",
                Gender = "Nam",
                CurrentGpa = currentGpa,
                TotalCredits = credits,
                AcademicStatus = academicStatus
            });
        }
    }

    private static async Task EnsureStudentEnrollmentsAsync(
        ApplicationDbContext db,
        Guid studentEntityId,
        List<Guid> courseIds,
        double baseScore,
        CancellationToken ct)
    {
        foreach (var courseId in courseIds)
        {
            var enrollment = await db.Enrollments
                .FirstOrDefaultAsync(e => e.StudentId == studentEntityId && e.CourseId == courseId, ct);
            if (enrollment == null)
            {
                enrollment = new Enrollment
                {
                    Id = Guid.NewGuid(),
                    StudentId = studentEntityId,
                    CourseId = courseId,
                    AttendanceRate = 95.0,
                    MidtermScore = baseScore,
                    FinalScore = baseScore,
                    TotalScore = baseScore,
                    LetterGrade = baseScore >= 8.5 ? "A" : "B",
                    IsPassed = true
                };
                db.Enrollments.Add(enrollment);
            }
        }
    }
}
