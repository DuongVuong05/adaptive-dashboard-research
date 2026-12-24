using System.Security.Claims;
using AdaptiveDashboard.Backend.Data;
using AdaptiveDashboard.Backend.Entities;
using AdaptiveDashboard.Backend.Models;
using AdaptiveDashboard.Backend.Security;
using AdaptiveDashboard.Backend.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AdaptiveDashboard.Backend.Controllers;

[ApiController]
[Route("api/admin/accounts")]
[Authorize(Roles = RoleCodes.Admin)]
public class AdminAccountController : ControllerBase
{
    private readonly ApplicationDbContext _db;
    private readonly IEmailService _emailService;
    private readonly IConfiguration _config;
    private readonly ILogger<AdminAccountController> _logger;

    public AdminAccountController(
        ApplicationDbContext db,
        IEmailService emailService,
        IConfiguration config,
        ILogger<AdminAccountController> logger)
    {
        _db = db;
        _emailService = emailService;
        _config = config;
        _logger = logger;
    }

    public record CreateMemberRequest(
        string FullName,
        string Email,
        string Role,
        string? Department,
        string? UserCode,
        string? StudentCode
    );

    public record UpdateMemberRequest(
        string FullName,
        string? Department,
        string? UserName,
        string? AnonymizedSubjectCode,
        string? Role = null
    );

    public record AccountStatusChangeRequest(string Action); // "LOCK" | "UNLOCK" | "DEACTIVATE" | "ACTIVATE"

    /// <summary>
    /// 1. Xem danh sách toàn bộ tài khoản trong hệ thống kèm tìm kiếm, lọc vai trò, lọc trạng thái và phân trang.
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> GetAccounts(
        [FromQuery] string? search = null,
        [FromQuery] string? role = null,
        [FromQuery] string? status = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken ct = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 5, 100);

