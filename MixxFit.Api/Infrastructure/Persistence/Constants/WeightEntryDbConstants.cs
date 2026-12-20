using MixxFit.Api.Domain.Entities.WeightEntries;

namespace MixxFit.Api.Infrastructure.Persistence.Constants;

public static class WeightEntryDbConstants
{
    public const string PrimaryKey = "PK_WeightEntries";
    public const string MeasuredDate = "MeasuredDate";
    public const string IndexOnePerDay = "IX_WeightEntries_OnePerDay";
    public const string NonNegativeConstraint = $"CK_{nameof(WeightEntry)}_NonNegative{nameof(WeightEntry.Weight)}";
}