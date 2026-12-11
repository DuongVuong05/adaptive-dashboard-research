using System.Net;
using Microsoft.AspNetCore.HttpOverrides;

namespace AdaptiveDashboard.Backend.Security;

/// <summary>
/// Phase 4.2 — P1-04 (B-04 / SEC-07): Transport security options (HTTPS enforcement, HSTS,
/// trusted reverse proxies) for the middleware pipeline.
///
/// Defaults are safe for local HTTP development inside Docker Compose:
///   - EnforceHttps = false (must be enabled via SECURITY_ENFORCE_HTTPS=true on staging/production).
///   - EnableHsts follows EnforceHttps unless overridden.
///   - TrustedNetworks defaults to the Docker internal network 10.88.0.0/24 plus ASP.NET Core's
///     built-in loopback; never trust the whole Internet (prevents X-Forwarded-* spoofing).
/// </summary>
public class SecurityTransportOptions
{
    public const string SectionName = "Security";

    public bool EnforceHttps { get; set; }
    public bool EnableHsts { get; set; }
    public int HstsMaxAgeDays { get; set; } = 365;
    public string TrustedNetworks { get; set; } = "10.88.0.0/24";
    public string TrustedProxies { get; set; } = string.Empty;
    public int ForwardLimit { get; set; } = 2;

    public static SecurityTransportOptions FromConfiguration(IConfiguration configuration)
    {
        var cfg = configuration.GetSection(SectionName);

        var enforceHttps = Environment.GetEnvironmentVariable("SECURITY_ENFORCE_HTTPS") is { Length: > 0 } envHttps
            ? bool.TryParse(envHttps, out var parsedHttps) && parsedHttps
            : cfg.GetValue("EnforceHttps", false);

        var enableHsts = Environment.GetEnvironmentVariable("SECURITY_ENABLE_HSTS") is { Length: > 0 } envHsts
            ? bool.TryParse(envHsts, out var parsedHsts) && parsedHsts
            : cfg.GetValue("EnableHsts", enforceHttps);

        var hstsDays = int.TryParse(Environment.GetEnvironmentVariable("SECURITY_HSTS_MAX_AGE_DAYS"), out var envDays) && envDays > 0
            ? envDays
            : cfg.GetValue("HstsMaxAgeDays", 365);

        var trustedNetworks = Environment.GetEnvironmentVariable("SECURITY_TRUSTED_NETWORKS")
                              ?? cfg.GetValue("TrustedNetworks", "10.88.0.0/24");

        var trustedProxies = Environment.GetEnvironmentVariable("SECURITY_TRUSTED_PROXIES")
                             ?? cfg.GetValue("TrustedProxies", string.Empty) ?? string.Empty;

        var forwardLimit = int.TryParse(Environment.GetEnvironmentVariable("SECURITY_FORWARD_LIMIT"), out var envLimit) && envLimit >= 1
            ? envLimit
            : cfg.GetValue("ForwardLimit", 2);

        return new SecurityTransportOptions
        {
            EnforceHttps = enforceHttps,
            EnableHsts = enableHsts,
            HstsMaxAgeDays = hstsDays,
            TrustedNetworks = trustedNetworks,
            TrustedProxies = trustedProxies,
            ForwardLimit = forwardLimit
        };
    }

    public IEnumerable<Microsoft.AspNetCore.HttpOverrides.IPNetwork> ParsedTrustedNetworks()
    {
        foreach (var part in (TrustedNetworks ?? string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var cidr = part.Contains('/') ? part : $"{part}/32";
            if (Microsoft.AspNetCore.HttpOverrides.IPNetwork.TryParse(cidr, out var network))
            {
                yield return network;
            }
        }
    }

    public IEnumerable<IPAddress> ParsedTrustedProxies()
    {
        foreach (var part in (TrustedProxies ?? string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (IPAddress.TryParse(part, out var ip))
            {
                yield return ip;
            }
        }
    }
}
