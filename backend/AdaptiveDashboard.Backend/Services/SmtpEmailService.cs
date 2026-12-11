using System.Net;
using System.Net.Mail;
using System.Text;

namespace AdaptiveDashboard.Backend.Services;

public class SmtpEmailService : IEmailService
{
    private readonly IConfiguration _config;
    private readonly ILogger<SmtpEmailService> _logger;

    public SmtpEmailService(IConfiguration config, ILogger<SmtpEmailService> logger)
    {
        _config = config;
        _logger = logger;
    }

    public async Task<bool> SendAdminLoginOtpAsync(
        string toEmail,
        string adminName,
        string otpCode,
        int expiryMinutes,
        CancellationToken ct = default)
    {
        // Phase 4.1 — P1-03 (B-03): the OTP must never appear in the email subject
        // (subjects are routinely logged by SMTP relays and mail clients).
        var subject = "[Xác thực Bảo mật] Mã OTP Đăng nhập Quản trị của bạn";
        var body = $$"""
            <!DOCTYPE html>
            <html lang="vi">
            <head>
                <meta charset="utf-8" />
                <title>Mã OTP Đăng nhập Quản trị</title>
                <style>
                    body { font-family: -apple-system, BlinkMacSystemFont, 'Segoe UI', Roboto, Helvetica, Arial, sans-serif; background-color: #f4f7fc; margin: 0; padding: 24px; color: #1e293b; }
                    .card { max-width: 540px; margin: 0 auto; background: #ffffff; border-radius: 16px; border: 1px solid #e2e8f0; overflow: hidden; box-shadow: 0 4px 16px rgba(15, 23, 42, 0.08); }
                    .header { background: linear-gradient(135deg, #0284c7 0%, #0369a1 100%); color: #ffffff; padding: 28px 32px; text-align: center; }
                    .header h1 { margin: 0; font-size: 20px; font-weight: 800; }
                    .header p { margin: 6px 0 0; font-size: 13px; color: #e0f2fe; }
                    .content { padding: 32px; line-height: 1.6; font-size: 14px; }
                    .otp-box { margin: 24px 0; padding: 18px; background: #f0fdf4; border: 2px dashed #16a34a; border-radius: 12px; text-align: center; }
                    .otp-code { font-family: monospace; font-size: 32px; font-weight: 800; color: #15803d; letter-spacing: 8px; margin: 0; }
                    .notice { font-size: 12.5px; color: #64748b; margin-top: 20px; padding-top: 16px; border-top: 1px solid #f1f5f9; }
                    .warning { color: #dc2626; font-weight: 600; }
                </style>
            </head>
            <body>
                <div class="card">
                    <div class="header">
                        <h1>Adaptive Dashboard Research</h1>
                        <p>Xác thực Hai yếu tố (2FA Email OTP) - Quyền Quản trị viên</p>
                    </div>
                    <div class="content">
                        <p>Xin chào <strong>{{WebUtility.HtmlEncode(adminName)}}</strong>,</p>
                        <p>Hệ thống nhận được yêu cầu đăng nhập vào tài khoản Quản trị viên (Admin) của bạn. Vui lòng sử dụng mã xác minh một lần (OTP) dưới đây để hoàn tất:</p>
                        
                        <div class="otp-box">
                            <div class="otp-code">{{otpCode}}</div>
                        </div>

                        <p>Mã này có hiệu lực trong vòng <strong>{{expiryMinutes}} phút</strong> và chỉ sử dụng được <strong>một lần duy nhất</strong>.</p>
                        <p class="warning">⚠️ Tuyệt đối không chia sẻ mã này cho bất kỳ ai. Nếu bạn không thực hiện yêu cầu đăng nhập này, vui lòng đổi mật khẩu ngay lập tức.</p>

                        <div class="notice">
                            Hệ thống Nghiên cứu Dashboard Thích ứng (Adaptive Dashboard Research)<br/>
                            Thời gian tạo yêu cầu: {{DateTimeOffset.UtcNow:dd/MM/yyyy HH:mm:ss}} UTC
                        </div>
                    </div>
                </div>
            </body>
            </html>
            """;

        return await SendEmailAsync(toEmail, subject, body, ct);
    }

