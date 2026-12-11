namespace AdaptiveDashboard.Backend.Services;

public interface IEmailService
{
    Task<bool> SendAdminLoginOtpAsync(
        string toEmail,
        string adminName,
        string otpCode,
        int expiryMinutes,
        CancellationToken ct = default);

    Task<bool> SendMemberInvitationAsync(
        string toEmail,
        string memberName,
        string roleName,
        string invitationUrl,
        int expiryHours,
        CancellationToken ct = default);

    Task<bool> SendPasswordResetAsync(
        string toEmail,
        string memberName,
        string resetUrl,
        int expiryHours,
        CancellationToken ct = default);

    Task<bool> SendAccountStatusNoticeAsync(
        string toEmail,
        string memberName,
        string statusTitle,
        string message,
        CancellationToken ct = default);

    Task<(bool Success, string Message)> SendTestEmailAsync(
        string toEmail,
        CancellationToken ct = default);
}
