namespace MixxFit.Api.Domain.Entities.WeightGoals;

public static class WeightGoalConstants
{
    public const decimal MaintainToleranceRatio = 0.025m;
    /// <summary>How old, relative to the goal's set time, the latest measurement may be to serve as its starting weight.</summary>
    public const int StartingWeightMaxAgeInDays = 7;
}
