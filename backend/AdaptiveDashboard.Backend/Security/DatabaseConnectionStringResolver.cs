using Npgsql;

namespace AdaptiveDashboard.Backend.Security;

/// <summary>
/// Phase 4.2 — SEC-13.1 (Batch A): Central resolver + validation for the application
/// database connection string.
///
/// Resolution order (no default, no fallback):
///   1. Environment variable ADAPTIVE_DASHBOARD_DB_CONNECTION
///   2. ConnectionStrings:DefaultConnection in IConfiguration (user-secrets / ASPNETCORE_* / compose env)
///
/// Fail-fast rules:
///   - Missing/blank configuration  -> InvalidOperationException (startup aborts).
///   - Unparseable PostgreSQL string -> InvalidOperationException.
///   - Production without a database password -> InvalidOperationException
///     (Development may use local trust auth without a password).
///
/// The connection string — and any secret inside it — is NEVER included in error
/// messages or logs; only variable names and remediation guidance are printed.
/// </summary>
public static class DatabaseConnectionStringResolver
{
    public const string ConnectionStringEnvVar = "ADAPTIVE_DASHBOARD_DB_CONNECTION";

    public static bool IsProductionEnvironment(string? environmentName) =>
        !string.IsNullOrWhiteSpace(environmentName) &&
        string.Equals(environmentName, "Production", StringComparison.OrdinalIgnoreCase);

    public static string Resolve(IConfiguration configuration, string? environmentName)
    {
        var raw = Environment.GetEnvironmentVariable(ConnectionStringEnvVar)
                  ?? configuration?.GetConnectionString("DefaultConnection");

        if (string.IsNullOrWhiteSpace(raw))
        {
            throw new InvalidOperationException(
                "Cấu hình bảo mật lỗi: chưa có chuỗi kết nối cơ sở dữ liệu PostgreSQL. " +
                "Đặt biến môi trường ADAPTIVE_DASHBOARD_DB_CONNECTION " +
                "(hoặc cấu hình ConnectionStrings:DefaultConnection). " +
                "Hệ thống không có chuỗi kết nối mặc định — từ chối khởi động (fail-fast).");
        }

        NpgsqlConnectionStringBuilder csb;
        try
        {
            csb = new NpgsqlConnectionStringBuilder(raw);
        }
        catch (Exception)
        {
            throw new InvalidOperationException(
                "Cấu hình bảo mật lỗi: chuỗi kết nối PostgreSQL không đúng định dạng. " +
                "Kiểm tra lại giá trị biến môi trường ADAPTIVE_DASHBOARD_DB_CONNECTION " +
                "(giá trị cấu hình không được hiển thị để bảo vệ thông tin đăng nhập).");
        }

        if (IsProductionEnvironment(environmentName) && string.IsNullOrWhiteSpace(csb.Password))
        {
            throw new InvalidOperationException(
                "Cấu hình bảo mật lỗi: môi trường Production bắt buộc phải có mật khẩu PostgreSQL trong chuỗi kết nối. " +
                "Thiết lập mật khẩu qua biến môi trường POSTGRES_PASSWORD và truyền vào chuỗi kết nối " +
                "(giá trị mật khẩu không được hiển thị).");
        }

        return raw;
    }
}
