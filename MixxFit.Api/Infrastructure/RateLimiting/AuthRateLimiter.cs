using System.Threading.RateLimiting;

namespace MixxFit.Api.Infrastructure.RateLimiting;

public static class AuthRateLimiter
{
    public const string PolicyName = "AuthLimiter";

    public static void AddAuthRateLimiter(this IServiceCollection services)
    {
        services.AddRateLimiter(options =>
        {
            options.AddPolicy(PolicyName, context =>
            {
                var partitionKey = context.Connection.RemoteIpAddress?.ToString() ?? "Unknown IP";

                return RateLimitPartition.GetSlidingWindowLimiter(partitionKey, _ => new SlidingWindowRateLimiterOptions
                {
                    PermitLimit = 5,
                    Window = TimeSpan.FromMinutes(1),
                    SegmentsPerWindow = 6,
                });
            });
        });
    }
}
