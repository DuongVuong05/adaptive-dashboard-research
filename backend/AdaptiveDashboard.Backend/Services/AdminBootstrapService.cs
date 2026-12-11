using System.Security.Cryptography;
using System.Text;
using AdaptiveDashboard.Backend.Data;
using AdaptiveDashboard.Backend.Entities;
using AdaptiveDashboard.Backend.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace AdaptiveDashboard.Backend.Services;

public static class AdminBootstrapService
{
    public const string DefaultAdminEmail = "admin@adaptivedashboard.edu.vn";
    public const string DefaultAdminFullName = "System Administrator";

    /// <summary>
    /// Phase 4.1 — P1-02 (B-02): admin passwords that were hard-coded as defaults in the
    /// repository / compose file before Phase 4.1. Rejected so a leaked default can never
    /// be used to create the initial admin.
    /// </summary>
    public static readonly IReadOnlyList<string> CompromisedAdminPasswords =
    [
        "AdminSecure_2026!@#"
    ];

    public static async Task BootstrapInitialAdminAsync(
        ApplicationDbContext db,
        IConfiguration config,
        IPasswordHasher<ApplicationUser> hasher,
        ILogger logger,
        CancellationToken ct = default)
    {
        var envAdminEmail = Environment.GetEnvironmentVariable("ADMIN_EMAIL")
                         ?? Environment.GetEnvironmentVariable("ADAPTIVE_ADMIN_EMAIL")
                         ?? config["Admin:Email"];

        var isExplicitEnv = !string.IsNullOrWhiteSpace(envAdminEmail);
        var adminEmail = isExplicitEnv ? envAdminEmail : DefaultAdminEmail;

        adminEmail = adminEmail.Trim().ToLowerInvariant();
        var normalizedEmail = adminEmail.ToUpperInvariant();

        var adminPassword = Environment.GetEnvironmentVariable("ADMIN_PASSWORD")
                            ?? Environment.GetEnvironmentVariable("ADAPTIVE_ADMIN_PASSWORD")
                            ?? config["Admin:Password"];

        var adminFullName = Environment.GetEnvironmentVariable("ADAPTIVE_ADMIN_FULLNAME")
                            ?? config["Admin:FullName"]
                            ?? DefaultAdminFullName;

        // Ensure ADMIN role exists
        var adminRole = await db.Roles.FirstOrDefaultAsync(r => r.Code == RoleCodes.Admin, ct);
        if (adminRole == null)
        {
            adminRole = new ApplicationRole
            {
                Id = Guid.NewGuid(),
                Name = "Administrator",
                NormalizedName = RoleCodes.Admin,
                Code = RoleCodes.Admin,
                Description = "System Administrator Role with highest authority",
                IsSystemRole = true,
                CreatedAt = DateTimeOffset.UtcNow
            };
            db.Roles.Add(adminRole);
            await db.SaveChangesAsync(ct);
        }

        // 1. Phase 4.1 — P1-02 (B-02): If the admin account already exists, bootstrap is a NO-OP.
        // It must NEVER overwrite the current password hash, account status, flags, name or
        // role assignments of an existing admin (previous behaviour reset them on every start).
        var user = await db.Users.FirstOrDefaultAsync(u => u.NormalizedEmail == normalizedEmail, ct);
        var now = DateTimeOffset.UtcNow;

        if (user != null)
        {
            logger.LogInformation(
                "[BOOTSTRAP] Tài khoản Quản trị viên '{Email}' đã tồn tại. Bỏ qua bootstrap — mật khẩu và trạng thái tài khoản hiện tại được giữ nguyên (không ghi đè).",
                adminEmail);
            return;
        }

        // 2. Safety Rule: If not explicit env, only bootstrap if no other real Admin user exists in DB
        if (!isExplicitEnv)
        {
            var anyAdminExists = await (from ur in db.UserRoles
                                        join r in db.Roles on ur.RoleId equals r.Id
                                        join u in db.Users on ur.UserId equals u.Id
                                        where r.Code == RoleCodes.Admin && !u.IsDemoAccount
                                        select u.Id).AnyAsync(ct);

            if (anyAdminExists)
            {
                logger.LogInformation("[BOOTSTRAP] Hệ thống đã tồn tại Quản trị viên thật. Bỏ qua tự động tạo tài khoản admin mới.");
                return;
            }
        }

        // 3. Phase 4.1 — P1-02 (B-02): There is NO default admin password anymore.
        // Creating the initial admin requires a secret supplied from outside the source tree.
        if (string.IsNullOrWhiteSpace(adminPassword))
        {
            if (string.Equals(Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT"),
                    "Production", StringComparison.OrdinalIgnoreCase))
            {
                // Fail-fast: production must not run with an un-bootstrapped admin account.
                throw new InvalidOperationException(
                    "[BOOTSTRAP] Từ chối khởi tạo: hệ thống chưa có tài khoản Quản trị viên nào nhưng ADMIN_PASSWORD chưa được cấu hình. " +
                    "Không có mật khẩu mặc định — hãy đặt ADMIN_PASSWORD (mật khẩu mạnh) ở môi trường rồi khởi động lại.");
            }

            logger.LogWarning(
                "[BOOTSTRAP] Chưa có tài khoản Quản trị viên nào và ADMIN_PASSWORD chưa được cấu hình. " +
                "Bỏ qua tạo tài khoản admin (không có mật khẩu mặc định). Đặt ADMIN_PASSWORD để khởi tạo admin lần đầu.");
            return;
        }

        ValidateAdminPasswordPolicy(adminPassword);

        // Create new Admin user
        user = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            UserName = adminEmail,
            NormalizedUserName = normalizedEmail,
            Email = adminEmail,
            NormalizedEmail = normalizedEmail,
            FullName = adminFullName,
            Department = "Trung tâm Quản trị Hệ thống",
            EmailConfirmed = false, // Sẽ được xác thực chính thức khi Admin nhập mã OTP gửi tới Email
            IsActive = true,
            AccountStatus = AccountStatuses.Active,
            IsDemoAccount = false,
            ResearchConsent = false,
            PreferredDashboardMode = DashboardModes.D2RoleAndBehavior,
            SecurityStamp = Guid.NewGuid().ToString("N"),
            ConcurrencyStamp = Guid.NewGuid().ToString("N"),
            CreatedAt = now,
            UpdatedAt = now,
            ActivatedAt = now
        };

