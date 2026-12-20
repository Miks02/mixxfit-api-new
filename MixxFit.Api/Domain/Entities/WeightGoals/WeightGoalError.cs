using MixxFit.Api.Common.Results;

namespace MixxFit.Api.Domain.Entities.WeightGoals;

public static class WeightGoalError
{
    public static Error InvalidGoalType() =>
        new("WeightGoal.InvalidGoalType", "Invalid goal type for given weight.", ErrorType.Validation);

    public static Error InvalidGoalSetDate() =>
        new("WeightGoal.InvalidGoalSetDate", "Invalid goal set date.", ErrorType.Validation);

    public static Error EqualWeights() =>
        new("WeightGoal.EqualWeights", "Start and target weight are equal.", ErrorType.Validation);

    public static Error MaintainTargetOutOfRange() =>
        new(
            "WeightGoal.MaintainTargetOutOfRange",
            "Target weight for a maintain goal is too far from the starting weight.",
            ErrorType.Validation);

    public static Error AlreadyDeactivated() =>
        new("WeightGoal.AlreadyDeactivated", "Weight goal is already deactivated.", ErrorType.Conflict);

    public static Error AlreadyExists() =>
        new("WeightGoal.AlreadyExists", "Weight goal already exists.", ErrorType.Conflict);

    public static Error ConcurrencyError() =>
        new("WeightGoal.ConcurrencyError", "Weight goal has been modified in the meantime. PLease try again.",
            ErrorType.Conflict);

    public static Error AlreadyCompleted() =>
        new("WeightGoal.AlreadyCompleted", "Weight goal is already completed.", ErrorType.Conflict);
}