using System.Globalization;
using AdaptiveDashboard.Backend.Data;
using AdaptiveDashboard.Backend.Entities;
using AdaptiveDashboard.Backend.Models;
using ClosedXML.Excel;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace AdaptiveDashboard.Backend.Services;

public class ExcelImportService
{
    private readonly ApplicationDbContext _db;
    private readonly IPasswordHasher<ApplicationUser> _passwordHasher;

    public ExcelImportService(ApplicationDbContext db, IPasswordHasher<ApplicationUser> passwordHasher)
    {
        _db = db;
        _passwordHasher = passwordHasher;
    }

    public async Task<ImportResultDto> ValidateAndImportAsync(Stream stream, bool dryRun, CancellationToken ct = default)
    {
        var errors = new List<ImportErrorDto>();
        var importedStudentCodes = new List<string>();

        using var workbook = new XLWorkbook(stream);

        // 1. Check required sheets
        var studentsSheet = workbook.Worksheets.FirstOrDefault(w => w.Name.Equals("Students", StringComparison.OrdinalIgnoreCase));
        if (studentsSheet == null)
        {
            errors.Add(new ImportErrorDto("Workbook", 1, "Sheet", "Không tìm thấy Sheet bắt buộc 'Students'."));
            return new ImportResultDto(false, dryRun, "File thiếu Sheet bắt buộc 'Students'.", new ImportSummaryDto(0, 0, 0, 0, 0, 0), errors, importedStudentCodes);
        }

        var coursesSheet = workbook.Worksheets.FirstOrDefault(w => w.Name.Equals("Courses", StringComparison.OrdinalIgnoreCase));
        var enrollmentsSheet = workbook.Worksheets.FirstOrDefault(w => w.Name.Equals("Enrollments", StringComparison.OrdinalIgnoreCase));
        var assignmentsSheet = workbook.Worksheets.FirstOrDefault(w => w.Name.Equals("Assignments", StringComparison.OrdinalIgnoreCase));
        var gradesSheet = workbook.Worksheets.FirstOrDefault(w => w.Name.Equals("Grades", StringComparison.OrdinalIgnoreCase));
        var schedulesSheet = workbook.Worksheets.FirstOrDefault(w => w.Name.Equals("Schedules", StringComparison.OrdinalIgnoreCase));

        // 2. Parse and Validate Students Sheet
        var studentRows = ParseStudentsSheet(studentsSheet, errors);

        // 3. Parse and Validate Courses Sheet
        var courseRows = ParseCoursesSheet(coursesSheet, errors);

        // 4. Parse and Validate Enrollments Sheet
        var enrollmentRows = ParseEnrollmentsSheet(enrollmentsSheet, studentRows, courseRows, errors);

        // 5. Parse and Validate Assignments Sheet
        var assignmentRows = ParseAssignmentsSheet(assignmentsSheet, courseRows, errors);

        // 6. Parse and Validate Grades Sheet
        var gradeRows = ParseGradesSheet(gradesSheet, studentRows, courseRows, enrollmentRows, errors);

        // 7. Parse Schedules Sheet
        var scheduleRows = ParseSchedulesSheet(schedulesSheet, courseRows, errors);

        var summary = new ImportSummaryDto(
            studentRows.Count,
            courseRows.Count,
            enrollmentRows.Count,
            assignmentRows.Count,
            gradeRows.Count,
            scheduleRows.Count
        );

        if (errors.Any())
        {
            return new ImportResultDto(
                false,
                dryRun,
                $"Phát hiện {errors.Count} lỗi dữ liệu trong file Excel. Vui lòng kiểm tra lại danh sách lỗi.",
                summary,
                errors,
                importedStudentCodes
            );
        }

        if (dryRun)
        {
            return new ImportResultDto(
                true,
                true,
                $"Kiểm tra thành công (DryRun)! File hợp lệ với {summary.TotalStudents} sinh viên, {summary.TotalCourses} môn học, {summary.TotalEnrollments} đăng ký, {summary.TotalGrades} điểm số.",
                summary,
                errors,
                studentRows.Select(s => s.StudentCode).ToList()
            );
        }

        // =========================================================================
        // ATOMIC DATABASE IMPORT TRANSACTION
        // =========================================================================
        var strategy = _db.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async () =>
        {
            await using var tx = await _db.Database.BeginTransactionAsync(ct);
            try
            {
                // Ensure Student role exists
                var studentRole = await _db.Roles.FirstOrDefaultAsync(r => r.NormalizedName == "STUDENT", ct);
                if (studentRole == null)
                {
                    studentRole = new ApplicationRole
                    {
                        Id = Guid.Parse("10000000-0000-0000-0000-000000000004"),
                        Name = "Student",
                        NormalizedName = "STUDENT",
                        Code = "STUDENT",
                        Description = "Vai trò Sinh viên chính quy",
                        IsSystemRole = true,
                        CreatedAt = DateTimeOffset.UtcNow
                    };
                    _db.Roles.Add(studentRole);
                    await _db.SaveChangesAsync(ct);
                }

                // Find a default Lecturer for new imported courses
                var defaultLecturer = await _db.Users.FirstOrDefaultAsync(u => u.UserName == "lecturer1.demo", ct)
                                      ?? await _db.Users.FirstOrDefaultAsync(ct);
                var defaultLecturerId = defaultLecturer?.Id ?? Guid.Parse("20000000-0000-0000-0000-000000000003");

                // Process Classes
                var classMap = new Dictionary<string, AcademicClass>(StringComparer.OrdinalIgnoreCase);
                foreach (var stRow in studentRows)
                {
                    if (!classMap.ContainsKey(stRow.ClassCode))
                    {
                        var existingClass = await _db.AcademicClasses.FirstOrDefaultAsync(c => c.ClassCode == stRow.ClassCode, ct);
                        if (existingClass == null)
                        {
                            existingClass = new AcademicClass
                            {
                                Id = Guid.NewGuid(),
                                ClassCode = stRow.ClassCode,
                                ClassName = $"Lớp {stRow.ClassCode}",
                                Department = stRow.Department,
                                CohortYear = stRow.EnrollmentYear
                            };
                            _db.AcademicClasses.Add(existingClass);
                            await _db.SaveChangesAsync(ct);
                        }
                        classMap[stRow.ClassCode] = existingClass;
                    }
                }

                // Process Students & Identity Accounts
                var studentEntityMap = new Dictionary<string, Student>(StringComparer.OrdinalIgnoreCase);
                foreach (var stRow in studentRows)
                {
                    var existingStudent = await _db.Students.Include(s => s.User).FirstOrDefaultAsync(s => s.StudentCode == stRow.StudentCode, ct);
                    if (existingStudent == null)
                    {
                        var userName = stRow.StudentCode.ToLowerInvariant();
                        var userEmail = string.IsNullOrWhiteSpace(stRow.Email) ? $"{userName}@student.ictu.edu.vn" : stRow.Email;

                        var appUser = await _db.Users.FirstOrDefaultAsync(u => u.UserName == userName, ct);
                        if (appUser == null)
                        {
                            appUser = new ApplicationUser
                            {
                                Id = Guid.NewGuid(),
                                UserName = userName,
                                NormalizedUserName = userName.ToUpperInvariant(),
                                Email = userEmail,
                                NormalizedEmail = userEmail.ToUpperInvariant(),
                                FullName = stRow.FullName,
                                // ĐỢT A (A11): mã ẩn danh độc lập — không dẫn xuất từ StudentCode (MSSV)
                                AnonymizedSubjectCode = $"SUBJ_{Guid.NewGuid().ToString("N")[..8].ToUpperInvariant()}",
                                ResearchConsent = false,
                                ResearchConsentAt = null,
                                CreatedAt = DateTimeOffset.UtcNow,
                                UpdatedAt = DateTimeOffset.UtcNow
                            };
                            appUser.PasswordHash = _passwordHasher.HashPassword(appUser, "Student@2026!");
                            _db.Users.Add(appUser);
                            await _db.SaveChangesAsync(ct);

                            _db.UserRoles.Add(new ApplicationUserRole
                            {
                                UserId = appUser.Id,
                                RoleId = studentRole.Id
                            });
                            await _db.SaveChangesAsync(ct);

                            // G1 P0-5: gán ActiveRoleId sau khi membership đã tồn tại
                            // (trg_enforce_active_role_membership từ chối thứ tự ngược lại)
                            appUser.ActiveRoleId = studentRole.Id;
                            await _db.SaveChangesAsync(ct);
                        }

                        var targetClass = classMap[stRow.ClassCode];
                        existingStudent = new Student
                        {
                            Id = Guid.NewGuid(),
                            StudentCode = stRow.StudentCode,
                            UserId = appUser.Id,
                            AcademicClassId = targetClass.Id,
                            Major = stRow.Department,
                            CurrentGpa = 0.0,
                            TotalCredits = 0,
                            AcademicStatus = AcademicStatuses.Normal
                        };
                        _db.Students.Add(existingStudent);
                        await _db.SaveChangesAsync(ct);
                    }

                    studentEntityMap[stRow.StudentCode] = existingStudent;
                    importedStudentCodes.Add(stRow.StudentCode);
                }

                // Process Courses
                var courseEntityMap = new Dictionary<string, Course>(StringComparer.OrdinalIgnoreCase);
                foreach (var cRow in courseRows)
                {
                    var existingCourse = await _db.Courses.FirstOrDefaultAsync(c => c.CourseCode == cRow.CourseCode, ct);
                    if (existingCourse == null)
                    {
                        existingCourse = new Course
                        {
                            Id = Guid.NewGuid(),
                            CourseCode = cRow.CourseCode,
                            CourseName = cRow.CourseName,
                            Credits = cRow.Credits,
                            Department = string.IsNullOrWhiteSpace(cRow.Department) ? "Khoa Công nghệ thông tin" : cRow.Department,
                            Semester = string.IsNullOrWhiteSpace(cRow.Semester) ? "2024-2" : cRow.Semester,
                            LecturerUserId = defaultLecturerId,
                            ScheduleInfo = ""
                        };
                        _db.Courses.Add(existingCourse);
                        await _db.SaveChangesAsync(ct);
                    }
                    courseEntityMap[cRow.CourseCode] = existingCourse;
                }

                // Process Schedules
                foreach (var sRow in scheduleRows)
                {
                    if (courseEntityMap.TryGetValue(sRow.CourseCode, out var cEntity))
                    {
                        cEntity.ScheduleInfo = $"{sRow.DayOfWeek} ({sRow.StartTime} - {sRow.EndTime}) • Phòng {sRow.Room}";
                    }
                }
                await _db.SaveChangesAsync(ct);

                // Process Assignments
                var assignmentEntityMap = new Dictionary<string, Assignment>(StringComparer.OrdinalIgnoreCase);
                foreach (var aRow in assignmentRows)
                {
                    if (courseEntityMap.TryGetValue(aRow.CourseCode, out var cEntity))
                    {
                        var key = $"{aRow.CourseCode}_{aRow.AssignmentCode}";
                        var existingAssignment = await _db.Assignments.FirstOrDefaultAsync(a => a.CourseId == cEntity.Id && a.Title == aRow.Title, ct);
                        if (existingAssignment == null)
                        {
                            existingAssignment = new Assignment
                            {
                                Id = Guid.NewGuid(),
                                CourseId = cEntity.Id,
                                Title = aRow.Title,
                                DueDate = aRow.DueDate,
                                MaxScore = 10.0,
                                WeightPercent = aRow.WeightPercent
                            };
                            _db.Assignments.Add(existingAssignment);
                            await _db.SaveChangesAsync(ct);
                        }
                        assignmentEntityMap[key] = existingAssignment;
                    }
                }

                // Process Enrollments
                var enrollmentEntityMap = new Dictionary<string, Enrollment>(StringComparer.OrdinalIgnoreCase);
                foreach (var eRow in enrollmentRows)
                {
                    if (studentEntityMap.TryGetValue(eRow.StudentCode, out var stEntity) &&
                        courseEntityMap.TryGetValue(eRow.CourseCode, out var crsEntity))
                    {
                        var key = $"{eRow.StudentCode}_{eRow.CourseCode}";
                        var existingEnrollment = await _db.Enrollments.FirstOrDefaultAsync(e => e.StudentId == stEntity.Id && e.CourseId == crsEntity.Id, ct);
                        if (existingEnrollment == null)
                        {
                            existingEnrollment = new Enrollment
                            {
                                Id = Guid.NewGuid(),
                                StudentId = stEntity.Id,
                                CourseId = crsEntity.Id,
                                AttendanceRate = 100.0,
                                MidtermScore = null,
                                FinalScore = null,
                                TotalScore = null,
                                LetterGrade = null,
                                IsPassed = null
                            };
                            _db.Enrollments.Add(existingEnrollment);
                            await _db.SaveChangesAsync(ct);
                        }
                        enrollmentEntityMap[key] = existingEnrollment;
                    }
                }

                // Process Grades
                foreach (var gRow in gradeRows)
                {
                    var enrollmentKey = $"{gRow.StudentCode}_{gRow.CourseCode}";
                    if (enrollmentEntityMap.TryGetValue(enrollmentKey, out var enrEntity) &&
                        courseEntityMap.TryGetValue(gRow.CourseCode, out var crsEntity))
                    {
                        if (gRow.FinalScore.HasValue)
                        {
                            enrEntity.TotalScore = gRow.FinalScore.Value;
                            enrEntity.MidtermScore = gRow.AssignmentScore ?? gRow.FinalScore.Value;
                            enrEntity.FinalScore = gRow.ExamScore ?? gRow.FinalScore.Value;
                            enrEntity.LetterGrade = ComputeLetterGrade(gRow.FinalScore.Value);
                            enrEntity.IsPassed = gRow.FinalScore.Value >= 4.0;
                        }

                        // If an assignment code was specified, link to Grade
                        if (!string.IsNullOrWhiteSpace(gRow.AssignmentCode))
                        {
                            var assignKey = $"{gRow.CourseCode}_{gRow.AssignmentCode}";
                            if (assignmentEntityMap.TryGetValue(assignKey, out var assignEntity))
                            {
                                var existingGrade = await _db.Grades.FirstOrDefaultAsync(
                                    g => g.EnrollmentId == enrEntity.Id && g.AssignmentId == assignEntity.Id, ct);
                                if (existingGrade == null)
                                {
                                    existingGrade = new Grade
                                    {
                                        Id = Guid.NewGuid(),
                                        EnrollmentId = enrEntity.Id,
                                        AssignmentId = assignEntity.Id,
                                        CourseId = crsEntity.Id,
                                        Score = gRow.AssignmentScore ?? gRow.FinalScore,
                                        SubmittedAt = DateTimeOffset.UtcNow.AddDays(-2),
                                        GradedAt = DateTimeOffset.UtcNow.AddDays(-1),
                                        Status = GradeSubmissionStatuses.Graded
                                    };
                                    _db.Grades.Add(existingGrade);
                                }
                                else
                                {
                                    existingGrade.Score = gRow.AssignmentScore ?? gRow.FinalScore;
                                    existingGrade.Status = GradeSubmissionStatuses.Graded;
                                }
                            }
                        }
                    }
                }
                await _db.SaveChangesAsync(ct);

                // Compute student CurrentGpa and TotalCredits
                foreach (var stEntity in studentEntityMap.Values)
                {
                    var studentEnrollments = await _db.Enrollments
                        .Include(e => e.Course)
                        .Where(e => e.StudentId == stEntity.Id && e.TotalScore.HasValue)
                        .ToListAsync(ct);

                    if (studentEnrollments.Any())
                    {
                        double weightedScoreSum = studentEnrollments.Sum(e => e.TotalScore!.Value * e.Course.Credits);
                        int totalCreds = studentEnrollments.Sum(e => e.Course.Credits);
                        stEntity.CurrentGpa = totalCreds > 0 ? Math.Round(weightedScoreSum / totalCreds, 2) : 0.0;
                        stEntity.TotalCredits = totalCreds;
                    }
                }
                await _db.SaveChangesAsync(ct);

                await tx.CommitAsync(ct);
            }
            catch
            {
                await tx.RollbackAsync(ct);
                throw;
            }
        });

