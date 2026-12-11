using System;

namespace AdaptiveDashboard.Backend.Entities;

/// <summary>
/// Quản lý các phiên thách thức mã OTP đăng nhập qua Email dành cho Admin.
/// </summary>
public class LoginOtpChallenge
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid UserId { get; set; }
    public string OtpHashed { get; set; } = string.Empty;
    public string ChallengeToken { get; set; } = string.Empty;
    public string Purpose { get; set; } = "ADMIN_LOGIN";
    public DateTimeOffset ExpiresAt { get; set; }
    public int AttemptsCount { get; set; } = 0;
    public bool IsUsed { get; set; } = false;
    public DateTimeOffset? UsedAt { get; set; }
    public DateTimeOffset? LastResentAt { get; set; }
    public int ResendCount { get; set; } = 0;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    public ApplicationUser User { get; set; } = null!;
}

/// <summary>
/// Quản lý thư mời tham gia và liên kết xác minh kích hoạt tài khoản thành viên.
/// </summary>
public class AccountInvitation
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid UserId { get; set; }
    public string TokenHash { get; set; } = string.Empty;
    public Guid? InvitedByUserId { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
    public bool IsAccepted { get; set; } = false;
    public DateTimeOffset? AcceptedAt { get; set; }
    public bool IsRevoked { get; set; } = false;
    public DateTimeOffset? RevokedAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    public ApplicationUser User { get; set; } = null!;
    public ApplicationUser? InvitedByUser { get; set; }
}

/// <summary>
/// Quản lý token đặt lại mật khẩu an toàn.
/// </summary>
public class PasswordResetToken
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid UserId { get; set; }
    public string TokenHash { get; set; } = string.Empty;
    public DateTimeOffset ExpiresAt { get; set; }
    public bool IsUsed { get; set; } = false;
    public DateTimeOffset? UsedAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    public ApplicationUser User { get; set; } = null!;
}
