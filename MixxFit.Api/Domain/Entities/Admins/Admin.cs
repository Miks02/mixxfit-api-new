using MixxFit.Api.Domain.Entities.Users;

namespace MixxFit.Api.Domain.Entities.Admins;

public class Admin
{
    public string UserId { get; private set; } = null!;
    public User User { get; private set; } = null!;

    private Admin() {}

    internal static Admin Create(User user) => new()
    {
        UserId = user.Id,
        User = user
    };
}
