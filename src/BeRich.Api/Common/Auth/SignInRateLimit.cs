using System.Threading.RateLimiting;

namespace BeRich.Api.Common.Auth;

/// <summary>B11: up to 10 sign-in attempts per minute per IP; the rest get 429 with rate_limit.exceeded.</summary>
public static class SignInRateLimit
{
    public const string PolicyName = "sign-in";

    public static IServiceCollection AddSignInRateLimit(this IServiceCollection services)
    {
        return services.AddRateLimiter(options =>
        {
            // The body is left empty, so the status code pages write the ProblemDetails.
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.AddPolicy(PolicyName, context => RateLimitPartition.GetFixedWindowLimiter(
                context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = 10,
                    Window = TimeSpan.FromMinutes(1),
                    QueueLimit = 0,
                }));
        });
    }
}
