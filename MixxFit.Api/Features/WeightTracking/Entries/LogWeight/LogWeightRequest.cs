namespace MixxFit.Api.Features.WeightTracking.Entries.LogWeight;

public record LogWeightRequest
{
    public Guid Id { get; init; }
    public decimal Weight { get; init; }
    public DateTimeOffset MeasuredAt { get; init; }
    public string? Note { get; init; }
};