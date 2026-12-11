using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;

namespace AdaptiveDashboard.Backend.Security;

/// <summary>
/// Phase 4.2 — P1-05 (B-05 / SEC-08): Named rate-limit policy identifiers.
/// </summary>
public static class RateLimitPolicies
{
    /// <summary>POST /api/auth/login — 30 req/phút/IP (sliding window, đủ rộng cho phòng máy NAT).</summary>
    public const string AuthLogin = "auth-login";

    /// <summary>forgot-password / resend-verification / resend-otp — 5 req/5 phút/IP + cooldown 60s/người dùng ở tầng ứng dụng.</summary>
    public const string AuthEmailTrigger = "auth-email-trigger";

    /// <summary>verify-otp / reset-password / accept-invitation / invitation-details / verify-email — 15 req/5 phút/IP.</summary>
    public const string AuthTokenVerify = "auth-token-verify";
}

/// <summary>
/// Phase 4.2 — P1-05 (B-05 / SEC-08): Centralized rate-limiting registration.
///
/// - Uses the built-in Microsoft.AspNetCore.RateLimiting (no extra NuGet packages).
/// - Rejection status is 429 (NOT the framework default 503), with `Retry-After` header and a
///   JSON body `{ message, retryAfterSeconds }` matching the frontend ApiError contract
///   (frontend/src/api/client.ts parses `errorDetails?.message` and displays it).
/// - Partitioned per client IP (correct IP is guaranteed by UseForwardedHeaders from P1-04).
/// - No global limiter: /api/interactions, /api/dashboard, /api/recommendations,
///   /api/experiments are untouched so behavioral research data can never be silently dropped.
/// </summary>
public static class RateLimitingExtensions
{
    public static IServiceCollection AddAdaptiveRateLimiting(this IServiceCollection services, IConfiguration configuration)
    {
        var loginPermitLimit = configuration.GetValue("RateLimiting:LoginPermitLimit", 30);
        var loginWindowMinutes = configuration.GetValue("RateLimiting:LoginWindowMinutes", 1);
        var emailPermitLimit = configuration.GetValue("RateLimiting:EmailTriggerPermitLimit", 5);
        var emailWindowMinutes = configuration.GetValue("RateLimiting:EmailTriggerWindowMinutes", 5);
        var verifyPermitLimit = configuration.GetValue("RateLimiting:TokenVerifyPermitLimit", 15);
        var verifyWindowMinutes = configuration.GetValue("RateLimiting:TokenVerifyWindowMinutes", 5);

        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

            options.OnRejected = async (context, cancellationToken) =>
            {
                var retryAfterSeconds = context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter)
                    ? Math.Max(1, (int)retryAfter.TotalSeconds)
                    : 60;

                context.HttpContext.Response.StatusCode = StatusCodes.Status429TooManyRequests;
                context.HttpContext.Response.Headers.RetryAfter = retryAfterSeconds.ToString();
                context.HttpContext.Response.ContentType = "application/json";

                await context.HttpContext.Response.WriteAsJsonAsync(new
                {
                    message = "Bạn đã gửi quá nhiều yêu cầu. Vui lòng thử lại sau ít phút.",
                    retryAfterSeconds
                }, cancellationToken);
            };

            options.AddPolicy(RateLimitPolicies.AuthLogin, httpContext =>
                RateLimitPartition.GetSlidingWindowLimiter(ClientIpKey(httpContext), _ =>
                    new SlidingWindowRateLimiterOptions
                    {
                        PermitLimit = loginPermitLimit,
                        Window = TimeSpan.FromMinutes(loginWindowMinutes),
                        SegmentsPerWindow = 6,
                        QueueLimit = 0,
                        QueueProcessingOrder = QueueProcessingOrder.OldestFirst
                    }));

            options.AddPolicy(RateLimitPolicies.AuthEmailTrigger, httpContext =>
                RateLimitPartition.GetFixedWindowLimiter(ClientIpKey(httpContext), _ =>
                    new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = emailPermitLimit,
                        Window = TimeSpan.FromMinutes(emailWindowMinutes),
                        QueueLimit = 0,
                        QueueProcessingOrder = QueueProcessingOrder.OldestFirst
                    }));

            options.AddPolicy(RateLimitPolicies.AuthTokenVerify, httpContext =>
                RateLimitPartition.GetFixedWindowLimiter(ClientIpKey(httpContext), _ =>
                    new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = verifyPermitLimit,
                        Window = TimeSpan.FromMinutes(verifyWindowMinutes),
                        QueueLimit = 0,
                        QueueProcessingOrder = QueueProcessingOrder.OldestFirst
                    }));
        });

        return services;
    }

    private static string ClientIpKey(HttpContext context) =>
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown";
}
