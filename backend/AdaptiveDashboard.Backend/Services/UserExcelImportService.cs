using System.Collections.Concurrent;
using System.Net.Mail;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using AdaptiveDashboard.Backend.Data;
using AdaptiveDashboard.Backend.Entities;
using AdaptiveDashboard.Backend.Models;
using ClosedXML.Excel;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace AdaptiveDashboard.Backend.Services;

public class UserExcelImportService
{
    public const int MaxFileSizeBytes = 5 * 1024 * 1024; // 5 MB
    public const int MaxImportRows = 500;
    public const string TransactionPolicyName = "ALL_OR_NOTHING_ATOMIC";

    private static readonly string[] RequiredColumns = ["UserCode", "FullName", "Email", "Role"];
    private static readonly Regex UserCodeRegex = new(@"^[A-Za-z0-9._\-]{3,100}$", RegexOptions.Compiled);
    private static readonly Regex MultiSpaceRegex = new(@"\s+", RegexOptions.Compiled);

    // Static thread-safe history and idempotency store across requests
    private static readonly ConcurrentDictionary<Guid, UserImportHistoryDto> ImportHistoryStore = new();
    private static readonly ConcurrentDictionary<string, byte> ActiveConfirmLocks = new(StringComparer.OrdinalIgnoreCase);

    private readonly ApplicationDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;

    public UserExcelImportService(
        ApplicationDbContext db,
        UserManager<ApplicationUser> userManager)
    {
        _db = db;
        _userManager = userManager;
    }

    public UserImportHistoryDto? GetHistoryById(Guid importId)
    {
        return ImportHistoryStore.TryGetValue(importId, out var history) ? history : null;
    }

    public IReadOnlyList<UserImportHistoryDto> GetAllHistory()
    {
        return ImportHistoryStore.Values
            .OrderByDescending(h => h.ImportedAt)
            .ToList();
    }

    /// <summary>
    /// Verifies that the uploaded stream starts with the OpenXML / ZIP magic signature (PK\x03\x04).
    /// Prevents non-Excel files renamed to .xlsx from being processed.
    /// </summary>
    public static bool HasValidOpenXmlSignature(Stream stream)
    {
        if (!stream.CanRead || stream.Length < 4)
        {
            return false;
        }

        stream.Position = 0;
        Span<byte> header = stackalloc byte[4];
        int read = stream.Read(header);
        stream.Position = 0;

        return read == 4 &&
               header[0] == 0x50 && // 'P'
               header[1] == 0x4B && // 'K'
               header[2] == 0x03 &&
               header[3] == 0x04;
    }

    public static string ComputeStreamSha256(Stream stream)
    {
        stream.Position = 0;
        var hashBytes = SHA256.HashData(stream);
        stream.Position = 0;
        return Convert.ToHexString(hashBytes);
    }

