using MixxFit.Api.Common.Results;
using MixxFit.Api.Domain.Entities.FitnessProfiles;
using MixxFit.Api.Domain.Entities.ValueObjects.Weights;
using MixxFit.Api.Domain.Entities.WeightGoals;

namespace MixxFit.Api.Domain.Entities.WeightEntries;

public class WeightEntry : IAuditable, ISoftDeletable
{
    public Guid Id { get; private set; }
    public Weight Weight { get; private set; } = null!;
    public DateTime MeasuredAt { get; private set; }
    
    public FitnessProfile FitnessProfile { get; private set; } = null!;
    public string FitnessProfileId { get; private set; } = null!;

    public DateTime CreatedAt { get; private set; }
    public DateTime? UpdatedAt { get; private set; }
    public bool IsDeleted { get; private set; }
    public DateTime? DeletedAt { get; private set; }
    
    public Guid? WeightGoalId { get; private set; }
    public WeightGoal? WeightGoal { get; private set; }
    
    public uint Version { get; private set; }
    
    private WeightEntry() {}

    public static Result<WeightEntry> Create(Guid id, string fitnessProfileId, Weight weight, DateTime measuredAt, DateTime utcNow)
    {
        var validationResult = Validate(weight.Value, measuredAt, utcNow);
        if (validationResult is not Validated)
            return validationResult.GetErrorOrThrow();

        return new WeightEntry
        {
            Id = id,
            FitnessProfileId = fitnessProfileId,
            Weight = weight,
            MeasuredAt = measuredAt,
        };
    }

    public Result<Deleted> Delete(DateTime utcNow)
    {
        if(IsDeleted)
            return WeightEntryError.ConcurrencyError();

        IsDeleted = true;
        DeletedAt = utcNow;
        return new Deleted();
    }

    private static Result<Validated> Validate(decimal weight, DateTime measuredAt, DateTime utcNow)
    {
        if(weight < WeightConstants.MinimumBodyWeight)
            return WeightError.MinBodyWeightExceeded(); 
        
        if(weight > WeightConstants.MaximumBodyWeight)
            return WeightError.MaxBodyWeightExceeded(); 
        
        if(measuredAt > utcNow)
            return WeightError.MeasuredAtInFuture();
        
        return new Validated();
    } 
    
}