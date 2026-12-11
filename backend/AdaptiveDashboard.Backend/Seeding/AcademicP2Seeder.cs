using AdaptiveDashboard.Backend.Data;
using AdaptiveDashboard.Backend.Entities;
using AdaptiveDashboard.Backend.Models;
using AdaptiveDashboard.Backend.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace AdaptiveDashboard.Backend.Seeding;

public static class AcademicP2Seeder
{
    public const string PrimaryClassCode = "CNTTK23M";
    public const string SecondaryClassCode = "KTPMK23A";
    public const string DefaultSemester = "2024-2";
    public const string DefaultDepartment = "Khoa Công nghệ thông tin";
    public const string DefaultMajor = "Công nghệ thông tin";

    /// <summary>
    /// Converts a 10-point course score to the 4.0 credit-grade point scale
    /// with A+ (>=9.5 -> 4.0) and A (8.5..9.4 -> 3.7) distinction.
    /// </summary>
    public static double ConvertScore10ToGradePoint4(double score10) => score10 switch
    {
        >= 9.5 => 4.0,
        >= 8.5 => 3.7,
        >= 8.0 => 3.5,
        >= 7.0 => 3.0,
        >= 6.5 => 2.5,
        >= 5.5 => 2.0,
        >= 5.0 => 1.5,
        >= 4.0 => 1.0,
        _ => 0.0
    };

    public static string ConvertScore10ToLetterGrade(double score10) => score10 switch
    {
        >= 9.5 => "A+",
        >= 8.5 => "A",
        >= 8.0 => "B+",
        >= 7.0 => "B",
        >= 6.5 => "C+",
        >= 5.5 => "C",
        >= 5.0 => "D+",
        >= 4.0 => "D",
        _ => "F"
    };

    public static (double Gpa4, double Gpa10, int TotalCredits, string AcademicStatus) CalculateStudentGpa(
        IEnumerable<(double TotalScore, int Credits)> gradedCourses)
    {
        var items = gradedCourses.Where(x => x.Credits > 0).ToList();
        if (items.Count == 0)
        {
            return (0.0, 0.0, 0, AcademicStatuses.Normal);
        }

        var totalCredits = items.Sum(x => x.Credits);
        var weightedSum10 = items.Sum(x => x.TotalScore * x.Credits);
        var weightedSum4 = items.Sum(x => ConvertScore10ToGradePoint4(x.TotalScore) * x.Credits);

        var gpa10 = Math.Round(weightedSum10 / totalCredits, 2);
        var gpa4 = Math.Round(weightedSum4 / totalCredits, 2);

        var status = gpa4 >= 3.60
            ? AcademicStatuses.Honors
            : gpa4 < 2.00
                ? AcademicStatuses.Warning
                : AcademicStatuses.Normal;

        return (gpa4, gpa10, totalCredits, status);
    }

    public static string DetermineAcademicStatus(double gpa4)
    {
        return gpa4 >= 3.60
            ? AcademicStatuses.Honors
            : gpa4 < 2.00
                ? AcademicStatuses.Warning
                : AcademicStatuses.Normal;
    }

