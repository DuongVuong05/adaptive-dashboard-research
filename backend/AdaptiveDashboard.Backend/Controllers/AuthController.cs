using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using AdaptiveDashboard.Backend.Data;
using AdaptiveDashboard.Backend.Entities;
using AdaptiveDashboard.Backend.Models;
using AdaptiveDashboard.Backend.Security;
using AdaptiveDashboard.Backend.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace AdaptiveDashboard.Backend.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class AuthController : ControllerBase
{
    private readonly ApplicationDbContext _db;
    private readonly IConfiguration _config;
    private readonly IPasswordHasher<ApplicationUser> _hasher;
    private readonly ITokenRevocationService _revocationService;
    private readonly IEmailService _emailService;
    private readonly ILogger<AuthController> _logger;
    private readonly SecurityTransportOptions _transportOptions;

    public AuthController(
        ApplicationDbContext db,
        IConfiguration config,
        IPasswordHasher<ApplicationUser> hasher,
        ITokenRevocationService revocationService,
        IEmailService emailService,
        ILogger<AuthController> logger,
        IOptions<SecurityTransportOptions> transportOptions)
    {
        _db = db;
        _config = config;
        _hasher = hasher;
        _revocationService = revocationService;
        _emailService = emailService;
        _logger = logger;
        _transportOptions = transportOptions.Value;
    }

    public record LoginRequest(string UsernameOrEmail, string Password, string? RequestedRole = null);
    public record VerifyOtpRequest(string ChallengeToken, string Otp);
    public record ResendOtpRequest(string ChallengeToken);
    public record AcceptInvitationRequest(string Token, string Password, string ConfirmPassword);
    public record ForgotPasswordRequest(string Email);
    public record ResetPasswordRequest(string Token, string NewPassword, string ConfirmPassword);
    public record ResendVerificationRequest(string Email);
    public record SwitchRoleRequest(string RoleIdOrCode);

    /// <summary>
    /// Đăng nhập tài khoản.
    /// Nếu là ADMIN: Bắt buộc gửi mã xác thực 2FA OTP qua Email (không cấp JWT trước khi qua OTP).
    /// Nếu là Thành viên thông thường: Kiểm tra kích hoạt và cấp JWT access token.
    /// </summary>
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitPolicies.AuthLogin)]
    [HttpPost("login")]
    public async Task<IActionResult> Login([FromBody] LoginRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.UsernameOrEmail) || string.IsNullOrWhiteSpace(request.Password))
        {
            return BadRequest(new { message = "Tên đăng nhập/Email và mật khẩu không được để trống." });
        }

        var normalized = request.UsernameOrEmail.Trim().ToUpperInvariant();
        var user = await _db.Users
            .FirstOrDefaultAsync(u => u.NormalizedUserName == normalized || u.NormalizedEmail == normalized, ct);

        // Security: Generic error message to prevent user enumeration
        if (user == null)
        {
            return Unauthorized(new { message = "Thông tin đăng nhập không hợp lệ hoặc tài khoản chưa sẵn sàng." });
        }

        // Demo account lockout check
        if (user.IsDemoAccount || user.AccountStatus == AccountStatuses.DemoDisabled)
        {
            return Unauthorized(new { message = "Tài khoản demo đã bị vô hiệu hóa trong hệ thống thực tế." });
        }

        // Account status check
        if (user.AccountStatus == AccountStatuses.Invited || user.AccountStatus == AccountStatuses.PendingActivation)
        {
            return Unauthorized(new
            {
                message = "Tài khoản chưa được kích hoạt. Vui lòng kiểm tra email thư mời để thiết lập mật khẩu và kích hoạt tài khoản.",
                requiresEmailVerification = true
            });
        }

        if (!user.IsActive || user.AccountStatus == AccountStatuses.Locked)
        {
            return Unauthorized(new { message = "Tài khoản đã bị tạm khóa hoặc vô hiệu hóa. Vui lòng liên hệ Quản trị viên." });
        }

        if (user.LockoutEnd.HasValue && user.LockoutEnd.Value > DateTimeOffset.UtcNow)
        {
            var remaining = Math.Ceiling((user.LockoutEnd.Value - DateTimeOffset.UtcNow).TotalMinutes);
            return Unauthorized(new
            {
                message = $"Tài khoản đang tạm khóa do nhập sai mật khẩu nhiều lần. Vui lòng thử lại sau {remaining} phút."
            });
        }

        if (string.IsNullOrWhiteSpace(user.PasswordHash))
        {
            return Unauthorized(new { message = "Tài khoản chưa được thiết lập mật khẩu hợp lệ. Vui lòng kiểm tra email kích hoạt." });
        }

        var verifyResult = _hasher.VerifyHashedPassword(user, user.PasswordHash, request.Password);
        if (verifyResult == PasswordVerificationResult.Failed)
        {
            user.AccessFailedCount += 1;
            if (user.AccessFailedCount >= 5)
            {
                user.LockoutEnd = DateTimeOffset.UtcNow.AddMinutes(15);
            }
            user.UpdatedAt = DateTimeOffset.UtcNow;
            await _db.SaveChangesAsync(ct);

            return Unauthorized(new { message = "Tên đăng nhập hoặc mật khẩu không chính xác." });
        }

        // Reset failed count on successful password check
        if (user.AccessFailedCount > 0 || user.LockoutEnd.HasValue)
        {
            user.AccessFailedCount = 0;
            user.LockoutEnd = null;
        }

        var assignedRoles = await (from ur in _db.UserRoles
                                   join r in _db.Roles on ur.RoleId equals r.Id
                                   where ur.UserId == user.Id
                                   orderby r.Code
                                   select new { r.Id, r.Code, r.Name })
                                  .ToListAsync(ct);

        if (!assignedRoles.Any())
        {
            return Unauthorized(new { message = "Tài khoản chưa được phân vai trò hợp lệ trong hệ thống." });
        }

        bool isAdmin = assignedRoles.Any(r => r.Code.Equals(RoleCodes.Admin, StringComparison.OrdinalIgnoreCase));

        // Mandatory Email Verification Check for non-admin accounts
        if (!isAdmin)
        {
            if (!user.EmailConfirmed)
            {
                return Unauthorized(new
                {
                    message = "Email chưa được xác thực (IsEmailVerified = false). Vui lòng xác thực email để kích hoạt tài khoản.",
                    requiresEmailVerification = true
                });
            }

            if (user.AccountStatus != AccountStatuses.Active)
            {
                return Unauthorized(new
                {
                    message = "Tài khoản chưa ở trạng thái ACTIVE. Vui lòng kích hoạt qua email."
                });
            }
        }

        // ========================================================
        // ADMIN MANDATORY 2FA EMAIL OTP FLOW
        // Không cấp JWT Token cho đến khi xác thực OTP thành công!
        // ========================================================
        if (isAdmin)
        {
            // Invalidate any older unused login challenge for this admin
            var oldChallenges = await _db.LoginOtpChallenges
                .Where(c => c.UserId == user.Id && !c.IsUsed && c.Purpose == "ADMIN_LOGIN")
                .ToListAsync(ct);

            foreach (var oc in oldChallenges)
            {
                oc.IsUsed = true;
                oc.UsedAt = DateTimeOffset.UtcNow;
            }

            var otpCode = AdminBootstrapService.GenerateNumericOtp();
            var otpHashed = AdminBootstrapService.ComputeSha256Hash(otpCode);
            var challengeToken = AdminBootstrapService.GenerateSecureToken();
            var expiresAt = DateTimeOffset.UtcNow.AddMinutes(5);

            var challenge = new LoginOtpChallenge
            {
                Id = Guid.NewGuid(),
                UserId = user.Id,
                OtpHashed = otpHashed,
                ChallengeToken = challengeToken,
                Purpose = "ADMIN_LOGIN",
                ExpiresAt = expiresAt,
                AttemptsCount = 0,
                IsUsed = false,
                ResendCount = 0,
                CreatedAt = DateTimeOffset.UtcNow
            };

            _db.LoginOtpChallenges.Add(challenge);
            await _db.SaveChangesAsync(ct);

            // Send OTP email
            await _emailService.SendAdminLoginOtpAsync(
                user.Email!,
                user.FullName,
                otpCode,
                expiryMinutes: 5,
                ct);

            _logger.LogInformation("[2FA OTP] Đã phát hành challenge OTP đăng nhập cho Admin: {Email}", user.Email);

            return Ok(new
            {
                requiresOtp = true,
                challengeToken = challengeToken,
                maskedEmail = AdminBootstrapService.MaskEmail(user.Email!),
                expiresInSeconds = 300,
                message = "Mã xác thực OTP đã được gửi đến email quản trị của bạn."
            });
        }

        // ========================================================
        // REGULAR MEMBER LOGIN (LEADERSHIP, LECTURER, STUDENT)
        // ========================================================
        var selectedRole = assignedRoles.First();
        if (!string.IsNullOrWhiteSpace(request.RequestedRole))
        {
            var requestedCode = AuthClaimsExtensions.NormalizeRoleCode(request.RequestedRole);
            var matchedRole = assignedRoles.FirstOrDefault(r => r.Code.Equals(requestedCode, StringComparison.OrdinalIgnoreCase));
            if (matchedRole == null)
            {
                return StatusCode(StatusCodes.Status403Forbidden, new
                {
                    message = "Tài khoản của bạn không có quyền truy cập vào vai trò đã yêu cầu."
                });
            }
            selectedRole = matchedRole;
        }
        else if (user.ActiveRoleId.HasValue)
        {
            var activeMatch = assignedRoles.FirstOrDefault(r => r.Id == user.ActiveRoleId.Value);
            if (activeMatch != null)
            {
                selectedRole = activeMatch;
            }
        }

        if (user.ActiveRoleId != selectedRole.Id)
        {
            user.ActiveRoleId = selectedRole.Id;
            user.UpdatedAt = DateTimeOffset.UtcNow;
        }

        await _db.SaveChangesAsync(ct);

        var (tokenString, jwtExpiresAt) = GenerateJwtToken(user, selectedRole.Code);
        AppendAccessTokenCookie(tokenString, jwtExpiresAt);

        return Ok(new
        {
            requiresOtp = false,
            token = tokenString,
            expiresAt = jwtExpiresAt.ToString("o"),
            user = new
            {
                id = user.Id,
                userName = user.UserName,
                email = user.Email,
                fullName = user.FullName,
                department = user.Department,
                activeRole = selectedRole.Code.ToUpperInvariant(),
                roles = assignedRoles.Select(r => r.Code.ToUpperInvariant()).ToArray(),
                researchConsent = user.ResearchConsent,
                participantCode = user.AnonymizedSubjectCode
            }
        });
    }

    /// <summary>
    /// Bước 2 trong Đăng nhập Admin: Xác minh mã OTP 6 chữ số gửi qua email.
    /// Cấp JWT Token truy cập khi và chỉ khi OTP hợp lệ.
    /// </summary>
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitPolicies.AuthTokenVerify)]
    [HttpPost("verify-otp")]
    public async Task<IActionResult> VerifyOtp([FromBody] VerifyOtpRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.ChallengeToken) || string.IsNullOrWhiteSpace(request.Otp))
        {
            return BadRequest(new { message = "Mã phiên xác thực (Challenge Token) và mã OTP không được để trống." });
        }

        var challenge = await _db.LoginOtpChallenges
            .Include(c => c.User)
            .FirstOrDefaultAsync(c => c.ChallengeToken == request.ChallengeToken.Trim(), ct);

        if (challenge == null || challenge.Purpose != "ADMIN_LOGIN")
        {
            return BadRequest(new { message = "Phiên xác thực OTP không tồn tại hoặc đã bị hủy." });
        }

        if (challenge.IsUsed)
        {
            return BadRequest(new { message = "Mã OTP này đã được sử dụng. Vui lòng đăng nhập lại." });
        }

        if (challenge.ExpiresAt < DateTimeOffset.UtcNow)
        {
            return BadRequest(new { message = "Mã OTP đã hết hạn (hiệu lực trong 5 phút). Vui lòng yêu cầu gửi lại mã mới." });
        }

        if (challenge.AttemptsCount >= 5)
        {
            return BadRequest(new { message = "Bạn đã nhập sai OTP quá 5 lần. Phiên xác thực bị hủy vì lý do an toàn." });
        }

        var incomingHash = AdminBootstrapService.ComputeSha256Hash(request.Otp.Trim());
        if (!string.Equals(challenge.OtpHashed, incomingHash, StringComparison.OrdinalIgnoreCase))
        {
            challenge.AttemptsCount += 1;
            await _db.SaveChangesAsync(ct);

            int remaining = Math.Max(0, 5 - challenge.AttemptsCount);
            return BadRequest(new
            {
                message = $"Mã OTP không chính xác. Bạn còn {remaining} lần thử.",
                remainingAttempts = remaining
            });
        }

        // OTP verified successfully
        challenge.IsUsed = true;
        challenge.UsedAt = DateTimeOffset.UtcNow;

        var user = challenge.User;
        if (!user.IsActive || user.AccountStatus == AccountStatuses.Locked)
        {
            await _db.SaveChangesAsync(ct);
            return Unauthorized(new { message = "Tài khoản Quản trị viên đã bị vô hiệu hóa." });
        }

        var assignedRoles = await (from ur in _db.UserRoles
                                   join r in _db.Roles on ur.RoleId equals r.Id
                                   where ur.UserId == user.Id
                                   orderby r.Code
                                   select new { r.Id, r.Code, r.Name })
                                  .ToListAsync(ct);

        var adminRole = assignedRoles.FirstOrDefault(r => r.Code.Equals(RoleCodes.Admin, StringComparison.OrdinalIgnoreCase));
        if (adminRole == null)
        {
            await _db.SaveChangesAsync(ct);
            return StatusCode(StatusCodes.Status403Forbidden, new { message = "Tài khoản không có quyền Quản trị viên." });
        }

        user.ActiveRoleId = adminRole.Id;
        user.EmailConfirmed = true; // Xác minh quyền sở hữu email của Quản trị viên qua mã OTP thực tế
        user.AccountStatus = AccountStatuses.Active;
        user.IsActive = true;
        user.UpdatedAt = DateTimeOffset.UtcNow;
        await _db.SaveChangesAsync(ct);

        var (tokenString, expiresAt) = GenerateJwtToken(user, RoleCodes.Admin);
        AppendAccessTokenCookie(tokenString, expiresAt);

        _logger.LogInformation("[2FA SUCCESS] Admin {Email} xác thực OTP thành công. Phiên làm việc bắt đầu.", user.Email);

        return Ok(new
        {
            success = true,
            token = tokenString,
            expiresAt = expiresAt.ToString("o"),
            user = new
            {
                id = user.Id,
                userName = user.UserName,
                email = user.Email,
                fullName = user.FullName,
                department = user.Department,
                activeRole = RoleCodes.Admin,
                roles = assignedRoles.Select(r => r.Code.ToUpperInvariant()).ToArray(),
                researchConsent = user.ResearchConsent,
                participantCode = user.AnonymizedSubjectCode
            }
        });
    }

    /// <summary>
    /// Gửi lại mã OTP qua email cho phiên xác thực Admin.
    /// Có thời gian chờ (cooldown 60s) và giới hạn tối đa 3 lần gửi lại.
    /// </summary>
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitPolicies.AuthEmailTrigger)]
    [HttpPost("resend-otp")]
    public async Task<IActionResult> ResendOtp([FromBody] ResendOtpRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.ChallengeToken))
        {
            return BadRequest(new { message = "Mã phiên xác thực không hợp lệ." });
        }

        var challenge = await _db.LoginOtpChallenges
            .Include(c => c.User)
            .FirstOrDefaultAsync(c => c.ChallengeToken == request.ChallengeToken.Trim(), ct);

        if (challenge == null || challenge.IsUsed || challenge.Purpose != "ADMIN_LOGIN")
        {
            return BadRequest(new { message = "Phiên xác thực không tồn tại hoặc đã hoàn tất." });
        }

        // Enforce 60-second cooldown
        if (challenge.LastResentAt.HasValue)
        {
            var elapsed = DateTimeOffset.UtcNow - challenge.LastResentAt.Value;
            if (elapsed < TimeSpan.FromSeconds(60))
            {
                var waitSeconds = Math.Ceiling((TimeSpan.FromSeconds(60) - elapsed).TotalSeconds);
                return BadRequest(new
                {
                    message = $"Vui lòng đợi {waitSeconds} giây trước khi yêu cầu gửi lại mã OTP.",
                    cooldownSeconds = waitSeconds
                });
            }
        }

        if (challenge.ResendCount >= 3)
        {
            return BadRequest(new { message = "Bạn đã vượt quá giới hạn gửi lại OTP (3 lần). Vui lòng đăng nhập lại." });
        }

        var newOtp = AdminBootstrapService.GenerateNumericOtp();
        challenge.OtpHashed = AdminBootstrapService.ComputeSha256Hash(newOtp);
        challenge.ExpiresAt = DateTimeOffset.UtcNow.AddMinutes(5);
        challenge.LastResentAt = DateTimeOffset.UtcNow;
        challenge.ResendCount += 1;
        challenge.AttemptsCount = 0; // Reset attempts for new OTP

        await _db.SaveChangesAsync(ct);

        await _emailService.SendAdminLoginOtpAsync(
            challenge.User.Email!,
            challenge.User.FullName,
            newOtp,
            expiryMinutes: 5,
            ct);

        _logger.LogInformation("[2FA RESEND] Đã gửi lại mã OTP lần {Count} cho {Email}", challenge.ResendCount, challenge.User.Email);

        return Ok(new
        {
            success = true,
            expiresInSeconds = 300,
            resendCount = challenge.ResendCount,
            message = "Mã OTP mới đã được gửi đến email quản trị của bạn."
        });
    }

    /// <summary>
    /// Tra cứu thông tin thư mời trước khi thành viên thiết lập mật khẩu.
    /// </summary>
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitPolicies.AuthTokenVerify)]
    [HttpGet("invitation-details")]
    public async Task<IActionResult> GetInvitationDetails([FromQuery] string token, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(token))
        {
            return BadRequest(new { message = "Token kích hoạt không được để trống." });
        }

        var tokenHash = AdminBootstrapService.ComputeSha256Hash(token.Trim());
        var invitation = await _db.AccountInvitations
            .Include(i => i.User)
            .FirstOrDefaultAsync(i => i.TokenHash == tokenHash, ct);

        if (invitation == null || invitation.IsRevoked)
        {
            return BadRequest(new { message = "Thư mời không tồn tại hoặc đã bị thu hồi bởi Quản trị viên." });
        }

        if (invitation.IsAccepted)
        {
            return BadRequest(new { message = "Tài khoản này đã được kích hoạt trước đó. Bạn có thể đăng nhập ngay." });
        }

        if (invitation.ExpiresAt < DateTimeOffset.UtcNow)
        {
            return BadRequest(new { message = "Thư mời đã hết thời hạn kích hoạt. Vui lòng liên hệ Quản trị viên để gửi lại lời mời." });
        }

        var user = invitation.User;
        var role = await (from ur in _db.UserRoles
                          join r in _db.Roles on ur.RoleId equals r.Id
                          where ur.UserId == user.Id
                          select r.Name).FirstOrDefaultAsync(ct) ?? "Thành viên";

        return Ok(new
        {
            valid = true,
            email = user.Email,
            fullName = user.FullName,
            department = user.Department,
            role = role,
            expiresAt = invitation.ExpiresAt.ToString("o")
        });
    }

    /// <summary>
    /// Thành viên xác nhận thư mời, thiết lập mật khẩu cá nhân và kích hoạt tài khoản.
    /// </summary>
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitPolicies.AuthTokenVerify)]
    [HttpPost("accept-invitation")]
    public async Task<IActionResult> AcceptInvitation([FromBody] AcceptInvitationRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Token))
        {
            return BadRequest(new { message = "Mã token kích hoạt không được để trống." });
        }

        if (string.IsNullOrWhiteSpace(request.Password) || request.Password.Length < 8)
        {
            return BadRequest(new { message = "Mật khẩu phải có độ dài tối thiểu 8 ký tự." });
        }

        if (request.Password != request.ConfirmPassword)
        {
            return BadRequest(new { message = "Mật khẩu xác nhận không trùng khớp." });
        }

        var tokenHash = AdminBootstrapService.ComputeSha256Hash(request.Token.Trim());
        var invitation = await _db.AccountInvitations
            .Include(i => i.User)
            .FirstOrDefaultAsync(i => i.TokenHash == tokenHash, ct);

        if (invitation == null || invitation.IsRevoked)
        {
            return BadRequest(new { message = "Thư mời không hợp lệ hoặc đã bị thu hồi." });
        }

        if (invitation.IsAccepted)
        {
            return BadRequest(new { message = "Thư mời này đã được chấp nhận và kích hoạt trước đó." });
        }

        if (invitation.ExpiresAt < DateTimeOffset.UtcNow)
        {
            return BadRequest(new { message = "Thư mời đã hết hạn. Vui lòng liên hệ Quản trị viên để nhận thư mời mới." });
        }

        var user = invitation.User;
        var now = DateTimeOffset.UtcNow;

        user.PasswordHash = _hasher.HashPassword(user, request.Password);
        user.EmailConfirmed = true;
        user.IsActive = true;
        user.AccountStatus = AccountStatuses.Active;
        user.ActivatedAt = now;
        user.UpdatedAt = now;

        invitation.IsAccepted = true;
        invitation.AcceptedAt = now;

        await _db.SaveChangesAsync(ct);

        _logger.LogInformation("[INVITE ACCEPTED] Thành viên {Email} đã kích hoạt tài khoản thành công.", user.Email);

        return Ok(new
        {
            success = true,
            message = "Tài khoản của bạn đã được kích hoạt thành công! Bạn có thể tiến hành đăng nhập."
        });
    }

    /// <summary>
    /// Gửi email đặt lại mật khẩu khi quên.
    /// </summary>
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitPolicies.AuthEmailTrigger)]
    [HttpPost("forgot-password")]
    public async Task<IActionResult> ForgotPassword([FromBody] ForgotPasswordRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Email))
        {
            return BadRequest(new { message = "Vui lòng nhập địa chỉ email hợp lệ." });
        }

        var normalized = request.Email.Trim().ToUpperInvariant();
        var user = await _db.Users.FirstOrDefaultAsync(u => u.NormalizedEmail == normalized, ct);

        // Security: Always return generic success to prevent email enumeration attacks
        if (user == null || !user.IsActive || user.IsDemoAccount)
        {
            return Ok(new { message = "Nếu email tồn tại trong hệ thống, hướng dẫn đặt lại mật khẩu đã được gửi đến bạn." });
        }

        // Phase 4.2 (P1-05): per-user email cooldown 60s — prevents SMTP email-bombing while
        // keeping the generic 200 response (anti-enumeration). No additional email is sent.
        var lastResetRequestAt = await _db.PasswordResetTokens
            .Where(t => t.UserId == user.Id)
            .OrderByDescending(t => t.CreatedAt)
            .Select(t => (DateTimeOffset?)t.CreatedAt)
            .FirstOrDefaultAsync(ct);

        if (lastResetRequestAt.HasValue && (DateTimeOffset.UtcNow - lastResetRequestAt.Value) < TimeSpan.FromSeconds(60))
        {
            return Ok(new { message = "Nếu email tồn tại trong hệ thống, hướng dẫn đặt lại mật khẩu đã được gửi đến bạn." });
        }

        var token = AdminBootstrapService.GenerateSecureToken();
        var tokenHash = AdminBootstrapService.ComputeSha256Hash(token);

        var resetToken = new PasswordResetToken
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            TokenHash = tokenHash,
            ExpiresAt = DateTimeOffset.UtcNow.AddHours(2),
            IsUsed = false,
            CreatedAt = DateTimeOffset.UtcNow
        };

        _db.PasswordResetTokens.Add(resetToken);
        await _db.SaveChangesAsync(ct);

        var frontendUrl = Environment.GetEnvironmentVariable("FRONTEND_BASE_URL")
                          ?? _config["App:FrontendBaseUrl"]
                          ?? "http://localhost:3005";

        var resetUrl = $"{frontendUrl}/reset-password?token={token}";
        await _emailService.SendPasswordResetAsync(user.Email!, user.FullName, resetUrl, 2, ct);

        return Ok(new { message = "Nếu email tồn tại trong hệ thống, hướng dẫn đặt lại mật khẩu đã được gửi đến bạn." });
    }

    /// <summary>
    /// Đặt mật khẩu mới qua token xác thực email.
    /// </summary>
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitPolicies.AuthTokenVerify)]
    [HttpPost("reset-password")]
    public async Task<IActionResult> ResetPassword([FromBody] ResetPasswordRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Token))
        {
            return BadRequest(new { message = "Token không được để trống." });
        }

        if (string.IsNullOrWhiteSpace(request.NewPassword) || request.NewPassword.Length < 8)
        {
            return BadRequest(new { message = "Mật khẩu mới phải có tối thiểu 8 ký tự." });
        }

        if (request.NewPassword != request.ConfirmPassword)
        {
            return BadRequest(new { message = "Mật khẩu xác nhận không trùng khớp." });
        }

        var tokenHash = AdminBootstrapService.ComputeSha256Hash(request.Token.Trim());
        var record = await _db.PasswordResetTokens
            .Include(t => t.User)
            .FirstOrDefaultAsync(t => t.TokenHash == tokenHash, ct);

        if (record == null || record.IsUsed || record.ExpiresAt < DateTimeOffset.UtcNow)
        {
            return BadRequest(new { message = "Yêu cầu đặt lại mật khẩu không hợp lệ hoặc đã hết hạn." });
        }

        var user = record.User;
        user.PasswordHash = _hasher.HashPassword(user, request.NewPassword);
        user.UpdatedAt = DateTimeOffset.UtcNow;
        user.AccessFailedCount = 0;
        user.LockoutEnd = null;

        record.IsUsed = true;
        record.UsedAt = DateTimeOffset.UtcNow;

        await _db.SaveChangesAsync(ct);

        return Ok(new { success = true, message = "Mật khẩu đã được cập nhật thành công. Vui lòng đăng nhập lại." });
    }

    /// <summary>
    /// Gửi lại liên kết xác thực/thư mời kích hoạt email cho thành viên chưa kích hoạt.
    /// Có rate limit chống spam, vô hiệu hóa token cũ và sinh token mới ngẫu nhiên.
    /// </summary>
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitPolicies.AuthEmailTrigger)]
    [HttpPost("resend-verification")]
    public async Task<IActionResult> ResendVerification([FromBody] ResendVerificationRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Email))
        {
            return BadRequest(new { message = "Vui lòng nhập địa chỉ email cần xác thực." });
        }

        var normalized = request.Email.Trim().ToUpperInvariant();
        var user = await _db.Users.FirstOrDefaultAsync(u => u.NormalizedEmail == normalized, ct);

        // Security: Always return generic message for non-existent or demo users to prevent enumeration
        if (user == null || user.IsDemoAccount || (!user.IsActive && user.AccountStatus == AccountStatuses.Locked))
        {
            return Ok(new
            {
                success = true,
                message = "Nếu email hợp lệ và chưa kích hoạt trong hệ thống, liên kết xác thực mới đã được gửi."
            });
        }

        if (user.EmailConfirmed && user.AccountStatus == AccountStatuses.Active)
        {
            return BadRequest(new
            {
                message = "Tài khoản này đã hoàn tất xác thực email và đang hoạt động bình thường. Bạn có thể đăng nhập ngay."
            });
        }

        // Phase 4.2 (P1-05): per-user email cooldown 60s — prevents SMTP email-bombing.
        var lastInvitationAt = await _db.AccountInvitations
            .Where(i => i.UserId == user.Id)
            .OrderByDescending(i => i.CreatedAt)
            .Select(i => (DateTimeOffset?)i.CreatedAt)
            .FirstOrDefaultAsync(ct);

        if (lastInvitationAt.HasValue && (DateTimeOffset.UtcNow - lastInvitationAt.Value) < TimeSpan.FromSeconds(60))
        {
            var retryAfterSeconds = Math.Max(1, (int)Math.Ceiling((lastInvitationAt.Value.AddSeconds(60) - DateTimeOffset.UtcNow).TotalSeconds));
            return StatusCode(StatusCodes.Status429TooManyRequests, new
            {
                message = "Bạn vừa gửi yêu cầu xác thực email. Vui lòng chờ 60 giây trước khi gửi lại.",
                retryAfterSeconds
            });
        }

        // Revoke any previous active invitations
        var existingInvites = await _db.AccountInvitations
            .Where(i => i.UserId == user.Id && !i.IsAccepted && !i.IsRevoked)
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
                          where ur.UserId == user.Id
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
            message = $"Đã gửi lại email xác thực thành công tới '{user.Email}'. Vui lòng kiểm tra hộp thư."
        });
    }

    /// <summary>
    /// Kiểm tra token xác minh email.
    /// </summary>
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitPolicies.AuthTokenVerify)]
    [HttpGet("verify-email")]
    public async Task<IActionResult> VerifyEmailToken([FromQuery] string token, CancellationToken ct)
    {
        return await GetInvitationDetails(token, ct);
    }

    [Authorize]
    [HttpPost("logout")]
    public IActionResult Logout()
    {
        var jti = User.FindFirst(JwtRegisteredClaimNames.Jti)?.Value;
        var expClaim = User.FindFirst(JwtRegisteredClaimNames.Exp)?.Value;

        var expiresAt = DateTimeOffset.UtcNow.AddHours(12);
        if (!string.IsNullOrWhiteSpace(expClaim) && long.TryParse(expClaim, out var expUnix))
        {
            expiresAt = DateTimeOffset.FromUnixTimeSeconds(expUnix);
        }

        if (!string.IsNullOrWhiteSpace(jti))
        {
            _revocationService.RevokeToken(jti, expiresAt);
        }

        Response.Cookies.Delete(AuthClaimsExtensions.AccessTokenCookieName, new CookieOptions
        {
            HttpOnly = true,
            // Phase 4.2 (P1-04): after UseForwardedHeaders, Request.IsHttps is correct behind a TLS
            // proxy; when SECURITY_ENFORCE_HTTPS=true the cookie is always flagged Secure.
            Secure = Request.IsHttps || _transportOptions.EnforceHttps,
            SameSite = SameSiteMode.Lax,
            Path = "/"
        });

        return Ok(new
        {
            success = true,
            message = "Đã đăng xuất và kết thúc phiên làm việc an toàn."
        });
    }

    [Authorize]
    [HttpGet("me")]
    public async Task<IActionResult> GetCurrentUser(CancellationToken ct)
    {
        try
        {
            var (userId, _, activeRoleCode) = await User.GetVerifiedUserAndRoleAsync(_db, ct);

            var user = await _db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId && u.IsActive, ct);
            if (user == null)
            {
                return Unauthorized(new { message = "Không tìm thấy người dùng hoặc tài khoản đã bị khóa." });
            }

            var roleCodes = await (from ur in _db.UserRoles.AsNoTracking()
                                   join r in _db.Roles.AsNoTracking() on ur.RoleId equals r.Id
                                   where ur.UserId == user.Id
                                   orderby r.Code
                                   select r.Code.ToUpperInvariant())
                                  .ToListAsync(ct);

            return Ok(new
            {
                id = user.Id,
                userName = user.UserName,
                email = user.Email,
                fullName = user.FullName,
                department = user.Department,
                activeRole = activeRoleCode.ToUpperInvariant(),
                roles = roleCodes.ToArray(),
                accountStatus = user.AccountStatus,
                researchConsent = user.ResearchConsent,
                researchConsentAt = user.ResearchConsentAt?.ToString("o"),
                participantCode = user.AnonymizedSubjectCode
            });
        }
        catch (UnauthorizedAccessException ex)
        {
            return Unauthorized(new { message = ex.Message });
        }
    }

    public sealed class UpdateConsentRequest
    {
        public bool Consent { get; set; }
    }

    /// <summary>
    /// Updates the authenticated user's Informed Consent status (opt-in / opt-out)
    /// for behavioral telemetry and preference modeling (Phase 1.2 Ethics Gate).
    /// </summary>
    [Authorize]
    [HttpPut("consent")]
    [HttpPost("consent")]
    public async Task<IActionResult> UpdateConsent([FromBody] UpdateConsentRequest request, CancellationToken ct)
    {
        if (request == null)
        {
            return BadRequest(new { message = "Dữ liệu đồng thuận không hợp lệ." });
        }

        var (userId, _, _) = await User.GetVerifiedUserAndRoleAsync(_db, ct);
        var user = await _db.Users.FirstOrDefaultAsync(u => u.Id == userId && u.IsActive, ct);
        if (user == null)
        {
            return Unauthorized(new { message = "Không tìm thấy người dùng hoặc tài khoản đã bị khóa." });
        }

        user.ResearchConsent = request.Consent;
        user.ResearchConsentAt = DateTimeOffset.UtcNow;
        user.UpdatedAt = DateTimeOffset.UtcNow;

        // ĐỢT A (A1): opt-out (Consent == false) chỉ ghi trên User.ResearchConsent — KHÔNG ghi
        // subjectMapping.ConsentVerified = false (vi phạm CK_ExperimentSubjectMappings_Consent
        // "ConsentVerified" = true → 23514 → HTTP 500). Mapping lịch sử được giữ nguyên để bảo
        // toàn FK của các phiên đã có; Tracking Gate đọc user.ResearchConsent làm nguồn sự thật.
        if (request.Consent)
        {
            var subjectMapping = await _db.ExperimentSubjectMappings.FirstOrDefaultAsync(m => m.UserId == userId, ct);
            if (subjectMapping != null)
            {
                subjectMapping.ConsentVerified = true;
            }
        }

        await _db.SaveChangesAsync(ct);

        _logger.LogInformation(
            "[ETHICS CONSENT] User {UserId} updated ResearchConsent={Consent}.",
            userId,
            request.Consent);

        return Ok(new
        {
            success = true,
            researchConsent = user.ResearchConsent,
            researchConsentAt = user.ResearchConsentAt?.ToString("o"),
            message = request.Consent
                ? "Bạn đã đồng ý tham gia thu thập dữ liệu tương tác phục vụ nghiên cứu."
                : "Bạn đã tắt đồng thuận thu thập dữ liệu tương tác (opt-out). Hệ thống sẽ không ghi nhận hành vi của bạn."
        });
    }

    [Authorize]
    [HttpPost("switch-role")]
    public async Task<IActionResult> SwitchRole([FromBody] SwitchRoleRequest request, CancellationToken ct)
    {
        var userId = User.GetRequiredUserId();

        if (string.IsNullOrWhiteSpace(request.RoleIdOrCode))
        {
            return BadRequest(new { message = "Thông tin vai trò cần chuyển không hợp lệ." });
        }

        ApplicationRole? targetRole = null;
        if (Guid.TryParse(request.RoleIdOrCode, out var parsedRoleId))
        {
            targetRole = await _db.Roles.FirstOrDefaultAsync(r => r.Id == parsedRoleId, ct);
        }
        else
        {
            var normalizedCode = AuthClaimsExtensions.NormalizeRoleCode(request.RoleIdOrCode);
            targetRole = await _db.Roles.FirstOrDefaultAsync(r => r.Code == normalizedCode, ct);
        }

        if (targetRole == null)
        {
            return BadRequest(new { message = "Vai trò yêu cầu không tồn tại trong hệ thống." });
        }

        var hasRole = await _db.UserRoles.AnyAsync(ur => ur.UserId == userId && ur.RoleId == targetRole.Id, ct);
        if (!hasRole)
        {
            return StatusCode(StatusCodes.Status403Forbidden, new
            {
                message = "Bạn không được cấp quyền chuyển sang vai trò này."
            });
        }

        var user = await _db.Users.FirstOrDefaultAsync(u => u.Id == userId && u.IsActive, ct);
        if (user == null)
        {
            return Unauthorized();
        }

        user.ActiveRoleId = targetRole.Id;
        user.UpdatedAt = DateTimeOffset.UtcNow;
        await _db.SaveChangesAsync(ct);

        var oldJti = User.FindFirst(JwtRegisteredClaimNames.Jti)?.Value;
        if (!string.IsNullOrWhiteSpace(oldJti))
        {
            _revocationService.RevokeToken(oldJti, DateTimeOffset.UtcNow.AddHours(12));
        }

        var (tokenString, expiresAt) = GenerateJwtToken(user, targetRole.Code);
        AppendAccessTokenCookie(tokenString, expiresAt);

        return Ok(new
        {
            success = true,
            activeRoleId = targetRole.Id,
            activeRole = targetRole.Code,
            token = tokenString,
            expiresAt = expiresAt.ToString("o")
        });
    }

    private (string Token, DateTime ExpiresAt) GenerateJwtToken(ApplicationUser user, string activeRoleCode)
    {
        // Phase 4.1 — P1-01 (B-01): single validated resolution path shared with Program.cs.
        // Fail-fast when missing, too short, or matching a known-compromised key.
        var jwtKey = JwtSigningKeyResolver.ResolveSigningKey(_config);

        var jwtIssuer = _config["Jwt:Issuer"] ?? "AdaptiveDashboardResearch.Api";
        var jwtAudience = _config["Jwt:Audience"] ?? "AdaptiveDashboardResearch.Client";
        var expireMinutes = int.TryParse(_config["Jwt:ExpireMinutes"], out var mins) && mins > 0 ? mins : 480;

        var expiresAt = DateTime.UtcNow.AddMinutes(expireMinutes);
        var normalizedRole = activeRoleCode.ToUpperInvariant();

        var claims = new[]
        {
            new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString("N")),
            new Claim(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
            new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new Claim(ClaimTypes.Name, user.UserName ?? user.Email ?? "user"),
            new Claim(ClaimTypes.Email, user.Email ?? string.Empty),
            new Claim(ClaimTypes.Role, normalizedRole),
            new Claim("activeRole", normalizedRole),
            new Claim("email_verified", user.EmailConfirmed ? "true" : "false"),
            new Claim("account_status", user.AccountStatus)
        };

        var tokenDescriptor = new SecurityTokenDescriptor
        {
            Subject = new ClaimsIdentity(claims),
            Issuer = jwtIssuer,
            Audience = jwtAudience,
            Expires = expiresAt,
            SigningCredentials = new SigningCredentials(
                new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey)),
                SecurityAlgorithms.HmacSha256Signature)
        };

        var tokenHandler = new JwtSecurityTokenHandler();
        var token = tokenHandler.CreateToken(tokenDescriptor);
        return (tokenHandler.WriteToken(token), expiresAt);
    }

    private void AppendAccessTokenCookie(string tokenString, DateTime expiresAt)
    {
        Response.Cookies.Append(AuthClaimsExtensions.AccessTokenCookieName, tokenString, new CookieOptions
        {
            HttpOnly = true,
            // Phase 4.2 (P1-04): after UseForwardedHeaders, Request.IsHttps is correct behind a TLS
            // proxy; when SECURITY_ENFORCE_HTTPS=true the cookie is always flagged Secure.
            Secure = Request.IsHttps || _transportOptions.EnforceHttps,
            SameSite = SameSiteMode.Lax,
            Expires = new DateTimeOffset(expiresAt, TimeSpan.Zero),
            IsEssential = true,
            Path = "/"
        });
    }
}
