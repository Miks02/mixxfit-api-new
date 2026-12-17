using MixxFit.Api.Common.Results;

namespace MixxFit.Api.Domain.Entities.ValueObjects.Weights;

public static class WeightError
{
    public static Error NegativeValue() 
        => new("Weight.GreaterThanZero", "Weight must be greater than zero", ErrorType.Validation);
}