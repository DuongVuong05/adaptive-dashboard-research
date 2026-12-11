using AdaptiveDashboard.Backend.Data;
using AdaptiveDashboard.Backend.Models;
using AdaptiveDashboard.Backend.Security;
using AdaptiveDashboard.Backend.Seeding;
using AdaptiveDashboard.Backend.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AdaptiveDashboard.Backend.Controllers;

[ApiController]
[Route("api/students")]
[Authorize]
public class StudentImportController : ControllerBase
{
    private readonly ExcelImportService _importService;
    private readonly ApplicationDbContext _db;

    public StudentImportController(ExcelImportService importService, ApplicationDbContext db)
    {
        _importService = importService;
        _db = db;
    }

    /// <summary>
    /// Danh sách sinh viên theo phạm vi phân quyền:
    /// - LEADERSHIP / ADMIN: Toàn bộ sinh viên (hỗ trợ lọc theo classCode, search).
    /// - LECTURER: Sinh viên thuộc lớp cố vấn hoặc học phần giảng dạy (trả về 403 nếu truy vấn lớp không phụ trách).
    /// - STUDENT: Bị từ chối (403 Forbidden) - sinh viên không được truy cập API danh sách sinh viên toàn hệ thống.
    /// </summary>
    [Authorize(Roles = "LECTURER,LEADERSHIP,ADMIN")]
    [HttpGet]
    public async Task<IActionResult> GetStudents(
        [FromQuery] string? classCode = null,
        [FromQuery] string? search = null,
        CancellationToken ct = default)
    {
        var (userId, _, roleCode) = await User.GetVerifiedUserAndRoleAsync(_db, ct);

        var query = _db.Students
            .AsNoTracking()
            .Include(s => s.User)
            .Include(s => s.AcademicClass)
            .Include(s => s.Enrollments)
                .ThenInclude(e => e.Course)
            .AsQueryable();

        if (roleCode == RoleCodes.Student)
        {
            return StatusCode(StatusCodes.Status403Forbidden, new
            {
                message = "Sinh viên không có quyền truy cập danh sách sinh viên toàn hệ thống."
            });
        }
        else if (roleCode == RoleCodes.Lecturer)
        {
            if (!string.IsNullOrWhiteSpace(classCode))
            {
                var normClass = classCode.Trim();
                var isAssignedToClass = await _db.AcademicClasses
                    .AsNoTracking()
                    .AnyAsync(c => c.ClassCode == normClass &&
                                   (c.AdvisorUserId == userId ||
                                    c.Schedules.Any(sch => sch.LecturerUserId == userId) ||
                                    c.Students.Any(st => st.Enrollments.Any(e => e.Course.LecturerUserId == userId))),
                        ct);

                if (!isAssignedToClass)
                {
                    return StatusCode(StatusCodes.Status403Forbidden, new
                    {
                        message = "Giảng viên không có quyền xem danh sách sinh viên của lớp không phụ trách."
                    });
                }
            }

            query = query.Where(s =>
                s.AcademicClass.AdvisorUserId == userId ||
                s.Enrollments.Any(e => e.Course.LecturerUserId == userId));
        }

        if (!string.IsNullOrWhiteSpace(classCode))
        {
            var normClass = classCode.Trim();
            query = query.Where(s => s.AcademicClass.ClassCode == normClass);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var keyword = search.Trim().ToLowerInvariant();
            query = query.Where(s =>
                s.StudentCode.ToLower().Contains(keyword) ||
                s.User.FullName.ToLower().Contains(keyword));
        }

        var students = await query
            .OrderBy(s => s.StudentCode)
            .ToListAsync(ct);

        var items = students.Select(s =>
        {
            var graded = s.Enrollments
                .Where(e => e.TotalScore.HasValue && e.Course != null)
                .Select(e => (e.TotalScore!.Value, e.Course.Credits))
                .ToList();
            var (gpa4, gpa10, totalCredits, status) = graded.Count > 0
                ? AcademicP2Seeder.CalculateStudentGpa(graded)
                : (s.CurrentGpa, Math.Round(s.CurrentGpa * 2.5, 2), s.TotalCredits, s.AcademicStatus);

            return new
            {
                studentId = s.Id.ToString(),
                studentCode = s.StudentCode,
                fullName = s.User?.FullName ?? string.Empty,
                dateOfBirth = s.DateOfBirth,
                gender = s.Gender,
                email = s.User?.Email ?? string.Empty,
                classCode = s.AcademicClass?.ClassCode ?? string.Empty,
                className = s.AcademicClass?.ClassName ?? string.Empty,
                department = s.AcademicClass?.Department ?? s.Major,
                major = s.Major,
                cohortYear = s.AcademicClass?.CohortYear ?? 2024,
                currentGpa = gpa4,
                gpa10,
                totalCredits,
                academicStatus = status,
                enrolledCourseCount = s.Enrollments.Count
            };
        }).ToList();

        return Ok(new
        {
            totalCount = items.Count,
            items
        });
    }