    /// <summary>
    /// Step 1: Parses and validates the Excel file without writing to PostgreSQL.
    /// </summary>
    public async Task<UserImportPreviewResponseDto> PreviewAsync(Stream stream, CancellationToken ct = default)
    {
        var errors = new List<UserImportRowErrorDto>();
        var rows = new List<UserImportRowPreviewDto>();
        var missingColumns = new List<string>();

        if (!HasValidOpenXmlSignature(stream))
        {
            errors.Add(new UserImportRowErrorDto(0, "File", "INVALID_FILE_SIGNATURE", "Nội dung file không đúng định dạng OpenXML Excel (.xlsx)."));
            return BuildPreviewFailure("File tải lên không phải là file Excel (.xlsx) hợp lệ.", string.Empty, missingColumns, rows, errors);
        }

        var fileHash = ComputeStreamSha256(stream);

        XLWorkbook workbook;
        try
        {
            workbook = new XLWorkbook(stream);
        }
        catch (Exception)
        {
            errors.Add(new UserImportRowErrorDto(0, "File", "CORRUPTED_WORKBOOK", "Không thể đọc cấu trúc file Excel (.xlsx)."));
            return BuildPreviewFailure("Không thể đọc cấu trúc file Excel (.xlsx).", fileHash, missingColumns, rows, errors);
        }

        using (workbook)
        {
            var sheet = workbook.Worksheets.FirstOrDefault(w => w.Name.Equals("Users", StringComparison.OrdinalIgnoreCase))
                        ?? workbook.Worksheets.FirstOrDefault();

            if (sheet == null)
            {
                errors.Add(new UserImportRowErrorDto(0, "Sheet", "MISSING_SHEET", "File Excel không có trang tính (Sheet) nào."));
                return BuildPreviewFailure("File Excel không có trang tính hợp lệ.", fileHash, missingColumns, rows, errors);
            }

            var lastRowUsed = sheet.LastRowUsed()?.RowNumber() ?? 0;
            var lastColUsed = sheet.LastColumnUsed()?.ColumnNumber() ?? 0;

            if (lastRowUsed == 0 || lastColUsed == 0)
            {
                errors.Add(new UserImportRowErrorDto(1, "Sheet", "EMPTY_FILE", "File Excel hoàn toàn trống."));
                return BuildPreviewFailure("File Excel rỗng, không chứa tiêu đề cột và dữ liệu.", fileHash, missingColumns, rows, errors);
            }

            // Map header columns from Row 1
            var headerMap = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            for (int col = 1; col <= Math.Min(lastColUsed, 50); col++)
            {
                var headerText = sheet.Cell(1, col).GetString().Trim();
                if (!string.IsNullOrWhiteSpace(headerText) && !headerMap.ContainsKey(headerText))
                {
                    headerMap[headerText] = col;
                }
            }

            foreach (var reqCol in RequiredColumns)
            {
                if (!headerMap.ContainsKey(reqCol))
                {
                    missingColumns.Add(reqCol);
                    errors.Add(new UserImportRowErrorDto(1, reqCol, "MISSING_COLUMN", $"Thiếu cột bắt buộc '{reqCol}' ở dòng tiêu đề (Dòng 1)."));
                }
            }

            if (missingColumns.Count > 0)
            {
                return BuildPreviewFailure(
                    $"File Excel thiếu các cột bắt buộc: {string.Join(", ", missingColumns)}.",
                    fileHash,
                    missingColumns,
                    rows,
                    errors);
            }

            // Collect non-empty data rows starting from Row 2
            var rawDataRows = new List<(int RowNum, string UserCode, string FullName, string Email, string Role, string ClassCode, string FacultyCode, string ParticipantCode)>();

            for (int r = 2; r <= lastRowUsed; r++)
            {
                string GetCellVal(string colName) =>
                    headerMap.TryGetValue(colName, out var cIdx)
                        ? NormalizeWhitespace(sheet.Cell(r, cIdx).GetString())
                        : string.Empty;

                var userCode = GetCellVal("UserCode");
                var fullName = GetCellVal("FullName");
                var email = GetCellVal("Email");
                var role = GetCellVal("Role");
                var classCode = GetCellVal("ClassCode");
                var facultyCode = GetCellVal("FacultyCode");
                var participantCode = GetCellVal("ParticipantCode");

                if (string.IsNullOrWhiteSpace(userCode) &&
                    string.IsNullOrWhiteSpace(fullName) &&
                    string.IsNullOrWhiteSpace(email) &&
                    string.IsNullOrWhiteSpace(role) &&
                    string.IsNullOrWhiteSpace(classCode) &&
                    string.IsNullOrWhiteSpace(facultyCode) &&
                    string.IsNullOrWhiteSpace(participantCode))
                {
                    continue;
                }

                rawDataRows.Add((r, userCode, fullName, email, role, classCode, facultyCode, participantCode));
            }

            if (rawDataRows.Count == 0)
            {
                errors.Add(new UserImportRowErrorDto(2, "Sheet", "EMPTY_DATA_ROWS", "File Excel không có dòng dữ liệu người dùng nào."));
                return BuildPreviewFailure("File Excel rỗng (không có dòng dữ liệu người dùng bên dưới dòng tiêu đề).", fileHash, missingColumns, rows, errors);
            }

            if (rawDataRows.Count > MaxImportRows)
            {
                errors.Add(new UserImportRowErrorDto(0, "Sheet", "MAX_ROWS_EXCEEDED", $"Số lượng dòng dữ liệu ({rawDataRows.Count}) vượt quá giới hạn tối đa {MaxImportRows} dòng/lần."));
                return BuildPreviewFailure($"Số lượng dòng vượt quá giới hạn {MaxImportRows} dòng mỗi lần import.", fileHash, missingColumns, rows, errors);
            }

            // Load existing database values for fast lookup
            var existingUserNames = await _db.Users
                .AsNoTracking()
                .Where(u => u.NormalizedUserName != null)
                .Select(u => u.NormalizedUserName!)
                .ToHashSetAsync(StringComparer.OrdinalIgnoreCase, ct);

            var existingStudentCodes = await _db.Students
                .AsNoTracking()
                .Select(s => s.StudentCode)
                .ToHashSetAsync(StringComparer.OrdinalIgnoreCase, ct);

            var existingEmails = await _db.Users
                .AsNoTracking()
                .Where(u => u.NormalizedEmail != null)
                .Select(u => u.NormalizedEmail!)
                .ToHashSetAsync(StringComparer.OrdinalIgnoreCase, ct);

            var existingParticipantCodes = await _db.Users
                .AsNoTracking()
                .Where(u => u.AnonymizedSubjectCode != null && u.AnonymizedSubjectCode != "")
                .Select(u => u.AnonymizedSubjectCode!)
                .ToHashSetAsync(StringComparer.OrdinalIgnoreCase, ct);

            var existingClassCodes = await _db.AcademicClasses
                .AsNoTracking()
                .Select(c => c.ClassCode)
                .ToHashSetAsync(StringComparer.OrdinalIgnoreCase, ct);

            // Track duplicates inside the Excel file itself
            var seenUserCodesInFile = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var seenEmailsInFile = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var seenParticipantCodesInFile = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            int existingAccountCount = 0;
            int duplicateEmailCount = 0;
            int duplicateUserCodeCount = 0;
            int duplicateParticipantCodeCount = 0;
            int invalidRoleCount = 0;
            int missingClassCodeCount = 0;

            foreach (var raw in rawDataRows)
            {
                var rowErrors = new List<string>();
                var rowWarnings = new List<string>();
                var statusLabels = new List<string>();

                // 1. Validate UserCode
                if (string.IsNullOrWhiteSpace(raw.UserCode))
                {
                    rowErrors.Add("Thiếu mã người dùng (UserCode).");
                    errors.Add(new UserImportRowErrorDto(raw.RowNum, "UserCode", "REQUIRED_USERCODE", "UserCode không được để trống."));
                    statusLabels.Add("Thiếu UserCode");
                }
                else if (!UserCodeRegex.IsMatch(raw.UserCode))
                {
                    rowErrors.Add($"UserCode '{raw.UserCode}' không hợp lệ (3-100 ký tự chữ, số, '.', '_', '-').");
                    errors.Add(new UserImportRowErrorDto(raw.RowNum, "UserCode", "INVALID_USERCODE_FORMAT", $"UserCode '{raw.UserCode}' sai định dạng."));
                    statusLabels.Add("UserCode sai định dạng");
                }
                else
                {
                    bool inDb = existingUserNames.Contains(raw.UserCode) || existingStudentCodes.Contains(raw.UserCode);
                    bool inFile = !seenUserCodesInFile.Add(raw.UserCode);

                    if (inDb)
                    {
                        existingAccountCount++;
                        duplicateUserCodeCount++;
                        rowErrors.Add($"UserCode '{raw.UserCode}' đã tồn tại trong hệ thống.");
                        errors.Add(new UserImportRowErrorDto(raw.RowNum, "UserCode", "DUPLICATE_USERCODE_DB", $"Tài khoản với UserCode '{raw.UserCode}' đã tồn tại."));
                        statusLabels.Add("Trùng UserCode (Đã tồn tại)");
                    }
                    else if (inFile)
                    {
                        duplicateUserCodeCount++;
                        rowErrors.Add($"UserCode '{raw.UserCode}' bị lặp lại trong file Excel.");
                        errors.Add(new UserImportRowErrorDto(raw.RowNum, "UserCode", "DUPLICATE_USERCODE_FILE", $"UserCode '{raw.UserCode}' bị trùng trong file Excel."));
                        statusLabels.Add("Trùng UserCode");
                    }
                }

                // 2. Validate FullName
                if (string.IsNullOrWhiteSpace(raw.FullName))
                {
                    rowErrors.Add("Họ và tên (FullName) không được để trống.");
                    errors.Add(new UserImportRowErrorDto(raw.RowNum, "FullName", "REQUIRED_FULLNAME", "FullName không được để trống."));
                    statusLabels.Add("Thiếu họ tên");
                }
                else if (raw.FullName.Length > 150)
                {
                    rowErrors.Add("Họ và tên vượt quá 150 ký tự.");
                    errors.Add(new UserImportRowErrorDto(raw.RowNum, "FullName", "FULLNAME_TOO_LONG", "FullName vượt quá 150 ký tự."));
                }

                // 3. Validate Email
                var normalizedEmail = raw.Email.Trim().ToLowerInvariant();
                if (string.IsNullOrWhiteSpace(normalizedEmail))
                {
                    rowErrors.Add("Email không được để trống.");
                    errors.Add(new UserImportRowErrorDto(raw.RowNum, "Email", "REQUIRED_EMAIL", "Email không được để trống."));
                    statusLabels.Add("Thiếu Email");
                }
                else if (!IsValidEmailFormat(normalizedEmail))
                {
                    rowErrors.Add($"Email '{raw.Email}' không đúng định dạng chuẩn.");
                    errors.Add(new UserImportRowErrorDto(raw.RowNum, "Email", "INVALID_EMAIL_FORMAT", $"Email '{raw.Email}' không hợp lệ."));
                    statusLabels.Add("Email không hợp lệ");
                }
                else
                {
                    bool emailInDb = existingEmails.Contains(normalizedEmail);
                    bool emailInFile = !seenEmailsInFile.Add(normalizedEmail);

                    if (emailInDb)
                    {
                        existingAccountCount++;
                        duplicateEmailCount++;
                        rowErrors.Add($"Email '{normalizedEmail}' đã được sử dụng bởi tài khoản khác.");
                        errors.Add(new UserImportRowErrorDto(raw.RowNum, "Email", "DUPLICATE_EMAIL_DB", $"Email '{normalizedEmail}' đã tồn tại trong hệ thống."));
                        statusLabels.Add("Trùng email");
                    }
                    else if (emailInFile)
                    {
                        duplicateEmailCount++;
                        rowErrors.Add($"Email '{normalizedEmail}' bị trùng lặp trong file Excel.");
                        errors.Add(new UserImportRowErrorDto(raw.RowNum, "Email", "DUPLICATE_EMAIL_FILE", $"Email '{normalizedEmail}' bị trùng trong file Excel."));
                        statusLabels.Add("Trùng email");
                    }
                }

                // 4. Validate Role (Only Leader/Leadership, Lecturer, Student are permitted; Admin is rejected!)
                string? normalizedRole = TryMapPermittedImportRole(raw.Role);
                if (normalizedRole == null)
                {
                    invalidRoleCount++;
                    rowErrors.Add($"Vai trò '{raw.Role}' không hợp lệ. Chỉ cho phép: Leader, Lecturer, Student.");
                    errors.Add(new UserImportRowErrorDto(raw.RowNum, "Role", "INVALID_ROLE", $"Role '{raw.Role}' không hợp lệ (chỉ chấp nhận Leader, Lecturer, Student)."));
                    statusLabels.Add("Role không hợp lệ");
                }

                // 5. Validate ClassCode (If provided, must exist in AcademicClasses; do not auto-create)
                if (!string.IsNullOrWhiteSpace(raw.ClassCode))
                {
                    if (!existingClassCodes.Contains(raw.ClassCode))
                    {
                        missingClassCodeCount++;
                        rowErrors.Add($"Mã lớp '{raw.ClassCode}' không tồn tại trong hệ thống.");
                        errors.Add(new UserImportRowErrorDto(raw.RowNum, "ClassCode", "CLASSCODE_NOT_FOUND", $"ClassCode '{raw.ClassCode}' không tồn tại trong bảng AcademicClasses."));
                        statusLabels.Add("ClassCode không tồn tại");
                    }
                }

                // 6. Validate FacultyCode
                if (!string.IsNullOrWhiteSpace(raw.FacultyCode) && raw.FacultyCode.Length > 150)
                {
                    rowErrors.Add("Mã khoa (FacultyCode) vượt quá 150 ký tự.");
                    errors.Add(new UserImportRowErrorDto(raw.RowNum, "FacultyCode", "FACULTYCODE_TOO_LONG", "FacultyCode vượt quá 150 ký tự."));
                }

                // 7. Validate ParticipantCode (Optional, anonymous research subject code)
                if (!string.IsNullOrWhiteSpace(raw.ParticipantCode))
                {
                    if (raw.ParticipantCode.Length > 50)
                    {
                        rowErrors.Add("ParticipantCode vượt quá 50 ký tự.");
                        errors.Add(new UserImportRowErrorDto(raw.RowNum, "ParticipantCode", "PARTICIPANTCODE_TOO_LONG", "ParticipantCode vượt quá 50 ký tự."));
                    }
                    else if (raw.ParticipantCode.Contains('@'))
                    {
                        rowErrors.Add("ParticipantCode phải là mã ẩn danh, không được sử dụng địa chỉ Email.");
                        errors.Add(new UserImportRowErrorDto(raw.RowNum, "ParticipantCode", "PARTICIPANTCODE_PII_VIOLATION", "ParticipantCode không được chứa thông tin định danh cá nhân (Email)."));
                        statusLabels.Add("ParticipantCode chứa PII");
                    }
                    else
                    {
                        bool pInDb = existingParticipantCodes.Contains(raw.ParticipantCode);
                        bool pInFile = !seenParticipantCodesInFile.Add(raw.ParticipantCode);

                        if (pInDb || pInFile)
                        {
                            duplicateParticipantCodeCount++;
                            rowErrors.Add($"ParticipantCode '{raw.ParticipantCode}' đã tồn tại hoặc bị trùng lặp.");
                            errors.Add(new UserImportRowErrorDto(raw.RowNum, "ParticipantCode", "DUPLICATE_PARTICIPANTCODE", $"ParticipantCode '{raw.ParticipantCode}' bị trùng."));
                            statusLabels.Add("Trùng ParticipantCode");
                        }
                    }
                }
                else
                {
                    rowWarnings.Add("Tài khoản không gắn mã thực nghiệm (ParticipantCode trống).");
                }

                bool isRowValid = rowErrors.Count == 0;
                string rowStatus = isRowValid ? "Hợp lệ" : string.Join("; ", statusLabels.Distinct());

                rows.Add(new UserImportRowPreviewDto(
                    RowNumber: raw.RowNum,
                    UserCode: raw.UserCode,
                    FullName: raw.FullName,
                    Email: normalizedEmail,
                    Role: raw.Role,
                    NormalizedRole: normalizedRole,
                    ClassCode: string.IsNullOrWhiteSpace(raw.ClassCode) ? null : raw.ClassCode,
                    FacultyCode: string.IsNullOrWhiteSpace(raw.FacultyCode) ? null : raw.FacultyCode,
                    ParticipantCode: string.IsNullOrWhiteSpace(raw.ParticipantCode) ? null : raw.ParticipantCode,
                    IsValid: isRowValid,
                    Status: rowStatus,
                    Errors: rowErrors,
                    Warnings: rowWarnings));
            }

            int totalRows = rows.Count;
            int validRows = rows.Count(r => r.IsValid);
            int invalidRows = totalRows - validRows;
            bool canConfirm = totalRows > 0 && invalidRows == 0;

            string msg = canConfirm
                ? $"Kiểm tra hoàn tất: Tất cả {totalRows} dòng dữ liệu đều hợp lệ và sẵn sàng import."
                : $"Phát hiện {invalidRows}/{totalRows} dòng không hợp lệ ({errors.Count} lỗi). Vui lòng sửa file Excel trước khi xác nhận import.";

            return new UserImportPreviewResponseDto(
                Success: canConfirm,
                Message: msg,
                FileHash: fileHash,
                TransactionPolicy: TransactionPolicyName,
                CanConfirm: canConfirm,
                TotalRows: totalRows,
                ValidRows: validRows,
                InvalidRows: invalidRows,
                ExistingAccountCount: existingAccountCount,
                DuplicateEmailCount: duplicateEmailCount,
                DuplicateUserCodeCount: duplicateUserCodeCount,
                DuplicateParticipantCodeCount: duplicateParticipantCodeCount,
                InvalidRoleCount: invalidRoleCount,
                MissingClassCodeCount: missingClassCodeCount,
                MissingColumns: missingColumns,
                Rows: rows,
                Errors: errors);
        }
    }

