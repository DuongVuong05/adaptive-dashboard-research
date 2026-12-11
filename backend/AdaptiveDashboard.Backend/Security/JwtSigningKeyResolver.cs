using System.Text;
using Microsoft.Extensions.Configuration;

namespace AdaptiveDashboard.Backend.Security;

/// <summary>
/// Phase 4.1 — P1-01 (B-01): Central resolver + validation for the JWT HMAC-SHA256 signing key.
///
/// Resolution order:
///   1. ADAPTIVE_JWT_KEY  (backend convention)
///   2. JWT_SECRET        (docker-compose convention)
///   3. Jwt:Key in IConfiguration (user-secrets / ASPNETCORE_Jwt__Key; last resort)
///
/// Fail-fast rules: the key MUST be present, at least 32 UTF-8 bytes, and MUST NOT equal any
/// known-compromised value that was previously hard-coded in the repository. There is no
/// default key. The resolved value is never written to logs.
/// </summary>
public static class JwtSigningKeyResolver
{
    /// <summary>
    /// Signing keys that were committed to the repository before Phase 4.1 and are considered
    /// leaked (see Phase 4.0 Security Audit B-01). Any deployment still using one of these
    /// MUST fail-fast and rotate to a freshly generated key.
    /// </summary>
    public static readonly IReadOnlyList<string> CompromisedSigningKeys =
    [
        "AdaptiveDashboardResearch_JwtSigningKey_2026_Secure64Bytes_HmacSha256!"
    ];

    public static string ResolveSigningKey(IConfiguration configuration)
    {
        var key = Environment.GetEnvironmentVariable("ADAPTIVE_JWT_KEY")
                  ?? Environment.GetEnvironmentVariable("JWT_SECRET")
                  ?? configuration["Jwt:Key"];

        if (string.IsNullOrWhiteSpace(key))
        {
            throw new InvalidOperationException(
                "Cấu hình bảo mật lỗi: chưa có khóa ký JWT. Đặt biến môi trường ADAPTIVE_JWT_KEY (hoặc JWT_SECRET) " +
                "với giá trị ngẫu nhiên ≥ 32 bytes, ví dụ: openssl rand -base64 48. Hệ thống không có khóa mặc định.");
        }

        if (Encoding.UTF8.GetByteCount(key) < 32)
        {
            throw new InvalidOperationException(
                "Cấu hình bảo mật lỗi: khóa ký JWT phải có độ dài tối thiểu 32 bytes (256 bit).");
        }

        if (CompromisedSigningKeys.Any(k => string.Equals(k, key, StringComparison.Ordinal)))
        {
            throw new InvalidOperationException(
                "Cấu hình bảo mật lỗi: khóa ký JWT đang dùng trùng với khóa cũ đã bị lộ trong repository (Phase 4.0 B-01) " +
                "và đã bị thu hồi. Vui lòng tạo khóa mới (openssl rand -base64 48), cập nhật JWT_SECRET và khởi động lại.");
        }

        return key;
    }
}
