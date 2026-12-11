namespace AdaptiveDashboard.Backend.Models;

public record ImportErrorDto(string Sheet, int Row, string Column, string ErrorMessage, string? Value = null);

public record ImportSummaryDto(
    int TotalStudents,
    int TotalCourses,
    int TotalEnrollments,
    int TotalAssignments,
    int TotalGrades,
    int TotalSchedules);

public record ImportResultDto(
    bool Success,
    bool IsDryRun,
    string Message,
    ImportSummaryDto Summary,
    IReadOnlyList<ImportErrorDto> Errors,
    IReadOnlyList<string> ImportedStudentCodes);