        user.PasswordHash = hasher.HashPassword(user, adminPassword);
        db.Users.Add(user);
        await db.SaveChangesAsync(ct);

        // Assign ADMIN role
        db.UserRoles.Add(new ApplicationUserRole
        {
            UserId = user.Id,
            RoleId = adminRole.Id,
            AssignedAt = now
        });

        user.ActiveRoleId = adminRole.Id;
        await db.SaveChangesAsync(ct);

        logger.LogInformation("[SECURITY BOOTSTRAP] Khởi tạo thành công Quản trị viên khởi đầu: {Email} (Role: ADMIN)", adminEmail);
    }

    /// <summary>
    /// Phase 4.1 — P1-02 (B-02): validates the operator-supplied initial admin password against
    /// the Identity password policy (>= 8 chars, upper + lower + digit + special char) and against
    /// known-compromised default passwords. The password value is never included in the error message.
    /// </summary>
    public static void ValidateAdminPasswordPolicy(string adminPassword)
    {
        if (CompromisedAdminPasswords.Any(p => string.Equals(p, adminPassword, StringComparison.Ordinal)))
        {
            throw new InvalidOperationException(
                "Cấu hình bảo mật lỗi: ADMIN_PASSWORD trùng với mật khẩu admin mặc định cũ đã bị lộ trong repository (Phase 4.0 B-02). " +
                "Mật khẩu này đã bị thu hồi — hãy đặt một mật khẩu mới và không dùng giá trị mặc định.");
        }

        bool lengthOk = adminPassword.Length >= 8;
        bool hasDigit = adminPassword.Any(char.IsDigit);
        bool hasUpper = adminPassword.Any(char.IsUpper);
        bool hasLower = adminPassword.Any(char.IsLower);
        bool hasSpecial = adminPassword.Any(c => !char.IsLetterOrDigit(c));

        if (!lengthOk || !hasDigit || !hasUpper || !hasLower || !hasSpecial)
        {
            throw new InvalidOperationException(
                "Cấu hình bảo mật lỗi: ADMIN_PASSWORD không đáp ứng chính sách mật khẩu " +
                "(tối thiểu 8 ký tự, gồm chữ hoa, chữ thường, chữ số và ký tự đặc biệt).");
        }
    }

    /// <summary>
    /// Sinh mã OTP ngẫu nhiên gồm 6 chữ số bảo mật cao bằng RandomNumberGenerator.
    /// </summary>
    public static string GenerateNumericOtp()
    {
        return RandomNumberGenerator.GetInt32(100000, 1000000).ToString("D6");
    }

    /// <summary>
    /// Băm chuỗi (OTP hoặc Token) bằng SHA-256 để lưu an toàn vào cơ sở dữ liệu.
    /// </summary>
    public static string ComputeSha256Hash(string input)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(input));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }

    /// <summary>
    /// Sinh token ngẫu nhiên an toàn 64 ký tự hex.
    /// </summary>
    public static string GenerateSecureToken()
    {
        var bytes = RandomNumberGenerator.GetBytes(32);
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }

    /// <summary>
    /// Che giấu email hiển thị trên giao diện (vd: a***n@adaptivedashboard.edu.vn).
    /// </summary>
    public static string MaskEmail(string email)
    {
        if (string.IsNullOrWhiteSpace(email) || !email.Contains('@'))
        {
            return email;
        }

        var parts = email.Split('@');
        var name = parts[0];
        var domain = parts[1];

        if (name.Length <= 2)
        {
            return $"{name}***@{domain}";
        }

        return $"{name[0]}***{name[^1]}@{domain}";
    }
}
