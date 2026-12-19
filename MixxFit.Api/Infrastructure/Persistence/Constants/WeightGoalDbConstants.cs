using MixxFit.Api.Domain.Entities.WeightGoals;

namespace MixxFit.Api.Infrastructure.Persistence.Constants;

public static class WeightGoalDbConstants
{
    public const string PrimaryKey = $"PK_{nameof(WeightGoal)}s";
    public const string IndexOneActivePerProfile = $"IX_{nameof(WeightGoal)}_OneActivePerProfile";
    public const string ConstraintTargetWeightPerGoalType = $"CK_{nameof(WeightGoal)}_TargetWeightPerGoalType";
}