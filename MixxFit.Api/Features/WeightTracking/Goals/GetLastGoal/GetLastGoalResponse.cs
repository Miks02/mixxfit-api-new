using MixxFit.Api.Features.WeightTracking.Common;

namespace MixxFit.Api.Features.WeightTracking.Goals.GetLastGoal;

public record GetLastGoalResponse
{
    public decimal CurrentWeight { get; init; }
    public GoalItem? Goal { get; init; }
}