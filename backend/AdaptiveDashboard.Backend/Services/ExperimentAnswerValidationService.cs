using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using AdaptiveDashboard.Backend.Data;
using AdaptiveDashboard.Backend.Entities;
using AdaptiveDashboard.Backend.Models;
using Microsoft.EntityFrameworkCore;

namespace AdaptiveDashboard.Backend.Services;

/// <summary>
/// Phase 4.2B (Batch D / DEC-03): Server-side objective task answer validation service.
/// - Supports MULTIPLE_CHOICE, NUMERIC_EXACT, NUMERIC_TOLERANCE, TEXT_NORMALIZED.
/// - Supports Hybrid Ground-Truth Evaluation: live RBAC-scoped LINQ evaluators matching DashboardController
///   plus static CorrectAnswer fallback, AND M1 condition-specific equivalent variants (ConditionVariantsJson).
/// - NEVER exposes CorrectAnswer, ValidationEvaluatorKey, or ExpectedAnswerSnapshot to clients.
/// </summary>
public static class ExperimentAnswerValidationService
{
    public sealed record AnswerOptionDto(string Value, string Label);

    public sealed record ConditionVariantSpec(
        string? Instruction = null,
        string? AnswerValidationType = null,
        string? ValidationEvaluatorKey = null,
        string? Param = null,
        double? AnswerTolerance = null,
        List<AnswerOptionDto>? Options = null);

    public sealed record ResolvedTaskPresentation(
        string Instruction,
        string AnswerValidationType,
        IReadOnlyList<AnswerOptionDto> AnswerOptions);

