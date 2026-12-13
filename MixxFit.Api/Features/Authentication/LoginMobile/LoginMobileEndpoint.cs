using MixxFit.Api.Common.Interfaces;
using MixxFit.Api.Common.Results;
using MixxFit.Api.Infrastructure.RateLimiting;

namespace MixxFit.Api.Features.Authentication.LoginMobile;

public class LoginMobileEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("/auth/mobile/login", async (
                LoginMobileRequest request,
                IHandler<LoginMobileRequest, LoginMobileResponse> handler,
                CancellationToken ct) =>
            {
                var result = await handler.HandleAsync(request, ct);
                return result.ToOk();
            })
            .WithTags("Authentication")
            .RequireRateLimiting(AuthRateLimiter.PolicyName)
            .AllowAnonymous()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status429TooManyRequests);
    }
}