    public static async Task EnsureSchemaAndSeedAsync(
        ApplicationDbContext db,
        IConfiguration? config = null,
        ILogger? logger = null,
        CancellationToken ct = default)
    {
        // Schema/DDL execution intentionally removed from startup seeder (Phase 2 - Group A).
        // Administrators must apply manual transactional SQL migrations under Data/SqlMigrations/ before starting the Backend.

        // Ensure base roles & demo users exist first
        await DatabaseSeeder.SeedAsync(db, ct);

        // Bootstrap Initial Master Admin account securely
        var adminHasher = new PasswordHasher<ApplicationUser>();
        var effectiveLogger = logger ?? Microsoft.Extensions.Logging.Abstractions.NullLogger.Instance;
        var effectiveConfig = config ?? new ConfigurationBuilder().Build();
        await AdminBootstrapService.BootstrapInitialAdminAsync(db, effectiveConfig, adminHasher, effectiveLogger, ct);

        // 2. Seed AcademicClasses (CNTTK23M + KTPMK23A)
        var cnttClass = await db.AcademicClasses
            .FirstOrDefaultAsync(c => c.ClassCode == PrimaryClassCode, ct);

        if (cnttClass == null)
        {
            cnttClass = new AcademicClass
            {
                Id = Guid.Parse("71000000-0000-0000-0000-000000000001"),
                ClassCode = PrimaryClassCode,
                ClassName = "CNTT K23M",
                Department = DefaultDepartment,
                CohortYear = 2024,
                AdvisorUserId = DatabaseSeeder.Lecturer1UserId
            };
            db.AcademicClasses.Add(cnttClass);
        }
        else
        {
            cnttClass.ClassName = "CNTT K23M";
            cnttClass.Department = DefaultDepartment;
            cnttClass.AdvisorUserId = DatabaseSeeder.Lecturer1UserId;
        }

        var ktpmClass = await db.AcademicClasses
            .FirstOrDefaultAsync(c => c.ClassCode == SecondaryClassCode, ct);

        if (ktpmClass == null)
        {
            ktpmClass = new AcademicClass
            {
                Id = Guid.Parse("71000000-0000-0000-0000-000000000002"),
                ClassCode = SecondaryClassCode,
                ClassName = "KTPM K23A",
                Department = DefaultDepartment,
                CohortYear = 2024,
                AdvisorUserId = DatabaseSeeder.Lecturer1UserId
            };
            db.AcademicClasses.Add(ktpmClass);
        }

        await db.SaveChangesAsync(ct);

        // 3. Seed 5 Core Courses for CNTTK23M (IT001..IT005) + 1 course for KTPMK23A (SE001)
        var courseDefinitions = new[]
        {
            new
            {
                Id = Guid.Parse("72000000-0000-0000-0000-000000000001"),
                Code = "IT001",
                Name = "Lập trình hướng đối tượng",
                Credits = 3,
                LecturerId = DatabaseSeeder.Lecturer1UserId,
                ScheduleInfo = "T2 Sáng (07:30-11:00) - Phòng A201"
            },
            new
            {
                Id = Guid.Parse("72000000-0000-0000-0000-000000000002"),
                Code = "IT002",
                Name = "Cơ sở dữ liệu",
                Credits = 3,
                LecturerId = DatabaseSeeder.Lecturer1UserId,
                ScheduleInfo = "T2 Chiều (13:30-17:00) - Phòng A201 & T6 Sáng - Lab B102"
            },
            new
            {
                Id = Guid.Parse("72000000-0000-0000-0000-000000000003"),
                Code = "IT003",
                Name = "Mạng máy tính",
                Credits = 3,
                LecturerId = DatabaseSeeder.Lecturer2UserId,
                ScheduleInfo = "T3 Sáng (07:30-11:00) - Phòng A302"
            },
            new
            {
                Id = Guid.Parse("72000000-0000-0000-0000-000000000004"),
                Code = "IT004",
                Name = "Phát triển ứng dụng Web",
                Credits = 3,
                LecturerId = DatabaseSeeder.Lecturer1UserId,
                ScheduleInfo = "T4 Chiều (13:30-17:00) - Lab B104"
            },
            new
            {
                Id = Guid.Parse("72000000-0000-0000-0000-000000000005"),
                Code = "IT005",
                Name = "Phân tích thiết kế hệ thống",
                Credits = 3,
                LecturerId = DatabaseSeeder.Lecturer2UserId,
                ScheduleInfo = "T5 Sáng (07:30-11:00) - Phòng A302"
            },
            new
            {
                Id = Guid.Parse("72000000-0000-0000-0000-000000000006"),
                Code = "SE001",
                Name = "Kiểm thử và đảm bảo chất lượng phần mềm",
                Credits = 3,
                LecturerId = DatabaseSeeder.Lecturer1UserId,
                ScheduleInfo = "T7 Sáng (07:30-11:00) - Phòng C101"
            }
        };

        var coursesByCode = new Dictionary<string, Course>(StringComparer.OrdinalIgnoreCase);
        foreach (var def in courseDefinitions)
        {
            var course = await db.Courses.FirstOrDefaultAsync(c => c.CourseCode == def.Code, ct);
            if (course == null)
            {
                course = new Course
                {
                    Id = def.Id,
                    CourseCode = def.Code,
                    CourseName = def.Name,
                    Department = DefaultDepartment,
                    Credits = def.Credits,
                    Semester = DefaultSemester,
                    LecturerUserId = def.LecturerId,
                    ScheduleInfo = def.ScheduleInfo
                };
                db.Courses.Add(course);
            }
            else
            {
                course.CourseName = def.Name;
                course.Department = DefaultDepartment;
                course.Credits = def.Credits;
                course.Semester = DefaultSemester;
                course.LecturerUserId = def.LecturerId;
                course.ScheduleInfo = def.ScheduleInfo;
            }
            coursesByCode[def.Code] = course;
        }

        await db.SaveChangesAsync(ct);

        // 4. Seed 2 Assignments per Course (IT001..IT005)
        var baseDueDate = new DateTimeOffset(2026, 11, 20, 17, 0, 0, TimeSpan.Zero);
        var coreCourseCodes = new[] { "IT001", "IT002", "IT003", "IT004", "IT005" };
        var assignmentsByCourseCode = new Dictionary<string, List<Assignment>>(StringComparer.OrdinalIgnoreCase);

        foreach (var code in coreCourseCodes)
        {
            var course = coursesByCode[code];
            var existingAssignments = await db.Assignments
                .Where(a => a.CourseId == course.Id)
                .OrderBy(a => a.WeightPercent)
                .ToListAsync(ct);

            var title1 = $"[{code}] Bài kiểm tra quá trình - {course.CourseName}";
            var title2 = $"[{code}] Bài tập lớn / Đồ án học phần - {course.CourseName}";

            var a1 = existingAssignments.FirstOrDefault(a => a.Title == title1);
            if (a1 == null)
            {
                a1 = new Assignment
                {
                    Id = Guid.NewGuid(),
                    CourseId = course.Id,
                    Title = title1,
                    DueDate = baseDueDate.AddDays(-7),
                    MaxScore = 10.0,
                    WeightPercent = 40.0
                };
                db.Assignments.Add(a1);
            }

            var a2 = existingAssignments.FirstOrDefault(a => a.Title == title2);
            if (a2 == null)
            {
                var offsetDays = code is "IT004" or "IT005" ? 5 : -1;
                a2 = new Assignment
                {
                    Id = Guid.NewGuid(),
                    CourseId = course.Id,
                    Title = title2,
                    DueDate = baseDueDate.AddDays(offsetDays),
                    MaxScore = 10.0,
                    WeightPercent = 60.0
                };
                db.Assignments.Add(a2);
            }

            assignmentsByCourseCode[code] = new List<Assignment> { a1, a2 };
        }

        await db.SaveChangesAsync(ct);

        // 5. Seed the 6 Students of CNTTK23M and their Grades across IT001..IT005
        var studentDefinitions = new[]
        {
            new
            {
                UserId = Guid.Parse("73000000-0000-0000-0000-000000000001"),
                StudentId = Guid.Parse("74000000-0000-0000-0000-000000000001"),
                StudentCode = "DTC245200672",
                FullName = "Nguyễn Anh Tuấn",
                DateOfBirth = "06/06/2006",
                Gender = "Nam",
                AnonCode = "SUBJ-CNTTK23M-01",
                Scores = new Dictionary<string, double>
                {
                    ["IT001"] = 7.5,
                    ["IT002"] = 7.0,
                    ["IT003"] = 7.5,
                    ["IT004"] = 8.0,
                    ["IT005"] = 7.5
                }
            },
            new
            {
                UserId = Guid.Parse("73000000-0000-0000-0000-000000000002"),
                StudentId = Guid.Parse("74000000-0000-0000-0000-000000000002"),
                StudentCode = "DTC245200942",
                FullName = "Giàng A Tùng",
                DateOfBirth = "01/01/2001",
                Gender = "Nam",
                AnonCode = "SUBJ-CNTTK23M-02",
                Scores = new Dictionary<string, double>
                {
                    ["IT001"] = 6.0,
                    ["IT002"] = 6.5,
                    ["IT003"] = 5.5,
                    ["IT004"] = 6.5,
                    ["IT005"] = 6.0
                }
            },
            new
            {
                UserId = Guid.Parse("73000000-0000-0000-0000-000000000003"),
                StudentId = Guid.Parse("74000000-0000-0000-0000-000000000003"),
                StudentCode = "DTC245200790",
                FullName = "Hoàng Trí Tường",
                DateOfBirth = "19/05/2003",
                Gender = "Nam",
                AnonCode = "SUBJ-CNTTK23M-03",
                Scores = new Dictionary<string, double>
                {
                    ["IT001"] = 8.0,
                    ["IT002"] = 8.5,
                    ["IT003"] = 7.5,
                    ["IT004"] = 8.0,
                    ["IT005"] = 8.0
                }
            },
            new
            {
                UserId = Guid.Parse("73000000-0000-0000-0000-000000000004"),
                StudentId = Guid.Parse("74000000-0000-0000-0000-000000000004"),
                StudentCode = "DTC245200457",
                FullName = "Phùng Đức Việt",
                DateOfBirth = "29/10/2006",
                Gender = "Nam",
                AnonCode = "SUBJ-CNTTK23M-04",
                Scores = new Dictionary<string, double>
                {
                    ["IT001"] = 6.5,
                    ["IT002"] = 7.0,
                    ["IT003"] = 6.0,
                    ["IT004"] = 7.0,
                    ["IT005"] = 6.5
                }
            },
            new
            {
                UserId = Guid.Parse("73000000-0000-0000-0000-000000000005"),
                StudentId = Guid.Parse("74000000-0000-0000-0000-000000000005"),
                StudentCode = "DTC245200717",
                FullName = "Ma Hoàng Vũ",
                DateOfBirth = "01/12/2006",
                Gender = "Nam",
                AnonCode = "SUBJ-CNTTK23M-05",
                Scores = new Dictionary<string, double>
                {
                    ["IT001"] = 8.5,
                    ["IT002"] = 8.0,
                    ["IT003"] = 8.5,
                    ["IT004"] = 8.0,
                    ["IT005"] = 8.5
                }
            },
            new
            {
                UserId = Guid.Parse("73000000-0000-0000-0000-000000000006"),
                StudentId = Guid.Parse("74000000-0000-0000-0000-000000000006"),
                StudentCode = "DTC245200671",
                FullName = "Dương Văn Vương",
                DateOfBirth = "21/09/2005",
                Gender = "Nam",
                AnonCode = "SUBJ-CNTTK23M-06",
                Scores = new Dictionary<string, double>
                {
                    ["IT001"] = 9.5,
                    ["IT002"] = 9.0,
                    ["IT003"] = 9.5,
                    ["IT004"] = 9.0,
                    ["IT005"] = 9.5
                }
            }
        };

        var hasher = new PasswordHasher<ApplicationUser>();
        var now = DateTimeOffset.UtcNow;

        foreach (var sDef in studentDefinitions)
        {
            var normalizedUserName = sDef.StudentCode.ToUpperInvariant();
            var email = $"{sDef.StudentCode.ToLowerInvariant()}@ictu.edu.vn";
            var normalizedEmail = email.ToUpperInvariant();

            var existingStudent = await db.Students
                .Include(s => s.User)
                .FirstOrDefaultAsync(s => s.StudentCode == sDef.StudentCode, ct);

            ApplicationUser user;
            if (existingStudent?.User != null)
            {
                user = existingStudent.User;
            }
            else
            {
                user = await db.Users.FirstOrDefaultAsync(
                    u => u.NormalizedUserName == normalizedUserName || u.NormalizedEmail == normalizedEmail,
                    ct) ?? new ApplicationUser
                {
                    Id = sDef.UserId,
                    UserName = sDef.StudentCode,
                    NormalizedUserName = normalizedUserName,
                    Email = email,
                    NormalizedEmail = normalizedEmail,
                    EmailConfirmed = true,
                    FullName = sDef.FullName,
                    Department = DefaultDepartment,
                    ActiveRoleId = null,
                    PreferredDashboardMode = DashboardModes.D2RoleAndBehavior,
                    AnonymizedSubjectCode = sDef.AnonCode,
                    ResearchConsent = true,
                    ResearchConsentAt = now,
                    IsActive = true,
                    SecurityStamp = $"SEC-{sDef.StudentCode}",
                    ConcurrencyStamp = $"CONC-{sDef.StudentCode}",
                    CreatedAt = now,
                    UpdatedAt = now
                };

                if (db.Entry(user).State == EntityState.Detached &&
                    !await db.Users.AnyAsync(u => u.Id == user.Id, ct))
                {
                    user.PasswordHash = hasher.HashPassword(user, $"DemoPass_{sDef.StudentCode}_2026!");
                    db.Users.Add(user);
                    await db.SaveChangesAsync(ct);
                }
            }

            user.FullName = sDef.FullName;
            user.Department = DefaultDepartment;
            user.IsActive = true;
            if (string.IsNullOrWhiteSpace(user.PasswordHash))
            {
                user.PasswordHash = hasher.HashPassword(user, $"DemoPass_{sDef.StudentCode}_2026!");
            }

            var hasStudentRole = await db.UserRoles.AnyAsync(
                ur => ur.UserId == user.Id && ur.RoleId == DatabaseSeeder.StudentRoleId,
                ct);
            if (!hasStudentRole)
            {
                db.UserRoles.Add(new ApplicationUserRole
                {
                    UserId = user.Id,
                    RoleId = DatabaseSeeder.StudentRoleId,
                    AssignedAt = now
                });
                await db.SaveChangesAsync(ct);
            }

            if (user.ActiveRoleId != DatabaseSeeder.StudentRoleId)
            {
                user.ActiveRoleId = DatabaseSeeder.StudentRoleId;
                await db.SaveChangesAsync(ct);
            }

            var gradedCourseList = sDef.Scores
                .Select(kv => (TotalScore: kv.Value, Credits: coursesByCode[kv.Key].Credits))
                .ToList();
            var (gpa4, _, totalCredits, academicStatus) = CalculateStudentGpa(gradedCourseList);

            Student student;
            if (existingStudent == null)
            {
                student = new Student
                {
                    Id = sDef.StudentId,
                    StudentCode = sDef.StudentCode,
                    UserId = user.Id,
                    AcademicClassId = cnttClass.Id,
                    Major = DefaultMajor,
                    DateOfBirth = sDef.DateOfBirth,
                    Gender = sDef.Gender,
                    CurrentGpa = gpa4,
                    TotalCredits = totalCredits,
                    AcademicStatus = academicStatus
                };
                db.Students.Add(student);
            }
            else
            {
                student = existingStudent;
                student.UserId = user.Id;
                student.AcademicClassId = cnttClass.Id;
                student.Major = DefaultMajor;
                student.DateOfBirth = sDef.DateOfBirth;
                student.Gender = sDef.Gender;
                student.CurrentGpa = gpa4;
                student.TotalCredits = totalCredits;
                student.AcademicStatus = academicStatus;
            }

            await db.SaveChangesAsync(ct);

            // Seed Enrollments and Grades for this student across IT001..IT005
            foreach (var (courseCode, targetScore) in sDef.Scores)
            {
                var course = coursesByCode[courseCode];
                var enrollment = await db.Enrollments
                    .FirstOrDefaultAsync(e => e.StudentId == student.Id && e.CourseId == course.Id, ct);

                var letterGrade = ConvertScore10ToLetterGrade(targetScore);
                var attendanceRate = targetScore >= 8.5 ? 98.0 : targetScore >= 7.0 ? 94.0 : 88.0;

                if (enrollment == null)
                {
                    enrollment = new Enrollment
                    {
                        Id = Guid.NewGuid(),
                        StudentId = student.Id,
                        CourseId = course.Id,
                        AttendanceRate = attendanceRate,
                        MidtermScore = targetScore,
                        FinalScore = targetScore,
                        TotalScore = targetScore,
                        LetterGrade = letterGrade,
                        IsPassed = targetScore >= 4.0
                    };
                    db.Enrollments.Add(enrollment);
                    await db.SaveChangesAsync(ct);
                }
                else
                {
                    enrollment.AttendanceRate = attendanceRate;
                    enrollment.MidtermScore = targetScore;
                    enrollment.FinalScore = targetScore;
                    enrollment.TotalScore = targetScore;
                    enrollment.LetterGrade = letterGrade;
                    enrollment.IsPassed = targetScore >= 4.0;
                    await db.SaveChangesAsync(ct);
                }

                var courseAssignments = assignmentsByCourseCode[courseCode];
                foreach (var assignment in courseAssignments)
                {
                    var grade = await db.Grades.FirstOrDefaultAsync(
                        g => g.EnrollmentId == enrollment.Id && g.AssignmentId == assignment.Id,
                        ct);

                    if (grade == null)
                    {
                        grade = new Grade
                        {
                            Id = Guid.NewGuid(),
                            EnrollmentId = enrollment.Id,
                            AssignmentId = assignment.Id,
                            CourseId = course.Id,
                            Score = targetScore,
                            SubmittedAt = assignment.DueDate.AddHours(-6),
                            GradedAt = assignment.DueDate.AddHours(12),
                            Status = GradeSubmissionStatuses.Graded
                        };
                        db.Grades.Add(grade);
                    }
                    else
                    {
                        grade.CourseId = course.Id;
                        grade.Score = targetScore;
                        grade.Status = GradeSubmissionStatuses.Graded;
                        grade.SubmittedAt ??= assignment.DueDate.AddHours(-6);
                        grade.GradedAt ??= assignment.DueDate.AddHours(12);
                    }
                }

                await db.SaveChangesAsync(ct);
            }
        }

        // 6. Seed Weekly TeachingSchedules for CNTTK23M (Starting Monday T2..T6)
        var scheduleDefinitions = new[]
        {
            new
            {
                DayOfWeekCode = "T2",
                DayOrder = 2,
                SessionPeriod = "Sáng",
                CourseCode = "IT001",
                SessionTitle = "Lập trình hướng đối tượng",
                StartTime = "07:30",
                EndTime = "11:00",
                Room = "Phòng A201"
            },
            new
            {
                DayOfWeekCode = "T2",
                DayOrder = 2,
                SessionPeriod = "Chiều",
                CourseCode = "IT002",
                SessionTitle = "Cơ sở dữ liệu",
                StartTime = "13:30",
                EndTime = "17:00",
                Room = "Phòng A201"
            },
            new
            {
                DayOfWeekCode = "T3",
                DayOrder = 3,
                SessionPeriod = "Sáng",
                CourseCode = "IT003",
                SessionTitle = "Mạng máy tính",
                StartTime = "07:30",
                EndTime = "11:00",
                Room = "Phòng A302"
            },
            new
            {
                DayOfWeekCode = "T4",
                DayOrder = 4,
                SessionPeriod = "Chiều",
                CourseCode = "IT004",
                SessionTitle = "Phát triển ứng dụng Web",
                StartTime = "13:30",
                EndTime = "17:00",
                Room = "Lab B104"
            },
            new
            {
                DayOfWeekCode = "T5",
                DayOrder = 5,
                SessionPeriod = "Sáng",
                CourseCode = "IT005",
                SessionTitle = "Phân tích thiết kế hệ thống",
                StartTime = "07:30",
                EndTime = "11:00",
                Room = "Phòng A302"
            },
            new
            {
                DayOfWeekCode = "T6",
                DayOrder = 6,
                SessionPeriod = "Sáng",
                CourseCode = "IT002",
                SessionTitle = "Thực hành cơ sở dữ liệu",
                StartTime = "07:30",
                EndTime = "11:00",
                Room = "Lab B102"
            }
        };

        foreach (var sch in scheduleDefinitions)
        {
            var course = coursesByCode[sch.CourseCode];
            var existingSchedule = await db.TeachingSchedules.FirstOrDefaultAsync(
                s => s.AcademicClassId == cnttClass.Id &&
                     s.DayOfWeekCode == sch.DayOfWeekCode &&
                     s.SessionPeriod == sch.SessionPeriod &&
                     s.Semester == DefaultSemester,
                ct);

            if (existingSchedule == null)
            {
                db.TeachingSchedules.Add(new TeachingSchedule
                {
                    Id = Guid.NewGuid(),
                    CourseId = course.Id,
                    AcademicClassId = cnttClass.Id,
                    LecturerUserId = course.LecturerUserId,
                    DayOfWeekCode = sch.DayOfWeekCode,
                    DayOrder = sch.DayOrder,
                    SessionPeriod = sch.SessionPeriod,
                    SessionTitle = sch.SessionTitle,
                    StartTime = sch.StartTime,
                    EndTime = sch.EndTime,
                    Room = sch.Room,
                    Semester = DefaultSemester
                });
            }
            else
            {
                existingSchedule.CourseId = course.Id;
                existingSchedule.LecturerUserId = course.LecturerUserId;
                existingSchedule.DayOrder = sch.DayOrder;
                existingSchedule.SessionTitle = sch.SessionTitle;
                existingSchedule.StartTime = sch.StartTime;
                existingSchedule.EndTime = sch.EndTime;
                existingSchedule.Room = sch.Room;
            }
        }

        await db.SaveChangesAsync(ct);

        // 7. Seed Academic Notifications (for Widget W14)
        if (!await db.Notifications.AnyAsync(ct))
        {
            db.Notifications.AddRange(
                new Notification
                {
                    Id = Guid.Parse("75000000-0000-0000-0000-000000000001"),
                    Title = "Lịch học và thực hành tuần học kỳ 2024-2 lớp CNTTK23M",
                    Content = "Sinh viên lớp CNTTK23M theo dõi lịch học lý thuyết tại Phòng A201, A302 và lịch thực hành Cơ sở dữ liệu sáng Thứ 6 tại Lab B102.",
                    Category = "SCHEDULE",
                    TargetRole = "ALL",
                    TargetClassCode = PrimaryClassCode,
                    CreatedAt = now.AddDays(-2)
                },
                new Notification
                {
                    Id = Guid.Parse("75000000-0000-0000-0000-000000000002"),
                    Title = "Hạn nộp Đồ án học phần Phát triển ứng dụng Web (IT004)",
                    Content = "Sinh viên hoàn thiện báo cáo và source code Đồ án học phần IT004 và IT005 trước hạn nộp trên hệ thống.",
                    Category = "ASSIGNMENT",
                    TargetRole = "STUDENT",
                    TargetClassCode = PrimaryClassCode,
                    CreatedAt = now.AddDays(-1)
                },
                new Notification
                {
                    Id = Guid.Parse("75000000-0000-0000-0000-000000000003"),
                    Title = "Báo cáo tổng hợp kết quả học tập học kỳ 2024-2",
                    Content = "Đã hoàn tất đồng bộ điểm 5 học phần nền tảng (IT001–IT005) của lớp CNTTK23M lên hệ thống Adaptive Dashboard.",
                    Category = "ACADEMIC",
                    TargetRole = "ALL",
                    TargetClassCode = PrimaryClassCode,
                    CreatedAt = now
                });
            await db.SaveChangesAsync(ct);
        }

        // 8. Ensure 12 balanced ExperimentTasks (4/4/4 per DEC-03 / W2-Q4=C1) + W08/KTPMK23A synthetic benchmark data (idempotent, 0 DDL)
        await EnsureWave2SyntheticAcademicAndTaskDataAsync(db, ct);

        // 9. Standardize Widgets names and descriptions to clean UTF-8 Vietnamese (prevents Mojibake double-encoding)
        const string normalizeWidgetsSql = @"
UPDATE ""Widgets"" SET ""Name"" = 'Tổng số sinh viên', ""Description"" = 'Thống kê tổng số sinh viên theo hệ đào tạo, khóa học và trạng thái học vụ.' WHERE ""Code"" = 'W01';
UPDATE ""Widgets"" SET ""Name"" = 'Tỷ lệ hoàn thành học phần', ""Description"" = 'Tỷ lệ sinh viên hoàn thành đúng hạn các học phần trong học kỳ hiện tại.' WHERE ""Code"" = 'W02';
UPDATE ""Widgets"" SET ""Name"" = 'Xu hướng kết quả học tập', ""Description"" = 'Biểu đồ xu hướng kết quả học tập, điểm TB và biến động qua các học kỳ.' WHERE ""Code"" = 'W03';
UPDATE ""Widgets"" SET ""Name"" = 'Thống kê theo khoa/lớp', ""Description"" = 'Chỉ số so sánh hiệu quả đào tạo, chuẩn đầu ra giữa các khoa và chuyên ngành.' WHERE ""Code"" = 'W04';
UPDATE ""Widgets"" SET ""Name"" = 'Tiến độ bài tập', ""Description"" = 'Tiến độ nộp bài, tỷ lệ chấm bài và hạn chót chấm điểm bài tập học phần.' WHERE ""Code"" = 'W05';
UPDATE ""Widgets"" SET ""Name"" = 'Tỷ lệ nộp bài', ""Description"" = 'Tỷ lệ nộp bài tập đúng hạn, nộp muộn và chưa nộp theo từng lớp học phần.' WHERE ""Code"" = 'W06';
UPDATE ""Widgets"" SET ""Name"" = 'Phân bố điểm lớp', ""Description"" = 'Phổ điểm quá trình, điểm thi và tỷ lệ đạt chuẩn theo thang A/B/C/D/F.' WHERE ""Code"" = 'W07';
UPDATE ""Widgets"" SET ""Name"" = 'Sinh viên có nguy cơ', ""Description"" = 'Cảnh báo sinh viên vắng nhiều, điểm quá trình thấp có nguy cơ rớt môn.' WHERE ""Code"" = 'W08';
UPDATE ""Widgets"" SET ""Name"" = 'Lịch giảng dạy', ""Description"" = 'Thời khóa biểu lịch dạy trong tuần, phòng học và ca giảng dạy của giảng viên.' WHERE ""Code"" = 'W09';
UPDATE ""Widgets"" SET ""Name"" = 'Kết quả học tập cá nhân', ""Description"" = 'Theo dõi điểm tích lũy GPA, biểu đồ học lực và tình trạng học phí/học bổng.' WHERE ""Code"" = 'W10';
UPDATE ""Widgets"" SET ""Name"" = 'Tiến độ bài tập cá nhân', ""Description"" = 'Danh sách bài tập cần nộp, hạn chót và thông báo nhận xét của giảng viên.' WHERE ""Code"" = 'W11';
UPDATE ""Widgets"" SET ""Name"" = 'Tiến độ học tập cá nhân', ""Description"" = 'Tiến độ tích lũy tín chỉ, tiến độ chuẩn đầu ra và đồ thị GPA qua các kỳ.' WHERE ""Code"" = 'W12';
UPDATE ""Widgets"" SET ""Name"" = 'Lịch học', ""Description"" = 'Thời khóa biểu các lớp học phần, phòng học và thông báo đổi lịch trong ngày.' WHERE ""Code"" = 'W13';
UPDATE ""Widgets"" SET ""Name"" = 'Thông báo & Tin tức', ""Description"" = 'Thông báo học vụ, lịch thi và tin tức đào tạo quan trọng.' WHERE ""Code"" = 'W14';
UPDATE ""Widgets"" SET ""Name"" = 'Công việc ưu tiên', ""Description"" = 'Danh sách tác vụ cần xử lý ngay theo vai trò (duyệt điểm, nộp bài, xem lịch).' WHERE ""Code"" = 'W15';
";
        await db.Database.ExecuteSqlRawAsync(normalizeWidgetsSql, ct);

        // 10. Deactivate and lock all legacy demo accounts safely (preserves FK constraints in historical data)
        const string deactivateDemoUsersSql = @"
UPDATE ""AspNetUsers""
SET ""IsActive"" = false,
    ""AccountStatus"" = 'DEMO_DISABLED',
    ""IsDemoAccount"" = true,
    ""EmailConfirmed"" = false,
    ""PasswordHash"" = NULL,
    ""LockoutEnabled"" = true,
    ""LockoutEnd"" = '9999-12-31 23:59:59+00'
WHERE ""UserName"" IN ('sysadmin', 'leader.demo', 'lecturer1.demo', 'lecturer2.demo', 'student1.demo')
   OR ""Email"" LIKE '%@demo.edu.vn'
   OR ""UserName"" LIKE 'SYN245%'
   OR ""UserName"" IN ('DTC245200672', 'DTC245200942', 'DTC245200790', 'DTC245200457', 'DTC245200717', 'DTC245200671');
";
        await db.Database.ExecuteSqlRawAsync(deactivateDemoUsersSql, ct);
    }

