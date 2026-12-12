using MixxFit.Api.Domain.Entities.Users;

namespace MixxFit.Api.Domain.Entities.Coaches;

public class Coach
{
    public string UserId { get; private set; } = null!;
    public User User { get; private set; } = null!;

    private Coach() {}

    internal static Coach Create(User user) => new()
    {
        UserId = user.Id,
        User = user
    };
}
