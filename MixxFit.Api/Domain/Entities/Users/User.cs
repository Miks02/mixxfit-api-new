using Microsoft.AspNetCore.Identity;
using MixxFit.Api.Domain.Entities.RefreshTokens;

namespace MixxFit.Api.Domain.Entities.Users;

public class User : IdentityUser
{
    public string? FirstName { get; private set; }
    public string? LastName { get; private set; }

    private readonly List<RefreshToken> _refreshTokens = [];
    public IReadOnlyCollection<RefreshToken> RefreshTokens => _refreshTokens.AsReadOnly();
}
