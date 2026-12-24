using MixxFit.Api.Common.Interfaces;
using MixxFit.Api.Common.Results;

namespace MixxFit.Api.Features.WeightTracking.GetWeightSummary;

public class GetWeightSummaryEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("/weight-tracking/summary", async (
                GetWeightSummaryRequest request,
                IHandler<GetWeightSummaryRequest, GetWeightSummaryResponse> handler,
                CancellationToken ct) =>
            {
                var result = await handler.HandleAsync(request, ct);
                return result.ToOk();
            })
            .WithTags("Weight Tracking");
    }
}