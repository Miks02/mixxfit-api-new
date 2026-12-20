using MixxFit.Api.Common.Interfaces;
using MixxFit.Api.Common.Results;

namespace MixxFit.Api.Features.WeightTracking.Entries.LogWeight;

public class LogWeightEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("/weight-tracking/entries", async (
                LogWeightRequest request,
                IHandler<LogWeightRequest, LogWeightResponse> handler,
                CancellationToken ct) =>
            {
                var result = await handler.HandleAsync(request, ct);
                return result.ToCreated(r => $"/weight-tracking/entries/{r.Id}");
            })
            .WithTags("Weight Tracking")
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status409Conflict);
    }
}