    public sealed record AnswerEvaluationOutcome(
        bool IsSuccessful,
        string NormalizedSubmittedAnswer,
        string ExpectedAnswerSnapshot);

    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNameCaseInsensitive = true
    };

    /// <summary>
    /// Resolves the safe client-facing presentation (Instruction, AnswerValidationType, AnswerOptions)
    /// for a given condition (M1 anti-memorization variants). NEVER returns CorrectAnswer or evaluator keys.
    /// </summary>
    public static ResolvedTaskPresentation ResolvePresentationForCondition(
        ExperimentTask task,
        string? condition)
    {
        var variant = TryGetVariantSpec(task.ConditionVariantsJson, condition);

        string instruction = !string.IsNullOrWhiteSpace(variant?.Instruction)
            ? variant!.Instruction!
            : task.Instruction;

        string validationType = !string.IsNullOrWhiteSpace(variant?.AnswerValidationType)
            ? variant!.AnswerValidationType!.Trim().ToUpperInvariant()
            : task.AnswerValidationType;

        IReadOnlyList<AnswerOptionDto> options = variant?.Options is { Count: > 0 }
            ? variant.Options
            : ParseOptions(task.AnswerOptionsJson);

        return new ResolvedTaskPresentation(instruction, validationType, options);
    }

    public static IReadOnlyList<AnswerOptionDto> ParseOptions(string? optionsJson)
    {
        if (string.IsNullOrWhiteSpace(optionsJson))
        {
            return Array.Empty<AnswerOptionDto>();
        }

        try
        {
            return JsonSerializer.Deserialize<List<AnswerOptionDto>>(optionsJson, JsonOpts)
                ?? (IReadOnlyList<AnswerOptionDto>)Array.Empty<AnswerOptionDto>();
        }
        catch (JsonException)
        {
            return Array.Empty<AnswerOptionDto>();
        }
    }

    public static ConditionVariantSpec? TryGetVariantSpec(string? variantsJson, string? condition)
    {
        if (string.IsNullOrWhiteSpace(variantsJson) || string.IsNullOrWhiteSpace(condition))
        {
            return null;
        }

        try
        {
            var dict = JsonSerializer.Deserialize<Dictionary<string, ConditionVariantSpec>>(variantsJson, JsonOpts);
            if (dict == null) return null;

            var normCond = condition.Trim().ToUpperInvariant();
            foreach (var kv in dict)
            {
                if (string.Equals(kv.Key.Trim(), normCond, StringComparison.OrdinalIgnoreCase))
                {
                    return kv.Value;
                }
            }
        }
        catch (JsonException)
        {
            return null;
        }

        return null;
    }

    public static string StripVietnameseDiacritics(string input)
    {
        if (string.IsNullOrWhiteSpace(input)) return string.Empty;
        var normalized = input.Replace('đ', 'd').Replace('Đ', 'D').Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(normalized.Length);
        foreach (char ch in normalized)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark)
            {
                sb.Append(ch);
            }
        }
        return sb.ToString().Normalize(NormalizationForm.FormC);
    }

    public static string NormalizeCodeAnswer(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return string.Empty;
        var clean = StripVietnameseDiacritics(raw.Trim()).ToUpperInvariant();
        // Extract code before " - " if label was submitted (e.g. "IT003 - Mang may tinh" -> "IT003")
        int dashIdx = clean.IndexOf(" - ", StringComparison.Ordinal);
        if (dashIdx > 0)
        {
            clean = clean[..dashIdx].Trim();
        }
        // Strip bracketed prefix "[IT004] ..." -> "IT004"
        var bracketMatch = Regex.Match(clean, @"^\[([A-Z0-9_]+)\]");
        if (bracketMatch.Success)
        {
            return bracketMatch.Groups[1].Value;
        }
        // Normalize spaces and hyphens for class/course codes (e.g. "KTPM K23A" -> "KTPMK23A")
        return Regex.Replace(clean, @"[\s\-]+", "");
    }

    public static string NormalizeRoomAnswer(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return string.Empty;
        var clean = StripVietnameseDiacritics(raw.Trim()).ToUpperInvariant();
        clean = Regex.Replace(clean, @"\b(PHONG|LAB|THUC HANH|LOP)\b", " ");
        clean = Regex.Replace(clean, @"[^A-Z0-9]", "");
        return clean;
    }

    public static bool TryParseNumericAnswer(string? raw, out double value)
    {
        value = 0;
        if (string.IsNullOrWhiteSpace(raw)) return false;

        var clean = StripVietnameseDiacritics(raw.Trim()).ToUpperInvariant();
        // Remove trailing denominators like "/4.0", "/4", "/10", "/100"
        clean = Regex.Replace(clean, @"/\s*(4\.0|4|10\.0|10|100)\b", "");
        // Remove common units
        clean = Regex.Replace(clean, @"(SINH\s*VIEN|HOC\s*PHAN|TIN\s*CHI|NGUOI|DIEM|BAI\s*TAP|LOP|SV|TC|EM|%)", "");
        clean = clean.Trim().Replace(',', '.');
        clean = Regex.Replace(clean, @"\s+", "");

        return double.TryParse(clean, NumberStyles.Float, CultureInfo.InvariantCulture, out value);
    }

    /// <summary>
    /// Pure evaluation helper (unit-testable without DB) matching submittedAnswer against a set of expected answers.
    /// </summary>
    public static AnswerEvaluationOutcome MatchSubmittedAgainstExpected(
        string validationType,
        string? submittedAnswer,
        IReadOnlyList<string> expectedAnswers,
        double? tolerance = null)
    {
        var normType = (validationType ?? TaskAnswerValidationTypes.None).Trim().ToUpperInvariant();
        string rawSub = (submittedAnswer ?? string.Empty).Trim();
        string snapshot = expectedAnswers.Count > 0 ? string.Join("|", expectedAnswers) : string.Empty;

        if (expectedAnswers.Count == 0 || string.IsNullOrWhiteSpace(rawSub))
        {
            return new AnswerEvaluationOutcome(false, rawSub, snapshot);
        }

        switch (normType)
        {
            case TaskAnswerValidationTypes.NumericExact:
            {
                if (!TryParseNumericAnswer(rawSub, out var subNum))
                {
                    return new AnswerEvaluationOutcome(false, rawSub, snapshot);
                }

                long subInt = (long)Math.Round(subNum);
                if (Math.Abs(subNum - subInt) > 1e-6)
                {
                    return new AnswerEvaluationOutcome(false, subNum.ToString(CultureInfo.InvariantCulture), snapshot);
                }

                bool matched = expectedAnswers.Any(exp =>
                    TryParseNumericAnswer(exp, out var expNum) && Math.Abs(subInt - expNum) < 1e-6);

                return new AnswerEvaluationOutcome(matched, subInt.ToString(CultureInfo.InvariantCulture), snapshot);
            }

            case TaskAnswerValidationTypes.NumericTolerance:
            {
                if (!TryParseNumericAnswer(rawSub, out var subNum))
                {
                    return new AnswerEvaluationOutcome(false, rawSub, snapshot);
                }

                double tol = Math.Max(0.0, tolerance ?? 0.05);
                bool matched = expectedAnswers.Any(exp =>
                    TryParseNumericAnswer(exp, out var expNum) && Math.Abs(subNum - expNum) <= tol + 1e-9);

                return new AnswerEvaluationOutcome(matched, subNum.ToString("0.##", CultureInfo.InvariantCulture), snapshot);
            }

            case TaskAnswerValidationTypes.TextNormalized:
            {
                string normSub = NormalizeRoomAnswer(rawSub);
                bool matched = expectedAnswers.Any(exp =>
                    string.Equals(normSub, NormalizeRoomAnswer(exp), StringComparison.OrdinalIgnoreCase));
                return new AnswerEvaluationOutcome(matched, normSub, snapshot);
            }

            case TaskAnswerValidationTypes.MultipleChoice:
            default:
            {
                string normSub = NormalizeCodeAnswer(rawSub);
                bool matched = expectedAnswers.Any(exp =>
                    string.Equals(normSub, NormalizeCodeAnswer(exp), StringComparison.OrdinalIgnoreCase));
                return new AnswerEvaluationOutcome(matched, normSub, snapshot);
            }
        }
    }

    /// <summary>
    /// Full server-side evaluation: resolves M1 condition variant, executes RBAC-scoped dynamic evaluator
    /// (falling back to task.CorrectAnswer), and grades submittedAnswer objectively.
    /// </summary>
    public static async Task<AnswerEvaluationOutcome> EvaluateAsync(
        ApplicationDbContext db,
        ExperimentTask task,
        Guid userId,
        Guid effectiveRoleId,
        string roleCode,
        string condition,
        string? submittedAnswer,
        CancellationToken ct)
    {
        var variant = TryGetVariantSpec(task.ConditionVariantsJson, condition);
        string validationType = !string.IsNullOrWhiteSpace(variant?.AnswerValidationType)
            ? variant!.AnswerValidationType!.Trim().ToUpperInvariant()
            : task.AnswerValidationType;
        string? evaluatorKey = !string.IsNullOrWhiteSpace(variant?.ValidationEvaluatorKey)
            ? variant!.ValidationEvaluatorKey!.Trim().ToUpperInvariant()
            : task.ValidationEvaluatorKey?.Trim().ToUpperInvariant();
        string? param = variant?.Param?.Trim();
        double? tolerance = variant?.AnswerTolerance ?? task.AnswerTolerance;

        List<string> expectedAnswers = new();

        if (!string.IsNullOrWhiteSpace(evaluatorKey))
        {
            expectedAnswers = await ComputeDynamicExpectedAnswersAsync(
                db,
                evaluatorKey!,
                param,
                userId,
                roleCode,
                ct);
        }

        if (expectedAnswers.Count == 0 && !string.IsNullOrWhiteSpace(task.CorrectAnswer))
        {
            expectedAnswers.AddRange(
                task.CorrectAnswer
                    .Split('|', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
        }

        return MatchSubmittedAgainstExpected(validationType, submittedAnswer, expectedAnswers, tolerance);
    }

    public static bool IsStudentHighRisk(Student student)
    {
        if (string.Equals(student.AcademicStatus, AcademicStatuses.Warning, StringComparison.OrdinalIgnoreCase) ||
            student.CurrentGpa < 2.0)
        {
            return true;
        }

        return student.Enrollments.Any(e =>
            e.AttendanceRate < 80.0 &&
            ((e.MidtermScore.HasValue && e.MidtermScore.Value < 4.0) ||
             (e.TotalScore.HasValue && e.TotalScore.Value < 4.0)));
    }

    private static async Task<List<string>> ComputeDynamicExpectedAnswersAsync(
        ApplicationDbContext db,
        string key,
        string? param,
        Guid userId,
        string roleCode,
        CancellationToken ct)
    {
        switch (key)
        {
            // --------------------- LEADERSHIP (W01-W04) ---------------------
            case "LEAD_W01_TOTAL_STUDENTS":
            {
                int total = await db.Students.AsNoTracking().CountAsync(ct);
                return [total.ToString(CultureInfo.InvariantCulture)];
            }
            case "LEAD_W01_WARNING_COUNT":
            {
                var students = await db.Students.AsNoTracking().Include(s => s.Enrollments).ToListAsync(ct);
                int count = students.Count(IsStudentHighRisk);
                return [count.ToString(CultureInfo.InvariantCulture)];
            }
            case "LEAD_W01_HONOR_COUNT":
            {
                int count = await db.Students.AsNoTracking()
                    .CountAsync(s => s.AcademicStatus == AcademicStatuses.Honors, ct);
                return [count.ToString(CultureInfo.InvariantCulture)];
            }
            case "LEAD_W01_TOTAL_CLASSES":
            {
                int count = await db.AcademicClasses.AsNoTracking().CountAsync(ct);
                return [count.ToString(CultureInfo.InvariantCulture)];
            }
            case "LEAD_W02_PASS_RATE":
            {
                var graded = await db.Enrollments.AsNoTracking()
                    .Where(e => e.TotalScore.HasValue)
                    .Select(e => new { e.IsPassed, Score = e.TotalScore!.Value })
                    .ToListAsync(ct);
                if (graded.Count == 0) return [];
                double rate = Math.Round(graded.Count(e => e.IsPassed == true || e.Score >= 4.0) * 100.0 / graded.Count, 1);
                return [rate.ToString("0.0", CultureInfo.InvariantCulture)];
            }
            case "LEAD_W02_AVG_GPA10":
            {
                var students = await db.Students.AsNoTracking().Include(s => s.Enrollments).ToListAsync(ct);
                var gpas = students
                    .Select(s => s.Enrollments.Where(e => e.TotalScore.HasValue).Select(e => e.TotalScore!.Value).ToList())
                    .Where(scores => scores.Count > 0)
                    .Select(scores => scores.Average())
                    .ToList();
                if (gpas.Count == 0) return [];
                return [Math.Round(gpas.Average(), 2).ToString("0.00", CultureInfo.InvariantCulture)];
            }
            case "LEAD_W02_AVG_GPA4":
            {
                var gpas = await db.Students.AsNoTracking().Select(s => s.CurrentGpa).ToListAsync(ct);
                if (gpas.Count == 0) return [];
                return [Math.Round(gpas.Average(), 2).ToString("0.00", CultureInfo.InvariantCulture)];
            }
            case "LEAD_W03_LOWEST_AVG_COURSE":
            case "LEAD_W03_HIGHEST_AVG_COURSE":
            {
                var stats = await db.Courses.AsNoTracking()
                    .Include(c => c.Enrollments)
                    .Where(c => c.Enrollments.Any(e => e.TotalScore.HasValue))
                    .Select(c => new
                    {
                        c.CourseCode,
                        Avg = c.Enrollments.Where(e => e.TotalScore.HasValue).Average(e => e.TotalScore!.Value)
                    })
                    .ToListAsync(ct);
                if (stats.Count == 0) return [];
                double target = key == "LEAD_W03_LOWEST_AVG_COURSE" ? stats.Min(x => x.Avg) : stats.Max(x => x.Avg);
                return stats.Where(x => Math.Abs(x.Avg - target) < 0.005).Select(x => x.CourseCode).ToList();
            }
            case "LEAD_W04_HIGHEST_GPA_CLASS":
            case "LEAD_W04_LOWEST_GPA_CLASS":
            {
                var classes = await db.AcademicClasses.AsNoTracking()
                    .Include(c => c.Students)
                    .Where(c => c.Students.Count > 0)
                    .Select(c => new
                    {
                        c.ClassCode,
                        AvgGpa = c.Students.Average(s => s.CurrentGpa)
                    })
                    .ToListAsync(ct);
                if (classes.Count == 0) return [];
                double target = key == "LEAD_W04_HIGHEST_GPA_CLASS" ? classes.Max(x => x.AvgGpa) : classes.Min(x => x.AvgGpa);
                return classes.Where(x => Math.Abs(x.AvgGpa - target) < 0.005).Select(x => x.ClassCode).ToList();
            }
            case "LEAD_W04_LARGEST_CLASS":
            {
                var classes = await db.AcademicClasses.AsNoTracking()
                    .Include(c => c.Students)
                    .Where(c => c.Students.Count > 0)
                    .Select(c => new { c.ClassCode, Count = c.Students.Count })
                    .ToListAsync(ct);
                if (classes.Count == 0) return [];
                int maxCnt = classes.Max(x => x.Count);
                return classes.Where(x => x.Count == maxCnt).Select(x => x.ClassCode).ToList();
            }

            // --------------------- LECTURER (W05-W08) ---------------------
            case "LEC_W06_LOWEST_SUBMISSION_COURSE":
            case "LEC_W06_HIGHEST_SUBMISSION_COURSE":
            {
                var coursesQuery = db.Courses.AsNoTracking()
                    .Include(c => c.Enrollments)
                    .Include(c => c.Assignments).ThenInclude(a => a.Grades)
                    .AsQueryable();

                if (roleCode == RoleCodes.Lecturer)
                {
                    coursesQuery = coursesQuery.Where(c =>
                        c.LecturerUserId == userId ||
                        c.Enrollments.Any(e => e.Student.AcademicClass.AdvisorUserId == userId));
                }

                var courses = await coursesQuery.ToListAsync(ct);
                var rates = courses
                    .Where(c => c.Enrollments.Count > 0 && c.Assignments.Any(a => a.Grades.Count > 0))
                    .Select(c =>
                    {
                        var allG = c.Assignments.SelectMany(a => a.Grades).ToList();
                        double rate = allG.Count > 0
                            ? allG.Count(g => g.Status == GradeSubmissionStatuses.Graded) * 100.0 / allG.Count
                            : 100.0;
                        return new { c.CourseCode, Rate = rate };
                    })
                    .ToList();

                if (rates.Count == 0) return [];
                double target = key == "LEC_W06_LOWEST_SUBMISSION_COURSE" ? rates.Min(x => x.Rate) : rates.Max(x => x.Rate);
                return rates.Where(x => Math.Abs(x.Rate - target) < 0.05).Select(x => x.CourseCode).ToList();
            }
            case "LEC_W07_LOWEST_SCORE_COURSE":
            case "LEC_W07_HIGHEST_SCORE_COURSE":
            {
                var enrQuery = db.Enrollments.AsNoTracking()
                    .Include(e => e.Course)
                    .Include(e => e.Student).ThenInclude(s => s.AcademicClass)
                    .Where(e => e.TotalScore.HasValue);

                if (roleCode == RoleCodes.Lecturer)
                {
                    enrQuery = enrQuery.Where(e =>
                        e.Course.LecturerUserId == userId ||
                        e.Student.AcademicClass.AdvisorUserId == userId);
                }

                var grouped = (await enrQuery.ToListAsync(ct))
                    .GroupBy(e => e.Course.CourseCode)
                    .Select(g => new { CourseCode = g.Key, Avg = g.Average(x => x.TotalScore!.Value) })
                    .ToList();

                if (grouped.Count == 0) return [];
                double target = key == "LEC_W07_LOWEST_SCORE_COURSE" ? grouped.Min(x => x.Avg) : grouped.Max(x => x.Avg);
                return grouped.Where(x => Math.Abs(x.Avg - target) < 0.005).Select(x => x.CourseCode).ToList();
            }
            case "LEC_W08_AT_RISK_COUNT":
            case "LEC_W08_FOLLOWUP_COUNT":
            {
                var stQuery = db.Students.AsNoTracking()
                    .Include(s => s.AcademicClass)
                    .Include(s => s.Enrollments).ThenInclude(e => e.Course)
                    .AsQueryable();

                if (roleCode == RoleCodes.Lecturer)
                {
                    stQuery = stQuery.Where(s =>
                        s.AcademicClass.AdvisorUserId == userId ||
                        s.Enrollments.Any(e => e.Course.LecturerUserId == userId));
                }

                var students = await stQuery.ToListAsync(ct);
                if (key == "LEC_W08_AT_RISK_COUNT")
                {
                    return [students.Count(IsStudentHighRisk).ToString(CultureInfo.InvariantCulture)];
                }

                int followUp = students.Count(s =>
                {
                    var scores = s.Enrollments.Where(e => e.TotalScore.HasValue).Select(e => e.TotalScore!.Value).ToList();
                    double gpa10 = scores.Count > 0 ? scores.Average() : 0.0;
                    double? minScore = scores.Count > 0 ? scores.Min() : null;
                    return IsStudentHighRisk(s) || gpa10 < 7.0 || (minScore.HasValue && minScore.Value <= 6.0);
                });
                return [followUp.ToString(CultureInfo.InvariantCulture)];
            }
            case "LEC_W05_NEAREST_PENDING_ASSIGNMENT":
            case "LEC_W05_LATEST_PENDING_ASSIGNMENT":
            {
                var asgQuery = db.Assignments.AsNoTracking()
                    .Include(a => a.Course)
                    .Include(a => a.Grades)
                    .AsQueryable();

                if (roleCode == RoleCodes.Lecturer)
                {
                    asgQuery = asgQuery.Where(a => a.Course.LecturerUserId == userId);
                }

                var pending = (await asgQuery.ToListAsync(ct))
                    .Where(a => a.Grades.Any(g => g.Status != GradeSubmissionStatuses.Graded))
                    .OrderBy(a => a.DueDate)
                    .ThenBy(a => a.Course.CourseCode)
                    .ToList();

                if (pending.Count == 0) return [];
                var picked = key == "LEC_W05_NEAREST_PENDING_ASSIGNMENT" ? pending.First() : pending.Last();
                return [picked.Course.CourseCode];
            }

            // --------------------- STUDENT (W10-W13) ---------------------
            case "STU_W10_HIGHEST_SCORE_COURSE":
            case "STU_W10_LOWEST_SCORE_COURSE":
            {
                var enrs = await db.Enrollments.AsNoTracking()
                    .Include(e => e.Course)
                    .Include(e => e.Student)
                    .Where(e => e.Student.UserId == userId && e.TotalScore.HasValue)
                    .ToListAsync(ct);
                if (enrs.Count == 0) return [];
                double target = key == "STU_W10_HIGHEST_SCORE_COURSE"
                    ? enrs.Max(e => e.TotalScore!.Value)
                    : enrs.Min(e => e.TotalScore!.Value);
                return enrs.Where(e => Math.Abs(e.TotalScore!.Value - target) < 0.005)
                    .Select(e => e.Course.CourseCode)
                    .ToList();
            }
            case "STU_W10_COURSE_SCORE":
            {
                if (string.IsNullOrWhiteSpace(param)) return [];
                var enr = await db.Enrollments.AsNoTracking()
                    .Include(e => e.Course)
                    .Include(e => e.Student)
                    .FirstOrDefaultAsync(e => e.Student.UserId == userId && e.Course.CourseCode == param && e.TotalScore.HasValue, ct);
                return enr?.TotalScore != null
                    ? [enr.TotalScore.Value.ToString("0.0", CultureInfo.InvariantCulture)]
                    : [];
            }
            case "STU_W11_NEAREST_PENDING_ASSIGNMENT":
            case "STU_W11_LATEST_PENDING_ASSIGNMENT":
            case "STU_W11_PENDING_COUNT":
            {
                var myGrades = await db.Grades.AsNoTracking()
                    .Include(g => g.Enrollment).ThenInclude(e => e.Student)
                    .Include(g => g.Assignment).ThenInclude(a => a.Course)
                    .Where(g => g.Enrollment.Student.UserId == userId && g.Status != GradeSubmissionStatuses.Graded)
                    .OrderBy(g => g.Assignment.DueDate)
                    .ThenBy(g => g.Assignment.Course.CourseCode)
                    .ToListAsync(ct);

                if (key == "STU_W11_PENDING_COUNT")
                {
                    return [myGrades.Count.ToString(CultureInfo.InvariantCulture)];
                }

                if (myGrades.Count == 0) return [];
                var picked = key == "STU_W11_NEAREST_PENDING_ASSIGNMENT" ? myGrades.First() : myGrades.Last();
                return [picked.Assignment.Course.CourseCode];
            }
            case "STU_W12_CURRENT_GPA4":
            case "STU_W12_TOTAL_CREDITS":
            case "STU_W12_CURRENT_GPA10":
            {
                var st = await db.Students.AsNoTracking()
                    .Include(s => s.Enrollments)
                    .FirstOrDefaultAsync(s => s.UserId == userId, ct);
                if (st == null) return [];

                if (key == "STU_W12_CURRENT_GPA4")
                {
                    return [Math.Round(st.CurrentGpa, 2).ToString("0.00", CultureInfo.InvariantCulture)];
                }
                if (key == "STU_W12_TOTAL_CREDITS")
                {
                    return [st.TotalCredits.ToString(CultureInfo.InvariantCulture)];
                }

                var scores = st.Enrollments.Where(e => e.TotalScore.HasValue).Select(e => e.TotalScore!.Value).ToList();
                return scores.Count > 0
                    ? [Math.Round(scores.Average(), 2).ToString("0.00", CultureInfo.InvariantCulture)]
                    : [];
            }
            case "STU_W13_COURSE_ROOM":
            {
                string targetCourse = string.IsNullOrWhiteSpace(param) ? "IT004" : param.Trim().ToUpperInvariant();
                var st = await db.Students.AsNoTracking().FirstOrDefaultAsync(s => s.UserId == userId, ct);
                if (st == null) return [];

                var schedQuery = db.TeachingSchedules.AsNoTracking()
                    .Include(ts => ts.Course)
                    .Where(ts => ts.AcademicClassId == st.AcademicClassId);

                if (targetCourse == "IT002_LAB")
                {
                    var labRoom = await schedQuery
                        .Where(ts => ts.Course.CourseCode == "IT002" && ts.Room.Contains("Lab"))
                        .Select(ts => ts.Room)
                        .FirstOrDefaultAsync(ct);
                    return string.IsNullOrWhiteSpace(labRoom) ? [] : [labRoom];
                }

                var rooms = await schedQuery
                    .Where(ts => ts.Course.CourseCode == targetCourse)
                    .Select(ts => ts.Room)
                    .ToListAsync(ct);
                return rooms;
            }

            default:
                return [];
        }
    }
}
