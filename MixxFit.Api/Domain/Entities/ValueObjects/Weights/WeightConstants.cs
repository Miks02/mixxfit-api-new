namespace MixxFit.Api.Domain.Entities.ValueObjects.Weights;

public static class WeightConstants
{
    public const decimal KilogramsPerPound = 0.45359237m;
    public const decimal MaximumBodyWeight = 500m;
    public const decimal MinimumBodyWeight = 20m;

    /// <summary>Column precision and scale; <see cref="Weight"/> rounds to <see cref="Scale"/> so the domain checks the stored value.</summary>
    public const int Precision = 6;
    public const int Scale = 3;
}