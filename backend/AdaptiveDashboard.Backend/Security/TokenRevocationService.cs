using System.Collections.Concurrent;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using AdaptiveDashboard.Backend.Data;
using AdaptiveDashboard.Backend.Models;
using Microsoft.EntityFrameworkCore;

namespace AdaptiveDashboard.Backend.Security;

public interface ITokenRevocationService
{
    void RevokeToken(string jti, DateTimeOffset expiresAt);
    bool IsRevoked(string? jti);
}

public class InMemoryTokenRevocationService : ITokenRevocationService
{
    private readonly ConcurrentDictionary<string, DateTimeOffset> _revokedTokens = new(StringComparer.Ordinal);

    public void RevokeToken(string jti, DateTimeOffset expiresAt)
    {
        if (string.IsNullOrWhiteSpace(jti))
        {
            return;
        }

        CleanupExpired();
        _revokedTokens[jti] = expiresAt;
    }

    public bool IsRevoked(string? jti)
    {
        if (string.IsNullOrWhiteSpace(jti))
        {
            return false;
        }

        if (_revokedTokens.TryGetValue(jti, out var exp))
        {
            if (exp > DateTimeOffset.UtcNow)
            {
                return true;
            }

            _revokedTokens.TryRemove(jti, out _);
        }

        return false;
    }

    private void CleanupExpired()
    {
        var now = DateTimeOffset.UtcNow;
        foreach (var kvp in _revokedTokens)
        {
            if (kvp.Value <= now)
            {
                _revokedTokens.TryRemove(kvp.Key, out _);
            }
        }
    }
}

public static class AuthClaimsExtensions
{
    public const string AccessTokenCookieName = "adaptive_access_token";

    public static string NormalizeRoleCode(string? roleInput)
    {
        if (string.IsNullOrWhiteSpace(roleInput))
        {
            return string.Empty;
        }

        var upper = roleInput.Trim().ToUpperInvariant();
        return upper switch
        {
            "LEADER" or "LEADERSHIP" => RoleCodes.Leadership,
            "LECTURER" => RoleCodes.Lecturer,
            "STUDENT" => RoleCodes.Student,
            "ADMIN" or "ADMINISTRATOR" => RoleCodes.Admin,
            _ => upper
        };
    }

    public static bool TryGetAuthenticatedUserId(this ClaimsPrincipal principal, out Guid userId)
    {
        userId = Guid.Empty;
        if (principal?.Identity?.IsAuthenticated != true)
        {
            return false;
        }

        var idClaim = principal.FindFirst(ClaimTypes.NameIdentifier)?.Value
                      ?? principal.FindFirst(JwtRegisteredClaimNames.Sub)?.Value;

        return !string.IsNullOrWhiteSpace(idClaim) && Guid.TryParse(idClaim, out userId);
    }

    public static Guid GetRequiredUserId(this ClaimsPrincipal principal)
    {
        if (!principal.TryGetAuthenticatedUserId(out var userId))
        {
            throw new UnauthorizedAccessException("Phiên đăng nhập không hợp lệ hoặc thiếu định danh người dùng.");
        }

        return userId;
    }

    public static string GetRequiredRoleCode(this ClaimsPrincipal principal)
    {
        var roleClaim = principal.FindFirst(ClaimTypes.Role)?.Value
                        ?? principal.FindFirst("activeRole")?.Value;
        var normalized = NormalizeRoleCode(roleClaim);
        if (string.IsNullOrWhiteSpace(normalized))
        {
            throw new UnauthorizedAccessException("Token không chứa thông tin vai trò hợp lệ.");
        }

        return normalized;
    }

    /// <summary>
    /// Verifies against PostgreSQL that the authenticated user exists, is active,
    /// and actually holds the claimed Role in AspNetUserRoles.
    /// Prevents client-side role tampering or stale role claims.
    /// </summary>
    public static async Task<(Guid UserId, Guid RoleId, string RoleCode)> GetVerifiedUserAndRoleAsync(
        this ClaimsPrincipal principal,
        ApplicationDbContext db,
        CancellationToken ct = default)
    {
        var userId = principal.GetRequiredUserId();
        var claimedRoleCode = principal.GetRequiredRoleCode();

        var user = await db.Users
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.Id == userId && u.IsActive, ct);

        if (user == null)
        {
            throw new UnauthorizedAccessException("Tài khoản không tồn tại hoặc đã bị vô hiệu hóa.");
        }

        var assignedRole = await (from ur in db.UserRoles.AsNoTracking()
                                  join r in db.Roles.AsNoTracking() on ur.RoleId equals r.Id
                                  where ur.UserId == userId && r.Code == claimedRoleCode
                                  select new { r.Id, r.Code })
                                 .FirstOrDefaultAsync(ct);

        if (assignedRole == null)
        {
            throw new UnauthorizedAccessException("Người dùng không có quyền truy cập với vai trò được yêu cầu.");
        }

        return (userId, assignedRole.Id, assignedRole.Code);
    }
}
