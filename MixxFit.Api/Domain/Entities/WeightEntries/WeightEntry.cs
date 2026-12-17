using MixxFit.Api.Domain.Entities.FitnessProfiles;
using MixxFit.Api.Domain.Entities.ValueObjects.Weights;

namespace MixxFit.Api.Domain.Entities.WeightEntries;

public class WeightEntry : IAuditable, ISoftDeletable
{
    public Guid Id { get; private set; }
    public Weight Weight { get; private set; }
    public DateTime MeasuredAt { get; private set; }
    
    public FitnessProfile FitnessProfile { get; private set; } = null!;
    public string FitnessProfileId { get; private set; } = null!;

    public DateTime CreatedAt { get; private set; }
    public DateTime? UpdatedAt { get; private set; }
    public bool IsDeleted { get; private set; }
    public DateTime? DeletedAt { get; private set; }
    
    private WeightEntry() {}

    
}