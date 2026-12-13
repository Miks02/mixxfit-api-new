using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using MixxFit.Api.Common.Interfaces;
using MixxFit.Api.Common.Results;
using MixxFit.Api.Domain.Entities.Auth;
using MixxFit.Api.Domain.Entities.RefreshTokens;
using MixxFit.Api.Infrastructure.Exceptions;
using MixxFit.Api.Infrastructure.Persistence;
using MixxFit.Api.Infrastructure.Security;

namespace MixxFit.Api.Features.Authentication.RotateTokensWeb;

public class RotateTokensWebHandler(
    AppDbContext context,
    TimeProvider timeProvider,
    ITokenService tokenService,
    ICookieProvider cookieProvider,
    IOptions<RefreshTokenOptions> refreshOptions)
    : IHandler<RotateTokensWebRequest, Updated>
{
    public async Task<Result<Updated>> HandleAsync(RotateTokensWebRequest request, CancellationToken ct = default)
    {
        var rawToken = cookieProvider.GetRefreshToken();

        if (string.IsNullOrWhiteSpace(rawToken))
            return AuthError.MissingToken();

        var utcNow = timeProvider.GetUtcNow().UtcDateTime;
        var tokenHash = RefreshToken.HashToken(rawToken);

        var current = await context.RefreshTokens
            .Include(rt => rt.User)
            .FirstOrDefaultAsync(rt => rt.TokenHash == tokenHash, ct);

        if (current is null)
        {
            cookieProvider.RemoveAuthCookies();
            return AuthError.ExpiredToken();
        }

        if (current.WasRotated)
        {
            var gracePeriod = TimeSpan.FromSeconds(refreshOptions.Value.ReuseGracePeriodInSeconds);

            // A parallel request rotated this token a moment ago and already set the new cookies: keep them.
            if (current.RevokedAt!.Value + gracePeriod > utcNow)
                return AuthError.TokenAlreadyRotated();

            await tokenService.RevokeAllUserTokensAsync(current.UserId, CancellationToken.None);
            throw new RefreshTokenReuseException(current.UserId, current.SessionId);
        }

        if (current.ClientType != ClientType.Web || !current.IsActive(utcNow))
        {
            cookieProvider.RemoveAuthCookies();
            return AuthError.ExpiredToken();
        }

        AuthTokens tokens;

        try
        {
            tokens = await tokenService.RotateAsync(current, ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            // A parallel request rotated this token first and already set the new cookies: keep them.
            return AuthError.TokenAlreadyRotated();
        }

        cookieProvider.SetAuthCookies(
            tokens.AccessToken,
            tokens.AccessTokenExpiresAt,
            tokens.RefreshToken,
            tokens.RefreshTokenExpiresAt);

        return new Updated();
    }
}
