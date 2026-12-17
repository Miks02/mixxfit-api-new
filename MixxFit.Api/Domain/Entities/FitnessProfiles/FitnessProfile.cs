using MixxFit.Api.Domain.Entities.Users;

namespace MixxFit.Api.Domain.Entities.FitnessProfiles;

public class FitnessProfile : IAuditable, ISoftDeletable
{
    public string UserId { get; private set; } = null!;
    public User User { get; private set; } = null!;
    
    public DateTime? DateOfBirth { get; private set; }
    public Gender? Gender { get; private set; }
    public decimal? Height { get; private set; }

    public DateTime CreatedAt { get; private set; }
    public DateTime? UpdatedAt { get; private set; }
    public bool IsDeleted { get; private set; }
    public DateTime? DeletedAt { get; private set; }
    
    private FitnessProfile() {}

    public static FitnessProfile CreateEmpty(string userId)
    {
        return new FitnessProfile
        {
            UserId = userId,
        };
    }
}