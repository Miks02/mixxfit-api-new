using AwesomeAssertions;
using MixxFit.Api.Common.Results;
using MixxFit.Api.Domain.Entities.ValueObjects.Weights;
using MixxFit.Api.Domain.Entities.WeightGoals;
using Xunit.Sdk;

namespace MixxFit.UnitTests.Domain.Entities.WeightGoals;

public class WeightGoalTests
{
    private static Guid _id = Guid.NewGuid();
    private const string FitnessProfileId = "0b6f7c1e-3d2a-4f5b-9c8d-1e2f3a4b5c6d";
    // Smallest step the database stores (precision 6, scale 3).
    private const decimal SmallestStep = 0.001m;

    private static readonly DateTime UtcNow = new(2026, 3, 15, 10, 30, 0, DateTimeKind.Utc);

    private static Weight Kilograms(decimal value)
        => Weight.FromKilograms(value) switch
        {
            Weight weight => weight,
            Error error => throw new XunitException($"Expected a weight, but got error '{error.Code}'.")
        };

    private static Result<WeightGoal> Create(
        decimal targetWeight = 75m,
        decimal startingWeight = 80m,
        GoalType goalType = GoalType.Lose,
        DateTime? goalSetAt = null)
        => WeightGoal.Create(
            _id,
            FitnessProfileId,
            Kilograms(targetWeight),
            Kilograms(startingWeight),
            goalType,
            goalSetAt ?? UtcNow,
            UtcNow);

    private static WeightGoal CreateValid(
        decimal targetWeight = 75m,
        decimal startingWeight = 80m,
        GoalType goalType = GoalType.Lose,
        DateTime? goalSetAt = null)
        => Create(targetWeight, startingWeight, goalType, goalSetAt) switch
        {
            WeightGoal goal => goal,
            Error error => throw new XunitException($"Expected a weight goal, but got error '{error.Code}'.")
        };

    private static Error CreateInvalid(
        decimal targetWeight = 75m,
        decimal startingWeight = 80m,
        GoalType goalType = GoalType.Lose,
        DateTime? goalSetAt = null)
        => Create(targetWeight, startingWeight, goalType, goalSetAt) switch
        {
            Error error => error,
            WeightGoal => throw new XunitException("Expected a validation error, but a weight goal was created.")
        };

    #region Creation

    [Fact]
    public void Create_ShouldMapProvidedValues()
    {
        var goalSetAt = UtcNow.AddDays(-1);

        var goal = CreateValid(targetWeight: 75m, startingWeight: 80m, goalType: GoalType.Lose, goalSetAt: goalSetAt);

        goal.Id.Should().Be(_id);
        goal.FitnessProfileId.Should().Be(FitnessProfileId);
        goal.TargetWeight.Should().Be(Kilograms(75m));
        goal.StartingWeight.Should().Be(Kilograms(80m));
        goal.GoalType.Should().Be(GoalType.Lose);
        goal.GoalSetAt.Should().Be(UtcNow.AddDays(-1));
    }

    [Fact]
    public void Create_ShouldStartInProgressWithoutReachedDate()
    {
        var goal = CreateValid();

        goal.GoalStatus.Should().Be(GoalStatus.InProgress);
        goal.GoalReachedAt.Should().BeNull();
        goal.DeactivatedAt.Should().BeNull();
        goal.IsDeleted.Should().BeFalse();
        goal.DeletedAt.Should().BeNull();
    }

    #endregion

    #region Goal set date

    public static TheoryData<TimeSpan> NotFutureOffsets => [TimeSpan.Zero, -TimeSpan.FromTicks(1), -TimeSpan.FromDays(365)];

    public static TheoryData<TimeSpan> FutureOffsets => [TimeSpan.FromTicks(1), TimeSpan.FromSeconds(1), TimeSpan.FromDays(1)];

    [Theory]
    [MemberData(nameof(NotFutureOffsets))]
    public void Create_WhenGoalSetAtIsNotInFuture_ShouldSucceed(TimeSpan offset)
    {
        CreateValid(goalSetAt: UtcNow + offset).GoalSetAt.Should().Be(UtcNow + offset);
    }

