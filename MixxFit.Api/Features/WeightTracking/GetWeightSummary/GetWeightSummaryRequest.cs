namespace MixxFit.Api.Features.WeightTracking.GetWeightSummary;

public record GetWeightSummaryRequest
{
    public int Limit { get; init; }
};