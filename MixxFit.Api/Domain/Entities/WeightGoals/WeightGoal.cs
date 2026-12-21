using MixxFit.Api.Common.Results;
using MixxFit.Api.Domain.Entities.FitnessProfiles;
using MixxFit.Api.Domain.Entities.ValueObjects.Weights;

namespace MixxFit.Api.Domain.Entities.WeightGoals;

public class WeightGoal : IAuditable, ISoftDeletable
{
    public Guid Id { get; private set; }
    public Weight TargetWeight { get; private set; } = null!;
    public Weight StartingWeight { get; private set; } = null!;
    public DateTime GoalSetAt { get; private set; }
    public GoalType GoalType { get; private set; }
    public GoalStatus GoalStatus { get; private set; } 
    public DateTime? GoalReachedAt { get; private set; }
    public DateTime? DeactivatedAt { get; private set; }
    
    public FitnessProfile FitnessProfile { get; private set; } = null!;
    public string FitnessProfileId { get; private set; } = null!;

    public DateTime CreatedAt { get; private set; }
    public DateTime? UpdatedAt { get; private set; }
    public bool IsDeleted { get; private set; }
    public DateTime? DeletedAt { get; private set; }
    
    public uint Version { get; private set; }
    
    private WeightGoal() {}

    public static Result<WeightGoal> Create(
        Guid id,
        string fitnessProfileId,
        Weight targetWeight,
        Weight startingWeight,
        GoalType goalType,
        DateTime goalSetAt,
        DateTime utcNow)
    {
        var validationResult = Validate(targetWeight.Value, startingWeight.Value, goalType, goalSetAt, utcNow); 
        
        if(validationResult.Value is Error error)
            return error;
        
        var weightGoal = new WeightGoal
        {
            Id = id,
            FitnessProfileId = fitnessProfileId,
            TargetWeight = targetWeight,
            StartingWeight = startingWeight,
            GoalType = goalType,
            GoalSetAt = goalSetAt,
            GoalStatus = GoalStatus.InProgress
        };

        return weightGoal;
    }

    public Result<Updated> Deactivate(DateTime deactivatedAt)
    {
        if(GoalStatus == GoalStatus.Reached)
            return WeightGoalError.AlreadyCompleted();
        
        if(GoalStatus == GoalStatus.Inactive)
            return WeightGoalError.AlreadyDeactivated();
        
        DeactivatedAt = deactivatedAt;
        GoalStatus = GoalStatus.Inactive;

        return new Updated();
    }
    

    public bool Covers(DateTime measuredAt)
    {
        if (IsDeleted || measuredAt < GoalSetAt)
            return false;

        if (GoalReachedAt != null && measuredAt > GoalReachedAt)
            return false;

        if (DeactivatedAt != null && measuredAt >= DeactivatedAt)
            return false;

        return true;
    }

    public bool ResolveCompletionStatus(Weight weight, DateTime weightMeasuredAt)
    {
        if (!ValidateCompletion(weight, weightMeasuredAt))
            return false;

        GoalStatus = GoalStatus.Reached;
        GoalReachedAt = weightMeasuredAt;

        return true;
    }

    private bool ValidateCompletion(Weight weight, DateTime weightMeasuredAt)
    {
        if (GoalStatus == GoalStatus.Reached || GoalType == GoalType.Maintain)
            return false;

        if (!Covers(weightMeasuredAt))
            return false;

        if(GoalType == GoalType.Lose && weight > TargetWeight)
            return false;
        
        if(GoalType == GoalType.Gain && weight < TargetWeight)
            return false;

        return true;
    }

    private static Result<Validated> Validate(
        decimal targetWeight,
        decimal startingWeight,
        GoalType goalType,
        DateTime goalSetAt,
        DateTime utcNow)
    {
        if(goalSetAt > utcNow)
            return WeightGoalError.InvalidGoalSetDate();

        if(goalType == GoalType.Maintain)
        {
            var maxDifference = startingWeight * WeightGoalConstants.MaintainToleranceRatio;

            if(Math.Abs(targetWeight - startingWeight) > maxDifference)
                return WeightGoalError.MaintainTargetOutOfRange();

            return new Validated();
        }

        if(targetWeight == startingWeight)
            return WeightGoalError.EqualWeights();
        
        if(targetWeight > startingWeight && goalType == GoalType.Lose)
            return WeightGoalError.InvalidGoalType();
        
        if(targetWeight < startingWeight && goalType == GoalType.Gain)
            return WeightGoalError.InvalidGoalType(); 
        
        return new Validated();
    }
}