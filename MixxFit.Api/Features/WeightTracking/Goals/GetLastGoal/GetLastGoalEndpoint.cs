using MixxFit.Api.Common.Interfaces;
using MixxFit.Api.Common.Results;

namespace MixxFit.Api.Features.WeightTracking.Goals.GetLastGoal;

public class GetLastGoalEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("/weight-tracking/goals/last", async Task<IResult> (
                IHandler<GetLastGoalRequest, GetLastGoalResponse> handler,
                CancellationToken ct
            ) =>
            {
                var result = await handler.HandleAsync(new GetLastGoalRequest(), ct);
                return result.ToOk();
            })
            .WithTags("Weight Tracking");
    }
}