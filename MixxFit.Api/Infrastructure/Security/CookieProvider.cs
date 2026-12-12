using Microsoft.Extensions.Options;
using MixxFit.Api.Common.Interfaces;

namespace MixxFit.Api.Infrastructure.Security;

public class CookieProvider(IOptions<AuthCookieOptions> options, IHttpContextAccessor http) : ICookieProvider
{
    private HttpContext Context
        => http.HttpContext ?? throw new InvalidOperationException("No active HTTP context.");

    private string? Domain => string.IsNullOrWhiteSpace(options.Value.Domain) ? null : options.Value.Domain;

    public string? GetRefreshToken() => Context.Request.Cookies[AuthCookies.RefreshToken];

    public void SetAuthCookies(
        string accessToken,
        DateTimeOffset accessTokenExpiresAt,
        string refreshToken,
        DateTimeOffset refreshTokenExpiresAt)
    {
        var cookies = Context.Response.Cookies;

        cookies.Append(AuthCookies.AccessToken, accessToken,
            BuildOptions("/", httpOnly: true, accessTokenExpiresAt));

        cookies.Append(AuthCookies.RefreshToken, refreshToken,
            BuildOptions(AuthCookies.RefreshTokenPath, httpOnly: true, refreshTokenExpiresAt));

        // Lives exactly as long as the refresh token, so it slides on every rotation too.
        cookies.Append(AuthCookies.Session, string.Empty,
            BuildOptions("/", httpOnly: false, refreshTokenExpiresAt));
    }

    public void RemoveAuthCookies()
    {
        var cookies = Context.Response.Cookies;

        // Path and Domain must match the ones used when setting, otherwise the browser keeps the cookie.
        cookies.Delete(AuthCookies.AccessToken, BuildOptions("/", httpOnly: true));
        cookies.Delete(AuthCookies.RefreshToken, BuildOptions(AuthCookies.RefreshTokenPath, httpOnly: true));
        cookies.Delete(AuthCookies.Session, BuildOptions("/", httpOnly: false));
    }

    private CookieOptions BuildOptions(string path, bool httpOnly, DateTimeOffset? expires = null) => new()
    {
        Path = path,
        Domain = Domain,
        HttpOnly = httpOnly,
        Secure = true,
        IsEssential = true,
        SameSite = SameSiteMode.Lax,
        Expires = expires
    };
}
