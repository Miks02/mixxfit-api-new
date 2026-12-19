using AwesomeAssertions;
using MixxFit.Api.Common.Results;
using MixxFit.Api.Domain.Entities.ValueObjects.Weights;
using Xunit.Sdk;

namespace MixxFit.UnitTests.Domain.ValueObjects;

public class WeightTests
{
    private const decimal SmallestStep = 0.0000000000000000000000000001m;

    public static TheoryData<decimal> NegativeValues => [-SmallestStep, -0.01m, -1m, decimal.MinValue];

    private static Weight Valid(Result<Weight> result)
        => result switch
        {
            Weight weight => weight,
            Error error => throw new XunitException($"Expected a weight, but got error '{error.Code}'.")
        };

    private static Error Invalid(Result<Weight> result)
        => result switch
        {
            Error error => error,
            Weight weight => throw new XunitException($"Expected an error, but got a weight of {weight.Value} kg.")
        };

    private static Weight Kilograms(decimal value) => Valid(Weight.FromKilograms(value));

    private static Weight Pounds(decimal value) => Valid(Weight.FromPounds(value));

    #region Creation

    public static TheoryData<decimal> ValidKilograms => [0m, 0.001m, 0.01m, 82.5m, 82.125m, decimal.MaxValue];

    [Theory]
    [MemberData(nameof(ValidKilograms))]
    public void FromKilograms_WhenValueHasAtMostScaleDecimals_ShouldKeepExactValue(decimal value)
    {
        Kilograms(value).Value.Should().Be(value);
    }

    public static TheoryData<decimal, decimal> RoundedKilograms => new()
    {
        { SmallestStep, 0m },
        { 0.0004m, 0m },
        { 0.0005m, 0.001m },
        { 80.0004m, 80m },
        { 80.0005m, 80.001m },
        { 80.0025m, 80.003m },
        { 79.9996m, 80m },
        { 82.4999m, 82.5m }
    };

    [Theory]
    [MemberData(nameof(RoundedKilograms))]
    public void FromKilograms_WhenValueHasMoreDecimalsThanScale_ShouldRoundHalfAwayFromZero(decimal value, decimal expected)
    {
        Kilograms(value).Value.Should().Be(expected);
    }

    [Theory]
    [MemberData(nameof(NegativeValues))]
    public void FromKilograms_WhenValueIsNegative_ShouldReturnNegativeValueError(decimal value)
    {
        Invalid(Weight.FromKilograms(value)).Should().Be(WeightError.NegativeValue());
    }

    public static TheoryData<decimal, decimal> PoundsInKilograms => new()
    {
        { 0m, 0m },
        { 0.01m, 0.005m },
        { 1m, 0.454m },
        { 100m, 45.359m },
        { 220.5m, 100.017m }
    };

    [Theory]
    [MemberData(nameof(PoundsInKilograms))]
    public void FromPounds_WhenValueIsNotNegative_ShouldConvertToRoundedKilograms(decimal pounds, decimal expectedKilograms)
    {
        Pounds(pounds).Value.Should().Be(expectedKilograms);
    }

    [Fact]
    public void FromPounds_WhenValueIsMaximum_ShouldNotOverflow()
    {
        Pounds(decimal.MaxValue).Value.Should().BePositive().And.BeLessThan(decimal.MaxValue);
    }

    [Theory]
    [MemberData(nameof(NegativeValues))]
    public void FromPounds_WhenValueIsNegative_ShouldReturnNegativeValueError(decimal value)
    {
        Invalid(Weight.FromPounds(value)).Should().Be(WeightError.NegativeValue());
    }

    #endregion

    #region Arithmetic

    public static TheoryData<decimal, decimal, decimal> Sums => new()
    {
        { 0m, 0m, 0m },
        { 80m, 0m, 80m },
        { 0m, 80m, 80m },
        { 80.25m, 2.5m, 82.75m },
        { decimal.MaxValue, 0m, decimal.MaxValue },
        { decimal.MaxValue - 1m, 1m, decimal.MaxValue }
    };

