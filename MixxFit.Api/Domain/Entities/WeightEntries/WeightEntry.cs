using MixxFit.Api.Common.Results;
using MixxFit.Api.Domain.Entities.FitnessProfiles;
using MixxFit.Api.Domain.Entities.ValueObjects.Weights;

namespace MixxFit.Api.Domain.Entities.WeightEntries;

public class WeightEntry : IAuditable, ISoftDeletable
{
    public Guid Id { get; private set; }
    public Weight Weight { get; private set; } = null!;
    public DateTime MeasuredAt { get; private set; }
    public string? Note { get; private set; }
    
    public FitnessProfile FitnessProfile { get; private set; } = null!;
    public string FitnessProfileId { get; private set; } = null!;

    public DateTime CreatedAt { get; private set; }
    public DateTime? UpdatedAt { get; private set; }
    public bool IsDeleted { get; private set; }
    public DateTime? DeletedAt { get; private set; }
    
    public uint Version { get; private set; }
    
    private WeightEntry() {}

    public static Result<WeightEntry> Create(Guid id, string fitnessProfileId, Weight weight, string? note, DateTime measuredAt, DateTime utcNow)
    {
        var normalizedNote = NormalizeNote(note);

        var validationResult = Validate(weight.Value, normalizedNote, measuredAt, utcNow);
        if (validationResult is not Validated)
            return validationResult.GetErrorOrThrow();

        return new WeightEntry
        {
            Id = id,
            FitnessProfileId = fitnessProfileId,
            Weight = weight,
            MeasuredAt = measuredAt,
            Note = normalizedNote,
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

    public static string? NormalizeNote(string? note)
        => string.IsNullOrWhiteSpace(note) ? null : note.Trim();

    private static Result<Validated> Validate(decimal weight, string? note, DateTime measuredAt, DateTime utcNow)
    {
        if(weight < WeightConstants.MinimumBodyWeight)
            return WeightError.MinBodyWeightExceeded(); 
        
        if(weight > WeightConstants.MaximumBodyWeight)
            return WeightError.MaxBodyWeightExceeded(); 
        
        if(measuredAt > utcNow)
            return WeightError.MeasuredAtInFuture();

        if(note?.Length > WeightEntryConstants.MaxNoteLength)
            return WeightEntryError.NoteTooLong();
        
        return new Validated();
    } 
    
}