    public async Task<bool> SendMemberInvitationAsync(
        string toEmail,
        string memberName,
        string roleName,
        string invitationUrl,
        int expiryHours,
        CancellationToken ct = default)
    {
        var subject = $"[Thư mời] Kích hoạt Tài khoản {roleName} - Adaptive Dashboard Research";
        var body = $$"""
            <!DOCTYPE html>
            <html lang="vi">
            <head>
                <meta charset="utf-8" />
                <title>Thư mời kích hoạt tài khoản</title>
                <style>
                    body { font-family: -apple-system, BlinkMacSystemFont, 'Segoe UI', Roboto, Helvetica, Arial, sans-serif; background-color: #f4f7fc; margin: 0; padding: 24px; color: #1e293b; }
                    .card { max-width: 560px; margin: 0 auto; background: #ffffff; border-radius: 16px; border: 1px solid #e2e8f0; overflow: hidden; box-shadow: 0 4px 16px rgba(15, 23, 42, 0.08); }
                    .header { background: linear-gradient(135deg, #0284c7 0%, #0369a1 100%); color: #ffffff; padding: 28px 32px; text-align: center; }
                    .header h1 { margin: 0; font-size: 20px; font-weight: 800; }
                    .header p { margin: 6px 0 0; font-size: 13px; color: #e0f2fe; }
                    .content { padding: 32px; line-height: 1.6; font-size: 14px; }
                    .btn-wrap { text-align: center; margin: 28px 0; }
                    .btn { display: inline-block; background-color: #2563eb; color: #ffffff !important; padding: 13px 32px; font-size: 14px; font-weight: 700; text-decoration: none; border-radius: 10px; box-shadow: 0 4px 12px rgba(37, 99, 235, 0.3); }
                    .link-box { background: #f8fafc; border: 1px solid #e2e8f0; padding: 12px; border-radius: 8px; font-size: 12px; word-break: break-all; color: #0284c7; margin-top: 14px; }
                    .notice { font-size: 12.5px; color: #64748b; margin-top: 24px; padding-top: 16px; border-top: 1px solid #f1f5f9; }
                </style>
            </head>
            <body>
                <div class="card">
                    <div class="header">
                        <h1>Adaptive Dashboard Research</h1>
                        <p>Thư mời tham gia Hệ thống Nghiên cứu Dashboard Thích ứng</p>
                    </div>
                    <div class="content">
                        <p>Xin chào <strong>{{WebUtility.HtmlEncode(memberName)}}</strong>,</p>
                        <p>Bạn đã được Quản trị viên cấp quyền tham gia hệ thống với vai trò: <strong>{{WebUtility.HtmlEncode(roleName)}}</strong>.</p>
                        <p>Để hoàn tất đăng ký và bắt đầu trải nghiệm giao diện nghiên cứu thích ứng, vui lòng nhấn nút bên dưới để thiết lập mật khẩu cá nhân và kích hoạt tài khoản của bạn:</p>

                        <div class="btn-wrap">
                            <a href="{{invitationUrl}}" class="btn" target="_blank">Thiết lập Mật khẩu & Kích hoạt Tài khoản</a>
                        </div>

                        <p>Liên kết này có hiệu lực trong vòng <strong>{{expiryHours}} giờ</strong>.</p>
                        <p>Nếu không bấm được nút bấm trên, bạn có thể sao chép liên kết sau dán vào trình duyệt:</p>
                        <div class="link-box">{{invitationUrl}}</div>

                        <div class="notice">
                            Hệ thống Nghiên cứu Thích ứng Giao diện theo Vai trò & Hành vi tương tác.<br/>
                            Thư này được tạo tự động, vui lòng không trả lời trực tiếp email này.
                        </div>
                    </div>
                </div>
            </body>
            </html>
            """;

        return await SendEmailAsync(toEmail, subject, body, ct);
    }

    public async Task<bool> SendPasswordResetAsync(
        string toEmail,
        string memberName,
        string resetUrl,
        int expiryHours,
        CancellationToken ct = default)
    {
        var subject = "[Yêu cầu] Đặt lại Mật khẩu Tài khoản - Adaptive Dashboard Research";
        var body = $$"""
            <!DOCTYPE html>
            <html lang="vi">
            <head>
                <meta charset="utf-8" />
                <title>Đặt lại mật khẩu</title>
                <style>
                    body { font-family: -apple-system, BlinkMacSystemFont, 'Segoe UI', Roboto, Helvetica, Arial, sans-serif; background-color: #f4f7fc; margin: 0; padding: 24px; color: #1e293b; }
                    .card { max-width: 540px; margin: 0 auto; background: #ffffff; border-radius: 16px; border: 1px solid #e2e8f0; overflow: hidden; }
                    .header { background: #0284c7; color: #ffffff; padding: 24px; text-align: center; }
                    .content { padding: 28px; line-height: 1.6; font-size: 14px; }
                    .btn { display: inline-block; background-color: #2563eb; color: #ffffff !important; padding: 12px 28px; font-size: 14px; font-weight: 700; text-decoration: none; border-radius: 8px; margin: 20px 0; }
                </style>
            </head>
            <body>
                <div class="card">
                    <div class="header">
                        <h2 style="margin:0;">Adaptive Dashboard Research</h2>
                    </div>
                    <div class="content">
                        <p>Xin chào <strong>{{WebUtility.HtmlEncode(memberName)}}</strong>,</p>
                        <p>Chúng tôi nhận được yêu cầu đặt lại mật khẩu cho tài khoản <strong>{{toEmail}}</strong>.</p>
                        <p>Vui lòng nhấn vào nút dưới đây để thiết lập mật khẩu mới (hiệu lực trong {{expiryHours}} giờ):</p>
                        <div style="text-align: center;">
                            <a href="{{resetUrl}}" class="btn">Đặt lại Mật khẩu</a>
                        </div>
                        <p>Nếu bạn không gửi yêu cầu này, hãy bỏ qua email này. Mật khẩu hiện tại của bạn vẫn an toàn.</p>
                    </div>
                </div>
            </body>
            </html>
            """;

        return await SendEmailAsync(toEmail, subject, body, ct);
    }

