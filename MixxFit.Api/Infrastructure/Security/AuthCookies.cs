namespace MixxFit.Api.Infrastructure.Security;

public static class AuthCookies
{
    public const string AccessToken = "AccessToken";
    public const string RefreshToken = "RefreshToken";

    /// <summary>Non-HttpOnly, empty-valued cookie the web client reads to know a session exists.</summary>
    public const string Session = "Session";

    /// <summary>The refresh token is only sent to the auth endpoints, not with every API request.</summary>
    public const string RefreshTokenPath = "/auth";
}
