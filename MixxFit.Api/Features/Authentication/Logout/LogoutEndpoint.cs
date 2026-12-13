using MixxFit.Api.Common.Interfaces;
using MixxFit.Api.Common.Results;
using MixxFit.Api.Infrastructure.RateLimiting;

namespace MixxFit.Api.Features.Authentication.Logout;

public class LogoutEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("/auth/logout", async (
                IHandler<LogoutRequest, Updated> handler,
                CancellationToken ct) =>
            {
                var result = await handler.HandleAsync(new LogoutRequest(), ct);
                return result.ToNoContent();
            })
            .WithTags("Authentication")
            .RequireRateLimiting(AuthRateLimiter.PolicyName)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status429TooManyRequests);
    }
}
