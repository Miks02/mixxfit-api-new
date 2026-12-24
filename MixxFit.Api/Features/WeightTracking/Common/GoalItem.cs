using System.Linq.Expressions;
using MixxFit.Api.Domain.Entities.WeightGoals;

namespace MixxFit.Api.Features.WeightTracking.Common;

public record GoalItem
{
    public Guid Id { get; init; }
    public decimal StartingWeight { get; init; }
    public decimal TargetWeight { get; init; }
    public DateTime GoalSetAt { get; init; }
    public GoalStatus GoalStatus { get; init; }
    public GoalType GoalType { get; init; }

    public static Expression<Func<WeightGoal, GoalItem>> Projection =>
        wg => new GoalItem
        {
            Id = wg.Id,
            StartingWeight = wg.StartingWeight.Value,
            TargetWeight = wg.TargetWeight.Value,
            GoalSetAt = wg.GoalSetAt,
            GoalStatus = wg.GoalStatus,
            GoalType = wg.GoalType
        };
}