    /// <summary>
    /// Tải về file mẫu Excel chuẩn gồm 6 Sheets: chỉ dành cho Admin và Lãnh đạo.
    /// </summary>
    [Authorize(Roles = "ADMIN,LEADERSHIP")]
    [HttpGet("import/template")]
    public IActionResult DownloadTemplate()
    {
        var bytes = _importService.GenerateExcelTemplate();
        return File(
            bytes,
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            "student_import.xlsx");
    }

    /// <summary>
    /// Nhập dữ liệu sinh viên từ file Excel (.xlsx): chỉ dành cho Admin và Lãnh đạo.
    /// </summary>
    [Authorize(Roles = "ADMIN,LEADERSHIP")]
    [HttpPost("import")]
    [Consumes("multipart/form-data")]
    public async Task<IActionResult> ImportExcel(
        [FromForm] IFormFile file,
        [FromQuery] bool dryRun = false,
        CancellationToken ct = default)
    {
        if (file == null || file.Length == 0)
        {
            return BadRequest(new { message = "Vui lòng chọn file Excel (.xlsx) để tải lên." });
        }

        if (file.Length > 10 * 1024 * 1024)
        {
            return BadRequest(new { message = "Dung lượng file vượt quá giới hạn 10MB." });
        }

        var ext = Path.GetExtension(file.FileName);
        if (!string.Equals(ext, ".xlsx", StringComparison.OrdinalIgnoreCase))
        {
            return BadRequest(new { message = "Định dạng file không hợp lệ. Hệ thống chỉ hỗ trợ định dạng .xlsx." });
        }

        await using var stream = file.OpenReadStream();
        var result = await _importService.ValidateAndImportAsync(stream, dryRun, ct);

        if (!result.Success)
        {
            return UnprocessableEntity(result);
        }

        return Ok(result);
    }

