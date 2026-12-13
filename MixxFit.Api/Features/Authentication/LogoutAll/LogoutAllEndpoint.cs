using MixxFit.Api.Common.Interfaces;
using MixxFit.Api.Common.Results;

namespace MixxFit.Api.Features.Authentication.LogoutAll;

public class LogoutAllEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("/auth/logout-all", async (
                IHandler<LogoutAllRequest, Updated> handler,
                CancellationToken ct) =>
            {
                var result = await handler.HandleAsync(new LogoutAllRequest(), ct);
                return result.ToNoContent();
            })
            .WithTags("Authentication")
            .ProducesProblem(StatusCodes.Status401Unauthorized);
    }
}
