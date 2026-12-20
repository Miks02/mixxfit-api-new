namespace MixxFit.Api.Features.WeightTracking.Entries.DeleteWeight;

public record DeleteWeightRequest
{ 
    public Guid Id { get; init; }
};