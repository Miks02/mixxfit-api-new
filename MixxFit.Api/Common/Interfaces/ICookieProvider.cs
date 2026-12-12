namespace MixxFit.Api.Common.Interfaces;

public interface ICookieProvider
{
    string? GetRefreshToken();

    /// <summary>
    /// Sets access token, refresh token and the session indicator cookie together,
    /// so their lifetimes always match the tokens they carry.
    /// </summary>
    void SetAuthCookies(
        string accessToken,
        DateTimeOffset accessTokenExpiresAt,
        string refreshToken,
        DateTimeOffset refreshTokenExpiresAt);

    void RemoveAuthCookies();
}
