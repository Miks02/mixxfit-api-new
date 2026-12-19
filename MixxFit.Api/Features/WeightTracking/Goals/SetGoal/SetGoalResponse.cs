using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using MixxFit.Api.Domain.Entities.WeightGoals;

namespace MixxFit.Api.Features.WeightTracking.Goals.SetGoal;

public record SetGoalResponse
{
    public Guid Id { get; init; }
    public decimal TargetWeight { get; init; }
    public decimal StartingWeight { get; init; }
    public GoalType GoalType { get; init; }
    public DateTime GoalSetAt { get; init; }
    public GoalStatus GoalStatus { get; init; }

    public static readonly Expression<Func<WeightGoal, SetGoalResponse>>
        Projection = goal => new SetGoalResponse
        {
            Id = goal.Id,
            TargetWeight = goal.TargetWeight.Value,
            StartingWeight = goal.StartingWeight.Value,
            GoalSetAt = goal.GoalSetAt,
            GoalType = goal.GoalType,
            GoalStatus = goal.GoalStatus
        };
        
     public static SetGoalResponse MapToResponse(WeightGoal goal)
        => Mapper(goal);
        
    private static readonly Func<WeightGoal, SetGoalResponse>
        Mapper = Projection.Compile();
   
};