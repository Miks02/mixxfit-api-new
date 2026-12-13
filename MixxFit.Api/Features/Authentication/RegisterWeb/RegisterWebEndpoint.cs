using MixxFit.Api.Common.Interfaces;
using MixxFit.Api.Common.Results;

namespace MixxFit.Api.Features.Authentication.RegisterWeb;

public class RegisterWebEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("/auth/register", async (
                RegisterWebRequest request,
                IHandler<RegisterWebRequest, RegisterWebResponse> handler,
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
