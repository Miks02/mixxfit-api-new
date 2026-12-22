namespace MixxFit.Api.Features.WeightTracking.Entries.GetWeightHistory;

public record GetWeightHistoryResponse
{
    public Guid Id { get; init; }
    public decimal Weight { get; init; }
    public string? Note { get; init; }
    public DateTime MeasuredAt { get; init; }
};