    [Theory]
    [MemberData(nameof(FutureOffsets))]
    public void Create_WhenGoalSetAtIsInFuture_ShouldReturnInvalidGoalSetDate(TimeSpan offset)
    {
        CreateInvalid(goalSetAt: UtcNow + offset).Should().Be(WeightGoalError.InvalidGoalSetDate());
    }

    [Fact]
    public void Create_WhenGoalSetAtIsInFutureAndWeightsAreInvalid_ShouldReturnInvalidGoalSetDate()
    {
        CreateInvalid(80m, 80m, GoalType.Lose, UtcNow.AddTicks(1)).Should().Be(WeightGoalError.InvalidGoalSetDate());
    }

    #endregion

    #region Goal type

    public static TheoryData<decimal, decimal> LowerTargets => new()
    {
        { 75m, 80m },
        { 80m - SmallestStep, 80m },
        { 0m, 80m }
    };

    [Theory]
    [MemberData(nameof(LowerTargets))]
    public void Create_WhenLosingAndTargetIsBelowStart_ShouldSucceed(decimal target, decimal start)
    {
        CreateValid(target, start, GoalType.Lose).GoalType.Should().Be(GoalType.Lose);
    }

    [Theory]
    [MemberData(nameof(LowerTargets))]
    public void Create_WhenGainingAndTargetIsBelowStart_ShouldReturnInvalidGoalType(decimal target, decimal start)
    {
        CreateInvalid(target, start, GoalType.Gain).Should().Be(WeightGoalError.InvalidGoalType());
    }

    public static TheoryData<decimal, decimal> HigherTargets => new()
    {
        { 85m, 80m },
        { 80m + SmallestStep, 80m },
        { 80m, 0m }
    };

    [Theory]
    [MemberData(nameof(HigherTargets))]
    public void Create_WhenGainingAndTargetIsAboveStart_ShouldSucceed(decimal target, decimal start)
    {
        CreateValid(target, start, GoalType.Gain).GoalType.Should().Be(GoalType.Gain);
    }

    [Theory]
    [MemberData(nameof(HigherTargets))]
    public void Create_WhenLosingAndTargetIsAboveStart_ShouldReturnInvalidGoalType(decimal target, decimal start)
    {
        CreateInvalid(target, start, GoalType.Lose).Should().Be(WeightGoalError.InvalidGoalType());
    }

    [Theory]
    [InlineData(GoalType.Lose)]
    [InlineData(GoalType.Gain)]
    public void Create_WhenLosingOrGainingAndTargetEqualsStart_ShouldReturnEqualWeights(GoalType goalType)
    {
        CreateInvalid(80m, 80m, goalType).Should().Be(WeightGoalError.EqualWeights());
    }

    #endregion

    #region Maintain

    // At 80 kg the tolerance of 2.5% is exactly 2 kg; at 50 kg it is 1.25 kg.
    public static TheoryData<decimal, decimal> TargetsWithinTolerance => new()
    {
        { 80m, 80m },
        { 79m, 80m },
        { 81m, 80m },
        { 78m, 80m },
        { 82m, 80m },
        { 78m + SmallestStep, 80m },
        { 82m - SmallestStep, 80m },
        { 48.75m, 50m },
        { 51.25m, 50m },
        { 0m, 0m }
    };

    [Theory]
    [MemberData(nameof(TargetsWithinTolerance))]
    public void Create_WhenMaintainingAndTargetIsWithinTolerance_ShouldSucceed(decimal target, decimal start)
    {
        CreateValid(target, start, GoalType.Maintain).GoalType.Should().Be(GoalType.Maintain);
    }

    public static TheoryData<decimal, decimal> TargetsOutsideTolerance => new()
    {
        { 78m - SmallestStep, 80m },
        { 82m + SmallestStep, 80m },
        { 75m, 80m },
        { 85m, 80m },
        { 48.75m - SmallestStep, 50m },
        { 51.25m + SmallestStep, 50m },
        { SmallestStep, 0m },
        { 0m, 80m }
    };

    [Theory]
    [MemberData(nameof(TargetsOutsideTolerance))]
    public void Create_WhenMaintainingAndTargetIsOutsideTolerance_ShouldReturnMaintainTargetOutOfRange(decimal target, decimal start)
    {
        CreateInvalid(target, start, GoalType.Maintain).Should().Be(WeightGoalError.MaintainTargetOutOfRange());
    }

