using MixxFit.Api.Common.Results;

namespace MixxFit.Api.Domain.Entities.ValueObjects.Weights;

public record Weight : IComparable<Weight>
{
    public decimal Value { get; private init; }
    private Weight() { }

    public static Result<Weight> FromKilograms(decimal value)
    {
        if(value < 0)
            return WeightError.NegativeValue();

        return Rounded(value);
    }

    public static Result<Weight> FromPounds(decimal value)
    {
        if(value < 0)
            return WeightError.NegativeValue();

        return Rounded(value * WeightConstants.KilogramsPerPound);
    }

    // Half away from zero, the same as PostgreSQL numeric.
    private static Weight Rounded(decimal kilograms)
        => new() { Value = Math.Round(kilograms, WeightConstants.Scale, MidpointRounding.AwayFromZero) };

    public Weight Add(Weight other) => new() { Value = Value + other.Value };

    public Result<Weight> Subtract(Weight other) => FromKilograms(Value - other.Value);

    public int CompareTo(Weight? other) => other is null ? 1 : Value.CompareTo(other.Value);

    public static Weight operator +(Weight left, Weight right) => left.Add(right);
    public static Result<Weight> operator -(Weight left, Weight right) => left.Subtract(right);

    public static bool operator <(Weight left, Weight right) => left.CompareTo(right) < 0;
    public static bool operator >(Weight left, Weight right) => left.CompareTo(right) > 0;
    public static bool operator <=(Weight left, Weight right) => left.CompareTo(right) <= 0;
    public static bool operator >=(Weight left, Weight right) => left.CompareTo(right) >= 0;
}