    public async Task<bool> SendAccountStatusNoticeAsync(
        string toEmail,
        string memberName,
        string statusTitle,
        string message,
        CancellationToken ct = default)
    {
        var subject = $"[Thông báo Tài khoản] {statusTitle} - Adaptive Dashboard Research";
        var body = $$"""
            <!DOCTYPE html>
            <html lang="vi">
            <body>
                <div style="font-family: sans-serif; max-width: 500px; margin: 0 auto; padding: 24px; border: 1px solid #e2e8f0; border-radius: 12px;">
                    <h3 style="color: #0284c7; margin-top: 0;">Adaptive Dashboard Research</h3>
                    <p>Xin chào <strong>{{WebUtility.HtmlEncode(memberName)}}</strong>,</p>
                    <p>{{WebUtility.HtmlEncode(message)}}</p>
                    <hr style="border: none; border-top: 1px solid #e2e8f0; margin: 20px 0;" />
                    <p style="font-size: 12px; color: #64748b;">Hệ thống Quản lý Tài khoản Nghiên cứu</p>
                </div>
            </body>
            </html>
            """;

        return await SendEmailAsync(toEmail, subject, body, ct);
    }

    public async Task<(bool Success, string Message)> SendTestEmailAsync(string toEmail, CancellationToken ct = default)
    {
        var subject = "[Test] Kiểm tra Cấu hình Kết nối SMTP Gmail - Adaptive Dashboard Research";
        var body = $$"""
            <!DOCTYPE html>
            <html lang="vi">
            <head>
                <meta charset="utf-8" />
                <title>Kiểm tra Cấu hình SMTP</title>
                <style>
                    body { font-family: -apple-system, BlinkMacSystemFont, 'Segoe UI', Roboto, Helvetica, Arial, sans-serif; background-color: #f8fafc; margin: 0; padding: 24px; color: #1e293b; }
                    .card { max-width: 520px; margin: 0 auto; background: #ffffff; border-radius: 14px; border: 1px solid #e2e8f0; overflow: hidden; }
                    .header { background: #059669; color: #ffffff; padding: 20px; text-align: center; }
                    .content { padding: 24px; font-size: 14px; line-height: 1.6; }
                </style>
            </head>
            <body>
                <div class="card">
                    <div class="header">
                        <h2 style="margin: 0; font-size: 18px;">Kiểm tra Kết nối SMTP Thành công</h2>
                    </div>
                    <div class="content">
                        <p>Xin chào Quản trị viên,</p>
                        <p>Đây là email kiểm tra được gửi từ hệ thống <strong>Adaptive Dashboard Research</strong> nhằm xác minh dịch vụ gửi email (Gmail SMTP) đang hoạt động chính xác.</p>
                        <p><strong>Thời gian gửi:</strong> {{DateTimeOffset.UtcNow:dd/MM/yyyy HH:mm:ss}} UTC</p>
                        <p>Nếu bạn nhận được email này, cấu hình gửi email đã sẵn sàng để phục vụ mã xác thực 2FA OTP và thư mời thành viên.</p>
                    </div>
                </div>
            </body>
            </html>
            """;

        var success = await SendEmailAsync(toEmail, subject, body, ct);
        if (success)
        {
            return (true, $"Đã gửi email kiểm tra thành công tới hộp thư '{toEmail}'.");
        }

        return (false, $"Không thể gửi email tới '{toEmail}'. Vui lòng kiểm tra lại cấu hình SMTP_USERNAME và App Password trong biến môi trường.");
    }

