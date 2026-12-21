using MixxFit.Api.Domain.Entities.WeightGoals;

namespace MixxFit.Api.Features.WeightTracking.Goals.SetGoal;

public record SetGoalRequest
{
    public Guid Id { get; init; }
    public decimal TargetWeight { get; init; }
    public StartingWeightItem StartingWeight { get; init; } = null!;
    public GoalType GoalType { get; init; }
    public DateTimeOffset GoalSetAt { get; init; }

    public record StartingWeightItem
    {
        public Guid Id { get; init; }
        public decimal Weight { get; init; }
        public string? Note { get; init; }
    }
};