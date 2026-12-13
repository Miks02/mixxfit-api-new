using MixxFit.Api.Common.Interfaces;
using MixxFit.Api.Common.Results;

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
            .ProducesProblem(StatusCodes.Status401Unauthorized);
    }
}
