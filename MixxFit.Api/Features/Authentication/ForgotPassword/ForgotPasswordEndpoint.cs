using MixxFit.Api.Common.Interfaces;
using MixxFit.Api.Common.Results;
using MixxFit.Api.Infrastructure.RateLimiting;

namespace MixxFit.Api.Features.Authentication.ForgotPassword;

public class ForgotPasswordEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("/auth/forgot-password", async (
                ForgotPasswordRequest request,
                IHandler<ForgotPasswordRequest, Updated> handler,
                CancellationToken ct) =>
            {
                var result = await handler.HandleAsync(request, ct);
                return result.ToNoContent();
            })
            .WithTags("Authentication")
            .RequireRateLimiting(ForgotPasswordRateLimiter.PolicyName)
            .AllowAnonymous()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status429TooManyRequests);
    }
}