    /// <summary>
    /// Step 2: Re-validates the Excel file on the backend and executes atomic account creation via ASP.NET Core Identity UserManager.
    /// Never stores plain-text passwords, never logs passwords, and never returns passwords in the response.
    /// </summary>
    public async Task<UserImportConfirmResponseDto> ConfirmImportAsync(
        Stream stream,
        string fileName,
        Guid importedByUserId,
        CancellationToken ct = default)
    {
        var preview = await PreviewAsync(stream, ct);
        var importId = Guid.NewGuid();

        if (!preview.CanConfirm || preview.InvalidRows > 0 || preview.TotalRows == 0)
        {
            return new UserImportConfirmResponseDto(
                Success: false,
                ImportId: importId,
                Message: preview.Message,
                TransactionPolicy: TransactionPolicyName,
                ActivationNotice: "Không có tài khoản nào được tạo do dữ liệu chưa hợp lệ.",
                ImportedAt: DateTimeOffset.UtcNow,
                TotalRows: preview.TotalRows,
                CreatedCount: 0,
                FailedCount: preview.InvalidRows,
                CreatedUsers: Array.Empty<ImportedUserSummaryDto>(),
                Errors: preview.Errors);
        }

        // Prevent concurrent duplicate submission of the exact same file hash
        if (!ActiveConfirmLocks.TryAdd(preview.FileHash, 1))
        {
            return new UserImportConfirmResponseDto(
                Success: false,
                ImportId: importId,
                Message: "Yêu cầu xác nhận import đang được xử lý. Vui lòng không gửi lặp nhiều lần.",
                TransactionPolicy: TransactionPolicyName,
                ActivationNotice: "Chặn request trùng lặp.",
                ImportedAt: DateTimeOffset.UtcNow,
                TotalRows: preview.TotalRows,
                CreatedCount: 0,
                FailedCount: preview.TotalRows,
                CreatedUsers: Array.Empty<ImportedUserSummaryDto>(),
                Errors: [new UserImportRowErrorDto(0, "Request", "DUPLICATE_INFLIGHT_REQUEST", "Request confirm đang được thực thi.")]);
        }

        try
        {
            var createdUsers = new List<ImportedUserSummaryDto>();
            var strategy = _db.Database.CreateExecutionStrategy();

            await strategy.ExecuteAsync(async () =>
            {
                await using var tx = await _db.Database.BeginTransactionAsync(ct);
                try
                {
                    createdUsers.Clear();

                    var rolesByCode = await _db.Roles
                        .Where(r => r.Code == RoleCodes.Leadership || r.Code == RoleCodes.Lecturer || r.Code == RoleCodes.Student)
                        .ToDictionaryAsync(r => r.Code, StringComparer.OrdinalIgnoreCase, ct);

                    var classesByCode = await _db.AcademicClasses
                        .ToDictionaryAsync(c => c.ClassCode, StringComparer.OrdinalIgnoreCase, ct);

                    foreach (var row in preview.Rows)
                    {
                        var roleCode = row.NormalizedRole!;
                        if (!rolesByCode.TryGetValue(roleCode, out var roleEntity))
                        {
                            throw new InvalidOperationException($"Vai trò '{roleCode}' chưa được khởi tạo trong bảng AspNetRoles.");
                        }

                        var now = DateTimeOffset.UtcNow;
                        var appUser = new ApplicationUser
                        {
                            Id = Guid.NewGuid(),
                            UserName = row.UserCode,
                            Email = row.Email,
                            EmailConfirmed = false, // Requires first-time password setup / activation
                            FullName = row.FullName,
                            Department = row.FacultyCode ?? string.Empty,
                            ActiveRoleId = null, // Set after AspNetUserRoles insertion to satisfy DB trigger
                            PreferredDashboardMode = DashboardModes.D2RoleAndBehavior,
                            // ĐỢT A (A11): chấp nhận ParticipantCode do điều phối cấp riêng (khác StudentCode);
                            // nếu thiếu thì sinh mã ẩn danh độc lập — không bao giờ để trống hoặc dùng mã định danh thật.
                            AnonymizedSubjectCode = !string.IsNullOrWhiteSpace(row.ParticipantCode)
                                ? row.ParticipantCode.Trim()
                                : $"SUBJ_{Guid.NewGuid().ToString("N")[..8].ToUpperInvariant()}",
                            ResearchConsent = false, // Must be explicitly opted-in by user per research ethics
                            ResearchConsentAt = null,
                            IsActive = true,
                            LockoutEnabled = true,
                            CreatedAt = now,
                            UpdatedAt = now
                        };

                        // Generate unique cryptographically strong random password for Identity hash creation, then discard
                        var oneTimeRandomPassword = GenerateCryptographicStrongPassword();
                        var createResult = await _userManager.CreateAsync(appUser, oneTimeRandomPassword);
                        if (!createResult.Succeeded)
                        {
                            var reason = string.Join("; ", createResult.Errors.Select(e => e.Description));
                            throw new InvalidOperationException($"Lỗi tạo tài khoản ở dòng {row.RowNumber} ('{row.UserCode}'): {reason}");
                        }

                        var addRoleResult = await _userManager.AddToRoleAsync(appUser, roleEntity.Name!);
                        if (!addRoleResult.Succeeded)
                        {
                            var reason = string.Join("; ", addRoleResult.Errors.Select(e => e.Description));
                            throw new InvalidOperationException($"Lỗi gán vai trò ở dòng {row.RowNumber} ('{row.UserCode}'): {reason}");
                        }

                        appUser.ActiveRoleId = roleEntity.Id;
                        var updateResult = await _userManager.UpdateAsync(appUser);
                        if (!updateResult.Succeeded)
                        {
                            var reason = string.Join("; ", updateResult.Errors.Select(e => e.Description));
                            throw new InvalidOperationException($"Lỗi cập nhật ActiveRoleId ở dòng {row.RowNumber}: {reason}");
                        }

                        // If Student has a valid ClassCode, link Student academic profile
                        if (roleCode == RoleCodes.Student && !string.IsNullOrWhiteSpace(row.ClassCode))
                        {
                            if (!classesByCode.TryGetValue(row.ClassCode, out var academicClass))
                            {
                                throw new InvalidOperationException($"Mã lớp '{row.ClassCode}' ở dòng {row.RowNumber} không tồn tại.");
                            }

                            var studentEntity = new Student
                            {
                                Id = Guid.NewGuid(),
                                StudentCode = row.UserCode,
                                UserId = appUser.Id,
                                AcademicClassId = academicClass.Id,
                                Major = !string.IsNullOrWhiteSpace(row.FacultyCode) ? row.FacultyCode : academicClass.Department,
                                CurrentGpa = 0.0,
                                TotalCredits = 0,
                                AcademicStatus = AcademicStatuses.Normal
                            };
                            _db.Students.Add(studentEntity);
                            await _db.SaveChangesAsync(ct);
                        }

                        createdUsers.Add(new ImportedUserSummaryDto(
                            UserId: appUser.Id,
                            UserCode: appUser.UserName!,
                            FullName: appUser.FullName,
                            Email: appUser.Email!,
                            Role: roleEntity.Code,
                            ClassCode: row.ClassCode,
                            FacultyCode: string.IsNullOrWhiteSpace(appUser.Department) ? null : appUser.Department,
                            ParticipantCode: appUser.AnonymizedSubjectCode,
                            ActivationStatus: "PENDING_FIRST_TIME_PASSWORD_SETUP"));
                    }

                    await tx.CommitAsync(ct);
                }
                catch
                {
                    await tx.RollbackAsync(ct);
                    throw;
                }
            });

            var importedAt = DateTimeOffset.UtcNow;
            var historyEntry = new UserImportHistoryDto(
                ImportId: importId,
                ImportedAt: importedAt,
                ImportedByUserId: importedByUserId,
                FileName: Path.GetFileName(fileName),
                FileHash: preview.FileHash,
                TransactionPolicy: TransactionPolicyName,
                TotalRows: preview.TotalRows,
                CreatedCount: createdUsers.Count,
                FailedCount: 0,
                CreatedUsers: createdUsers);

            ImportHistoryStore[importId] = historyEntry;

            return new UserImportConfirmResponseDto(
                Success: true,
                ImportId: importId,
                Message: $"Đã import thành công {createdUsers.Count}/{preview.TotalRows} tài khoản người dùng vào hệ thống.",
                TransactionPolicy: TransactionPolicyName,
                ActivationNotice: "Mật khẩu khởi tạo ngẫu nhiên đã được băm bảo mật (PBKDF2). Hệ thống không lưu hoặc xuất mật khẩu văn bản thuần; người dùng kích hoạt qua luồng thiết lập mật khẩu lần đầu.",
                ImportedAt: importedAt,
                TotalRows: preview.TotalRows,
                CreatedCount: createdUsers.Count,
                FailedCount: 0,
                CreatedUsers: createdUsers,
                Errors: Array.Empty<UserImportRowErrorDto>());
        }
        finally
        {
            ActiveConfirmLocks.TryRemove(preview.FileHash, out _);
        }
    }