    #endregion

    #region Deactivate

    [Fact]
    public void Deactivate_WhenInProgress_ShouldSetInactiveAndDeactivatedAt()
    {
        var goal = CreateValid();
        var deactivatedAt = UtcNow.AddHours(1);

        var result = goal.Deactivate(deactivatedAt);

        result.Value.Should().BeOfType<Updated>();
        goal.GoalStatus.Should().Be(GoalStatus.Inactive);
        goal.DeactivatedAt.Should().Be(deactivatedAt);
    }

    [Fact]
    public void Deactivate_WhenAlreadyInactive_ShouldReturnAlreadyDeactivatedAndKeepFirstDate()
    {
        var goal = CreateValid();
        var firstDeactivation = UtcNow.AddHours(1);
        goal.Deactivate(firstDeactivation);

        var result = goal.Deactivate(UtcNow.AddHours(2));

        result.Value.Should().Be(WeightGoalError.AlreadyDeactivated());
        goal.GoalStatus.Should().Be(GoalStatus.Inactive);
        goal.DeactivatedAt.Should().Be(firstDeactivation);
    }

    [Fact]
    public void Deactivate_WhenReached_ShouldReturnAlreadyCompletedAndKeepReachedState()
    {
        var goal = CreateValid(targetWeight: 75m, startingWeight: 80m, goalType: GoalType.Lose);
        var reachedAt = UtcNow.AddDays(10);
        goal.ResolveCompletionStatus(Kilograms(75m), reachedAt);

        var result = goal.Deactivate(UtcNow.AddDays(20));

        result.Value.Should().Be(WeightGoalError.AlreadyCompleted());
        goal.GoalStatus.Should().Be(GoalStatus.Reached);
        goal.GoalReachedAt.Should().Be(reachedAt);
        goal.DeactivatedAt.Should().BeNull();
    }

    #endregion

    #region Completion

    private static bool Resolve(WeightGoal goal, decimal weight, DateTime measuredAt)
        => goal.ResolveCompletionStatus(Kilograms(weight), measuredAt);

    private static void ShouldBeReachedAt(WeightGoal goal, DateTime measuredAt)
    {
        goal.GoalStatus.Should().Be(GoalStatus.Reached);
        goal.GoalReachedAt.Should().Be(measuredAt);
    }

    private static void ShouldStillBeInProgress(WeightGoal goal)
    {
        goal.GoalStatus.Should().Be(GoalStatus.InProgress);
        goal.GoalReachedAt.Should().BeNull();
    }

    [Theory]
    [InlineData(75)]
    [InlineData(75 - 0.001)]
    [InlineData(60)]
    public void ResolveCompletionStatus_WhenLosingAndWeightIsAtOrBelowTarget_ShouldMarkReached(double weight)
    {
        var goal = CreateValid(targetWeight: 75m, startingWeight: 80m, goalType: GoalType.Lose);
        var measuredAt = UtcNow.AddDays(10);

        Resolve(goal, (decimal)weight, measuredAt).Should().BeTrue();

        ShouldBeReachedAt(goal, measuredAt);
    }

    [Theory]
    [InlineData(75 + 0.001)]
    [InlineData(80)]
    [InlineData(90)]
    public void ResolveCompletionStatus_WhenLosingAndWeightIsAboveTarget_ShouldReturnFalse(double weight)
    {
        var goal = CreateValid(targetWeight: 75m, startingWeight: 80m, goalType: GoalType.Lose);

        Resolve(goal, (decimal)weight, UtcNow.AddDays(10)).Should().BeFalse();

        ShouldStillBeInProgress(goal);
    }

    [Theory]
    [InlineData(85)]
    [InlineData(85 + 0.001)]
    [InlineData(100)]
    public void ResolveCompletionStatus_WhenGainingAndWeightIsAtOrAboveTarget_ShouldMarkReached(double weight)
    {
        var goal = CreateValid(targetWeight: 85m, startingWeight: 80m, goalType: GoalType.Gain);
        var measuredAt = UtcNow.AddDays(10);

        Resolve(goal, (decimal)weight, measuredAt).Should().BeTrue();

        ShouldBeReachedAt(goal, measuredAt);
    }

