using MixxFit.Api.Common.Interfaces;
using MixxFit.Api.Common.Results;
using MixxFit.Api.Infrastructure.RateLimiting;

namespace MixxFit.Api.Features.Authentication.LogoutBySessionId;

public class LogoutBySessionIdEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("/auth/logout-session", async (
                LogoutBySessionIdRequest request,
                IHandler<LogoutBySessionIdRequest, Updated> handler,
                CancellationToken ct) =>
            {
                var result = await handler.HandleAsync(request, ct);
                return result.ToNoContent();
            })
            .WithTags("Authentication")
            .RequireRateLimiting(AuthRateLimiter.PolicyName)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status429TooManyRequests);
    }
}
