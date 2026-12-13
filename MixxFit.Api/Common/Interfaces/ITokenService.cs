using MixxFit.Api.Domain.Entities.RefreshTokens;
using MixxFit.Api.Domain.Entities.Users;

namespace MixxFit.Api.Common.Interfaces;

public interface ITokenService
{
    /// <summary>Starts a new web session (login) and returns its first token pair.</summary>
    Task<AuthTokens> CreateWebSessionAsync(User user, IReadOnlyList<string> roles, CancellationToken ct = default);

    /// <summary>Starts a new mobile session (login) and returns its first token pair.</summary>
    Task<AuthTokens> CreateMobileSessionAsync(
        User user,
        IReadOnlyList<string> roles,
        string deviceName,
        MobilePlatform platform,
        CancellationToken ct = default);

    /// <summary>
    /// Revokes <paramref name="current"/> and issues its successor in the same session, in one SaveChanges.
    /// <paramref name="current"/> must be tracked, active and have <see cref="RefreshToken.User"/> loaded.
    /// Throws <see cref="Microsoft.EntityFrameworkCore.DbUpdateConcurrencyException"/> when a parallel
    /// request rotated the same token first.
    /// </summary>
    Task<AuthTokens> RotateAsync(RefreshToken current, CancellationToken ct = default);

    Task RevokeAllUserTokensAsync(string userId, CancellationToken ct = default);

    /// <summary>Revokes the active tokens of one session. Does nothing when the session is already revoked or expired.</summary>
    Task RevokeSessionAsync(string userId, Guid sessionId, CancellationToken ct = default);
}