    [Theory]
    [InlineData(85 - 0.001)]
    [InlineData(80)]
    [InlineData(70)]
    public void ResolveCompletionStatus_WhenGainingAndWeightIsBelowTarget_ShouldReturnFalse(double weight)
    {
        var goal = CreateValid(targetWeight: 85m, startingWeight: 80m, goalType: GoalType.Gain);

        Resolve(goal, (decimal)weight, UtcNow.AddDays(10)).Should().BeFalse();

        ShouldStillBeInProgress(goal);
    }

    [Theory]
    [InlineData(80)]
    [InlineData(79)]
    [InlineData(81)]
    [InlineData(60)]
    [InlineData(100)]
    public void ResolveCompletionStatus_WhenMaintaining_ShouldNeverMarkReached(double weight)
    {
        var goal = CreateValid(targetWeight: 80m, startingWeight: 80m, goalType: GoalType.Maintain);

        Resolve(goal, (decimal)weight, UtcNow.AddDays(10)).Should().BeFalse();

        ShouldStillBeInProgress(goal);
    }

    [Theory]
    [InlineData(GoalType.Lose, 75)]
    [InlineData(GoalType.Gain, 85)]
    public void ResolveCompletionStatus_WhenMeasuredOneTickBeforeGoalSetAt_ShouldReturnFalse(GoalType goalType, int target)
    {
        var goal = CreateValid(targetWeight: target, startingWeight: 80m, goalType: goalType, goalSetAt: UtcNow.AddDays(-1));

        Resolve(goal, target, goal.GoalSetAt.AddTicks(-1)).Should().BeFalse();

        ShouldStillBeInProgress(goal);
    }

    [Theory]
    [InlineData(GoalType.Lose, 75)]
    [InlineData(GoalType.Gain, 85)]
    public void ResolveCompletionStatus_WhenMeasuredExactlyAtGoalSetAt_ShouldMarkReached(GoalType goalType, int target)
    {
        var goal = CreateValid(targetWeight: target, startingWeight: 80m, goalType: goalType, goalSetAt: UtcNow.AddDays(-1));

        Resolve(goal, target, goal.GoalSetAt).Should().BeTrue();

        ShouldBeReachedAt(goal, goal.GoalSetAt);
    }

    [Theory]
    [InlineData(-5)]
    [InlineData(20)]
    public void ResolveCompletionStatus_WhenAlreadyReached_ShouldReturnFalseAndKeepFirstReachedAt(int daysFromGoalSetAt)
    {
        var goal = CreateValid(targetWeight: 75m, startingWeight: 80m, goalType: GoalType.Lose, goalSetAt: UtcNow.AddDays(-10));
        var firstReachedAt = UtcNow;
        Resolve(goal, 75m, firstReachedAt);

        Resolve(goal, 70m, UtcNow.AddDays(daysFromGoalSetAt)).Should().BeFalse();

        ShouldBeReachedAt(goal, firstReachedAt);
    }

    [Fact]
    public void ResolveCompletionStatus_WhenNotReachedFirst_ShouldStillMarkReachedLater()
    {
        var goal = CreateValid(targetWeight: 75m, startingWeight: 80m, goalType: GoalType.Lose);
        var reachedAt = UtcNow.AddDays(20);

        Resolve(goal, 78m, UtcNow.AddDays(10)).Should().BeFalse();
        Resolve(goal, 74m, reachedAt).Should().BeTrue();

        ShouldBeReachedAt(goal, reachedAt);
    }

    [Theory]
    [InlineData(GoalType.Lose, 75)]
    [InlineData(GoalType.Gain, 85)]
    public void ResolveCompletionStatus_WhenDeactivatedAndMeasuredBeforeDeactivation_ShouldMarkReachedAndKeepDeactivatedAt(GoalType goalType, int target)
    {
        var goal = CreateValid(targetWeight: target, startingWeight: 80m, goalType: goalType, goalSetAt: UtcNow.AddDays(-10));
        var deactivatedAt = UtcNow;
        goal.Deactivate(deactivatedAt);
        var measuredAt = deactivatedAt.AddTicks(-1);

        Resolve(goal, target, measuredAt).Should().BeTrue();

        ShouldBeReachedAt(goal, measuredAt);
        goal.DeactivatedAt.Should().Be(deactivatedAt);
    }

