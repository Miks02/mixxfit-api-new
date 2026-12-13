using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using MixxFit.Api.Common.Interfaces;
using MixxFit.Api.Common.Results;
using MixxFit.Api.Domain.Entities.Auth;
using MixxFit.Api.Domain.Entities.RefreshTokens;
using MixxFit.Api.Infrastructure.Exceptions;
using MixxFit.Api.Infrastructure.Persistence;
using MixxFit.Api.Infrastructure.Security;

namespace MixxFit.Api.Features.Authentication.RotateTokensMobile;

public class RotateTokensMobileHandler(
    AppDbContext context,
    TimeProvider timeProvider,
    ITokenService tokenService,
    IOptions<RefreshTokenOptions> refreshOptions)
    : IHandler<RotateTokensMobileRequest, RotateTokensMobileResponse>
{
    public async Task<Result<RotateTokensMobileResponse>> HandleAsync(RotateTokensMobileRequest request, CancellationToken ct = default)
    {
        var utcNow = timeProvider.GetUtcNow().UtcDateTime;
        var tokenHash = RefreshToken.HashToken(request.RefreshToken);

        var current = await context.RefreshTokens
            .Include(rt => rt.User)
            .FirstOrDefaultAsync(rt => rt.TokenHash == tokenHash, ct);

        if (current is null)
            return AuthError.ExpiredToken();

        if (current.WasRotated)
        {
            var gracePeriod = TimeSpan.FromSeconds(refreshOptions.Value.ReuseGracePeriodInSeconds);

            if (current.RevokedAt!.Value + gracePeriod > utcNow)
                return AuthError.TokenAlreadyRotated();

            await tokenService.RevokeAllUserTokensAsync(current.UserId, CancellationToken.None);
            throw new RefreshTokenReuseException(current.UserId, current.SessionId);
        }

        if (current.ClientType != ClientType.Mobile || !current.IsActive(utcNow))
            return AuthError.ExpiredToken();

        AuthTokens tokens;

        try
        {
            tokens = await tokenService.RotateAsync(current, ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            return AuthError.TokenAlreadyRotated();
        }

        return new RotateTokensMobileResponse
        {
            AccessToken = tokens.AccessToken,
            AccessTokenExpiresAt = tokens.AccessTokenExpiresAt,
            RefreshToken = tokens.RefreshToken,
            RefreshTokenExpiresAt = tokens.RefreshTokenExpiresAt
        };
    }
}
