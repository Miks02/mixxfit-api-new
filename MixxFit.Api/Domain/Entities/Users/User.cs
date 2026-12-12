using Microsoft.AspNetCore.Identity;
using MixxFit.Api.Domain.Entities.Admins;
using MixxFit.Api.Domain.Entities.Clients;
using MixxFit.Api.Domain.Entities.Coaches;
using MixxFit.Api.Domain.Entities.RefreshTokens;

namespace MixxFit.Api.Domain.Entities.Users;

public class User : IdentityUser
{
    public string? FirstName { get; private set; }
    public string? LastName { get; private set; }

    public Admin? Admin { get; private set; }
    public Coach? Coach { get; private set; }
    public Client? Client { get; private set; }

    private readonly List<RefreshToken> _refreshTokens = [];
    public IReadOnlyCollection<RefreshToken> RefreshTokens => _refreshTokens.AsReadOnly();

    private User() {}
    

    public static User CreateAdmin(string firstName, string lastName, string email)
    {
        var user = Create(firstName, lastName, email, emailConfirmed: true);
        user.Admin = Admin.Create(user);
        return user;
    }

    public static User CreateCoach(string firstName, string lastName, string email)
    {
        var user = Create(firstName, lastName, email, emailConfirmed: false);
        user.Coach = Coach.Create(user);
        return user;
    }

    public static User CreateClient(string firstName, string lastName, string email)
    {
        var user = Create(firstName, lastName, email, emailConfirmed: false);
        user.Client = Client.Create(user);
        return user;
    }

    private static User Create(string firstName, string lastName, string email, bool emailConfirmed)
    {
        var normalizedEmail = email.Trim();

        return new User
        {
            FirstName = firstName.Trim(),
            LastName = lastName.Trim(),
            Email = normalizedEmail,
            UserName = normalizedEmail,
            EmailConfirmed = emailConfirmed
        };
    }
}