    [Theory]
    [InlineData(GoalType.Lose, 75, 0)]
    [InlineData(GoalType.Gain, 85, 0)]
    [InlineData(GoalType.Lose, 75, 5)]
    [InlineData(GoalType.Gain, 85, 5)]
    public void ResolveCompletionStatus_WhenDeactivatedAndMeasuredAtOrAfterDeactivation_ShouldReturnFalseAndStayInactive(GoalType goalType, int target, int daysAfterDeactivation)
    {
        var goal = CreateValid(targetWeight: target, startingWeight: 80m, goalType: goalType, goalSetAt: UtcNow.AddDays(-10));
        var deactivatedAt = UtcNow.AddDays(-1);
        goal.Deactivate(deactivatedAt);

        Resolve(goal, target, deactivatedAt.AddDays(daysAfterDeactivation)).Should().BeFalse();

        goal.GoalStatus.Should().Be(GoalStatus.Inactive);
        goal.GoalReachedAt.Should().BeNull();
        goal.DeactivatedAt.Should().Be(deactivatedAt);
    }

    [Fact]
    public void ResolveCompletionStatus_WhenDeactivatedMaintainGoal_ShouldReturnFalseAndStayInactive()
    {
        var goal = CreateValid(targetWeight: 80m, startingWeight: 80m, goalType: GoalType.Maintain, goalSetAt: UtcNow.AddDays(-10));
        goal.Deactivate(UtcNow);

        Resolve(goal, 80m, UtcNow.AddDays(-5)).Should().BeFalse();

        goal.GoalStatus.Should().Be(GoalStatus.Inactive);
        goal.GoalReachedAt.Should().BeNull();
    }

    #endregion

    #region Covers

    [Fact]
    public void Covers_WhenInProgress_ShouldCoverFromGoalSetAtWithoutEnd()
    {
        var goal = CreateValid(goalSetAt: UtcNow.AddDays(-1));

        goal.Covers(goal.GoalSetAt.AddTicks(-1)).Should().BeFalse();
        goal.Covers(goal.GoalSetAt).Should().BeTrue();
        goal.Covers(goal.GoalSetAt.AddYears(10)).Should().BeTrue();
    }

    [Fact]
    public void Covers_WhenReached_ShouldCoverUpToAndIncludingGoalReachedAt()
    {
        var goal = CreateValid(targetWeight: 75m, startingWeight: 80m, goalType: GoalType.Lose, goalSetAt: UtcNow.AddDays(-10));
        var reachedAt = UtcNow;
        Resolve(goal, 75m, reachedAt);

        goal.Covers(goal.GoalSetAt.AddTicks(-1)).Should().BeFalse();
        goal.Covers(goal.GoalSetAt).Should().BeTrue();
        goal.Covers(reachedAt).Should().BeTrue();
        goal.Covers(reachedAt.AddTicks(1)).Should().BeFalse();
    }

    [Fact]
    public void Covers_WhenDeactivated_ShouldCoverUpToButExcludingDeactivatedAt()
    {
        var goal = CreateValid(goalSetAt: UtcNow.AddDays(-10));
        var deactivatedAt = UtcNow;
        goal.Deactivate(deactivatedAt);

        goal.Covers(goal.GoalSetAt.AddTicks(-1)).Should().BeFalse();
        goal.Covers(goal.GoalSetAt).Should().BeTrue();
        goal.Covers(deactivatedAt.AddTicks(-1)).Should().BeTrue();
        goal.Covers(deactivatedAt).Should().BeFalse();
    }

    [Fact]
    public void Covers_WhenDeactivatedGoalIsReachedLater_ShouldEndAtGoalReachedAt()
    {
        var goal = CreateValid(targetWeight: 75m, startingWeight: 80m, goalType: GoalType.Lose, goalSetAt: UtcNow.AddDays(-10));
        goal.Deactivate(UtcNow);
        var reachedAt = UtcNow.AddDays(-5);
        Resolve(goal, 75m, reachedAt);

        goal.Covers(reachedAt).Should().BeTrue();
        goal.Covers(reachedAt.AddTicks(1)).Should().BeFalse();
    }

    #endregion
}