    private async Task<bool> SendEmailAsync(string toEmail, string subject, string htmlBody, CancellationToken ct)
    {
        var host = Environment.GetEnvironmentVariable("SMTP_HOST") ?? _config["Smtp:Host"];
        var portStr = Environment.GetEnvironmentVariable("SMTP_PORT") ?? _config["Smtp:Port"];
        var username = Environment.GetEnvironmentVariable("SMTP_USERNAME") ?? _config["Smtp:Username"];
        var password = Environment.GetEnvironmentVariable("SMTP_PASSWORD") ?? _config["Smtp:Password"];
        var fromEmail = Environment.GetEnvironmentVariable("SMTP_FROM_EMAIL") 
                        ?? _config["Smtp:FromEmail"];
        if (string.IsNullOrWhiteSpace(fromEmail))
        {
            fromEmail = !string.IsNullOrWhiteSpace(username) ? username : "no-reply@adaptivedashboard.edu.vn";
        }
        var fromName = Environment.GetEnvironmentVariable("SMTP_FROM_NAME") ?? _config["Smtp:FromName"] ?? "Adaptive Dashboard Research";
        var enableSsl = bool.TryParse(Environment.GetEnvironmentVariable("SMTP_ENABLE_SSL") ?? _config["Smtp:EnableSsl"], out var ssl) ? ssl : true;

        int port = int.TryParse(portStr, out var p) ? p : 587;

        // Phase 4.1 — P1-03 (B-03): when SMTP is not configured, the email body (which contains
        // OTP codes / reset / invitation links) must NEVER be written to logs or the console.
        if (string.IsNullOrWhiteSpace(host) || string.IsNullOrWhiteSpace(username) || string.IsNullOrWhiteSpace(password))
        {
            // Opt-in local development mail catcher: writes the full email to an operator-designated
            // directory instead of logs. Disabled in production unless explicitly forced.
            var devCatcherDir = Environment.GetEnvironmentVariable("DEV_MAIL_CATCHER_DIR") ?? _config["Smtp:DevMailCatcherDir"];
            var catcherForce = string.Equals(
                Environment.GetEnvironmentVariable("DEV_MAIL_CATCHER_ALLOW_PRODUCTION") ?? _config["Smtp:DevMailCatcherAllowProduction"],
                "true", StringComparison.OrdinalIgnoreCase);
            var isProduction = string.Equals(
                Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT"),
                "Production", StringComparison.OrdinalIgnoreCase);

            if (!string.IsNullOrWhiteSpace(devCatcherDir) && (!isProduction || catcherForce))
            {
                try
                {
                    Directory.CreateDirectory(devCatcherDir);
                    var filePath = Path.Combine(devCatcherDir, $"{DateTimeOffset.UtcNow:yyyyMMddHHmmssfff}_{Guid.NewGuid():N}.eml");
                    var eml = $"To: {toEmail}{Environment.NewLine}" +
                              $"Subject: {subject}{Environment.NewLine}" +
                              $"Date: {DateTimeOffset.UtcNow:R}{Environment.NewLine}" +
                              $"Content-Type: text/html; charset=utf-8{Environment.NewLine}{Environment.NewLine}" +
                              htmlBody;
                    await File.WriteAllTextAsync(filePath, eml, Encoding.UTF8, ct);

                    _logger.LogInformation(
                        "[DEV MAIL CATCHER] SMTP chưa cấu hình — email giả lập đã được ghi vào {FilePath}. Nội dung email (chứa mã xác thực) KHÔNG được ghi vào log.",
                        filePath);
                    return true;
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "[DEV MAIL CATCHER] Không thể ghi email giả lập vào thư mục {Dir}.", devCatcherDir);
                    return false;
                }
            }

            _logger.LogWarning(
                "[DEV EMAIL] SMTP chưa được cấu hình (SMTP_HOST/SMTP_USERNAME/SMTP_PASSWORD trống). " +
                "Email tới {ToEmail} với chủ đề '{Subject}' KHÔNG được gửi và nội dung (chứa OTP/liên kết xác thực) KHÔNG được ghi log. " +
                "Hãy cấu hình SMTP thật, hoặc đặt DEV_MAIL_CATCHER_DIR để bắt email cục bộ trong môi trường phát triển.",
                toEmail, subject);
            return false;
        }

        try
        {
            using var client = new SmtpClient(host, port)
            {
                EnableSsl = enableSsl,
                DeliveryMethod = SmtpDeliveryMethod.Network,
                UseDefaultCredentials = false,
                Credentials = new NetworkCredential(username, password)
            };

            using var message = new MailMessage
            {
                From = new MailAddress(fromEmail, fromName, Encoding.UTF8),
                Subject = subject,
                Body = htmlBody,
                IsBodyHtml = true,
                BodyEncoding = Encoding.UTF8,
                SubjectEncoding = Encoding.UTF8
            };

            message.To.Add(new MailAddress(toEmail));

            await client.SendMailAsync(message, ct);
            _logger.LogInformation("Đã gửi email thành công qua SMTP tới {ToEmail} (Subject: {Subject})", toEmail, subject);
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Lỗi khi gửi email qua SMTP tới {ToEmail}", toEmail);
            return false;
        }
    }
}
