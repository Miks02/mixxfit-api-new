using MixxFit.Api.Common.Interfaces;
using MixxFit.Api.Common.Results;

namespace MixxFit.Api.Features.Authentication.GetMe;

public class GetMeEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("/auth/me", async (
                IHandler<GetMeRequest, GetMeResponse> handler,
                CancellationToken ct) =>
            {
                var result = await handler.HandleAsync(new GetMeRequest(), ct);
                return result.ToOk();
            })
            .WithTags("Authentication")
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status404NotFound);
    }
}
