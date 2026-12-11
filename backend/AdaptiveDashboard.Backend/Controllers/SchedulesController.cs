using AdaptiveDashboard.Backend.Data;
using AdaptiveDashboard.Backend.Models;
using AdaptiveDashboard.Backend.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AdaptiveDashboard.Backend.Controllers;

[ApiController]
[Route("api/schedules")]
[Authorize(Roles = "STUDENT,LECTURER,LEADERSHIP,ADMIN")]
public class SchedulesController : ControllerBase
{
    private readonly ApplicationDbContext _db;

    public SchedulesController(ApplicationDbContext db)
    {
        _db = db;
    }

    /// <summary>
    /// GET /api/schedules
    /// Trả về thời khóa biểu tuần được sắp xếp từ Thứ 2 (T2, DayOrder=2) đến Thứ 6/CN.
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> GetSchedules(
        [FromQuery] string? classCode = null,
        [FromQuery] string? courseCode = null,
        [FromQuery] string? semester = null,
        CancellationToken ct = default)
    {
        var (userId, _, roleCode) = await User.GetVerifiedUserAndRoleAsync(_db, ct);

        var query = _db.TeachingSchedules
            .AsNoTracking()
            .Include(s => s.Course)
            .Include(s => s.AcademicClass)
            .Include(s => s.LecturerUser)
            .AsQueryable();

        if (roleCode == RoleCodes.Student)
        {
            var student = await _db.Students
                .AsNoTracking()
                .Include(st => st.AcademicClass)
                .FirstOrDefaultAsync(st => st.UserId == userId, ct);

            // Phase 4.1 (P1-06 / B-16): Fail-closed when a STUDENT account has no Student profile.
            // Never fall through to return all students' schedules.
            if (student == null)
            {
                if (!string.IsNullOrWhiteSpace(classCode))
                {
                    return StatusCode(StatusCodes.Status403Forbidden, new
                    {
                        message = "Tài khoản sinh viên chưa có hồ sơ lớp học, không được phép truy cập lịch học."
                    });
                }

                return Ok(new
                {
                    totalCount = 0,
                    items = Array.Empty<object>()
                });
            }

            if (!string.IsNullOrWhiteSpace(classCode) &&
                (student.AcademicClass == null ||
                 !string.Equals(student.AcademicClass.ClassCode, classCode.Trim(), StringComparison.OrdinalIgnoreCase)))
            {
                return StatusCode(StatusCodes.Status403Forbidden, new
                {
                    message = "Sinh viên chỉ được phép xem lịch học của lớp mình."
                });
            }

            query = query.Where(s => s.AcademicClassId == student.AcademicClassId);
        }
        else if (roleCode == RoleCodes.Lecturer)
        {
            if (!string.IsNullOrWhiteSpace(classCode))
            {
                var normClass = classCode.Trim();
                var classExists = await _db.AcademicClasses.AsNoTracking().AnyAsync(c => c.ClassCode == normClass, ct);
                var isAssigned = await _db.AcademicClasses
                    .AsNoTracking()
                    .AnyAsync(c => c.ClassCode == normClass &&
                                   (c.AdvisorUserId == userId ||
                                    c.Schedules.Any(sch => sch.LecturerUserId == userId) ||
                                    c.Students.Any(st => st.Enrollments.Any(e => e.Course.LecturerUserId == userId))),
                        ct);

                if (classExists && !isAssigned)
                {
                    return StatusCode(StatusCodes.Status403Forbidden, new
                    {
                        message = "Giảng viên không có quyền xem lịch học của lớp không phụ trách."
                    });
                }
            }

            query = query.Where(s =>
                s.LecturerUserId == userId ||
                s.AcademicClass.AdvisorUserId == userId);
        }

        if (!string.IsNullOrWhiteSpace(classCode))
        {
            var normClass = classCode.Trim();
            query = query.Where(s => s.AcademicClass.ClassCode == normClass);
        }

        if (!string.IsNullOrWhiteSpace(courseCode))
        {
            var normCourse = courseCode.Trim();
            query = query.Where(s => s.Course.CourseCode == normCourse);
        }

        if (!string.IsNullOrWhiteSpace(semester))
        {
            var normSem = semester.Trim();
            query = query.Where(s => s.Semester == normSem);
        }

        var items = await query
            .OrderBy(s => s.DayOrder)
            .ThenBy(s => s.StartTime)
            .Select(s => new
            {
                scheduleId = s.Id.ToString(),
                dayOfWeekCode = s.DayOfWeekCode,
                dayOrder = s.DayOrder,
                sessionPeriod = s.SessionPeriod,
                sessionTitle = s.SessionTitle,
                courseId = s.CourseId.ToString(),
                courseCode = s.Course.CourseCode,
                courseName = s.Course.CourseName,
                credits = s.Course.Credits,
                classCode = s.AcademicClass.ClassCode,
                className = s.AcademicClass.ClassName,
                lecturerUserId = s.LecturerUserId.ToString(),
                lecturerName = s.LecturerUser.FullName,
                startTime = s.StartTime,
                endTime = s.EndTime,
                room = s.Room,
                semester = s.Semester
            })
            .ToListAsync(ct);

        return Ok(new
        {
            totalCount = items.Count,
            items
        });
    }

    /// <summary>
    /// GET /api/schedules/my
    /// Lịch học (đối với Student) hoặc lịch giảng dạy (đối với Lecturer) của người dùng hiện tại,
    /// bắt đầu từ Thứ 2 (DayOrder = 2).
    /// </summary>
    [HttpGet("my")]
    public async Task<IActionResult> GetMySchedule(CancellationToken ct = default)
    {
        var (userId, _, roleCode) = await User.GetVerifiedUserAndRoleAsync(_db, ct);

        var query = _db.TeachingSchedules
            .AsNoTracking()
            .Include(s => s.Course)
            .Include(s => s.AcademicClass)
            .Include(s => s.LecturerUser)
            .AsQueryable();

        if (roleCode == RoleCodes.Student)
        {
            var student = await _db.Students
                .AsNoTracking()
                .FirstOrDefaultAsync(st => st.UserId == userId, ct);

            if (student == null)
            {
                return Ok(new { role = roleCode, totalCount = 0, items = Array.Empty<object>() });
            }

            query = query.Where(s => s.AcademicClassId == student.AcademicClassId);
        }
        else if (roleCode == RoleCodes.Lecturer)
        {
            query = query.Where(s => s.LecturerUserId == userId);
        }

        var items = await query
            .OrderBy(s => s.DayOrder)
            .ThenBy(s => s.StartTime)
            .Select(s => new
            {
                scheduleId = s.Id.ToString(),
                dayOfWeekCode = s.DayOfWeekCode,
                dayOrder = s.DayOrder,
                sessionPeriod = s.SessionPeriod,
                sessionTitle = s.SessionTitle,
                courseId = s.CourseId.ToString(),
                courseCode = s.Course.CourseCode,
                courseName = s.Course.CourseName,
                credits = s.Course.Credits,
                classCode = s.AcademicClass.ClassCode,
                className = s.AcademicClass.ClassName,
                lecturerUserId = s.LecturerUserId.ToString(),
                lecturerName = s.LecturerUser.FullName,
                startTime = s.StartTime,
                endTime = s.EndTime,
                room = s.Room,
                semester = s.Semester
            })
            .ToListAsync(ct);

        return Ok(new
        {
            role = roleCode,
            totalCount = items.Count,
            items
        });
    }
}
