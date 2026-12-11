using AdaptiveDashboard.Backend.Data;
using AdaptiveDashboard.Backend.Security;
using AdaptiveDashboard.Backend.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AdaptiveDashboard.Backend.Controllers;

[ApiController]
[Route("api/admin/users/import")]
[Authorize(Roles = "ADMIN")]
public class AdminUserImportController : ControllerBase
{
    private static readonly HashSet<string> AllowedMimeTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
        "application/octet-stream"
    };

    private readonly UserExcelImportService _userImportService;
    private readonly ApplicationDbContext _db;

    public AdminUserImportController(
        UserExcelImportService userImportService,
        ApplicationDbContext db)
    {
        _userImportService = userImportService;
        _db = db;
    }

    /// <summary>
    /// Tải về file mẫu Excel chuẩn (.xlsx) dành cho Quản trị viên (Admin-only).
    /// </summary>
    [HttpGet("template")]
    public async Task<IActionResult> DownloadTemplate(CancellationToken ct = default)
    {
        await User.GetVerifiedUserAndRoleAsync(_db, ct);

        var bytes = _userImportService.GenerateUserImportTemplate();
        return File(
            bytes,
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            "user_import_template.xlsx");
    }

    /// <summary>
    /// Bước 1: Kiểm tra và xem trước (Preview) danh sách người dùng từ file Excel (.xlsx).
    /// Không tạo tài khoản hoặc thay đổi dữ liệu trong bước này.
    /// </summary>
    [HttpPost("preview")]
    [Consumes("multipart/form-data")]
    public async Task<IActionResult> PreviewImport(
        [FromForm] IFormFile? file,
        CancellationToken ct = default)
    {
        await User.GetVerifiedUserAndRoleAsync(_db, ct);

        var validationFailure = ValidateUploadedExcelFile(file, out var memoryStream);
        if (validationFailure != null)
        {
            return validationFailure;
        }

        await using (memoryStream!)
        {
            await file!.CopyToAsync(memoryStream, ct);
            memoryStream.Position = 0;

            if (!UserExcelImportService.HasValidOpenXmlSignature(memoryStream))
            {
                return BadRequest(new
                {
                    message = "Nội dung file không hợp lệ. Chỉ chấp nhận file Excel chuẩn định dạng .xlsx."
                });
            }

            var previewResult = await _userImportService.PreviewAsync(memoryStream, ct);
            if (previewResult.MissingColumns.Count > 0 || previewResult.TotalRows == 0)
            {
                return BadRequest(previewResult);
            }

            return Ok(previewResult);
        }
    }

    /// <summary>
    /// Bước 2: Xác nhận (Confirm) và tạo tài khoản bằng ASP.NET Core Identity UserManager trong giao dịch nguyên tử.
    /// Kiểm tra lại toàn bộ file trên Backend, không tin dữ liệu preview từ Frontend.
    /// </summary>
    [HttpPost("confirm")]
    [Consumes("multipart/form-data")]
    public async Task<IActionResult> ConfirmImport(
        [FromForm] IFormFile? file,
        CancellationToken ct = default)
    {
        var (adminUserId, _, _) = await User.GetVerifiedUserAndRoleAsync(_db, ct);

        var validationFailure = ValidateUploadedExcelFile(file, out var memoryStream);
        if (validationFailure != null)
        {
            return validationFailure;
        }

        await using (memoryStream!)
        {
            await file!.CopyToAsync(memoryStream, ct);
            memoryStream.Position = 0;

            if (!UserExcelImportService.HasValidOpenXmlSignature(memoryStream))
            {
                return BadRequest(new
                {
                    message = "Nội dung file không hợp lệ. Chỉ chấp nhận file Excel chuẩn định dạng .xlsx."
                });
            }

            try
            {
                var confirmResult = await _userImportService.ConfirmImportAsync(
                    memoryStream,
                    file.FileName,
                    adminUserId,
                    ct);

                if (!confirmResult.Success)
                {
                    return UnprocessableEntity(confirmResult);
                }

                return Ok(confirmResult);
            }
            catch (Exception ex)
            {
                return UnprocessableEntity(new
                {
                    success = false,
                    transactionPolicy = UserExcelImportService.TransactionPolicyName,
                    message = $"Giao dịch import đã được Rollback toàn bộ do lỗi: {ex.Message}"
                });
            }
        }
    }

    /// <summary>
    /// Tra cứu báo cáo lịch sử phiên import theo mã ImportId (Admin-only).
    /// </summary>
    [HttpGet("history/{id:guid}")]
    public async Task<IActionResult> GetImportHistoryById([FromRoute] Guid id, CancellationToken ct = default)
    {
        await User.GetVerifiedUserAndRoleAsync(_db, ct);

        var record = _userImportService.GetHistoryById(id);
        if (record == null)
        {
            return NotFound(new { message = $"Không tìm thấy lịch sử import với mã '{id}'." });
        }

        return Ok(record);
    }

    [HttpGet("history")]
    public async Task<IActionResult> GetAllImportHistory(CancellationToken ct = default)
    {
        await User.GetVerifiedUserAndRoleAsync(_db, ct);
        return Ok(_userImportService.GetAllHistory());
    }

    private IActionResult? ValidateUploadedExcelFile(IFormFile? file, out MemoryStream? memoryStream)
    {
        memoryStream = null;

        if (file == null || file.Length == 0)
        {
            return BadRequest(new { message = "File tải lên trống hoặc không tồn tại. Vui lòng chọn file Excel (.xlsx)." });
        }

        if (file.Length > UserExcelImportService.MaxFileSizeBytes)
        {
            return BadRequest(new
            {
                message = $"Dung lượng file vượt quá giới hạn tối đa cho phép ({UserExcelImportService.MaxFileSizeBytes / (1024 * 1024)}MB)."
            });
        }

        var safeFileName = Path.GetFileName(file.FileName ?? string.Empty);
        var ext = Path.GetExtension(safeFileName);
        if (!string.Equals(ext, ".xlsx", StringComparison.OrdinalIgnoreCase))
        {
            return BadRequest(new
            {
                message = "Định dạng file không được hỗ trợ. Hệ thống chỉ chấp nhận file Excel (.xlsx)."
            });
        }

        if (!string.IsNullOrWhiteSpace(file.ContentType) &&
            !AllowedMimeTypes.Contains(file.ContentType))
        {
            return BadRequest(new
            {
                message = $"MIME type '{file.ContentType}' không hợp lệ cho file Excel (.xlsx)."
            });
        }

        memoryStream = new MemoryStream((int)file.Length);
        return null;
    }
}