        return new ImportResultDto(
            true,
            false,
            $"Nhập dữ liệu thành công! Đã đưa vào hệ thống: {summary.TotalStudents} sinh viên, {summary.TotalCourses} môn học, {summary.TotalEnrollments} học phần và {summary.TotalGrades} bản ghi điểm.",
            summary,
            errors,
            importedStudentCodes
        );
    }

    public byte[] GenerateExcelTemplate()
    {
        using var workbook = new XLWorkbook();

        // 1. Sheet: Students
        var wsStudents = workbook.Worksheets.Add("Students");
        wsStudents.Cell(1, 1).Value = "StudentCode";
        wsStudents.Cell(1, 2).Value = "FullName";
        wsStudents.Cell(1, 3).Value = "Email";
        wsStudents.Cell(1, 4).Value = "ClassCode";
        wsStudents.Cell(1, 5).Value = "Department";
        wsStudents.Cell(1, 6).Value = "EnrollmentYear";

        wsStudents.Cell(2, 1).Value = "SV2024001";
        wsStudents.Cell(2, 2).Value = "Trần Thị Mai Anh";
        wsStudents.Cell(2, 3).Value = "maianh.tran@student.ictu.edu.vn";
        wsStudents.Cell(2, 4).Value = "K23-CNTT01";
        wsStudents.Cell(2, 5).Value = "Khoa Công nghệ thông tin";
        wsStudents.Cell(2, 6).Value = 2023;

        FormatHeader(wsStudents, 6);

        // 2. Sheet: Courses
        var wsCourses = workbook.Worksheets.Add("Courses");
        wsCourses.Cell(1, 1).Value = "CourseCode";
        wsCourses.Cell(1, 2).Value = "CourseName";
        wsCourses.Cell(1, 3).Value = "Credits";
        wsCourses.Cell(1, 4).Value = "Department";
        wsCourses.Cell(1, 5).Value = "Semester";

        var coursesSample = new[]
        {
            ("IT3100", "Lập trình Web nâng cao", 3, "Khoa CNTT", "2024-2"),
            ("IT2020", "Cơ sở dữ liệu nâng cao", 3, "Khoa CNTT", "2024-2"),
            ("IT3150", "Trí tuệ nhân tạo", 3, "Khoa CNTT", "2024-2"),
            ("EN2100", "Tiếng Anh chuyên ngành IT", 2, "Khoa Ngoại ngữ", "2024-2"),
            ("IT4200", "Kiến trúc máy tính & HĐH", 3, "Khoa CNTT", "2024-2")
        };

        for (int i = 0; i < coursesSample.Length; i++)
        {
            wsCourses.Cell(i + 2, 1).Value = coursesSample[i].Item1;
            wsCourses.Cell(i + 2, 2).Value = coursesSample[i].Item2;
            wsCourses.Cell(i + 2, 3).Value = coursesSample[i].Item3;
            wsCourses.Cell(i + 2, 4).Value = coursesSample[i].Item4;
            wsCourses.Cell(i + 2, 5).Value = coursesSample[i].Item5;
        }
        FormatHeader(wsCourses, 5);

        // 3. Sheet: Enrollments
        var wsEnrollments = workbook.Worksheets.Add("Enrollments");
        wsEnrollments.Cell(1, 1).Value = "StudentCode";
        wsEnrollments.Cell(1, 2).Value = "CourseCode";
        wsEnrollments.Cell(1, 3).Value = "Semester";
        wsEnrollments.Cell(1, 4).Value = "AcademicYear";

        for (int i = 0; i < coursesSample.Length; i++)
        {
            wsEnrollments.Cell(i + 2, 1).Value = "SV2024001";
            wsEnrollments.Cell(i + 2, 2).Value = coursesSample[i].Item1;
            wsEnrollments.Cell(i + 2, 3).Value = "2";
            wsEnrollments.Cell(i + 2, 4).Value = "2024-2025";
        }
        FormatHeader(wsEnrollments, 4);

        // 4. Sheet: Assignments
        var wsAssignments = workbook.Worksheets.Add("Assignments");
        wsAssignments.Cell(1, 1).Value = "AssignmentCode";
        wsAssignments.Cell(1, 2).Value = "CourseCode";
        wsAssignments.Cell(1, 3).Value = "Title";
        wsAssignments.Cell(1, 4).Value = "DueDate";
        wsAssignments.Cell(1, 5).Value = "WeightPercent";

        var assignmentsSample = new[]
        {
            ("WEB_LAB1", "IT3100", "Bài thực hành React Component & Hook", "2026-11-28 23:59:00", 20),
            ("DB_LAB1", "IT2020", "Bài tập thiết kế ERD & Chuẩn hóa CSDL BCNF", "2026-11-30 23:59:00", 20),
            ("AI_LAB1", "IT3150", "Bài tập về mô hình gợi ý tuần tự", "2026-12-05 23:59:00", 25)
        };

        for (int i = 0; i < assignmentsSample.Length; i++)
        {
            wsAssignments.Cell(i + 2, 1).Value = assignmentsSample[i].Item1;
            wsAssignments.Cell(i + 2, 2).Value = assignmentsSample[i].Item2;
            wsAssignments.Cell(i + 2, 3).Value = assignmentsSample[i].Item3;
            wsAssignments.Cell(i + 2, 4).Value = assignmentsSample[i].Item4;
            wsAssignments.Cell(i + 2, 5).Value = assignmentsSample[i].Item5;
        }
        FormatHeader(wsAssignments, 5);

        // 5. Sheet: Grades
        var wsGrades = workbook.Worksheets.Add("Grades");
        wsGrades.Cell(1, 1).Value = "StudentCode";
        wsGrades.Cell(1, 2).Value = "CourseCode";
        wsGrades.Cell(1, 3).Value = "AssignmentCode";
        wsGrades.Cell(1, 4).Value = "AssignmentScore";
        wsGrades.Cell(1, 5).Value = "ExamScore";
        wsGrades.Cell(1, 6).Value = "FinalScore";

        var gradesSample = new[]
        {
            ("SV2024001", "IT3100", "WEB_LAB1", 9.0, 8.6, 8.8),
            ("SV2024001", "IT2020", "DB_LAB1", 8.5, 8.0, 8.2),
            ("SV2024001", "IT3150", "AI_LAB1", 8.8, 8.3, 8.5),
            ("SV2024001", "EN2100", "", 8.0, 8.0, 8.0),
            ("SV2024001", "IT4200", "", 8.0, 7.6, 7.8)
        };

        for (int i = 0; i < gradesSample.Length; i++)
        {
            wsGrades.Cell(i + 2, 1).Value = gradesSample[i].Item1;
            wsGrades.Cell(i + 2, 2).Value = gradesSample[i].Item2;
            wsGrades.Cell(i + 2, 3).Value = gradesSample[i].Item3;
            wsGrades.Cell(i + 2, 4).Value = gradesSample[i].Item4;
            wsGrades.Cell(i + 2, 5).Value = gradesSample[i].Item5;
            wsGrades.Cell(i + 2, 6).Value = gradesSample[i].Item6;
        }
        FormatHeader(wsGrades, 6);

        // 6. Sheet: Schedules
        var wsSchedules = workbook.Worksheets.Add("Schedules");
        wsSchedules.Cell(1, 1).Value = "CourseCode";
        wsSchedules.Cell(1, 2).Value = "DayOfWeek";
        wsSchedules.Cell(1, 3).Value = "StartTime";
        wsSchedules.Cell(1, 4).Value = "EndTime";
        wsSchedules.Cell(1, 5).Value = "Room";

        var schedulesSample = new[]
        {
            ("IT3100", "Thứ 2", "08:00", "10:00", "P.A301"),
            ("IT2020", "Thứ 3", "10:00", "12:00", "P.B203"),
            ("IT3150", "Thứ 4", "14:00", "16:00", "P.C102"),
            ("EN2100", "Thứ 5", "08:00", "10:00", "P.A105"),
            ("IT4200", "Thứ 6", "08:00", "10:00", "P.A205")
        };

        for (int i = 0; i < schedulesSample.Length; i++)
        {
            wsSchedules.Cell(i + 2, 1).Value = schedulesSample[i].Item1;
            wsSchedules.Cell(i + 2, 2).Value = schedulesSample[i].Item2;
            wsSchedules.Cell(i + 2, 3).Value = schedulesSample[i].Item3;
            wsSchedules.Cell(i + 2, 4).Value = schedulesSample[i].Item4;
            wsSchedules.Cell(i + 2, 5).Value = schedulesSample[i].Item5;
        }
        FormatHeader(wsSchedules, 5);

        using var ms = new MemoryStream();
        workbook.SaveAs(ms);
        return ms.ToArray();
    }

    private static void FormatHeader(IXLWorksheet ws, int cols)
    {
        for (int c = 1; c <= cols; c++)
        {
            var cell = ws.Cell(1, c);
            cell.Style.Font.Bold = true;
            cell.Style.Font.FontColor = XLColor.White;
            cell.Style.Fill.BackgroundColor = XLColor.FromHtml("#0284c7");
            cell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
        }
        ws.Columns(1, cols).AdjustToContents();
    }

    private record StudentRow(string StudentCode, string FullName, string Email, string ClassCode, string Department, int EnrollmentYear);
    private record CourseRow(string CourseCode, string CourseName, int Credits, string Department, string Semester);
    private record EnrollmentRow(string StudentCode, string CourseCode, string Semester, string AcademicYear);
    private record AssignmentRow(string AssignmentCode, string CourseCode, string Title, DateTimeOffset DueDate, double WeightPercent);
    private record GradeRow(string StudentCode, string CourseCode, string AssignmentCode, double? AssignmentScore, double? ExamScore, double? FinalScore);
    private record ScheduleRow(string CourseCode, string DayOfWeek, string StartTime, string EndTime, string Room);

    private static List<StudentRow> ParseStudentsSheet(IXLWorksheet ws, List<ImportErrorDto> errors)
    {
        var result = new List<StudentRow>();
        int row = 2;
        while (!ws.Cell(row, 1).IsEmpty())
        {
            var studentCode = ws.Cell(row, 1).GetString().Trim();
            var fullName = ws.Cell(row, 2).GetString().Trim();
            var email = ws.Cell(row, 3).GetString().Trim();
            var classCode = ws.Cell(row, 4).GetString().Trim();
            var department = ws.Cell(row, 5).GetString().Trim();
            var yearStr = ws.Cell(row, 6).GetString().Trim();

            if (string.IsNullOrWhiteSpace(studentCode))
                errors.Add(new ImportErrorDto("Students", row, "StudentCode", "Mã sinh viên không được để trống."));
            if (string.IsNullOrWhiteSpace(fullName))
                errors.Add(new ImportErrorDto("Students", row, "FullName", "Họ và tên không được để trống."));
            if (string.IsNullOrWhiteSpace(classCode))
                errors.Add(new ImportErrorDto("Students", row, "ClassCode", "Mã lớp không được để trống."));

            if (result.Any(s => s.StudentCode.Equals(studentCode, StringComparison.OrdinalIgnoreCase)))
                errors.Add(new ImportErrorDto("Students", row, "StudentCode", $"Mã sinh viên '{studentCode}' bị trùng lặp trong file.", studentCode));

            int year = 2024;
            if (!string.IsNullOrWhiteSpace(yearStr) && !int.TryParse(yearStr, out year))
                errors.Add(new ImportErrorDto("Students", row, "EnrollmentYear", "Khóa tuyển sinh phải là số nguyên (ví dụ: 2023, 2024).", yearStr));

            result.Add(new StudentRow(studentCode, fullName, email, classCode, string.IsNullOrWhiteSpace(department) ? "Khoa Công nghệ thông tin" : department, year));
            row++;
        }
        return result;
    }

    private static List<CourseRow> ParseCoursesSheet(IXLWorksheet? ws, List<ImportErrorDto> errors)
    {
        var result = new List<CourseRow>();
        if (ws == null) return result;

        int row = 2;
        while (!ws.Cell(row, 1).IsEmpty())
        {
            var code = ws.Cell(row, 1).GetString().Trim();
            var name = ws.Cell(row, 2).GetString().Trim();
            var credStr = ws.Cell(row, 3).GetString().Trim();
            var dept = ws.Cell(row, 4).GetString().Trim();
            var sem = ws.Cell(row, 5).GetString().Trim();

            if (string.IsNullOrWhiteSpace(code))
                errors.Add(new ImportErrorDto("Courses", row, "CourseCode", "Mã môn học không được để trống."));
            if (string.IsNullOrWhiteSpace(name))
                errors.Add(new ImportErrorDto("Courses", row, "CourseName", "Tên môn học không được để trống."));

            int credits = 3;
            if (!string.IsNullOrWhiteSpace(credStr) && (!int.TryParse(credStr, out credits) || credits < 1 || credits > 10))
                errors.Add(new ImportErrorDto("Courses", row, "Credits", "Số tín chỉ phải từ 1 đến 10.", credStr));

            if (result.Any(c => c.CourseCode.Equals(code, StringComparison.OrdinalIgnoreCase)))
                errors.Add(new ImportErrorDto("Courses", row, "CourseCode", $"Mã môn học '{code}' bị trùng lặp.", code));

            result.Add(new CourseRow(code, name, credits, dept, sem));
            row++;
        }
        return result;
    }

    private static List<EnrollmentRow> ParseEnrollmentsSheet(IXLWorksheet? ws, List<StudentRow> students, List<CourseRow> courses, List<ImportErrorDto> errors)
    {
        var result = new List<EnrollmentRow>();
        if (ws == null) return result;

        int row = 2;
        while (!ws.Cell(row, 1).IsEmpty())
        {
            var sCode = ws.Cell(row, 1).GetString().Trim();
            var cCode = ws.Cell(row, 2).GetString().Trim();
            var sem = ws.Cell(row, 3).GetString().Trim();
            var year = ws.Cell(row, 4).GetString().Trim();

            if (!students.Any(s => s.StudentCode.Equals(sCode, StringComparison.OrdinalIgnoreCase)))
                errors.Add(new ImportErrorDto("Enrollments", row, "StudentCode", $"Mã sinh viên '{sCode}' chưa được khai báo ở Sheet 'Students'.", sCode));

            if (!courses.Any(c => c.CourseCode.Equals(cCode, StringComparison.OrdinalIgnoreCase)))
                errors.Add(new ImportErrorDto("Enrollments", row, "CourseCode", $"Mã môn học '{cCode}' chưa được khai báo ở Sheet 'Courses'.", cCode));

            result.Add(new EnrollmentRow(sCode, cCode, sem, year));
            row++;
        }
        return result;
    }

    private static List<AssignmentRow> ParseAssignmentsSheet(IXLWorksheet? ws, List<CourseRow> courses, List<ImportErrorDto> errors)
    {
        var result = new List<AssignmentRow>();
        if (ws == null) return result;

        int row = 2;
        while (!ws.Cell(row, 1).IsEmpty() || !ws.Cell(row, 2).IsEmpty())
        {
            var aCode = ws.Cell(row, 1).GetString().Trim();
            var cCode = ws.Cell(row, 2).GetString().Trim();
            var title = ws.Cell(row, 3).GetString().Trim();
            var dueStr = ws.Cell(row, 4).GetString().Trim();
            var weightStr = ws.Cell(row, 5).GetString().Trim();

            if (!courses.Any(c => c.CourseCode.Equals(cCode, StringComparison.OrdinalIgnoreCase)))
                errors.Add(new ImportErrorDto("Assignments", row, "CourseCode", $"Mã môn học '{cCode}' không tồn tại.", cCode));

            if (string.IsNullOrWhiteSpace(title))
                errors.Add(new ImportErrorDto("Assignments", row, "Title", "Tiêu đề bài tập không được để trống."));

            DateTimeOffset dueDate = DateTimeOffset.UtcNow.AddDays(7);
            if (!string.IsNullOrWhiteSpace(dueStr) && !DateTimeOffset.TryParse(dueStr, CultureInfo.InvariantCulture, DateTimeStyles.None, out dueDate))
            {
                if (!DateTime.TryParse(dueStr, out var dt))
                    errors.Add(new ImportErrorDto("Assignments", row, "DueDate", "Định dạng ngày hạn nộp không hợp lệ (YYYY-MM-DD HH:mm).", dueStr));
                else
                    dueDate = new DateTimeOffset(dt, TimeSpan.FromHours(7));
            }

            double weight = 20.0;
            if (!string.IsNullOrWhiteSpace(weightStr) && (!double.TryParse(weightStr, NumberStyles.Any, CultureInfo.InvariantCulture, out weight) || weight < 0 || weight > 100))
                errors.Add(new ImportErrorDto("Assignments", row, "WeightPercent", "Tỷ trọng % điểm bài tập phải từ 0 đến 100.", weightStr));

            result.Add(new AssignmentRow(aCode, cCode, title, dueDate, weight));
            row++;
        }
        return result;
    }

    private static List<GradeRow> ParseGradesSheet(IXLWorksheet? ws, List<StudentRow> students, List<CourseRow> courses, List<EnrollmentRow> enrollments, List<ImportErrorDto> errors)
    {
        var result = new List<GradeRow>();
        if (ws == null) return result;

        int row = 2;
        while (!ws.Cell(row, 1).IsEmpty())
        {
            var sCode = ws.Cell(row, 1).GetString().Trim();
            var cCode = ws.Cell(row, 2).GetString().Trim();
            var aCode = ws.Cell(row, 3).GetString().Trim();
            var aScoreStr = ws.Cell(row, 4).GetString().Trim();
            var eScoreStr = ws.Cell(row, 5).GetString().Trim();
            var fScoreStr = ws.Cell(row, 6).GetString().Trim();

            if (!students.Any(s => s.StudentCode.Equals(sCode, StringComparison.OrdinalIgnoreCase)))
                errors.Add(new ImportErrorDto("Grades", row, "StudentCode", $"Mã sinh viên '{sCode}' không tồn tại.", sCode));

            if (!courses.Any(c => c.CourseCode.Equals(cCode, StringComparison.OrdinalIgnoreCase)))
                errors.Add(new ImportErrorDto("Grades", row, "CourseCode", $"Mã môn học '{cCode}' không tồn tại.", cCode));

            // Validate enrollment exists
            if (enrollments.Any() && !enrollments.Any(e => e.StudentCode.Equals(sCode, StringComparison.OrdinalIgnoreCase) && e.CourseCode.Equals(cCode, StringComparison.OrdinalIgnoreCase)))
            {
                errors.Add(new ImportErrorDto("Grades", row, "CourseCode", $"Sinh viên '{sCode}' chưa đăng ký học phần môn '{cCode}'.", cCode));
            }

            double? aScore = ParseScore(aScoreStr, "AssignmentScore", row, errors);
            double? eScore = ParseScore(eScoreStr, "ExamScore", row, errors);
            double? fScore = ParseScore(fScoreStr, "FinalScore", row, errors);

            result.Add(new GradeRow(sCode, cCode, aCode, aScore, eScore, fScore));
            row++;
        }
        return result;
    }

    private static List<ScheduleRow> ParseSchedulesSheet(IXLWorksheet? ws, List<CourseRow> courses, List<ImportErrorDto> errors)
    {
        var result = new List<ScheduleRow>();
        if (ws == null) return result;

        int row = 2;
        while (!ws.Cell(row, 1).IsEmpty())
        {
            var cCode = ws.Cell(row, 1).GetString().Trim();
            var day = ws.Cell(row, 2).GetString().Trim();
            var start = ws.Cell(row, 3).GetString().Trim();
            var end = ws.Cell(row, 4).GetString().Trim();
            var room = ws.Cell(row, 5).GetString().Trim();

            if (!courses.Any(c => c.CourseCode.Equals(cCode, StringComparison.OrdinalIgnoreCase)))
                errors.Add(new ImportErrorDto("Schedules", row, "CourseCode", $"Mã môn học '{cCode}' không tồn tại.", cCode));

            result.Add(new ScheduleRow(cCode, day, start, end, room));
            row++;
        }
        return result;
    }

    private static double? ParseScore(string val, string col, int row, List<ImportErrorDto> errors)
    {
        if (string.IsNullOrWhiteSpace(val)) return null;
        if (!double.TryParse(val, NumberStyles.Any, CultureInfo.InvariantCulture, out var score) &&
            !double.TryParse(val, NumberStyles.Any, new CultureInfo("vi-VN"), out score))
        {
            errors.Add(new ImportErrorDto("Grades", row, col, $"Điểm số '{val}' không đúng định dạng số.", val));
            return null;
        }

        if (score < 0.0 || score > 10.0)
        {
            errors.Add(new ImportErrorDto("Grades", row, col, $"Điểm '{score}' nằm ngoài thang điểm hợp lệ [0.0 - 10.0].", val));
            return null;
        }
        return score;
    }

    private static string ComputeLetterGrade(double score)
    {
        return score switch
        {
            >= 8.5 => "A",
            >= 8.0 => "B+",
            >= 7.0 => "B",
            >= 6.5 => "C+",
            >= 5.5 => "C",
            >= 5.0 => "D+",
            >= 4.0 => "D",
            _ => "F"
        };
    }
}