        var query = _db.Users.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToUpperInvariant();
            query = query.Where(u =>
                u.NormalizedUserName.Contains(term) ||
                u.NormalizedEmail.Contains(term) ||
                u.FullName.ToUpper().Contains(term) ||
                (u.AnonymizedSubjectCode != null && u.AnonymizedSubjectCode.ToUpper().Contains(term)));
        }

        if (!string.IsNullOrWhiteSpace(role))
        {
            var normalizedRole = AuthClaimsExtensions.NormalizeRoleCode(role);
            query = from u in query
                    join ur in _db.UserRoles.AsNoTracking() on u.Id equals ur.UserId
                    join r in _db.Roles.AsNoTracking() on ur.RoleId equals r.Id
                    where r.Code == normalizedRole
                    select u;
        }

        if (!string.IsNullOrWhiteSpace(status))
        {
            var upperStatus = status.Trim().ToUpperInvariant();
            if (upperStatus == "LOCKED")
            {
                query = query.Where(u => !u.IsActive || u.AccountStatus == AccountStatuses.Locked || (u.LockoutEnd.HasValue && u.LockoutEnd.Value > DateTimeOffset.UtcNow));
            }
            else if (upperStatus == "INVITED" || upperStatus == "PENDING")
            {
                query = query.Where(u => u.AccountStatus == AccountStatuses.Invited || u.AccountStatus == AccountStatuses.PendingActivation);
            }
            else if (upperStatus == "ACTIVE")
            {
                query = query.Where(u => u.IsActive && u.AccountStatus == AccountStatuses.Active && (!u.LockoutEnd.HasValue || u.LockoutEnd.Value <= DateTimeOffset.UtcNow));
            }
            else if (upperStatus == "DEMO")
            {
                query = query.Where(u => u.IsDemoAccount || u.AccountStatus == AccountStatuses.DemoDisabled);
            }
        }

        var totalItems = await query.CountAsync(ct);

        var users = await query
            .OrderByDescending(u => u.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        var userIds = users.Select(u => u.Id).ToList();

        var userRoles = await (from ur in _db.UserRoles.AsNoTracking()
                               join r in _db.Roles.AsNoTracking() on ur.RoleId equals r.Id
                               where userIds.Contains(ur.UserId)
                               select new { ur.UserId, r.Code, r.Name })
                              .ToListAsync(ct);

        var roleMap = userRoles.GroupBy(ur => ur.UserId)
            .ToDictionary(g => g.Key, g => g.Select(x => x.Code).ToList());

        var invitations = await _db.AccountInvitations.AsNoTracking()
            .Where(i => userIds.Contains(i.UserId) && !i.IsAccepted && !i.IsRevoked)
            .GroupBy(i => i.UserId)
            .Select(g => g.OrderByDescending(x => x.CreatedAt).First())
            .ToDictionaryAsync(i => i.UserId, i => i, ct);

        var items = users.Select(u =>
        {
            var roles = roleMap.TryGetValue(u.Id, out var rList) ? rList : new List<string>();
            invitations.TryGetValue(u.Id, out var pendingInvite);

            var computedStatus = u.AccountStatus;
            if (u.IsDemoAccount || u.AccountStatus == AccountStatuses.DemoDisabled)
            {
                computedStatus = AccountStatuses.DemoDisabled;
            }
            else if (!u.IsActive || u.AccountStatus == AccountStatuses.Locked || (u.LockoutEnd.HasValue && u.LockoutEnd.Value > DateTimeOffset.UtcNow))
            {
                computedStatus = AccountStatuses.Locked;
            }

            return new
            {
                id = u.Id,
                userName = u.UserName,
                email = u.Email,
                fullName = u.FullName,
                department = u.Department,
                roles = roles,
                primaryRole = roles.FirstOrDefault() ?? "STUDENT",
                status = computedStatus,
                isActive = u.IsActive,
                emailConfirmed = u.EmailConfirmed,
                isDemoAccount = u.IsDemoAccount,
                participantCode = u.AnonymizedSubjectCode,
                createdAt = u.CreatedAt.ToString("o"),
                invitedAt = u.InvitedAt?.ToString("o"),
                activatedAt = u.ActivatedAt?.ToString("o"),
                hasPendingInvitation = pendingInvite != null && pendingInvite.ExpiresAt > DateTimeOffset.UtcNow
            };
        }).ToList();

        return Ok(new
        {
            items = items,
            page = page,
            pageSize = pageSize,
            totalItems = totalItems,
            totalPages = (int)Math.Ceiling((double)totalItems / pageSize)
        });
    }

    /// <summary>
    /// 2. Tạo tài khoản thành viên mới và gửi thư mời kích hoạt (Admin-only).
    /// </summary>
    [HttpPost]
    public async Task<IActionResult> CreateMember([FromBody] CreateMemberRequest request, CancellationToken ct)
    {
        var adminUserId = User.GetRequiredUserId();

        if (string.IsNullOrWhiteSpace(request.FullName) || string.IsNullOrWhiteSpace(request.Email))
        {
            return BadRequest(new { message = "Họ tên và địa chỉ email là bắt buộc." });
        }

        var normalizedEmail = request.Email.Trim().ToUpperInvariant();
        var normalizedRole = AuthClaimsExtensions.NormalizeRoleCode(request.Role);

        if (!RoleCodes.All.Contains(normalizedRole))
        {
            return BadRequest(new { message = $"Vai trò '{request.Role}' không hợp lệ. Chỉ chấp nhận: ADMIN, LEADERSHIP, LECTURER, STUDENT." });
        }

        if (await _db.Users.AnyAsync(u => u.NormalizedEmail == normalizedEmail, ct))
        {
            return Conflict(new { message = $"Địa chỉ email '{request.Email}' đã tồn tại trong hệ thống." });
        }

        var userName = string.IsNullOrWhiteSpace(request.UserCode)
            ? request.Email.Trim().ToLowerInvariant()
            : request.UserCode.Trim();

        var normalizedUserName = userName.ToUpperInvariant();
        if (await _db.Users.AnyAsync(u => u.NormalizedUserName == normalizedUserName, ct))
        {
            return Conflict(new { message = $"Mã người dùng/Tên đăng nhập '{userName}' đã tồn tại." });
        }

        var targetRole = await _db.Roles.FirstOrDefaultAsync(r => r.Code == normalizedRole, ct);
        if (targetRole == null)
        {
            return BadRequest(new { message = "Không tìm thấy vai trò tương ứng trong hệ thống." });
        }

        var now = DateTimeOffset.UtcNow;
        var newUser = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            UserName = userName,
            NormalizedUserName = normalizedUserName,
            Email = request.Email.Trim().ToLowerInvariant(),
            NormalizedEmail = normalizedEmail,
            FullName = request.FullName.Trim(),
            Department = request.Department?.Trim() ?? "Khoa Công nghệ thông tin",
            EmailConfirmed = false,
            IsActive = false, // Must be activated via invitation token
            AccountStatus = AccountStatuses.Invited,
            IsDemoAccount = false,
            ResearchConsent = false,
            PreferredDashboardMode = DashboardModes.D2RoleAndBehavior,
            // ĐỢT A (A11): tuyệt đối không dùng StudentCode làm AnonymizedSubjectCode
            // (ParticipantCode) — sinh mã ẩn danh độc lập để không lọt MSSV vào CSV M10.
            AnonymizedSubjectCode = GenerateAnonymizedSubjectCode(),
            SecurityStamp = Guid.NewGuid().ToString("N"),
            ConcurrencyStamp = Guid.NewGuid().ToString("N"),
            CreatedAt = now,
            UpdatedAt = now,
            InvitedAt = now
            // G1 P0-5: ActiveRoleId phải được gán SAU khi dòng AspNetUserRoles đã tồn tại —
            // trigger trg_enforce_active_role_membership từ chối INSERT user khi ActiveRoleId
            // chưa có membership tương ứng (23503). Gán ở bước cuối bên dưới.
        };

        _db.Users.Add(newUser);
        await _db.SaveChangesAsync(ct);

        _db.UserRoles.Add(new ApplicationUserRole
        {
            UserId = newUser.Id,
            RoleId = targetRole.Id,
            AssignedAt = now
        });
        await _db.SaveChangesAsync(ct);

        // G1 P0-5: membership đã tồn tại — gán ActiveRoleId an toàn qua trigger
        newUser.ActiveRoleId = targetRole.Id;
        await _db.SaveChangesAsync(ct);

        // If STUDENT role and StudentCode provided, ensure Student profile record
        if (normalizedRole == RoleCodes.Student && !string.IsNullOrWhiteSpace(request.StudentCode))
        {
            var student = await _db.Students.FirstOrDefaultAsync(s => s.StudentCode == request.StudentCode.Trim(), ct);
            if (student == null)
            {
                var defaultClass = await _db.AcademicClasses.FirstOrDefaultAsync(c => c.ClassCode == "CNTTK23M", ct);
                student = new Student
                {
                    Id = Guid.NewGuid(),
                    UserId = newUser.Id,
                    StudentCode = request.StudentCode.Trim(),
                    Major = newUser.Department,
                    DateOfBirth = "2005-01-01",
                    Gender = "Nam",
                    AcademicClassId = defaultClass?.Id ?? Guid.NewGuid(),
                    CurrentGpa = 3.0,
                    TotalCredits = 15,
                    AcademicStatus = AcademicStatuses.Normal
                };
                _db.Students.Add(student);
            }
            else
            {
                student.UserId = newUser.Id;
            }
        }

        // Generate cryptographically secure invitation token (64 hex characters)
        var rawToken = AdminBootstrapService.GenerateSecureToken();
        var tokenHash = AdminBootstrapService.ComputeSha256Hash(rawToken);

        var invitation = new AccountInvitation
        {
            Id = Guid.NewGuid(),
            UserId = newUser.Id,
            TokenHash = tokenHash,
            InvitedByUserId = adminUserId,
            ExpiresAt = now.AddHours(48), // Valid for 48 hours
            IsAccepted = false,
            IsRevoked = false,
            CreatedAt = now
        };

        _db.AccountInvitations.Add(invitation);
        await _db.SaveChangesAsync(ct);

        // Send Invitation Email
        var frontendUrl = Environment.GetEnvironmentVariable("FRONTEND_BASE_URL")
                          ?? _config["App:FrontendBaseUrl"]
                          ?? "http://localhost:3005";

        var invitationUrl = $"{frontendUrl}/accept-invitation?token={rawToken}";
        var roleDisplayName = targetRole.Name ?? normalizedRole;

        await _emailService.SendMemberInvitationAsync(
            newUser.Email,
            newUser.FullName,
            roleDisplayName,
            invitationUrl,
            expiryHours: 48,
            ct);

        _logger.LogInformation("[ADMIN] Đã tạo tài khoản {Email} (Role: {Role}) và gửi thư mời kích hoạt.", newUser.Email, normalizedRole);

        return StatusCode(StatusCodes.Status201Created, new
        {
            success = true,
            message = $"Đã tạo tài khoản thành viên cho '{newUser.FullName}' và gửi thư mời kích hoạt tới email {newUser.Email}.",
            userId = newUser.Id,
            email = newUser.Email,
            role = normalizedRole,
            invitationSent = true,
            invitationExpiresAt = invitation.ExpiresAt.ToString("o")
        });
    }

    /// <summary>
    /// 3. Xem chi tiết thông tin một tài khoản.
    /// </summary>
    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetAccountDetail([FromRoute] Guid id, CancellationToken ct)
    {
        var user = await _db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == id, ct);
        if (user == null)
        {
            return NotFound(new { message = "Không tìm thấy tài khoản người dùng." });
        }

        var roles = await (from ur in _db.UserRoles.AsNoTracking()
                           join r in _db.Roles.AsNoTracking() on ur.RoleId equals r.Id
                           where ur.UserId == id
                           select new { r.Id, r.Code, r.Name }).ToListAsync(ct);

        var pendingInvitation = await _db.AccountInvitations.AsNoTracking()
            .Where(i => i.UserId == id && !i.IsAccepted && !i.IsRevoked)
            .OrderByDescending(i => i.CreatedAt)
            .FirstOrDefaultAsync(ct);

        var studentProfile = await _db.Students.AsNoTracking()
            .Include(s => s.AcademicClass)
            .FirstOrDefaultAsync(s => s.UserId == id, ct);

        return Ok(new
        {
            id = user.Id,
            userName = user.UserName,
            email = user.Email,
            fullName = user.FullName,
            department = user.Department,
            roles = roles.Select(r => r.Code).ToList(),
            roleNames = roles.Select(r => r.Name).ToList(),
            status = user.AccountStatus,
            isActive = user.IsActive,
            emailConfirmed = user.EmailConfirmed,
            isDemoAccount = user.IsDemoAccount,
            lockoutEnd = user.LockoutEnd?.ToString("o"),
            createdAt = user.CreatedAt.ToString("o"),
            invitedAt = user.InvitedAt?.ToString("o"),
            activatedAt = user.ActivatedAt?.ToString("o"),
            studentProfile = studentProfile == null ? null : new
            {
                studentCode = studentProfile.StudentCode,
                className = studentProfile.AcademicClass?.ClassName,
                gpa = studentProfile.CurrentGpa
            },
            invitation = pendingInvitation == null ? null : new
            {
                isPending = pendingInvitation.ExpiresAt > DateTimeOffset.UtcNow,
                expiresAt = pendingInvitation.ExpiresAt.ToString("o")
            }
        });
    }

    /// <summary>
    /// 4. Chỉnh sửa thông tin thành viên (Họ tên, Đơn vị/Khoa, Tên đăng nhập, Mã ẩn danh và Vai trò).
    /// </summary>
    [HttpPut("{id:guid}")]
    public async Task<IActionResult> UpdateMember(
        [FromRoute] Guid id,
        [FromBody] UpdateMemberRequest request,
        CancellationToken ct)
    {
        var adminUserId = User.GetRequiredUserId();
        var user = await _db.Users.FirstOrDefaultAsync(u => u.Id == id, ct);
        if (user == null)
        {
            return NotFound(new { message = "Không tìm thấy tài khoản người dùng." });
        }

        if (!string.IsNullOrWhiteSpace(request.FullName))
        {
            user.FullName = request.FullName.Trim();
        }

        if (request.Department != null)
        {
            user.Department = request.Department.Trim();
        }

        if (!string.IsNullOrWhiteSpace(request.UserName))
        {
            var newUserName = request.UserName.Trim();
            var normalized = newUserName.ToUpperInvariant();
            if (normalized != user.NormalizedUserName)
            {
                if (await _db.Users.AnyAsync(u => u.Id != id && u.NormalizedUserName == normalized, ct))
                {
                    return Conflict(new { message = $"Mã người dùng '{newUserName}' đã được sử dụng bởi tài khoản khác." });
                }
                user.UserName = newUserName;
                user.NormalizedUserName = normalized;
            }
        }

        if (request.AnonymizedSubjectCode != null)
        {
            user.AnonymizedSubjectCode = string.IsNullOrWhiteSpace(request.AnonymizedSubjectCode)
                ? null
                : request.AnonymizedSubjectCode.Trim();
        }

        if (!string.IsNullOrWhiteSpace(request.Role))
        {
            var normalizedRole = AuthClaimsExtensions.NormalizeRoleCode(request.Role);
            if (!RoleCodes.All.Contains(normalizedRole))
            {
                return BadRequest(new { message = $"Vai trò '{request.Role}' không hợp lệ." });
            }

            if (adminUserId == id && normalizedRole != RoleCodes.Admin)
            {
                return BadRequest(new { message = "Bạn không thể tự hạ quyền Quản trị viên (ADMIN) của chính mình." });
            }

            var targetRole = await _db.Roles.FirstOrDefaultAsync(r => r.Code == normalizedRole, ct);
            if (targetRole != null)
            {
                var currentUserRoles = await _db.UserRoles.Where(ur => ur.UserId == id).ToListAsync(ct);
                _db.UserRoles.RemoveRange(currentUserRoles);

                _db.UserRoles.Add(new ApplicationUserRole
                {
                    UserId = id,
                    RoleId = targetRole.Id,
                    AssignedAt = DateTimeOffset.UtcNow
                });
                user.ActiveRoleId = targetRole.Id;
            }
        }

        user.UpdatedAt = DateTimeOffset.UtcNow;
        await _db.SaveChangesAsync(ct);

        return Ok(new { success = true, message = $"Đã cập nhật thông tin tài khoản '{user.FullName}' thành công." });
    }

    /// <summary>
    /// 4b. Xóa tài khoản thông minh (Smart Safe Delete):
    /// - Nếu chưa có dữ liệu nghiên cứu/học vụ: Xóa vĩnh viễn (Hard Delete).
    /// - Nếu đã có dữ liệu nghiên cứu/học vụ: Vô hiệu hóa vĩnh viễn (Soft Delete) để bảo toàn khóa ngoại.
    /// </summary>
    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> DeleteAccount([FromRoute] Guid id, CancellationToken ct)
    {
        var adminUserId = User.GetRequiredUserId();
        if (adminUserId == id)
        {
            return BadRequest(new { message = "Bạn không thể tự xóa tài khoản Quản trị viên đang đăng nhập của chính mình." });
        }

        var user = await _db.Users.FirstOrDefaultAsync(u => u.Id == id, ct);
        if (user == null)
        {
            return NotFound(new { message = "Không tìm thấy tài khoản người dùng." });
        }

        // Check foreign key links in academic & research tables
        bool hasHistoricalData =
            await _db.UserInteractions.AnyAsync(x => x.UserId == id, ct) ||
            await _db.WidgetFeedbacks.AnyAsync(x => x.UserId == id, ct) ||
            await _db.Students.AnyAsync(x => x.UserId == id, ct) ||
            await _db.ExperimentSubjectMappings.AnyAsync(x => x.UserId == id, ct) ||
            await _db.AcademicClasses.AnyAsync(x => x.AdvisorUserId == id, ct) ||
            await _db.Courses.AnyAsync(x => x.LecturerUserId == id, ct);

        if (!hasHistoricalData)
        {
            // Tier A: Hard Delete (Safe because no academic/research records depend on this user)
            var invites = await _db.AccountInvitations.Where(i => i.UserId == id).ToListAsync(ct);
            _db.AccountInvitations.RemoveRange(invites);

            var invitedOthers = await _db.AccountInvitations.Where(i => i.InvitedByUserId == id).ToListAsync(ct);
            foreach (var inv in invitedOthers) inv.InvitedByUserId = null;

            var otps = await _db.LoginOtpChallenges.Where(o => o.UserId == id).ToListAsync(ct);
            _db.LoginOtpChallenges.RemoveRange(otps);

            var resets = await _db.PasswordResetTokens.Where(p => p.UserId == id).ToListAsync(ct);
            _db.PasswordResetTokens.RemoveRange(resets);

            var prefs = await _db.UserPreferences.Where(p => p.UserId == id).ToListAsync(ct);
            _db.UserPreferences.RemoveRange(prefs);

            var layouts = await _db.DashboardLayouts.Where(l => l.UserId == id).ToListAsync(ct);
            _db.DashboardLayouts.RemoveRange(layouts);

            var recs = await _db.Recommendations.Where(r => r.UserId == id).ToListAsync(ct);
            _db.Recommendations.RemoveRange(recs);

            var roles = await _db.UserRoles.Where(r => r.UserId == id).ToListAsync(ct);
            _db.UserRoles.RemoveRange(roles);

            _db.Users.Remove(user);
            await _db.SaveChangesAsync(ct);

            _logger.LogInformation("[ADMIN DELETE] Đã xóa vĩnh viễn tài khoản {Email} (Hard Delete).", user.Email);

            return Ok(new
            {
                success = true,
                deleteMode = "HARD_DELETE",
                message = $"Đã xóa vĩnh viễn tài khoản '{user.FullName}' ({user.Email}) khỏi hệ thống."
            });
        }
        else
        {
            // Tier B: Soft Delete / Permanent Deactivation to preserve foreign keys in research data
            var pendingInvites = await _db.AccountInvitations
                .Where(i => i.UserId == id && !i.IsAccepted && !i.IsRevoked)
                .ToListAsync(ct);
            foreach (var inv in pendingInvites)
            {
                inv.IsRevoked = true;
                inv.RevokedAt = DateTimeOffset.UtcNow;
            }

            user.IsActive = false;
            user.EmailConfirmed = false;
            user.AccountStatus = AccountStatuses.Locked;
            user.PasswordHash = null;
            user.LockoutEnabled = true;
            user.LockoutEnd = DateTimeOffset.MaxValue;
            user.UpdatedAt = DateTimeOffset.UtcNow;

            await _db.SaveChangesAsync(ct);

            _logger.LogInformation("[ADMIN SOFT-DELETE] Đã vô hiệu hóa vĩnh viễn tài khoản {Email} (Soft Delete do có dữ liệu thực nghiệm).", user.Email);

            return Ok(new
            {
                success = true,
                deleteMode = "SOFT_DELETE",
                message = $"Tài khoản '{user.FullName}' đã gắn với dữ liệu nghiên cứu/học vụ nên được chuyển sang trạng thái Khóa & Vô hiệu hóa vĩnh viễn (Soft Delete) để bảo toàn dữ liệu lịch sử."
            });
        }
    }

    /// <summary>
    /// 5. Khóa (LOCK) hoặc Mở khóa (UNLOCK) tài khoản thành viên.
    /// </summary>
    [HttpPatch("{id:guid}/status")]
    public async Task<IActionResult> ChangeAccountStatus(
        [FromRoute] Guid id,
        [FromBody] AccountStatusChangeRequest request,
        CancellationToken ct)
    {
        var adminUserId = User.GetRequiredUserId();
        if (adminUserId == id)
        {
            return BadRequest(new { message = "Bạn không thể tự khóa hoặc vô hiệu hóa tài khoản của chính mình." });
        }

        var user = await _db.Users.FirstOrDefaultAsync(u => u.Id == id, ct);
        if (user == null)
        {
            return NotFound(new { message = "Không tìm thấy tài khoản người dùng." });
        }

        var action = request.Action.Trim().ToUpperInvariant();
        if (action == "LOCK" || action == "DEACTIVATE")
        {
            user.IsActive = false;
            user.IsDemoAccount = false;
            user.AccountStatus = AccountStatuses.Locked;
            user.LockoutEnd = DateTimeOffset.MaxValue;
            user.UpdatedAt = DateTimeOffset.UtcNow;
            await _db.SaveChangesAsync(ct);

            await _emailService.SendAccountStatusNoticeAsync(
                user.Email!,
                user.FullName,
                "Tài khoản bị tạm khóa",
                "Tài khoản của bạn đã bị tạm khóa bởi Quản trị viên. Vui lòng liên hệ ban quản trị để được hỗ trợ.",
                ct);

            return Ok(new { success = true, status = AccountStatuses.Locked, message = $"Đã khóa tài khoản '{user.FullName}' thành công." });
        }
        else if (action == "UNLOCK" || action == "ACTIVATE")
        {
            user.IsActive = true;
            user.IsDemoAccount = false;
            user.AccountStatus = string.IsNullOrWhiteSpace(user.PasswordHash) ? AccountStatuses.Invited : AccountStatuses.Active;
            user.LockoutEnd = null;
            user.AccessFailedCount = 0;
            user.UpdatedAt = DateTimeOffset.UtcNow;
            await _db.SaveChangesAsync(ct);

            await _emailService.SendAccountStatusNoticeAsync(
                user.Email!,
                user.FullName,
                "Tài khoản đã được mở khóa",
                "Tài khoản của bạn đã được mở khóa thành công. Bạn có thể đăng nhập bình thường vào hệ thống.",
                ct);

            return Ok(new { success = true, status = user.AccountStatus, message = $"Đã mở khóa tài khoản '{user.FullName}' thành công." });
        }

        return BadRequest(new { message = "Hành động không hợp lệ. Chỉ chấp nhận: LOCK, UNLOCK, ACTIVATE, DEACTIVATE." });
    }

    /// <summary>
    /// 6. Gửi lại thư mời kích hoạt cho tài khoản đang ở trạng thái INVITED.
    /// </summary>
    [HttpPost("{id:guid}/resend-invitation")]
    public async Task<IActionResult> ResendInvitation([FromRoute] Guid id, CancellationToken ct)
    {
        var adminUserId = User.GetRequiredUserId();
        var user = await _db.Users.FirstOrDefaultAsync(u => u.Id == id, ct);
        if (user == null)
        {
            return NotFound(new { message = "Không tìm thấy tài khoản người dùng." });
        }

        if (user.EmailConfirmed && user.AccountStatus == AccountStatuses.Active)
        {
            return BadRequest(new { message = "Tài khoản này đã được kích hoạt trước đó." });
        }

        // Revoke any previous pending invitation
        var existingInvites = await _db.AccountInvitations
            .Where(i => i.UserId == id && !i.IsAccepted && !i.IsRevoked)
            .ToListAsync(ct);

        foreach (var inv in existingInvites)
        {
            inv.IsRevoked = true;
            inv.RevokedAt = DateTimeOffset.UtcNow;
        }

        var rawToken = AdminBootstrapService.GenerateSecureToken();
        var tokenHash = AdminBootstrapService.ComputeSha256Hash(rawToken);
        var now = DateTimeOffset.UtcNow;

        var newInvite = new AccountInvitation
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            TokenHash = tokenHash,
            InvitedByUserId = adminUserId,
            ExpiresAt = now.AddHours(48),
            IsAccepted = false,
            IsRevoked = false,
            CreatedAt = now
        };

        _db.AccountInvitations.Add(newInvite);
        user.AccountStatus = AccountStatuses.Invited;
        user.InvitedAt = now;
        user.UpdatedAt = now;
        await _db.SaveChangesAsync(ct);

        var frontendUrl = Environment.GetEnvironmentVariable("FRONTEND_BASE_URL")
                          ?? _config["App:FrontendBaseUrl"]
                          ?? "http://localhost:3005";

        var invitationUrl = $"{frontendUrl}/accept-invitation?token={rawToken}";
        var role = await (from ur in _db.UserRoles
                          join r in _db.Roles on ur.RoleId equals r.Id
                          where ur.UserId == id
                          select r.Name).FirstOrDefaultAsync(ct) ?? "Thành viên";

        await _emailService.SendMemberInvitationAsync(
            user.Email!,
            user.FullName,
            role,
            invitationUrl,
            expiryHours: 48,
            ct);

        return Ok(new
        {
            success = true,
            message = $"Đã gửi lại email thư mời kích hoạt mới tới '{user.Email}'.",
            expiresAt = newInvite.ExpiresAt.ToString("o")
        });
    }

    /// <summary>
    /// 7. Thu hồi lời mời kích hoạt chưa sử dụng.
    /// </summary>
    [HttpPost("{id:guid}/revoke-invitation")]
    public async Task<IActionResult> RevokeInvitation([FromRoute] Guid id, CancellationToken ct)
    {
        var invites = await _db.AccountInvitations
            .Where(i => i.UserId == id && !i.IsAccepted && !i.IsRevoked)
            .ToListAsync(ct);

        if (!invites.Any())
        {
            return BadRequest(new { message = "Không tìm thấy thư mời nào đang chờ xử lý để thu hồi." });
        }

        foreach (var inv in invites)
        {
            inv.IsRevoked = true;
            inv.RevokedAt = DateTimeOffset.UtcNow;
        }

        await _db.SaveChangesAsync(ct);
        return Ok(new { success = true, message = "Đã thu hồi thư mời kích hoạt thành công." });
    }

    public record TestEmailRequest(string? TargetEmail);

    /// <summary>
    /// 8. Gửi email thử nghiệm để kiểm tra kết nối SMTP Gmail thực tế.
    /// </summary>
    [HttpPost("test-email")]
    public async Task<IActionResult> TestEmail([FromBody] TestEmailRequest? request, CancellationToken ct)
    {
        var currentAdminEmail = User.FindFirst(ClaimTypes.Email)?.Value;
        var targetEmail = !string.IsNullOrWhiteSpace(request?.TargetEmail)
            ? request.TargetEmail.Trim()
            : currentAdminEmail;

        if (string.IsNullOrWhiteSpace(targetEmail) || !targetEmail.Contains('@'))
        {
            return BadRequest(new { message = "Vui lòng nhập địa chỉ email hợp lệ để nhận thử nghiệm." });
        }

        var (success, message) = await _emailService.SendTestEmailAsync(targetEmail, ct);
        if (!success)
        {
            return BadRequest(new { success = false, message });
        }

        return Ok(new { success = true, message });
    }

    /// <summary>
    /// ĐỢT A (A11): sinh mã ẩn danh độc lập, tuyệt đối không dẫn xuất từ StudentCode (MSSV)
    /// để không lộ định danh thật của người tham gia qua ParticipantCode / CSV M10.
    /// </summary>
    private static string GenerateAnonymizedSubjectCode()
    {
        return $"SUBJ_{Guid.NewGuid().ToString("N")[..8].ToUpperInvariant()}";
    }
}