    [Theory]
    [MemberData(nameof(Sums))]
    public void Add_ShouldReturnSum(decimal left, decimal right, decimal expected)
    {
        Kilograms(left).Add(Kilograms(right)).Value.Should().Be(expected);
        (Kilograms(left) + Kilograms(right)).Value.Should().Be(expected);
    }

    public static TheoryData<decimal, decimal, decimal> Differences => new()
    {
        { 0m, 0m, 0m },
        { 80m, 0m, 80m },
        { 80m, 80m, 0m },
        { 80m, 79.99m, 0.01m },
        { 1m, 0.999m, 0.001m },
        { 1m, 1m - SmallestStep, 0m },
        { decimal.MaxValue, decimal.MaxValue, 0m }
    };

    [Theory]
    [MemberData(nameof(Differences))]
    public void Subtract_WhenResultIsNotNegative_ShouldReturnDifference(decimal left, decimal right, decimal expected)
    {
        Valid(Kilograms(left).Subtract(Kilograms(right))).Value.Should().Be(expected);
        Valid(Kilograms(left) - Kilograms(right)).Value.Should().Be(expected);
    }

    public static TheoryData<decimal, decimal> NegativeDifferences => new()
    {
        { 0m, 0.001m },
        { 0.999m, 1m },
        { 79.99m, 80m },
        { 0m, decimal.MaxValue }
    };

    [Theory]
    [MemberData(nameof(NegativeDifferences))]
    public void Subtract_WhenResultIsNegative_ShouldReturnNegativeValueError(decimal left, decimal right)
    {
        Invalid(Kilograms(left).Subtract(Kilograms(right))).Should().Be(WeightError.NegativeValue());
        Invalid(Kilograms(left) - Kilograms(right)).Should().Be(WeightError.NegativeValue());
    }

    [Fact]
    public void AddAndSubtract_ShouldNotChangeOperands()
    {
        var left = Kilograms(80m);
        var right = Kilograms(5m);

        _ = left + right;
        _ = left - right;

        left.Value.Should().Be(80m);
        right.Value.Should().Be(5m);
    }

    #endregion

    #region Comparison

    public static TheoryData<decimal, decimal, int> Comparisons => new()
    {
        { 0m, 0m, 0 },
        { 80m, 80m, 0 },
        { 80m, 80.00m, 0 },
        { 0.999m, 1m, -1 },
        { 1m, 0.999m, 1 },
        { 1m - SmallestStep, 1m, 0 },
        { 0m, decimal.MaxValue, -1 },
        { decimal.MaxValue, 0m, 1 }
    };

    [Theory]
    [MemberData(nameof(Comparisons))]
    public void Comparison_ShouldOrderByValue(decimal leftValue, decimal rightValue, int expectedSign)
    {
        var left = Kilograms(leftValue);
        var right = Kilograms(rightValue);

        Math.Sign(left.CompareTo(right)).Should().Be(expectedSign);
        (left < right).Should().Be(expectedSign < 0);
        (left > right).Should().Be(expectedSign > 0);
        (left <= right).Should().Be(expectedSign <= 0);
        (left >= right).Should().Be(expectedSign >= 0);
        (left == right).Should().Be(expectedSign == 0);
        (left != right).Should().Be(expectedSign != 0);
    }

    [Fact]
    public void CompareTo_WhenOtherIsNull_ShouldBePositive()
    {
        Kilograms(0m).CompareTo(null).Should().BePositive();
    }

    [Fact]
    public void Equality_WhenSameWeightInDifferentUnits_ShouldBeEqual()
    {
        var pounds = Pounds(100m);
        var kilograms = Kilograms(45.359237m);

        pounds.Should().Be(kilograms);
        pounds.GetHashCode().Should().Be(kilograms.GetHashCode());
    }

    #endregion
}
