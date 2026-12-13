using MixxFit.Api.Common.Interfaces;
using MixxFit.Api.Common.Results;

namespace MixxFit.Api.Features.Authentication.RegisterMobile;

public class RegisterMobileEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("/auth/mobile/register", async (
                RegisterMobileRequest request,
                IHandler<RegisterMobileRequest, RegisterMobileResponse> handler,
                CancellationToken ct) =>
            {
                var result = await handler.HandleAsync(request, ct);
                return result.ToCreated(_ => "/users/me");
            })
            .WithTags("Authentication")
            .AllowAnonymous()
            .ProducesValidationProblem();
    }
}
