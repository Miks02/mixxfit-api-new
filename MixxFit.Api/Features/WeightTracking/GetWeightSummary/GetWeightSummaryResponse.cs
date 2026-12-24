using MixxFit.Api.Common.Pagination;
using MixxFit.Api.Features.WeightTracking.Common;

namespace MixxFit.Api.Features.WeightTracking.GetWeightSummary;

public record GetWeightSummaryResponse
{
    public GoalItem? ActiveGoal { get; init; }
    public required CursorPage<WeightEntryItem> WeightEntries { get; init; }
}