using MixxFit.Api.Domain.Entities.WeightGoals;

namespace MixxFit.Api.Features.WeightTracking.Goals.SetGoal;

public record SetGoalResponse
{
    public Guid Id { get; init; }
    public decimal TargetWeight { get; init; }
    public decimal StartingWeight { get; init; }
    public GoalType GoalType { get; init; }
    public DateTime GoalSetAt { get; init; }
};