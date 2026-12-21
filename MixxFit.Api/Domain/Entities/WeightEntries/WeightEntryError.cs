using MixxFit.Api.Common.Results;

namespace MixxFit.Api.Domain.Entities.WeightEntries;

public static class WeightEntryError
{
    public static Error AlreadyExists()
        => new("WeightEntry.AlreadyExists", "There is already a weight entry with the same identifier.", ErrorType.Conflict);
    
    public static Error OverlappingWeightEntry()
        => new("WeightEntry.OverlappingWeightEntry", "There is already a weight entry for the given date.", ErrorType.Conflict);
    
    public static Error ConcurrencyError()
        => new("WeightEntry.ConcurrencyError", "There was a concurrency violation while modifying the state of the weight entry.", ErrorType.Conflict);
    
    public static Error NoteTooLong()
        => new("WeightEntry.NoteTooLong", $"Note must not exceed {WeightEntryConstants.MaxNoteLength} characters.", ErrorType.Validation);

    public static Error AlreadyDeleted()
        => new("WeightEntry.AlreadyDeleted", "The weight entry has already been deleted.", ErrorType.Conflict);
}