    public byte[] GenerateUserImportTemplate()
    {
        using var workbook = new XLWorkbook();
        var ws = workbook.Worksheets.Add("Users");

        var headers = new[]
        {
            "UserCode",
            "FullName",
            "Email",
            "Role",
            "ClassCode",
            "FacultyCode",
            "ParticipantCode"
        };

        for (int i = 0; i < headers.Length; i++)
        {
            var cell = ws.Cell(1, i + 1);
            cell.Value = headers[i];
            cell.Style.Font.Bold = true;
            cell.Style.Font.FontColor = XLColor.White;
            cell.Style.Fill.BackgroundColor = XLColor.FromHtml("#0284c7");
        }

        // Sample rows demonstrating valid Leader, Lecturer, and Student format
        ws.Cell(2, 1).Value = "LEAD_2026_01";
        ws.Cell(2, 2).Value = "PGS.TS. Trần Quốc Minh";
        ws.Cell(2, 3).Value = "tqminh.leader@demo.edu.vn";
        ws.Cell(2, 4).Value = "Leader";
        ws.Cell(2, 5).Value = "";
        ws.Cell(2, 6).Value = "FAC_IT";
        ws.Cell(2, 7).Value = "EXP_P_LEAD_101";

        ws.Cell(3, 1).Value = "GV_2026_01";
        ws.Cell(3, 2).Value = "TS. Lê Hoàng Hải";
        ws.Cell(3, 3).Value = "lhhai.lecturer@demo.edu.vn";
        ws.Cell(3, 4).Value = "Lecturer";
        ws.Cell(3, 5).Value = "";
        ws.Cell(3, 6).Value = "FAC_SE";
        ws.Cell(3, 7).Value = "EXP_P_LEC_101";

        ws.Cell(4, 1).Value = "SV_2026_01";
        ws.Cell(4, 2).Value = "Nguyễn Minh Anh";
        ws.Cell(4, 3).Value = "nmanh.student@demo.edu.vn";
        ws.Cell(4, 4).Value = "Student";
        ws.Cell(4, 5).Value = "";
        ws.Cell(4, 6).Value = "FAC_IT";
        ws.Cell(4, 7).Value = "";

        ws.Columns().AdjustToContents();

        using var ms = new MemoryStream();
        workbook.SaveAs(ms);
        return ms.ToArray();
    }

