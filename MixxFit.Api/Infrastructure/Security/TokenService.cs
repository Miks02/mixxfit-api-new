using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using MixxFit.Api.Common.Interfaces;
using MixxFit.Api.Domain.Entities.RefreshTokens;
using MixxFit.Api.Domain.Entities.Users;
using MixxFit.Api.Infrastructure.Exceptions;
using MixxFit.Api.Infrastructure.Persistence;

namespace MixxFit.Api.Infrastructure.Security;

public class TokenService(
    AppDbContext context,
    UserManager<User> userManager,
    IUserProvider userProvider,
    IOptions<JwtOptions> jwtOptions,
    IOptions<RefreshTokenOptions> refreshOptions,
    TimeProvider timeProvider) : ITokenService
{
    private const string RoleClaim = "role";

    private static readonly JsonWebTokenHandler TokenHandler = new();

    public Task<AuthTokens> CreateWebSessionAsync(User user, IReadOnlyList<string> roles, CancellationToken ct = default)
    {
        var now = timeProvider.GetUtcNow();
        var rawToken = RefreshToken.CreateRawToken();

        var refreshToken = RefreshToken.CreateForWeb(
            tokenHash: RefreshToken.HashToken(rawToken),
            userId: user.Id,
            sessionId: RefreshToken.GenerateSessionId(),
            userAgent: userProvider.GetUserAgent(),
            userIp: userProvider.GetUserIpAddress(),
            expiresAt: (now + refreshOptions.Value.GetLifetime(ClientType.Web)).UtcDateTime);

        return SaveNewSessionAsync(user, roles, refreshToken, rawToken, now, ct);
    }

    public Task<AuthTokens> CreateMobileSessionAsync(
        User user,
        IReadOnlyList<string> roles,
        string deviceName,
        MobilePlatform platform,
        CancellationToken ct = default)
    {
        var now = timeProvider.GetUtcNow();
        var rawToken = RefreshToken.CreateRawToken();

        var refreshToken = RefreshToken.CreateForMobile(
            tokenHash: RefreshToken.HashToken(rawToken),
            userId: user.Id,
            sessionId: RefreshToken.GenerateSessionId(),
            userAgent: userProvider.GetUserAgent(),
            userIp: userProvider.GetUserIpAddress(),
            expiresAt: (now + refreshOptions.Value.GetLifetime(ClientType.Mobile)).UtcDateTime,
            deviceName: deviceName,
            platform: platform);

        return SaveNewSessionAsync(user, roles, refreshToken, rawToken, now, ct);
    }

    public async Task<AuthTokens> RotateAsync(RefreshToken current, CancellationToken ct = default)
    {
        var now = timeProvider.GetUtcNow();
        var rawToken = RefreshToken.CreateRawToken();

        var successor = current.Rotate(
            newTokenHash: RefreshToken.HashToken(rawToken),
            userIp: userProvider.GetUserIpAddress(),
            utcNow: now.UtcDateTime,
            newExpiresAt: (now + refreshOptions.Value.GetLifetime(current.ClientType)).UtcDateTime);

        context.RefreshTokens.Add(successor);
        
        await context.SaveChangesAsync(ct);

        var roles = (await userManager.GetRolesAsync(current.User)).ToList();
        return BuildTokens(current.User, roles, successor, rawToken, now);
    }

    public async Task RevokeAllUserTokensAsync(string userId, CancellationToken ct = default)
    {
        var now = timeProvider.GetUtcNow().UtcDateTime;

        try
        {
            await context.RefreshTokens
                .Where(rt => rt.UserId == userId && rt.RevokedAt == null && rt.ExpiresAt > now)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(rt => rt.RevokedAt, now)
                    .SetProperty(rt => rt.UpdatedAt, now), ct);
        }
        catch (DbUpdateException ex)
        {
            throw new SecurityDbUpdateException(userId, "An error occurred while revoking refresh tokens in the database.", ex);
        }
    }

    public async Task RevokeSessionAsync(string userId, Guid sessionId, CancellationToken ct = default)
    {
        var now = timeProvider.GetUtcNow().UtcDateTime;

        try
        {
            await context.RefreshTokens
                .Where(rt => rt.UserId == userId && rt.SessionId == sessionId && rt.RevokedAt == null && rt.ExpiresAt > now)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(rt => rt.RevokedAt, now)
                    .SetProperty(rt => rt.UpdatedAt, now), ct);
        }
        catch (DbUpdateException ex)
        {
            throw new SecurityDbUpdateException(userId, "An error occurred while revoking refresh token in the database.", ex);
        }
    }

    private async Task<AuthTokens> SaveNewSessionAsync(
        User user,
        IReadOnlyList<string> roles,
        RefreshToken refreshToken,
        string rawToken,
        DateTimeOffset now,
        CancellationToken ct)
    {
        context.RefreshTokens.Add(refreshToken);
        await context.SaveChangesAsync(ct);

        return BuildTokens(user, roles, refreshToken, rawToken, now);
    }

    private AuthTokens BuildTokens(
        User user,
        IReadOnlyList<string> roles,
        RefreshToken refreshToken,
        string rawRefreshToken,
        DateTimeOffset now)
    {
        var accessTokenExpiresAt = now + jwtOptions.Value.AccessTokenLifetime;

        return new AuthTokens(
            SessionId: refreshToken.SessionId,
            AccessToken: GenerateAccessToken(user, roles, refreshToken.SessionId, now, accessTokenExpiresAt),
            AccessTokenExpiresAt: accessTokenExpiresAt,
            RefreshToken: rawRefreshToken,
            RefreshTokenExpiresAt: new DateTimeOffset(refreshToken.ExpiresAt, TimeSpan.Zero));
    }

    private string GenerateAccessToken(
        User user,
        IReadOnlyList<string> roles,
        Guid sessionId,
        DateTimeOffset now,
        DateTimeOffset expiresAt)
    {
        var jwt = jwtOptions.Value;

        List<Claim> claims =
        [
            new(JwtRegisteredClaimNames.Sub, user.Id),
            new(JwtRegisteredClaimNames.Email, user.Email!),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
            new(JwtRegisteredClaimNames.Sid, sessionId.ToString()),
            .. roles.Select(role => new Claim(RoleClaim, role))
        ];

        var descriptor = new SecurityTokenDescriptor
        {
            Subject = new ClaimsIdentity(claims),
            Issuer = jwt.Issuer,
            Audience = jwt.Audience,
            IssuedAt = now.UtcDateTime,
            NotBefore = now.UtcDateTime,
            Expires = expiresAt.UtcDateTime,
            SigningCredentials = new SigningCredentials(
                new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.Token)),
                SecurityAlgorithms.HmacSha256)
        };

        return TokenHandler.CreateToken(descriptor);
    }
}
