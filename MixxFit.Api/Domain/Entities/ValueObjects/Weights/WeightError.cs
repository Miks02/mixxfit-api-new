using MixxFit.Api.Common.Results;

namespace MixxFit.Api.Domain.Entities.ValueObjects.Weights;

public static class WeightError
{
    public static Error NegativeValue() 
        => new("Weight.GreaterThanZero", "Weight must be greater than zero", ErrorType.Validation);
    public static Error MaxBodyWeightExceeded() 
        => new("Weight.MaxBodyWeightExceeded", $"Weight is greater than {WeightConstants.MaximumBodyWeight}kg", ErrorType.Validation);
    public static Error MinBodyWeightExceeded() 
        => new("Weight.MinBodyWeightExceeded", $"Weight is lower than {WeightConstants.MinimumBodyWeight}kg", ErrorType.Validation);
    public static Error MeasuredAtInFuture()
        => new("Weight.MeasuredAtInFuture", "Weight must be measured at a time in the past", ErrorType.Validation);
}