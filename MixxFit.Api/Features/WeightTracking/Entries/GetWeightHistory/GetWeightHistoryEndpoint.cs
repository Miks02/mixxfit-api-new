using MixxFit.Api.Common.Interfaces;
using MixxFit.Api.Common.Pagination;
using MixxFit.Api.Common.Results;

namespace MixxFit.Api.Features.WeightTracking.Entries.GetWeightHistory;

public class GetWeightHistoryEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("/weight-tracking/entries/history", async (
            [AsParameters] GetWeightHistoryRequest request,
            IHandler<GetWeightHistoryRequest, CursorPage<GetWeightHistoryResponse>> handler,
            CancellationToken ct) =>
        {
            var result = await handler.HandleAsync(request, ct);
            return result.ToOk();
        })
        .WithTags("Weight Tracking")
        .ProducesProblem(StatusCodes.Status400BadRequest);
    }
}