    private static string NormalizeWhitespace(string? input)
    {
        if (string.IsNullOrWhiteSpace(input))
        {
            return string.Empty;
        }

        return MultiSpaceRegex.Replace(input.Trim(), " ");
    }

    private static bool IsValidEmailFormat(string email)
    {
        if (string.IsNullOrWhiteSpace(email) || email.Length > 256)
        {
            return false;
        }

        try
        {
            var addr = new MailAddress(email);
            if (!string.Equals(addr.Address, email, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            var atIdx = email.IndexOf('@');
            if (atIdx <= 0 || atIdx == email.Length - 1)
            {
                return false;
            }

            var domain = email[(atIdx + 1)..];
            return domain.Contains('.') && !domain.StartsWith('.') && !domain.EndsWith('.');
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// Strictly maps only the 3 allowed business roles: Leader/Leadership, Lecturer, Student.
    /// Rejects Admin or any unknown string. Never guesses role from UserCode or FullName.
    /// </summary>
    private static string? TryMapPermittedImportRole(string? roleInput)
    {
        if (string.IsNullOrWhiteSpace(roleInput))
        {
            return null;
        }

        return roleInput.Trim().ToUpperInvariant() switch
        {
            "LEADER" or "LEADERSHIP" => RoleCodes.Leadership,
            "LECTURER" => RoleCodes.Lecturer,
            "STUDENT" => RoleCodes.Student,
            _ => null
        };
    }

    private static string GenerateCryptographicStrongPassword()
    {
        const string uppers = "ABCDEFGHJKLMNPQRSTUVWXYZ";
        const string lowers = "abcdefghijkmnopqrstuvwxyz";
        const string digits = "23456789";
        const string specials = "!@#$%^&*_-+=";
        const string allChars = uppers + lowers + digits + specials;

        var chars = new char[24];
        chars[0] = uppers[RandomNumberGenerator.GetInt32(uppers.Length)];
        chars[1] = lowers[RandomNumberGenerator.GetInt32(lowers.Length)];
        chars[2] = digits[RandomNumberGenerator.GetInt32(digits.Length)];
        chars[3] = specials[RandomNumberGenerator.GetInt32(specials.Length)];

        for (int i = 4; i < chars.Length; i++)
        {
            chars[i] = allChars[RandomNumberGenerator.GetInt32(allChars.Length)];
        }

        // Fisher-Yates cryptographic shuffle
        for (int i = chars.Length - 1; i > 0; i--)
        {
            int j = RandomNumberGenerator.GetInt32(i + 1);
            (chars[i], chars[j]) = (chars[j], chars[i]);
        }

        return new string(chars);
    }

    private static UserImportPreviewResponseDto BuildPreviewFailure(
        string message,
        string fileHash,
        IReadOnlyList<string> missingColumns,
        IReadOnlyList<UserImportRowPreviewDto> rows,
        IReadOnlyList<UserImportRowErrorDto> errors)
    {
        return new UserImportPreviewResponseDto(
            Success: false,
            Message: message,
            FileHash: fileHash,
            TransactionPolicy: TransactionPolicyName,
            CanConfirm: false,
            TotalRows: rows.Count,
            ValidRows: rows.Count(r => r.IsValid),
            InvalidRows: rows.Count(r => !r.IsValid),
            ExistingAccountCount: 0,
            DuplicateEmailCount: 0,
            DuplicateUserCodeCount: 0,
            DuplicateParticipantCodeCount: 0,
            InvalidRoleCount: 0,
            MissingClassCodeCount: 0,
            MissingColumns: missingColumns,
            Rows: rows,
            Errors: errors);
    }
}
