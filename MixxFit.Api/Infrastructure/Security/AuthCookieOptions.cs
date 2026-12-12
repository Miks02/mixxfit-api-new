namespace MixxFit.Api.Infrastructure.Security;

public sealed class AuthCookieOptions
{
    public const string SectionName = "CookieConfig";

    /// <summary>
    /// Parent domain shared by web client and API (e.g. ".mixxfit.com").
    /// Empty means a host-only cookie, which is what local development uses.
    /// </summary>
    public string? Domain { get; init; }
}
