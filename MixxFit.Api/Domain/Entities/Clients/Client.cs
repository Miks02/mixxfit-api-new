using MixxFit.Api.Domain.Entities.Users;

namespace MixxFit.Api.Domain.Entities.Clients;

public class Client
{
    public string UserId { get; private set; } = null!;
    public User User { get; private set; } = null!;

    private Client() {}

    internal static Client Create(User user) => new()
    {
        UserId = user.Id,
        User = user
    };
}
