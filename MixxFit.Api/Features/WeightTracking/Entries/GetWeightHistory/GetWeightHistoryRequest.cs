using Microsoft.AspNetCore.Mvc;

namespace MixxFit.Api.Features.WeightTracking.Entries.GetWeightHistory;

public record GetWeightHistoryRequest
{
    [FromQuery(Name = "cursor")]
    public string? Cursor { get; init; }
    [FromQuery(Name = "limit")]
    public int Limit { get; init; }
}
