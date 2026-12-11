using AdaptiveDashboard.Backend.Data;
using AdaptiveDashboard.Backend.Models;
using AdaptiveDashboard.Backend.Security;
using AdaptiveDashboard.Backend.Seeding;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AdaptiveDashboard.Backend.Controllers;

[ApiController]
[Route("api")]
[Authorize(Roles = "STUDENT,LECTURER,LEADERSHIP,ADMIN")]
public class AcademicController : ControllerBase
{
    private readonly ApplicationDbContext _db;

    public AcademicController(ApplicationDbContext db)
    {
        _db = db;
    }

    private async Task<bool> IsLecturerAssignedToClassAsync(Guid lecturerUserId, string classCode, CancellationToken ct)
    {
        var normClass = classCode.Trim();
        return await _db.AcademicClasses
            .AsNoTracking()
            .AnyAsync(c => c.ClassCode == normClass &&
                           (c.AdvisorUserId == lecturerUserId ||
                            c.Schedules.Any(sch => sch.LecturerUserId == lecturerUserId) ||
                            c.Students.Any(st => st.Enrollments.Any(e => e.Course.LecturerUserId == lecturerUserId))),
                ct);
    }

    /// <summary>
    /// GET /api/classes
    /// </summary>
    [HttpGet("classes")]
    public async Task<IActionResult> GetClasses(
        [FromQuery] string? classCode = null,
        CancellationToken ct = default)
    {
        var (userId, _, roleCode) = await User.GetVerifiedUserAndRoleAsync(_db, ct);

        if (roleCode == RoleCodes.Student)
        {
            var studentClassCode = await _db.Students
                .AsNoTracking()
                .Where(s => s.UserId == userId)
                .Select(s => s.AcademicClass.ClassCode)
                .FirstOrDefaultAsync(ct);

            if (!string.IsNullOrWhiteSpace(classCode) &&
                !string.Equals(studentClassCode, classCode.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                return StatusCode(StatusCodes.Status403Forbidden, new
                {
                    message = "Sinh viên chỉ được phép xem thông tin lớp hành chính của chính mình."
                });
            }
        }
        else if (roleCode == RoleCodes.Lecturer && !string.IsNullOrWhiteSpace(classCode))
        {
            var classExists = await _db.AcademicClasses
                .AsNoTracking()
                .AnyAsync(c => c.ClassCode == classCode.Trim(), ct);

            if (classExists && !await IsLecturerAssignedToClassAsync(userId, classCode, ct))
            {
                return StatusCode(StatusCodes.Status403Forbidden, new
                {
                    message = "Giảng viên không có quyền xem dữ liệu lớp không do mình cố vấn hoặc giảng dạy."
                });
            }
        }

        var query = _db.AcademicClasses
            .AsNoTracking()
            .Include(c => c.AdvisorUser)
            .Include(c => c.Students)
                .ThenInclude(s => s.Enrollments)
                    .ThenInclude(e => e.Course)
            .AsQueryable();

        if (roleCode == RoleCodes.Student)
        {
            query = query.Where(c => c.Students.Any(s => s.UserId == userId));
        }
        else if (roleCode == RoleCodes.Lecturer)
        {
            query = query.Where(c =>
                c.AdvisorUserId == userId ||
                c.Schedules.Any(sch => sch.LecturerUserId == userId) ||
                c.Students.Any(st => st.Enrollments.Any(e => e.Course.LecturerUserId == userId)));
        }

        if (!string.IsNullOrWhiteSpace(classCode))
        {
            var norm = classCode.Trim();
            query = query.Where(c => c.ClassCode == norm);
        }

        var classes = await query.OrderBy(c => c.ClassCode).ToListAsync(ct);

        var items = classes.Select(c =>
        {
            var scopedStudents = roleCode == RoleCodes.Student
                ? c.Students.Where(s => s.UserId == userId).ToList()
                : c.Students.ToList();

            var studentMetrics = scopedStudents.Select(s =>
            {
                var graded = s.Enrollments
                    .Where(e => e.TotalScore.HasValue && e.Course != null)
                    .Select(e => (e.TotalScore!.Value, e.Course.Credits))
                    .ToList();
                return graded.Count > 0
                    ? AcademicP2Seeder.CalculateStudentGpa(graded)
                    : (Gpa4: s.CurrentGpa, Gpa10: Math.Round(s.CurrentGpa * 2.5, 2), TotalCredits: s.TotalCredits, AcademicStatus: s.AcademicStatus);
            }).ToList();

            var avgGpa4 = studentMetrics.Count > 0 ? Math.Round(studentMetrics.Average(m => m.Gpa4), 2) : 0.0;
            var avgGpa10 = studentMetrics.Count > 0 ? Math.Round(studentMetrics.Average(m => m.Gpa10), 2) : 0.0;

            return new
            {
                classId = c.Id.ToString(),
                classCode = c.ClassCode,
                className = c.ClassName,
                department = c.Department,
                cohortYear = c.CohortYear,
                advisorName = c.AdvisorUser?.FullName ?? "Chưa phân công",
                studentCount = scopedStudents.Count,
                averageGpa4 = avgGpa4,
                averageGpa10 = avgGpa10,
                honorCount = studentMetrics.Count(m => m.AcademicStatus == AcademicStatuses.Honors),
                normalCount = studentMetrics.Count(m => m.AcademicStatus == AcademicStatuses.Normal),
                warningCount = studentMetrics.Count(m => m.AcademicStatus == AcademicStatuses.Warning)
            };
        }).ToList();

        return Ok(new
        {
            totalCount = items.Count,
            items
        });
    }

    /// <summary>
    /// GET /api/classes/{classCode}
    /// </summary>
    [HttpGet("classes/{classCode}")]
    public async Task<IActionResult> GetClassByCode(
        [FromRoute] string classCode,
        CancellationToken ct = default)
    {
        var (userId, _, roleCode) = await User.GetVerifiedUserAndRoleAsync(_db, ct);
        var normClass = classCode.Trim();

        var academicClass = await _db.AcademicClasses
            .AsNoTracking()
            .Include(c => c.AdvisorUser)
            .Include(c => c.Students)
                .ThenInclude(s => s.User)
            .Include(c => c.Students)
                .ThenInclude(s => s.Enrollments)
                    .ThenInclude(e => e.Course)
            .FirstOrDefaultAsync(c => c.ClassCode == normClass, ct);

        if (academicClass == null)
        {
            return NotFound(new { message = $"Không tìm thấy lớp '{classCode}'." });
        }

        if (roleCode == RoleCodes.Student)
        {
            var isMember = academicClass.Students.Any(s => s.UserId == userId);
            if (!isMember)
            {
                return StatusCode(StatusCodes.Status403Forbidden, new
                {
                    message = "Sinh viên không có quyền xem dữ liệu lớp hành chính khác."
                });
            }
        }
        else if (roleCode == RoleCodes.Lecturer)
        {
            var isAssigned = await IsLecturerAssignedToClassAsync(userId, normClass, ct);
            if (!isAssigned)
            {
                return StatusCode(StatusCodes.Status403Forbidden, new
                {
                    message = "Giảng viên không có quyền xem dữ liệu lớp không phụ trách."
                });
            }
        }

        var visibleStudents = roleCode == RoleCodes.Student
            ? academicClass.Students.Where(s => s.UserId == userId)
            : academicClass.Students;

        var students = visibleStudents
            .OrderBy(s => s.StudentCode)
            .Select(s =>
            {
                var graded = s.Enrollments
                    .Where(e => e.TotalScore.HasValue && e.Course != null)
                    .Select(e => (e.TotalScore!.Value, e.Course.Credits))
                    .ToList();
                var (gpa4, gpa10, credits, status) = graded.Count > 0
                    ? AcademicP2Seeder.CalculateStudentGpa(graded)
                    : (s.CurrentGpa, Math.Round(s.CurrentGpa * 2.5, 2), s.TotalCredits, s.AcademicStatus);

                return new
                {
                    studentId = s.Id.ToString(),
                    studentCode = s.StudentCode,
                    fullName = s.User?.FullName ?? string.Empty,
                    dateOfBirth = s.DateOfBirth,
                    gender = s.Gender,
                    currentGpa = gpa4,
                    gpa10,
                    totalCredits = credits,
                    academicStatus = status
                };
            }).ToList();

        return Ok(new
        {
            classId = academicClass.Id.ToString(),
            classCode = academicClass.ClassCode,
            className = academicClass.ClassName,
            department = academicClass.Department,
            cohortYear = academicClass.CohortYear,
            advisorName = academicClass.AdvisorUser?.FullName ?? "Chưa phân công",
            studentCount = students.Count,
            averageGpa4 = students.Count > 0 ? Math.Round(students.Average(s => s.currentGpa), 2) : 0.0,
            averageGpa10 = students.Count > 0 ? Math.Round(students.Average(s => s.gpa10), 2) : 0.0,
            students
        });
    }

    /// <summary>
    /// GET /api/courses
    /// </summary>
    [HttpGet("courses")]
    public async Task<IActionResult> GetCourses(
        [FromQuery] string? classCode = null,
        [FromQuery] string? semester = null,
        CancellationToken ct = default)
    {
        var (userId, _, roleCode) = await User.GetVerifiedUserAndRoleAsync(_db, ct);

        if (roleCode == RoleCodes.Student && !string.IsNullOrWhiteSpace(classCode))
        {
            var ownClass = await _db.Students
                .AsNoTracking()
                .Where(s => s.UserId == userId)
                .Select(s => s.AcademicClass.ClassCode)
                .FirstOrDefaultAsync(ct);

            if (!string.Equals(ownClass, classCode.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                return StatusCode(StatusCodes.Status403Forbidden, new
                {
                    message = "Sinh viên không có quyền xem học phần của lớp khác."
                });
            }
        }
        else if (roleCode == RoleCodes.Lecturer && !string.IsNullOrWhiteSpace(classCode))
        {
            var classExists = await _db.AcademicClasses.AsNoTracking().AnyAsync(c => c.ClassCode == classCode.Trim(), ct);
            if (classExists && !await IsLecturerAssignedToClassAsync(userId, classCode, ct))
            {
                return StatusCode(StatusCodes.Status403Forbidden, new
                {
                    message = "Giảng viên không có quyền xem học phần của lớp không phụ trách."
                });
            }
        }

        var query = _db.Courses
            .AsNoTracking()
            .Include(c => c.LecturerUser)
            .Include(c => c.Enrollments)
                .ThenInclude(e => e.Student)
                    .ThenInclude(s => s.AcademicClass)
            .Include(c => c.Assignments)
            .AsQueryable();

        if (roleCode == RoleCodes.Student)
        {
            query = query.Where(c => c.Enrollments.Any(e => e.Student.UserId == userId));
        }
        else if (roleCode == RoleCodes.Lecturer)
        {
            query = query.Where(c => c.LecturerUserId == userId);
        }

        if (!string.IsNullOrWhiteSpace(semester))
        {
            var normSem = semester.Trim();
            query = query.Where(c => c.Semester == normSem);
        }

        if (!string.IsNullOrWhiteSpace(classCode))
        {
            var normClass = classCode.Trim();
            query = query.Where(c =>
                c.Enrollments.Any(e => e.Student.AcademicClass.ClassCode == normClass) ||
                c.Schedules.Any(sch => sch.AcademicClass.ClassCode == normClass));
        }

        var courses = await query.OrderBy(c => c.CourseCode).ToListAsync(ct);

        var items = courses.Select(c =>
        {
            var enrollmentPool = roleCode == RoleCodes.Student
                ? c.Enrollments.Where(e => e.Student != null && e.Student.UserId == userId)
                : c.Enrollments;

            var scopedEnrollments = string.IsNullOrWhiteSpace(classCode)
                ? enrollmentPool.ToList()
                : enrollmentPool.Where(e => e.Student?.AcademicClass?.ClassCode == classCode.Trim()).ToList();

            var graded = scopedEnrollments.Where(e => e.TotalScore.HasValue).ToList();
            var avgScore10 = graded.Count > 0 ? Math.Round(graded.Average(e => e.TotalScore!.Value), 2) : 0.0;
            var passRate = graded.Count > 0
                ? Math.Round(graded.Count(e => e.IsPassed == true || e.TotalScore!.Value >= 4.0) * 100.0 / graded.Count, 1)
                : 0.0;

            return new
            {
                courseId = c.Id.ToString(),
                courseCode = c.CourseCode,
                courseName = c.CourseName,
                department = c.Department,
                credits = c.Credits,
                semester = c.Semester,
                lecturerUserId = c.LecturerUserId.ToString(),
                lecturerName = c.LecturerUser?.FullName ?? "Giảng viên bộ môn",
                scheduleInfo = c.ScheduleInfo,
                enrolledCount = scopedEnrollments.Count,
                assignmentCount = c.Assignments.Count,
                averageScore10 = avgScore10,
                passRate
            };
        }).ToList();

        return Ok(new
        {
            totalCount = items.Count,
            items
        });
    }

    /// <summary>
    /// GET /api/enrollments
    /// </summary>
    [HttpGet("enrollments")]
    public async Task<IActionResult> GetEnrollments(
        [FromQuery] string? studentCode = null,
        [FromQuery] string? courseCode = null,
        [FromQuery] string? classCode = null,
        CancellationToken ct = default)
    {
        var (userId, _, roleCode) = await User.GetVerifiedUserAndRoleAsync(_db, ct);

        if (roleCode == RoleCodes.Student)
        {
            var ownStudent = await _db.Students
                .AsNoTracking()
                .Include(s => s.AcademicClass)
                .FirstOrDefaultAsync(s => s.UserId == userId, ct);
            if (!string.IsNullOrWhiteSpace(studentCode) &&
                (ownStudent == null || !string.Equals(ownStudent.StudentCode, studentCode.Trim(), StringComparison.OrdinalIgnoreCase)))
            {
                return StatusCode(StatusCodes.Status403Forbidden, new
                {
                    message = "Sinh viên không có quyền xem đăng ký học phần của sinh viên khác."
                });
            }

            if (!string.IsNullOrWhiteSpace(classCode) &&
                (ownStudent?.AcademicClass == null || !string.Equals(ownStudent.AcademicClass.ClassCode, classCode.Trim(), StringComparison.OrdinalIgnoreCase)))
            {
                return StatusCode(StatusCodes.Status403Forbidden, new
                {
                    message = "Sinh viên không có quyền xem đăng ký học phần của lớp khác."
                });
            }
        }
        else if (roleCode == RoleCodes.Lecturer)
        {
            if (!string.IsNullOrWhiteSpace(classCode))
            {
                var classExists = await _db.AcademicClasses.AsNoTracking().AnyAsync(c => c.ClassCode == classCode.Trim(), ct);
                if (classExists && !await IsLecturerAssignedToClassAsync(userId, classCode, ct))
                {
                    return StatusCode(StatusCodes.Status403Forbidden, new
                    {
                        message = "Giảng viên không có quyền xem đăng ký học phần của lớp không phụ trách."
                    });
                }
            }

            if (!string.IsNullOrWhiteSpace(courseCode))
            {
                var normCourse = courseCode.Trim();
                var course = await _db.Courses.AsNoTracking().FirstOrDefaultAsync(c => c.CourseCode == normCourse, ct);
                if (course != null && course.LecturerUserId != userId)
                {
                    return StatusCode(StatusCodes.Status403Forbidden, new
                    {
                        message = "Giảng viên không có quyền xem đăng ký của học phần do giảng viên khác phụ trách."
                    });
                }
            }
        }

        var query = _db.Enrollments
            .AsNoTracking()
            .Include(e => e.Student)
                .ThenInclude(s => s.User)
            .Include(e => e.Student)
                .ThenInclude(s => s.AcademicClass)
            .Include(e => e.Course)
            .AsQueryable();

        if (roleCode == RoleCodes.Student)
        {
            query = query.Where(e => e.Student.UserId == userId);
        }
        else if (roleCode == RoleCodes.Lecturer)
        {
            query = query.Where(e =>
                e.Course.LecturerUserId == userId ||
                e.Student.AcademicClass.AdvisorUserId == userId);
        }

        if (!string.IsNullOrWhiteSpace(studentCode))
        {
            var normStudent = studentCode.Trim();
            query = query.Where(e => e.Student.StudentCode == normStudent);
        }

        if (!string.IsNullOrWhiteSpace(courseCode))
        {
            var normCourse = courseCode.Trim();
            query = query.Where(e => e.Course.CourseCode == normCourse);
        }

        if (!string.IsNullOrWhiteSpace(classCode))
        {
            var normClass = classCode.Trim();
            query = query.Where(e => e.Student.AcademicClass.ClassCode == normClass);
        }

        var enrollments = await query
            .OrderBy(e => e.Student.StudentCode)
            .ThenBy(e => e.Course.CourseCode)
            .ToListAsync(ct);

        var items = enrollments.Select(e => new
        {
            enrollmentId = e.Id.ToString(),
            studentCode = e.Student.StudentCode,
            studentName = e.Student.User?.FullName ?? string.Empty,
            classCode = e.Student.AcademicClass?.ClassCode ?? string.Empty,
            courseCode = e.Course.CourseCode,
            courseName = e.Course.CourseName,
            credits = e.Course.Credits,
            semester = e.Course.Semester,
            attendanceRate = e.AttendanceRate,
            midtermScore = e.MidtermScore,
            finalScore = e.FinalScore,
            totalScore = e.TotalScore,
            gradePoint4 = e.TotalScore.HasValue ? AcademicP2Seeder.ConvertScore10ToGradePoint4(e.TotalScore.Value) : (double?)null,
            letterGrade = e.LetterGrade,
            isPassed = e.IsPassed
        }).ToList();

        return Ok(new
        {
            totalCount = items.Count,
            items
        });
    }

    /// <summary>
    /// GET /api/assignments
    /// </summary>
    [HttpGet("assignments")]
    public async Task<IActionResult> GetAssignments(
        [FromQuery] string? courseCode = null,
        [FromQuery] string? classCode = null,
        CancellationToken ct = default)
    {
        var (userId, _, roleCode) = await User.GetVerifiedUserAndRoleAsync(_db, ct);

        if (roleCode == RoleCodes.Student && !string.IsNullOrWhiteSpace(classCode))
        {
            var ownClass = await _db.Students
                .AsNoTracking()
                .Where(s => s.UserId == userId)
                .Select(s => s.AcademicClass.ClassCode)
                .FirstOrDefaultAsync(ct);

            if (!string.Equals(ownClass, classCode.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                return StatusCode(StatusCodes.Status403Forbidden, new
                {
                    message = "Sinh viên không có quyền xem bài tập của lớp khác."
                });
            }
        }
        else if (roleCode == RoleCodes.Lecturer && !string.IsNullOrWhiteSpace(classCode))
        {
            var classExists = await _db.AcademicClasses.AsNoTracking().AnyAsync(c => c.ClassCode == classCode.Trim(), ct);
            if (classExists && !await IsLecturerAssignedToClassAsync(userId, classCode, ct))
            {
                return StatusCode(StatusCodes.Status403Forbidden, new
                {
                    message = "Giảng viên không có quyền xem bài tập của lớp không phụ trách."
                });
            }
        }

        var query = _db.Assignments
            .AsNoTracking()
            .Include(a => a.Course)
            .Include(a => a.Grades)
                .ThenInclude(g => g.Enrollment)
                    .ThenInclude(e => e.Student)
                        .ThenInclude(s => s.AcademicClass)
            .AsQueryable();

        if (roleCode == RoleCodes.Student)
        {
            query = query.Where(a => a.Course.Enrollments.Any(e => e.Student.UserId == userId));
        }
        else if (roleCode == RoleCodes.Lecturer)
        {
            query = query.Where(a => a.Course.LecturerUserId == userId);
        }

        if (!string.IsNullOrWhiteSpace(courseCode))
        {
            var normCourse = courseCode.Trim();
            query = query.Where(a => a.Course.CourseCode == normCourse);
        }

        var assignments = await query
            .OrderBy(a => a.DueDate)
            .ThenBy(a => a.Course.CourseCode)
            .ToListAsync(ct);

        var items = assignments.Select(a =>
        {
            var gradePool = roleCode == RoleCodes.Student
                ? a.Grades.Where(g => g.Enrollment?.Student?.UserId == userId)
                : a.Grades;

            var scopedGrades = string.IsNullOrWhiteSpace(classCode)
                ? gradePool.ToList()
                : gradePool.Where(g => g.Enrollment?.Student?.AcademicClass?.ClassCode == classCode.Trim()).ToList();

            var ownGrade = roleCode == RoleCodes.Student
                ? scopedGrades.FirstOrDefault()
                : null;

            return new
            {
                assignmentId = a.Id.ToString(),
                courseId = a.CourseId.ToString(),
                courseCode = a.Course.CourseCode,
                courseName = a.Course.CourseName,
                title = a.Title,
                dueDate = a.DueDate,
                maxScore = a.MaxScore,
                weightPercent = a.WeightPercent,
                totalSubmissions = scopedGrades.Count,
                gradedCount = scopedGrades.Count(g => g.Status == GradeSubmissionStatuses.Graded),
                pendingCount = scopedGrades.Count(g => g.Status != GradeSubmissionStatuses.Graded),
                myStatus = ownGrade?.Status,
                myScore = ownGrade?.Score
            };
        }).ToList();

        return Ok(new
        {
            totalCount = items.Count,
            items
        });
    }

    /// <summary>
    /// GET /api/grades
    /// </summary>
    [HttpGet("grades")]
    public async Task<IActionResult> GetGrades(
        [FromQuery] string? studentCode = null,
        [FromQuery] string? courseCode = null,
        [FromQuery] string? classCode = null,
        CancellationToken ct = default)
    {
        var (userId, _, roleCode) = await User.GetVerifiedUserAndRoleAsync(_db, ct);

        if (roleCode == RoleCodes.Student)
        {
            var ownStudent = await _db.Students
                .AsNoTracking()
                .Include(s => s.AcademicClass)
                .FirstOrDefaultAsync(s => s.UserId == userId, ct);
            if (!string.IsNullOrWhiteSpace(studentCode) &&
                (ownStudent == null || !string.Equals(ownStudent.StudentCode, studentCode.Trim(), StringComparison.OrdinalIgnoreCase)))
            {
                return StatusCode(StatusCodes.Status403Forbidden, new
                {
                    message = "Sinh viên chỉ được phép xem bảng điểm của chính mình."
                });
            }

            if (!string.IsNullOrWhiteSpace(classCode) &&
                (ownStudent?.AcademicClass == null || !string.Equals(ownStudent.AcademicClass.ClassCode, classCode.Trim(), StringComparison.OrdinalIgnoreCase)))
            {
                return StatusCode(StatusCodes.Status403Forbidden, new
                {
                    message = "Sinh viên không có quyền xem bảng điểm của lớp khác."
                });
            }
        }
        else if (roleCode == RoleCodes.Lecturer)
        {
            if (!string.IsNullOrWhiteSpace(classCode))
            {
                var classExists = await _db.AcademicClasses.AsNoTracking().AnyAsync(c => c.ClassCode == classCode.Trim(), ct);
                if (classExists && !await IsLecturerAssignedToClassAsync(userId, classCode, ct))
                {
                    return StatusCode(StatusCodes.Status403Forbidden, new
                    {
                        message = "Giảng viên không có quyền xem bảng điểm của lớp không phụ trách."
                    });
                }
            }

            if (!string.IsNullOrWhiteSpace(courseCode))
            {
                var normCourse = courseCode.Trim();
                var course = await _db.Courses.AsNoTracking().FirstOrDefaultAsync(c => c.CourseCode == normCourse, ct);
                if (course != null && course.LecturerUserId != userId)
                {
                    return StatusCode(StatusCodes.Status403Forbidden, new
                    {
                        message = "Giảng viên không có quyền xem bảng điểm của học phần do giảng viên khác phụ trách."
                    });
                }
            }
        }

        var query = _db.Enrollments
            .AsNoTracking()
            .Include(e => e.Student)
                .ThenInclude(s => s.User)
            .Include(e => e.Student)
                .ThenInclude(s => s.AcademicClass)
            .Include(e => e.Course)
            .Include(e => e.Grades)
                .ThenInclude(g => g.Assignment)
            .AsQueryable();

        if (roleCode == RoleCodes.Student)
        {
            query = query.Where(e => e.Student.UserId == userId);
        }
        else if (roleCode == RoleCodes.Lecturer)
        {
            query = query.Where(e =>
                e.Course.LecturerUserId == userId ||
                e.Student.AcademicClass.AdvisorUserId == userId);
        }

        if (!string.IsNullOrWhiteSpace(studentCode))
        {
            var normStudent = studentCode.Trim();
            query = query.Where(e => e.Student.StudentCode == normStudent);
        }

        if (!string.IsNullOrWhiteSpace(courseCode))
        {
            var normCourse = courseCode.Trim();
            query = query.Where(e => e.Course.CourseCode == normCourse);
        }

        if (!string.IsNullOrWhiteSpace(classCode))
        {
            var normClass = classCode.Trim();
            query = query.Where(e => e.Student.AcademicClass.ClassCode == normClass);
        }

        var enrollments = await query
            .OrderBy(e => e.Student.StudentCode)
            .ThenBy(e => e.Course.CourseCode)
            .ToListAsync(ct);

        var items = enrollments.Select(e => new
        {
            enrollmentId = e.Id.ToString(),
            studentCode = e.Student.StudentCode,
            studentName = e.Student.User?.FullName ?? string.Empty,
            classCode = e.Student.AcademicClass?.ClassCode ?? string.Empty,
            courseCode = e.Course.CourseCode,
            courseName = e.Course.CourseName,
            credits = e.Course.Credits,
            midtermScore = e.MidtermScore,
            finalScore = e.FinalScore,
            totalScore = e.TotalScore,
            gradePoint4 = e.TotalScore.HasValue ? AcademicP2Seeder.ConvertScore10ToGradePoint4(e.TotalScore.Value) : (double?)null,
            letterGrade = e.LetterGrade,
            isPassed = e.IsPassed,
            assignmentGrades = e.Grades.Select(g => new
            {
                gradeId = g.Id.ToString(),
                assignmentTitle = g.Assignment?.Title ?? string.Empty,
                weightPercent = g.Assignment?.WeightPercent ?? 0.0,
                score = g.Score,
                status = g.Status
            }).ToList()
        }).ToList();

        return Ok(new
        {
            totalCount = items.Count,
            items
        });
    }
}
