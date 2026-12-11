namespace AdaptiveDashboard.Backend.Models;

public record UserImportRowPreviewDto(
    int RowNumber,
    string UserCode,
    string FullName,
    string Email,
    string Role,
    string? NormalizedRole,
    string? ClassCode,
    string? FacultyCode,
    string? ParticipantCode,
    bool IsValid,
    string Status,
    IReadOnlyList<string> Errors,
    IReadOnlyList<string> Warnings);

public record UserImportRowErrorDto(
    int RowNumber,
    string Column,
    string ErrorCode,
    string Message);

public record UserImportPreviewResponseDto(
    bool Success,
    string Message,
    string FileHash,
    string TransactionPolicy,
    bool CanConfirm,
    int TotalRows,
    int ValidRows,
    int InvalidRows,
    int ExistingAccountCount,
    int DuplicateEmailCount,
    int DuplicateUserCodeCount,
    int DuplicateParticipantCodeCount,
    int InvalidRoleCount,
    int MissingClassCodeCount,
    IReadOnlyList<string> MissingColumns,
    IReadOnlyList<UserImportRowPreviewDto> Rows,
    IReadOnlyList<UserImportRowErrorDto> Errors);

public record ImportedUserSummaryDto(
    Guid UserId,
    string UserCode,
    string FullName,
    string Email,
    string Role,
    string? ClassCode,
    string? FacultyCode,
    string? ParticipantCode,
    string ActivationStatus);

public record UserImportConfirmResponseDto(
    bool Success,
    Guid ImportId,
    string Message,
    string TransactionPolicy,
    string ActivationNotice,
    DateTimeOffset ImportedAt,
    int TotalRows,
    int CreatedCount,
    int FailedCount,
    IReadOnlyList<ImportedUserSummaryDto> CreatedUsers,
    IReadOnlyList<UserImportRowErrorDto> Errors);

public record UserImportHistoryDto(
    Guid ImportId,
    DateTimeOffset ImportedAt,
    Guid ImportedByUserId,
    string FileName,
    string FileHash,
    string TransactionPolicy,
    int TotalRows,
    int CreatedCount,
    int FailedCount,
    IReadOnlyList<ImportedUserSummaryDto> CreatedUsers);
