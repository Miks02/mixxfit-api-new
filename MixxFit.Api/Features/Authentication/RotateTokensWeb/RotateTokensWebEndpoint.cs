using MixxFit.Api.Common.Interfaces;
using MixxFit.Api.Common.Results;
using MixxFit.Api.Infrastructure.RateLimiting;

namespace MixxFit.Api.Features.Authentication.RotateTokensWeb;

public class RotateTokensWebEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("/auth/rotate-tokens", async (
                IHandler<RotateTokensWebRequest, Updated> handler,
                CancellationToken ct) =>
            {
                var result = await handler.HandleAsync(new RotateTokensWebRequest(), ct);
                return result.ToNoContent();
            })
            .WithTags("Authentication")
            .RequireRateLimiting(AuthRateLimiter.PolicyName)
            .AllowAnonymous()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status429TooManyRequests);
    }
}