    /// <summary>
    /// Lấy chi tiết hồ sơ học vụ của Sinh viên theo mã sinh viên (hỗ trợ cả /api/students/{studentCode} và /api/students/{studentCode}/profile).
    /// Kiểm soát quyền sở hữu và phạm vi chặt chẽ:
    /// - STUDENT: Chỉ được xem hồ sơ của chính mình (student.UserId == userId).
    /// - LECTURER: Chỉ được xem hồ sơ sinh viên thuộc lớp cố vấn hoặc học phần do giảng viên đó giảng dạy.
    /// - LEADERSHIP / ADMIN: Được phép tra cứu hồ sơ học vụ cấp khoa/trường.
    /// </summary>
    [Authorize(Roles = "STUDENT,LECTURER,LEADERSHIP,ADMIN")]
    [HttpGet("{studentCode}")]
    [HttpGet("{studentCode}/profile")]
    public async Task<IActionResult> GetStudentProfile(
        [FromRoute] string studentCode,
        CancellationToken ct = default)
    {
        var (userId, _, roleCode) = await User.GetVerifiedUserAndRoleAsync(_db, ct);

        var normalizedCode = studentCode.Trim();
        var student = await _db.Students
            .AsNoTracking()
            .Include(s => s.User)
            .Include(s => s.AcademicClass)
            .Include(s => s.Enrollments)
                .ThenInclude(e => e.Course)
                    .ThenInclude(c => c.LecturerUser)
            .Include(s => s.Enrollments)
                .ThenInclude(e => e.Grades)
                    .ThenInclude(g => g.Assignment)
            .FirstOrDefaultAsync(s => s.StudentCode == normalizedCode, ct);

        if (roleCode == RoleCodes.Student)
        {
            if (student == null || student.UserId != userId)
            {
                return StatusCode(StatusCodes.Status403Forbidden, new
                {
                    message = "Sinh viên chỉ được phép truy cập hồ sơ học tập của chính mình."
                });
            }
        }
        else if (roleCode == RoleCodes.Lecturer)
        {
            bool isWithinLecturerScope = student != null &&
                ((student.AcademicClass != null && student.AcademicClass.AdvisorUserId == userId) ||
                 student.Enrollments.Any(e => e.Course != null && e.Course.LecturerUserId == userId));

            if (!isWithinLecturerScope)
            {
                return StatusCode(StatusCodes.Status403Forbidden, new
                {
                    message = "Giảng viên không có quyền truy cập hồ sơ sinh viên nằm ngoài phạm vi lớp cố vấn hoặc học phần phụ trách."
                });
            }
        }

        if (student == null)
        {
            return NotFound(new { message = $"Không tìm thấy hồ sơ sinh viên với mã '{studentCode}'." });
        }

        // Compute average score strictly within caller's authorized scope
        var avgQuery = _db.Enrollments
            .AsNoTracking()
            .Where(e => e.Student.AcademicClassId == student.AcademicClassId && e.TotalScore.HasValue);

        if (roleCode == RoleCodes.Student)
        {
            avgQuery = avgQuery.Where(e => e.Student.UserId == userId);
        }

        var classCourseAverages = await avgQuery
            .GroupBy(e => e.CourseId)
            .Select(g => new
            {
                CourseId = g.Key,
                AvgScore = Math.Round(g.Average(x => x.TotalScore!.Value), 2)
            })
            .ToDictionaryAsync(x => x.CourseId, x => x.AvgScore, ct);

        var gradedCourses = student.Enrollments
            .Where(e => e.TotalScore.HasValue && e.Course != null)
            .Select(e => (e.TotalScore!.Value, e.Course.Credits))
            .ToList();
        var (gpa4, gpa10, totalCredits, computedStatus) = gradedCourses.Count > 0
            ? AcademicP2Seeder.CalculateStudentGpa(gradedCourses)
            : (student.CurrentGpa, Math.Round(student.CurrentGpa * 2.5, 2), student.TotalCredits, student.AcademicStatus);

        var enrollmentsData = student.Enrollments
            .OrderBy(e => e.Course.CourseCode)
            .Select(e => new
            {
                enrollmentId = e.Id.ToString(),
                courseId = e.CourseId.ToString(),
                courseCode = e.Course.CourseCode,
                courseName = e.Course.CourseName,
                credits = e.Course.Credits,
                semester = e.Course.Semester,
                department = e.Course.Department,
                lecturerName = e.Course.LecturerUser?.FullName ?? "Giảng viên bộ môn",
                scheduleInfo = e.Course.ScheduleInfo,
                attendanceRate = e.AttendanceRate,
                midtermScore = e.MidtermScore,
                finalScore = e.FinalScore,
                totalScore = e.TotalScore,
                gradePoint4 = e.TotalScore.HasValue ? AcademicP2Seeder.ConvertScore10ToGradePoint4(e.TotalScore.Value) : (double?)null,
                classAverageScore = classCourseAverages.TryGetValue(e.CourseId, out var avg) ? avg : e.TotalScore,
                letterGrade = e.LetterGrade,
                isPassed = e.IsPassed,
                grades = e.Grades
                    .OrderBy(g => g.Assignment?.DueDate)
                    .Select(g => new
                    {
                        gradeId = g.Id.ToString(),
                        assignmentId = g.AssignmentId.ToString(),
                        assignmentTitle = g.Assignment?.Title,
                        dueDate = g.Assignment?.DueDate,
                        weightPercent = g.Assignment?.WeightPercent,
                        maxScore = g.Assignment?.MaxScore ?? 10.0,
                        score = g.Score,
                        status = g.Status
                    }).ToList()
            }).ToList();

        var schedules = await _db.TeachingSchedules
            .AsNoTracking()
            .Include(sch => sch.Course)
            .Include(sch => sch.LecturerUser)
            .Where(sch => sch.AcademicClassId == student.AcademicClassId)
            .OrderBy(sch => sch.DayOrder)
            .ThenBy(sch => sch.StartTime)
            .Select(sch => new
            {
                scheduleId = sch.Id.ToString(),
                dayOfWeekCode = sch.DayOfWeekCode,
                dayOrder = sch.DayOrder,
                sessionPeriod = sch.SessionPeriod,
                sessionTitle = sch.SessionTitle,
                courseCode = sch.Course.CourseCode,
                courseName = sch.Course.CourseName,
                startTime = sch.StartTime,
                endTime = sch.EndTime,
                room = sch.Room,
                lecturerName = sch.LecturerUser.FullName,
                semester = sch.Semester
            })
            .ToListAsync(ct);

        return Ok(new
        {
            studentId = student.Id.ToString(),
            studentCode = student.StudentCode,
            fullName = student.User?.FullName,
            dateOfBirth = student.DateOfBirth,
            gender = student.Gender,
            email = student.User?.Email,
            classCode = student.AcademicClass?.ClassCode,
            className = student.AcademicClass?.ClassName,
            department = student.AcademicClass?.Department ?? student.Major,
            major = student.Major,
            cohortYear = student.AcademicClass?.CohortYear,
            currentGpa = gpa4,
            gpa10,
            totalCredits,
            academicStatus = computedStatus,
            enrollments = enrollmentsData,
            schedules
        });
    }
}
