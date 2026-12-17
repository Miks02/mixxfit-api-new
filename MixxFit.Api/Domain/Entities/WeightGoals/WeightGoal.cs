using MixxFit.Api.Domain.Entities.FitnessProfiles;
using MixxFit.Api.Domain.Entities.ValueObjects.Weights;

namespace MixxFit.Api.Domain.Entities.WeightGoals;

public class WeightGoal : IAuditable, ISoftDeletable
{
    public Guid Id { get; private set; }
    public Weight TargetWeight { get; private set; } = null!;
    public Weight StartingWeight { get; private set; } = null!;
    public DateTime GoalSetAt { get; private set; }
    public GoalType GoalType { get; private set; }
    public GoalStatus GoalStatus { get; private set; } 
    public DateTime? GoalReachedAt { get; private set; }
    
    public FitnessProfile FitnessProfile { get; private set; } = null!;
    public string FitnessProfileId { get; private set; } = null!;

    public DateTime CreatedAt { get; private set; }
    public DateTime? UpdatedAt { get; private set; }
    public bool IsDeleted { get; private set; }
    public DateTime? DeletedAt { get; private set; }
    
    private WeightGoal() {}
}