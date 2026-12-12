namespace MixxFit.Api.Common.Interfaces;

/// <summary>
/// Raw tokens of one session together with their expirations.
/// The web endpoints put these into cookies, the mobile endpoints return them in the body.
/// </summary>
public sealed record AuthTokens(
    Guid SessionId,
    string AccessToken,
    DateTimeOffset AccessTokenExpiresAt,
    string RefreshToken,
    DateTimeOffset RefreshTokenExpiresAt);
