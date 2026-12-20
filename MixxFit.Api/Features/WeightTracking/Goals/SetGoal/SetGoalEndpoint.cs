using MixxFit.Api.Common.Interfaces;
using MixxFit.Api.Common.Results;

namespace MixxFit.Api.Features.WeightTracking.Goals.SetGoal;

public class SetGoalEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("/weight-tracking/goals", async (
                SetGoalRequest request,
                IHandler<SetGoalRequest, SetGoalResponse> handler,
                CancellationToken ct) =>
            {
                var result = await handler.HandleAsync(request, ct);
                return result.ToCreated(r => $"/weight-tracking/goals/{r.Id}");
            })
            .WithTags("Weight Tracking")
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status409Conflict);
    }
}