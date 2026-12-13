using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;

namespace MixxFit.Api.Infrastructure.RateLimiting;

public static class ForgotPasswordRateLimiter
{
    public const string PolicyName = "ForgotPasswordLimiter";

    public static void AddForgotPasswordRateLimiter(this IServiceCollection services)
    {
        services.AddRateLimiter(options =>
        {
            options.AddPolicy(PolicyName, context =>
            {
                var partitionKey = context.Connection.RemoteIpAddress?.ToString() ?? "Unknown IP";

                return RateLimitPartition.GetTokenBucketLimiter(partitionKey, _ => new TokenBucketRateLimiterOptions
                {
                    TokenLimit = 1,
                    TokensPerPeriod = 1,
                    ReplenishmentPeriod = TimeSpan.FromMinutes(1),
                    AutoReplenishment = true
                });
            });
        });
    }
}