    private sealed record SyntheticStudentSeed(
        Guid UserId,
        Guid StudentId,
        string StudentCode,
        string FullName,
        string Gender,
        string DateOfBirth,
        Guid ClassId,
        Dictionary<string, (double Score, double Attendance)> CourseScores,
        HashSet<string> PendingA2Courses);

    /// <summary>
    /// Phase 4.2B (Batch D / DEC-03): Idempotently seeds:
    /// 1) 3 synthetic at-risk students in CNTTK23M (SYN2450001..003) satisfying W08 WARNING + attendance < 80% + score < 4.0.
    /// 2) 3 synthetic students in KTPMK23A (SYN2451001..003) + schedules so W04 class comparison is non-degenerate.
    /// 3) Unique a2 assignment DueDates & differentiated PENDING submission statuses for W05/W06/W11.
    /// 4) Complete 12 balanced ExperimentTasks (4/4/4: LEA-T1..T4, T1..T4, STU-T1..T4) with server-side validation metadata & M1 condition variants.
    /// ZERO DDL statements.
    /// </summary>
    public static async Task EnsureWave2SyntheticAcademicAndTaskDataAsync(ApplicationDbContext db, CancellationToken ct = default)
    {
        await using var seedTx = db.Database.IsRelational()
            ? await db.Database.BeginTransactionAsync(ct)
            : null;
        if (db.Database.IsRelational())
        {
            await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(74242003);", ct);
        }

        var cnttClass = await db.AcademicClasses.FirstOrDefaultAsync(c => c.ClassCode == PrimaryClassCode, ct);
        var ktpmClass = await db.AcademicClasses.FirstOrDefaultAsync(c => c.ClassCode == "KTPMK23A", ct);
        var courses = await db.Courses.Where(c => c.CourseCode.StartsWith("IT00")).ToDictionaryAsync(c => c.CourseCode, ct);

        if (cnttClass != null && ktpmClass != null && courses.Count >= 5)
        {
            // Differentiate a2 DueDates cleanly so nearest pending assignment is unambiguous (IT004 < IT003 < IT005 < IT001 < IT002)
            var baseDate = new DateTimeOffset(2026, 12, 18, 17, 0, 0, TimeSpan.Zero);
            var a2Offsets = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
            {
                ["IT004"] = 0,
                ["IT003"] = 2,
                ["IT005"] = 4,
                ["IT001"] = 6,
                ["IT002"] = 8
            };

            var a2Assignments = await db.Assignments
                .Include(a => a.Course)
                .Where(a => a.WeightPercent == 60 && a.Course.CourseCode.StartsWith("IT00"))
                .ToListAsync(ct);

            foreach (var asg in a2Assignments)
            {
                if (a2Offsets.TryGetValue(asg.Course.CourseCode, out var offsetDays))
                {
                    asg.DueDate = baseDate.AddDays(offsetDays);
                }
            }
            await db.SaveChangesAsync(ct);

            var allAssignmentsByCourse = (await db.Assignments
                .Include(a => a.Course)
                .Where(a => a.Course.CourseCode.StartsWith("IT00"))
                .ToListAsync(ct))
                .GroupBy(a => a.Course.CourseCode)
                .ToDictionary(g => g.Key, g => g.OrderBy(a => a.WeightPercent).ToList(), StringComparer.OrdinalIgnoreCase);

            var syntheticSeeds = new List<SyntheticStudentSeed>
            {
                // 3 High-Risk (WARNING) students in CNTTK23M (W08)
                new(
                    Guid.Parse("78000000-0000-0000-0000-000000000001"),
                    Guid.Parse("79000000-0000-0000-0000-000000000001"),
                    "SYN2450001", "Sinh viên Mẫu Cảnh báo 01", "Nam", "15/03/2005", cnttClass.Id,
                    new()
                    {
                        ["IT001"] = (3.5, 72.0), ["IT002"] = (4.5, 82.0), ["IT003"] = (3.0, 68.0),
                        ["IT004"] = (3.2, 70.0), ["IT005"] = (5.0, 84.0)
                    },
                    new(StringComparer.OrdinalIgnoreCase) { "IT004", "IT003", "IT005" }),
                new(
                    Guid.Parse("78000000-0000-0000-0000-000000000002"),
                    Guid.Parse("79000000-0000-0000-0000-000000000002"),
                    "SYN2450002", "Sinh viên Mẫu Cảnh báo 02", "Nữ", "22/07/2005", cnttClass.Id,
                    new()
                    {
                        ["IT001"] = (5.0, 85.0), ["IT002"] = (3.5, 74.0), ["IT003"] = (2.8, 65.0),
                        ["IT004"] = (3.8, 76.0), ["IT005"] = (4.5, 80.0)
                    },
                    new(StringComparer.OrdinalIgnoreCase) { "IT004", "IT003" }),
                new(
                    Guid.Parse("78000000-0000-0000-0000-000000000003"),
                    Guid.Parse("79000000-0000-0000-0000-000000000003"),
                    "SYN2450003", "Sinh viên Mẫu Cảnh báo 03", "Nam", "08/11/2005", cnttClass.Id,
                    new()
                    {
                        ["IT001"] = (5.5, 86.0), ["IT002"] = (5.0, 82.0), ["IT003"] = (3.2, 71.0),
                        ["IT004"] = (3.5, 75.0), ["IT005"] = (4.2, 80.0)
                    },
                    new(StringComparer.OrdinalIgnoreCase) { "IT004" }),

                // 3 Stable synthetic students in KTPMK23A (W04 non-degenerate comparison)
                new(
                    Guid.Parse("78000000-0000-0000-0000-000000000011"),
                    Guid.Parse("79000000-0000-0000-0000-000000000011"),
                    "SYN2451001", "Sinh viên Mẫu KTPM 01", "Nữ", "10/02/2005", ktpmClass.Id,
                    new()
                    {
                        ["IT001"] = (8.5, 96.0), ["IT002"] = (8.0, 95.0), ["IT003"] = (7.5, 92.0),
                        ["IT004"] = (8.5, 97.0), ["IT005"] = (8.0, 94.0)
                    },
                    new(StringComparer.OrdinalIgnoreCase)),
                new(
                    Guid.Parse("78000000-0000-0000-0000-000000000012"),
                    Guid.Parse("79000000-0000-0000-0000-000000000012"),
                    "SYN2451002", "Sinh viên Mẫu KTPM 02", "Nam", "19/05/2005", ktpmClass.Id,
                    new()
                    {
                        ["IT001"] = (7.5, 94.0), ["IT002"] = (8.0, 95.0), ["IT003"] = (7.0, 90.0),
                        ["IT004"] = (8.0, 94.0), ["IT005"] = (7.5, 92.0)
                    },
                    new(StringComparer.OrdinalIgnoreCase)),
                new(
                    Guid.Parse("78000000-0000-0000-0000-000000000013"),
                    Guid.Parse("79000000-0000-0000-0000-000000000013"),
                    "SYN2451003", "Sinh viên Mẫu KTPM 03", "Nam", "27/09/2005", ktpmClass.Id,
                    new()
                    {
                        ["IT001"] = (7.0, 92.0), ["IT002"] = (7.5, 93.0), ["IT003"] = (6.8, 90.0),
                        ["IT004"] = (7.5, 92.0), ["IT005"] = (7.2, 91.0)
                    },
                    new(StringComparer.OrdinalIgnoreCase))
            };

            foreach (var s in syntheticSeeds)
            {
                var existingUser = await db.Users.FirstOrDefaultAsync(u => u.Id == s.UserId || u.UserName == s.StudentCode, ct);
                if (existingUser == null)
                {
                    existingUser = new ApplicationUser
                    {
                        Id = s.UserId,
                        UserName = s.StudentCode,
                        NormalizedUserName = s.StudentCode.ToUpperInvariant(),
                        Email = $"{s.StudentCode.ToLowerInvariant()}@synthetic.adaptivedashboard.local",
                        NormalizedEmail = $"{s.StudentCode.ToUpperInvariant()}@SYNTHETIC.ADAPTIVEDASHBOARD.LOCAL",
                        EmailConfirmed = false,
                        FullName = s.FullName,
                        Department = DefaultDepartment,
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
                    db.Users.Add(existingUser);
                    await db.SaveChangesAsync(ct);

                    if (!await db.UserRoles.AnyAsync(ur => ur.UserId == existingUser.Id && ur.RoleId == DatabaseSeeder.StudentRoleId, ct))
                    {
                        db.UserRoles.Add(new ApplicationUserRole
                        {
                            UserId = existingUser.Id,
                            RoleId = DatabaseSeeder.StudentRoleId,
                            AssignedAt = DateTimeOffset.UtcNow
                        });
                        await db.SaveChangesAsync(ct);
                    }
                    existingUser.ActiveRoleId = DatabaseSeeder.StudentRoleId;
                    await db.SaveChangesAsync(ct);
                }

                var existingStudent = await db.Students.FirstOrDefaultAsync(st => st.StudentCode == s.StudentCode, ct);
                if (existingStudent == null)
                {
                    double gpa4 = Math.Round(s.CourseScores.Values.Average(v => ConvertScore10ToGradePoint4(v.Score)), 2);
                    int passedCredits = s.CourseScores.Values.Count(v => v.Score >= 4.0) * 3;
                    string status = DetermineAcademicStatus(gpa4);

                    existingStudent = new Student
                    {
                        Id = s.StudentId,
                        UserId = existingUser.Id,
                        StudentCode = s.StudentCode,
                        AcademicClassId = s.ClassId,
                        Major = DefaultMajor,
                        DateOfBirth = s.DateOfBirth,
                        Gender = s.Gender,
                        CurrentGpa = gpa4,
                        TotalCredits = passedCredits,
                        AcademicStatus = status
                    };
                    db.Students.Add(existingStudent);
                    await db.SaveChangesAsync(ct);
                }

                foreach (var kv in s.CourseScores)
                {
                    if (!courses.TryGetValue(kv.Key, out var course)) continue;

                    var enrollment = await db.Enrollments.FirstOrDefaultAsync(
                        e => e.StudentId == existingStudent.Id && e.CourseId == course.Id, ct);

                    if (enrollment == null)
                    {
                        enrollment = new Enrollment
                        {
                            Id = Guid.NewGuid(),
                            StudentId = existingStudent.Id,
                            CourseId = course.Id,
                            MidtermScore = kv.Value.Score,
                            FinalScore = kv.Value.Score,
                            TotalScore = kv.Value.Score,
                            LetterGrade = ConvertScore10ToLetterGrade(kv.Value.Score),
                            AttendanceRate = kv.Value.Attendance,
                            IsPassed = kv.Value.Score >= 4.0
                        };
                        db.Enrollments.Add(enrollment);
                        await db.SaveChangesAsync(ct);
                    }

                    if (allAssignmentsByCourse.TryGetValue(kv.Key, out var courseAsgs))
                    {
                        foreach (var asg in courseAsgs)
                        {
                            bool gradeExists = await db.Grades.AnyAsync(
                                g => g.EnrollmentId == enrollment.Id && g.AssignmentId == asg.Id, ct);
                            if (!gradeExists)
                            {
                                bool isPending = asg.WeightPercent == 60 && s.PendingA2Courses.Contains(kv.Key);
                                db.Grades.Add(new Grade
                                {
                                    Id = Guid.NewGuid(),
                                    EnrollmentId = enrollment.Id,
                                    AssignmentId = asg.Id,
                                    CourseId = course.Id,
                                    Score = isPending ? null : kv.Value.Score,
                                    Status = isPending ? GradeSubmissionStatuses.Pending : GradeSubmissionStatuses.Graded,
                                    SubmittedAt = isPending ? null : asg.DueDate.AddHours(-6),
                                    GradedAt = isPending ? null : asg.DueDate.AddHours(12)
                                });
                            }
                        }
                        await db.SaveChangesAsync(ct);
                    }
                }
            }

            // Seed TeachingSchedules for KTPMK23A if absent
            if (!await db.TeachingSchedules.AnyAsync(ts => ts.AcademicClassId == ktpmClass.Id, ct))
            {
                db.TeachingSchedules.AddRange(
                    new TeachingSchedule
                    {
                        Id = Guid.Parse("76000000-0000-0000-0000-000000000101"),
                        CourseId = courses["IT001"].Id,
                        AcademicClassId = ktpmClass.Id,
                        LecturerUserId = DatabaseSeeder.Lecturer1UserId,
                        DayOfWeekCode = "T3",
                        DayOrder = 3,
                        SessionPeriod = "Chiều",
                        SessionTitle = "Lập trình hướng đối tượng",
                        StartTime = "13:30",
                        EndTime = "17:00",
                        Room = "Phòng C201",
                        Semester = DefaultSemester
                    },
                    new TeachingSchedule
                    {
                        Id = Guid.Parse("76000000-0000-0000-0000-000000000102"),
                        CourseId = courses["IT003"].Id,
                        AcademicClassId = ktpmClass.Id,
                        LecturerUserId = DatabaseSeeder.Lecturer2UserId,
                        DayOfWeekCode = "T4",
                        DayOrder = 4,
                        SessionPeriod = "Sáng",
                        SessionTitle = "Mạng máy tính",
                        StartTime = "07:30",
                        EndTime = "11:00",
                        Room = "Phòng C202",
                        Semester = DefaultSemester
                    },
                    new TeachingSchedule
                    {
                        Id = Guid.Parse("76000000-0000-0000-0000-000000000103"),
                        CourseId = courses["IT004"].Id,
                        AcademicClassId = ktpmClass.Id,
                        LecturerUserId = DatabaseSeeder.Lecturer1UserId,
                        DayOfWeekCode = "T6",
                        DayOrder = 6,
                        SessionPeriod = "Chiều",
                        SessionTitle = "Phát triển ứng dụng Web",
                        StartTime = "13:30",
                        EndTime = "17:00",
                        Room = "Lab B105",
                        Semester = DefaultSemester
                    });
                await db.SaveChangesAsync(ct);
            }
        }

        // Seed & normalize all 12 balanced ExperimentTasks (4/4/4 per DEC-03 / W2-Q4=C1 + M1 condition variants)
        const string courseOptionsJson = """[{"value":"IT001","label":"IT001 - Lập trình hướng đối tượng"},{"value":"IT002","label":"IT002 - Cơ sở dữ liệu"},{"value":"IT003","label":"IT003 - Mạng máy tính"},{"value":"IT004","label":"IT004 - Phát triển ứng dụng Web"},{"value":"IT005","label":"IT005 - Phân tích thiết kế hệ thống"}]""";
        const string classOptionsJson = """[{"value":"CNTTK23M","label":"CNTTK23M - CNTT K23M"},{"value":"KTPMK23A","label":"KTPMK23A - KTPM K23A"}]""";

        var taskSpecs = new[]
        {
            // LEADERSHIP (4 tasks: LEA-T1..LEA-T4)
            new
            {
                Id = Guid.Parse("72000000-0000-0000-0000-000000000011"),
                Code = "LEA-T1",
                LegacyCode = (string?)"LEAD_T1",
                RoleId = DatabaseSeeder.LeadershipRoleId,
                WidgetId = Guid.Parse("30000000-0000-0000-0000-000000000001"),
                Title = "Xác định quy mô sinh viên toàn khoa (W01)",
                Instruction = "Quan sát Widget W01 (Tổng số sinh viên) để xác định chính xác tổng số sinh viên đang quản lý toàn khoa trong học kỳ 2024-2 (nhập số nguyên).",
                Duration = 35,
                Difficulty = TaskDifficultyLevels.Easy,
                ValType = TaskAnswerValidationTypes.NumericExact,
                Correct = "12",
                Tolerance = (double?)0.0,
                Options = (string?)null,
                EvalKey = "LEAD_W01_TOTAL_STUDENTS",
                Variants = """{"D0":{"instruction":"Quan sát Widget W01 (Tổng số sinh viên) để xác định chính xác tổng số sinh viên đang quản lý toàn khoa (nhập số nguyên).","validationEvaluatorKey":"LEAD_W01_TOTAL_STUDENTS"},"D1":{"instruction":"Quan sát Widget W01 (Tổng số sinh viên) để xác định chính xác số lượng sinh viên thuộc diện Cảnh báo học vụ (WARNING) toàn khoa (nhập số nguyên).","validationEvaluatorKey":"LEAD_W01_WARNING_COUNT"},"D2_OFF":{"instruction":"Quan sát Widget W01 (Tổng số sinh viên) để xác định số lượng sinh viên đạt thành tích Xuất sắc (HONORS) toàn khoa (nhập số nguyên).","validationEvaluatorKey":"LEAD_W01_HONOR_COUNT"},"D2_ON":{"instruction":"Quan sát Widget W01 (Tổng số sinh viên) để xác định tổng số sinh viên đang theo học toàn khoa trong học kỳ 2024-2 (nhập số nguyên).","validationEvaluatorKey":"LEAD_W01_TOTAL_STUDENTS"}}"""
            },
            new
            {
                Id = Guid.Parse("72000000-0000-0000-0000-000000000013"),
                Code = "LEA-T2",
                LegacyCode = (string?)null,
                RoleId = DatabaseSeeder.LeadershipRoleId,
                WidgetId = Guid.Parse("30000000-0000-0000-0000-000000000002"),
                Title = "Đánh giá tỷ lệ đạt và điểm trung bình toàn khoa (W02)",
                Instruction = "Khai thác Widget W02 (Tỷ lệ hoàn thành học phần) để xác định tỷ lệ đạt (Pass Rate, %) của toàn khoa trong học kỳ 2024-2.",
                Duration = 45,
                Difficulty = TaskDifficultyLevels.Medium,
                ValType = TaskAnswerValidationTypes.NumericTolerance,
                Correct = "86.7",
                Tolerance = (double?)0.5,
                Options = (string?)null,
                EvalKey = "LEAD_W02_PASS_RATE",
                Variants = """{"D0":{"instruction":"Khai thác Widget W02 (Tỷ lệ hoàn thành học phần) để xác định tỷ lệ đạt (Pass Rate, %) của toàn khoa (nhập số, ví dụ 86.7).","validationEvaluatorKey":"LEAD_W02_PASS_RATE","answerTolerance":0.5},"D1":{"instruction":"Khai thác Widget W02/tổng quan để xác định điểm trung bình hệ 4.0 (GPA 4.0) chung toàn khoa (nhập số thập phân).","validationEvaluatorKey":"LEAD_W02_AVG_GPA4","answerTolerance":0.05},"D2_OFF":{"instruction":"Khai thác Widget W02/tổng quan để xác định điểm trung bình hệ 10 chung toàn khoa (nhập số thập phân).","validationEvaluatorKey":"LEAD_W02_AVG_GPA10","answerTolerance":0.1},"D2_ON":{"instruction":"Khai thác Widget W02 (Tỷ lệ hoàn thành học phần) để xác định tỷ lệ đạt (Pass Rate, %) của toàn khoa.","validationEvaluatorKey":"LEAD_W02_PASS_RATE","answerTolerance":0.5}}"""
            },
            new
            {
                Id = Guid.Parse("72000000-0000-0000-0000-000000000014"),
                Code = "LEA-T3",
                LegacyCode = (string?)null,
                RoleId = DatabaseSeeder.LeadershipRoleId,
                WidgetId = Guid.Parse("30000000-0000-0000-0000-000000000003"),
                Title = "Phân tích xu hướng điểm trung bình các học phần (W03)",
                Instruction = "Quan sát biểu đồ Widget W03 (Xu hướng kết quả học tập) để xác định mã học phần (có sinh viên theo học) có điểm trung bình hệ 10 thấp nhất.",
                Duration = 50,
                Difficulty = TaskDifficultyLevels.Medium,
                ValType = TaskAnswerValidationTypes.MultipleChoice,
                Correct = "IT003",
                Tolerance = (double?)null,
                Options = (string?)courseOptionsJson,
                EvalKey = "LEAD_W03_LOWEST_AVG_COURSE",
                Variants = """{"D0":{"instruction":"Quan sát biểu đồ Widget W03 (Xu hướng kết quả học tập) để xác định mã học phần có điểm trung bình hệ 10 thấp nhất.","validationEvaluatorKey":"LEAD_W03_LOWEST_AVG_COURSE"},"D1":{"instruction":"Quan sát biểu đồ Widget W03 (Xu hướng kết quả học tập) để xác định mã học phần có điểm trung bình hệ 10 cao nhất.","validationEvaluatorKey":"LEAD_W03_HIGHEST_AVG_COURSE"},"D2_OFF":{"instruction":"Quan sát biểu đồ Widget W03 (Xu hướng kết quả học tập) để chọn mã học phần có điểm trung bình thấp nhất cần cải thiện.","validationEvaluatorKey":"LEAD_W03_LOWEST_AVG_COURSE"},"D2_ON":{"instruction":"Quan sát biểu đồ Widget W03 (Xu hướng kết quả học tập) để chọn mã học phần đạt điểm trung bình cao nhất.","validationEvaluatorKey":"LEAD_W03_HIGHEST_AVG_COURSE"}}"""
            },
            new
            {
                Id = Guid.Parse("72000000-0000-0000-0000-000000000012"),
                Code = "LEA-T4",
                LegacyCode = (string?)"LEAD_T2",
                RoleId = DatabaseSeeder.LeadershipRoleId,
                WidgetId = Guid.Parse("30000000-0000-0000-0000-000000000004"),
                Title = "So sánh hiệu quả học tập giữa các lớp chuyên ngành (W04)",
                Instruction = "Khai thác Widget W04 (Thống kê theo khoa/lớp) để xác định mã lớp có điểm trung bình tích lũy (GPA hệ 4.0) cao hơn.",
                Duration = 45,
                Difficulty = TaskDifficultyLevels.Medium,
                ValType = TaskAnswerValidationTypes.MultipleChoice,
                Correct = "KTPMK23A",
                Tolerance = (double?)null,
                Options = (string?)classOptionsJson,
                EvalKey = "LEAD_W04_HIGHEST_GPA_CLASS",
                Variants = """{"D0":{"instruction":"Khai thác Widget W04 (Thống kê theo khoa/lớp) để xác định mã lớp có điểm trung bình GPA 4.0 cao hơn.","validationEvaluatorKey":"LEAD_W04_HIGHEST_GPA_CLASS"},"D1":{"instruction":"Khai thác Widget W04 (Thống kê theo khoa/lớp) để xác định mã lớp có sĩ số sinh viên đông hơn.","validationEvaluatorKey":"LEAD_W04_LARGEST_CLASS"},"D2_OFF":{"instruction":"Khai thác Widget W04 (Thống kê theo khoa/lớp) để xác định mã lớp có điểm GPA 4.0 thấp hơn cần hỗ trợ.","validationEvaluatorKey":"LEAD_W04_LOWEST_GPA_CLASS"},"D2_ON":{"instruction":"Khai thác Widget W04 (Thống kê theo khoa/lớp) để xác định mã lớp có điểm GPA 4.0 cao hơn.","validationEvaluatorKey":"LEAD_W04_HIGHEST_GPA_CLASS"}}"""
            },

            // LECTURER (4 original tasks: T1..T4)
            new
            {
                Id = Guid.Parse("72000000-0000-0000-0000-000000000001"),
                Code = "T1",
                LegacyCode = (string?)null,
                RoleId = DatabaseSeeder.LecturerRoleId,
                WidgetId = Guid.Parse("30000000-0000-0000-0000-000000000006"),
                Title = "Xác định học phần có tỷ lệ nộp bài thấp nhất (W06)",
                Instruction = "Khai thác Widget W06 (Tỷ lệ nộp bài) để xác định mã học phần (có sinh viên đăng ký) có tỷ lệ nộp/chấm bài thấp nhất trong đợt hiện tại.",
                Duration = 45,
                Difficulty = TaskDifficultyLevels.Easy,
                ValType = TaskAnswerValidationTypes.MultipleChoice,
                Correct = "IT004",
                Tolerance = (double?)null,
                Options = (string?)courseOptionsJson,
                EvalKey = "LEC_W06_LOWEST_SUBMISSION_COURSE",
                Variants = """{"D0":{"instruction":"Khai thác Widget W06 (Tỷ lệ nộp bài) để xác định mã học phần có tỷ lệ nộp/chấm bài thấp nhất.","validationEvaluatorKey":"LEC_W06_LOWEST_SUBMISSION_COURSE"},"D1":{"instruction":"Khai thác Widget W06 (Tỷ lệ nộp bài) để xác định mã học phần có tỷ lệ nộp/chấm bài cao nhất (100%).","validationEvaluatorKey":"LEC_W06_HIGHEST_SUBMISSION_COURSE"},"D2_OFF":{"instruction":"Khai thác Widget W06 (Tỷ lệ nộp bài) để xác định mã học phần có tỷ lệ hoàn thành bài tập thấp nhất.","validationEvaluatorKey":"LEC_W06_LOWEST_SUBMISSION_COURSE"},"D2_ON":{"instruction":"Khai thác Widget W06 (Tỷ lệ nộp bài) để xác định mã học phần có tỷ lệ hoàn thành bài tập cao nhất.","validationEvaluatorKey":"LEC_W06_HIGHEST_SUBMISSION_COURSE"}}"""
            },
            new
            {
                Id = Guid.Parse("72000000-0000-0000-0000-000000000002"),
                Code = "T2",
                LegacyCode = (string?)null,
                RoleId = DatabaseSeeder.LecturerRoleId,
                WidgetId = Guid.Parse("30000000-0000-0000-0000-000000000007"),
                Title = "Tìm học phần có điểm trung bình thấp nhất (W07)",
                Instruction = "Khai thác Widget W07 (Phân bố điểm lớp) để xác định mã học phần có điểm trung bình hệ 10 thấp nhất trong phạm vi lớp phụ trách.",
                Duration = 60,
                Difficulty = TaskDifficultyLevels.Medium,
                ValType = TaskAnswerValidationTypes.MultipleChoice,
                Correct = "IT003",
                Tolerance = (double?)null,
                Options = (string?)courseOptionsJson,
                EvalKey = "LEC_W07_LOWEST_SCORE_COURSE",
                Variants = """{"D0":{"instruction":"Khai thác Widget W07 (Phân bố điểm lớp) để xác định mã học phần có điểm trung bình hệ 10 thấp nhất.","validationEvaluatorKey":"LEC_W07_LOWEST_SCORE_COURSE"},"D1":{"instruction":"Khai thác Widget W07 (Phân bố điểm lớp) để xác định mã học phần có điểm trung bình hệ 10 cao nhất.","validationEvaluatorKey":"LEC_W07_HIGHEST_SCORE_COURSE"},"D2_OFF":{"instruction":"Khai thác Widget W07 (Phân bố điểm lớp) để chọn học phần có điểm trung bình thấp nhất cần phụ đạo.","validationEvaluatorKey":"LEC_W07_LOWEST_SCORE_COURSE"},"D2_ON":{"instruction":"Khai thác Widget W07 (Phân bố điểm lớp) để chọn học phần đạt điểm trung bình cao nhất.","validationEvaluatorKey":"LEC_W07_HIGHEST_SCORE_COURSE"}}"""
            },
            new
            {
                Id = Guid.Parse("72000000-0000-0000-0000-000000000003"),
                Code = "T3",
                LegacyCode = (string?)null,
                RoleId = DatabaseSeeder.LecturerRoleId,
                WidgetId = Guid.Parse("30000000-0000-0000-0000-000000000008"),
                Title = "Xác định số sinh viên có nguy cơ học vụ (W08)",
                Instruction = "Khai thác Widget W08 (Sinh viên có nguy cơ) để thống kê chính xác số sinh viên thuộc diện Cảnh báo nguy cơ cao (vắng > 20% và điểm < 4.0 / GPA < 2.0).",
                Duration = 40,
                Difficulty = TaskDifficultyLevels.Easy,
                ValType = TaskAnswerValidationTypes.NumericExact,
                Correct = "3",
                Tolerance = (double?)0.0,
                Options = (string?)null,
                EvalKey = "LEC_W08_AT_RISK_COUNT",
                Variants = """{"D0":{"instruction":"Khai thác Widget W08 (Sinh viên có nguy cơ) để đếm số sinh viên thuộc diện Cảnh báo nguy cơ cao (nhập số nguyên).","validationEvaluatorKey":"LEC_W08_AT_RISK_COUNT"},"D1":{"instruction":"Khai thác Widget W08 (Sinh viên có nguy cơ) để đếm tổng số sinh viên hiển thị trong danh sách cần theo dõi/cảnh báo (nhập số nguyên).","validationEvaluatorKey":"LEC_W08_FOLLOWUP_COUNT"},"D2_OFF":{"instruction":"Khai thác Widget W08 (Sinh viên có nguy cơ) để đếm số sinh viên Cảnh báo nguy cơ cao (GPA < 2.0, nhập số nguyên).","validationEvaluatorKey":"LEC_W08_AT_RISK_COUNT"},"D2_ON":{"instruction":"Khai thác Widget W08 (Sinh viên có nguy cơ) để đếm tổng số sinh viên xuất hiện trong danh sách W08 (nhập số nguyên).","validationEvaluatorKey":"LEC_W08_FOLLOWUP_COUNT"}}"""
            },
            new
            {
                Id = Guid.Parse("72000000-0000-0000-0000-000000000004"),
                Code = "T4",
                LegacyCode = (string?)null,
                RoleId = DatabaseSeeder.LecturerRoleId,
                WidgetId = Guid.Parse("30000000-0000-0000-0000-000000000005"),
                Title = "Xác định bài tập chưa hoàn tất đến hạn gần nhất (W05)",
                Instruction = "Khai thác Widget W05 (Tiến độ bài tập) để xác định mã học phần có bài tập chưa hoàn tất (còn bài chưa chấm/chưa nộp) với hạn nộp gần nhất.",
                Duration = 30,
                Difficulty = TaskDifficultyLevels.Easy,
                ValType = TaskAnswerValidationTypes.MultipleChoice,
                Correct = "IT004",
                Tolerance = (double?)null,
                Options = (string?)courseOptionsJson,
                EvalKey = "LEC_W05_NEAREST_PENDING_ASSIGNMENT",
                Variants = """{"D0":{"instruction":"Khai thác Widget W05 (Tiến độ bài tập) để xác định mã học phần có bài tập chưa hoàn tất đến hạn gần nhất.","validationEvaluatorKey":"LEC_W05_NEAREST_PENDING_ASSIGNMENT"},"D1":{"instruction":"Khai thác Widget W05 (Tiến độ bài tập) để xác định mã học phần có bài tập chưa hoàn tất với hạn nộp muộn nhất.","validationEvaluatorKey":"LEC_W05_LATEST_PENDING_ASSIGNMENT"},"D2_OFF":{"instruction":"Khai thác Widget W05 (Tiến độ bài tập) để chọn mã học phần có bài tập còn tồn đọng gần hạn nhất.","validationEvaluatorKey":"LEC_W05_NEAREST_PENDING_ASSIGNMENT"},"D2_ON":{"instruction":"Khai thác Widget W05 (Tiến độ bài tập) để chọn mã học phần có bài tập còn tồn đọng hạn nộp xa nhất.","validationEvaluatorKey":"LEC_W05_LATEST_PENDING_ASSIGNMENT"}}"""
            },

            // STUDENT (4 tasks: STU-T1..STU-T4)
            new
            {
                Id = Guid.Parse("72000000-0000-0000-0000-000000000021"),
                Code = "STU-T1",
                LegacyCode = (string?)"STU_T1",
                RoleId = DatabaseSeeder.StudentRoleId,
                WidgetId = Guid.Parse("30000000-0000-0000-0000-000000000010"),
                Title = "Tra cứu điểm học phần cao nhất của bản thân (W10)",
                Instruction = "Quan sát Widget W10 (Điểm học tập cá nhân) để xác định mã học phần có điểm tổng kết hệ 10 cao nhất của bạn trong học kỳ 2024-2.",
                Duration = 35,
                Difficulty = TaskDifficultyLevels.Easy,
                ValType = TaskAnswerValidationTypes.MultipleChoice,
                Correct = "IT004",
                Tolerance = (double?)null,
                Options = (string?)courseOptionsJson,
                EvalKey = "STU_W10_HIGHEST_SCORE_COURSE",
                Variants = """{"D0":{"instruction":"Quan sát Widget W10 (Điểm học tập cá nhân) để xác định mã học phần có điểm tổng kết hệ 10 cao nhất của bạn.","validationEvaluatorKey":"STU_W10_HIGHEST_SCORE_COURSE"},"D1":{"instruction":"Quan sát Widget W10 (Điểm học tập cá nhân) để xác định mã học phần có điểm tổng kết hệ 10 thấp nhất của bạn.","validationEvaluatorKey":"STU_W10_LOWEST_SCORE_COURSE"},"D2_OFF":{"instruction":"Quan sát Widget W10 (Điểm học tập cá nhân) để chọn học phần bạn đạt điểm cao nhất học kỳ 2024-2.","validationEvaluatorKey":"STU_W10_HIGHEST_SCORE_COURSE"},"D2_ON":{"instruction":"Quan sát Widget W10 (Điểm học tập cá nhân) để chọn học phần bạn đạt điểm thấp nhất cần cải thiện.","validationEvaluatorKey":"STU_W10_LOWEST_SCORE_COURSE"}}"""
            },
            new
            {
                Id = Guid.Parse("72000000-0000-0000-0000-000000000022"),
                Code = "STU-T2",
                LegacyCode = (string?)"STU_T2",
                RoleId = DatabaseSeeder.StudentRoleId,
                WidgetId = Guid.Parse("30000000-0000-0000-0000-000000000011"),
                Title = "Kiểm tra bài tập chưa nộp sắp đến hạn (W11)",
                Instruction = "Quan sát Widget W11 (Bài tập sắp đến hạn) để xác định mã học phần có bài tập chưa nộp (Pending) với hạn nộp gần nhất.",
                Duration = 40,
                Difficulty = TaskDifficultyLevels.Easy,
                ValType = TaskAnswerValidationTypes.MultipleChoice,
                Correct = "IT004",
                Tolerance = (double?)null,
                Options = (string?)courseOptionsJson,
                EvalKey = "STU_W11_NEAREST_PENDING_ASSIGNMENT",
                Variants = """{"D0":{"instruction":"Quan sát Widget W11 (Bài tập sắp đến hạn) để xác định mã học phần có bài tập chưa nộp đến hạn gần nhất.","validationEvaluatorKey":"STU_W11_NEAREST_PENDING_ASSIGNMENT"},"D1":{"instruction":"Quan sát Widget W11 (Bài tập sắp đến hạn) để xác định mã học phần có bài tập chưa nộp với hạn nộp muộn nhất.","validationEvaluatorKey":"STU_W11_LATEST_PENDING_ASSIGNMENT"},"D2_OFF":{"instruction":"Quan sát Widget W11 (Bài tập sắp đến hạn) để chọn mã học phần cần ưu tiên nộp bài tập trước tiên.","validationEvaluatorKey":"STU_W11_NEAREST_PENDING_ASSIGNMENT"},"D2_ON":{"instruction":"Quan sát Widget W11 (Bài tập sắp đến hạn) để đếm số lượng bài tập chưa nộp (Pending) hiện tại của bạn (nhập số nguyên).","answerValidationType":"NUMERIC_EXACT","validationEvaluatorKey":"STU_W11_PENDING_COUNT","options":[]}}"""
            },
            new
            {
                Id = Guid.Parse("72000000-0000-0000-0000-000000000023"),
                Code = "STU-T3",
                LegacyCode = (string?)null,
                RoleId = DatabaseSeeder.StudentRoleId,
                WidgetId = Guid.Parse("30000000-0000-0000-0000-000000000012"),
                Title = "Tra cứu điểm GPA tích lũy cá nhân (W12)",
                Instruction = "Quan sát Widget W12 (Tiến độ học tập cá nhân) để xác định điểm trung bình tích lũy hệ 4.0 (GPA 4.0) hiện tại của bạn.",
                Duration = 35,
                Difficulty = TaskDifficultyLevels.Easy,
                ValType = TaskAnswerValidationTypes.NumericTolerance,
                Correct = "3.26",
                Tolerance = (double?)0.05,
                Options = (string?)null,
                EvalKey = "STU_W12_CURRENT_GPA4",
                Variants = """{"D0":{"instruction":"Quan sát Widget W12 (Tiến độ học tập cá nhân) để xác định điểm trung bình tích lũy hệ 4.0 (GPA 4.0) của bạn.","answerValidationType":"NUMERIC_TOLERANCE","validationEvaluatorKey":"STU_W12_CURRENT_GPA4","answerTolerance":0.05},"D1":{"instruction":"Quan sát Widget W12 (Tiến độ học tập cá nhân) để xác định tổng số tín chỉ bạn đã tích lũy được (nhập số nguyên).","answerValidationType":"NUMERIC_EXACT","validationEvaluatorKey":"STU_W12_TOTAL_CREDITS","answerTolerance":0},"D2_OFF":{"instruction":"Quan sát Widget W12 (Tiến độ học tập cá nhân) để xác định điểm trung bình hệ 10 hiện tại của bạn.","answerValidationType":"NUMERIC_TOLERANCE","validationEvaluatorKey":"STU_W12_CURRENT_GPA10","answerTolerance":0.1},"D2_ON":{"instruction":"Quan sát Widget W12 (Tiến độ học tập cá nhân) để xác định điểm trung bình tích lũy hệ 4.0 (GPA 4.0) hiện tại của bạn.","answerValidationType":"NUMERIC_TOLERANCE","validationEvaluatorKey":"STU_W12_CURRENT_GPA4","answerTolerance":0.05}}"""
            },
            new
            {
                Id = Guid.Parse("72000000-0000-0000-0000-000000000024"),
                Code = "STU-T4",
                LegacyCode = (string?)null,
                RoleId = DatabaseSeeder.StudentRoleId,
                WidgetId = Guid.Parse("30000000-0000-0000-0000-000000000013"),
                Title = "Tra cứu phòng học trên lịch học tuần (W13)",
                Instruction = "Quan sát Widget W13 (Lịch học) để xác định phòng học của học phần Phát triển ứng dụng Web (IT004) trong tuần học kỳ 2024-2.",
                Duration = 35,
                Difficulty = TaskDifficultyLevels.Easy,
                ValType = TaskAnswerValidationTypes.TextNormalized,
                Correct = "Lab B104",
                Tolerance = (double?)null,
                Options = (string?)null,
                EvalKey = "STU_W13_COURSE_ROOM",
                Variants = """{"D0":{"instruction":"Quan sát Widget W13 (Lịch học) để xác định phòng học của học phần Phát triển ứng dụng Web (IT004).","validationEvaluatorKey":"STU_W13_COURSE_ROOM","param":"IT004"},"D1":{"instruction":"Quan sát Widget W13 (Lịch học) để xác định phòng học của học phần Mạng máy tính (IT003).","validationEvaluatorKey":"STU_W13_COURSE_ROOM","param":"IT003"},"D2_OFF":{"instruction":"Quan sát Widget W13 (Lịch học) để xác định phòng thực hành của học phần Cơ sở dữ liệu (IT002 - Thứ 6).","validationEvaluatorKey":"STU_W13_COURSE_ROOM","param":"IT002_LAB"},"D2_ON":{"instruction":"Quan sát Widget W13 (Lịch học) để xác định phòng học của học phần Lập trình hướng đối tượng (IT001).","validationEvaluatorKey":"STU_W13_COURSE_ROOM","param":"IT001"}}"""
            }
        };

        foreach (var spec in taskSpecs)
        {
            var existing = await db.ExperimentTasks.FirstOrDefaultAsync(
                t => t.Id == spec.Id || t.TaskCode == spec.Code || (spec.LegacyCode != null && t.TaskCode == spec.LegacyCode),
                ct);

            if (existing == null)
            {
                db.ExperimentTasks.Add(new ExperimentTask
                {
                    Id = spec.Id,
                    TaskCode = spec.Code,
                    RoleId = spec.RoleId,
                    TargetWidgetId = spec.WidgetId,
                    Title = spec.Title,
                    Instruction = spec.Instruction,
                    ExpectedDurationSeconds = spec.Duration,
                    DifficultyLevel = spec.Difficulty,
                    AnswerValidationType = spec.ValType,
                    CorrectAnswer = spec.Correct,
                    AnswerTolerance = spec.Tolerance,
                    AnswerOptionsJson = spec.Options,
                    ValidationEvaluatorKey = spec.EvalKey,
                    ConditionVariantsJson = spec.Variants,
                    IsActive = true
                });
            }
            else
            {
                existing.TaskCode = spec.Code;
                existing.RoleId = spec.RoleId;
                existing.TargetWidgetId = spec.WidgetId;
                existing.Title = spec.Title;
                existing.Instruction = spec.Instruction;
                existing.ExpectedDurationSeconds = spec.Duration;
                existing.DifficultyLevel = spec.Difficulty;
                existing.AnswerValidationType = spec.ValType;
                existing.CorrectAnswer = spec.Correct;
                existing.AnswerTolerance = spec.Tolerance;
                existing.AnswerOptionsJson = spec.Options;
                existing.ValidationEvaluatorKey = spec.EvalKey;
                existing.ConditionVariantsJson = spec.Variants;
                existing.IsActive = true;
            }
        }

        await db.SaveChangesAsync(ct);
        if (seedTx != null)
        {
            await seedTx.CommitAsync(ct);
        }
    }
}
