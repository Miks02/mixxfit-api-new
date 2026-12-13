using System.Net;
using Microsoft.AspNetCore.Mvc;
using MixxFit.Api.Common.Interfaces;
using MixxFit.Api.Common.Results;
using MixxFit.Api.Infrastructure.RateLimiting;

namespace MixxFit.Api.Features.Authentication.LoginWeb;

public class LoginWebEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("/auth/login", async (
                LoginWebRequest request,
                IHandler<LoginWebRequest, LoginWebResponse> handler,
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