using AwesomeAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;
using Microsoft.Net.Http.Headers;
using MixxFit.Api.Infrastructure.Security;
using SameSiteMode = Microsoft.Net.Http.Headers.SameSiteMode;

namespace MixxFit.UnitTests.Infrastructure.Security;

public class CookieProviderTests
{
    private const string AccessToken = "access-token-value";
    private const string RefreshToken = "refresh-token-value";
    private const string ProductionDomain = ".mixxfit.com";

    // Whole seconds, because the Set-Cookie Expires attribute has second precision.
    private static readonly DateTimeOffset AccessExpiresAt = new(2026, 3, 1, 12, 15, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset RefreshExpiresAt = new(2026, 3, 8, 12, 0, 0, TimeSpan.Zero);

    private static readonly string[] AuthCookieNames = [AuthCookies.AccessToken, AuthCookies.RefreshToken, AuthCookies.Session];

    private static (CookieProvider Provider, DefaultHttpContext Context) Create(string? domain = null)
    {
        var context = new DefaultHttpContext();
        var provider = new CookieProvider(
            Options.Create(new AuthCookieOptions { Domain = domain }),
            new HttpContextAccessor { HttpContext = context });

        return (provider, context);
    }

    private static Dictionary<string, SetCookieHeaderValue> ReadSetCookies(DefaultHttpContext context)
        => SetCookieHeaderValue.ParseList(context.Response.Headers.SetCookie.OfType<string>().ToList())
            .ToDictionary(c => c.Name.Value!);

    private static Dictionary<string, SetCookieHeaderValue> SetAuthCookies(string? domain = null)
    {
        var (provider, context) = Create(domain);
        provider.SetAuthCookies(AccessToken, AccessExpiresAt, RefreshToken, RefreshExpiresAt);
        return ReadSetCookies(context);
    }

    private static Dictionary<string, SetCookieHeaderValue> RemoveAuthCookies(string? domain = null)
    {
        var (provider, context) = Create(domain);
        provider.RemoveAuthCookies();
        return ReadSetCookies(context);
    }

    #region SetAuthCookies

    [Fact]
    public void SetAuthCookies_ShouldSetExactlyTheThreeAuthCookies()
    {
        SetAuthCookies().Keys.Should().BeEquivalentTo(AuthCookieNames);
    }

    [Fact]
    public void SetAuthCookies_AccessToken_ShouldBeHttpOnlySecureLaxOnRootPathUntilAccessExpiry()
    {
        var cookie = SetAuthCookies()[AuthCookies.AccessToken];

        cookie.Value.Value.Should().Be(AccessToken);
        cookie.HttpOnly.Should().BeTrue();
        cookie.Secure.Should().BeTrue();
        cookie.SameSite.Should().Be(SameSiteMode.Lax);
        cookie.Path.Value.Should().Be("/");
        cookie.Expires.Should().Be(AccessExpiresAt);
    }

    [Fact]
    public void SetAuthCookies_RefreshToken_ShouldBeHttpOnlySecureLaxOnAuthPathUntilRefreshExpiry()
    {
        var cookie = SetAuthCookies()[AuthCookies.RefreshToken];

        cookie.Value.Value.Should().Be(RefreshToken);
        cookie.HttpOnly.Should().BeTrue();
        cookie.Secure.Should().BeTrue();
        cookie.SameSite.Should().Be(SameSiteMode.Lax);
        cookie.Path.Value.Should().Be(AuthCookies.RefreshTokenPath);
        cookie.Expires.Should().Be(RefreshExpiresAt);
    }

    [Fact]
    public void SetAuthCookies_Session_ShouldBeEmptyReadableByScriptAndLiveAsLongAsRefreshToken()
    {
        var cookie = SetAuthCookies()[AuthCookies.Session];

        cookie.Value.Value.Should().BeEmpty();
        cookie.HttpOnly.Should().BeFalse();
        cookie.Secure.Should().BeTrue();
        cookie.SameSite.Should().Be(SameSiteMode.Lax);
        cookie.Path.Value.Should().Be("/");
        cookie.Expires.Should().Be(RefreshExpiresAt);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void SetAuthCookies_WithoutConfiguredDomain_ShouldSetHostOnlyCookies(string? domain)
    {
        SetAuthCookies(domain).Values.Should().OnlyContain(c => c.Domain.HasValue == false);
    }

    [Fact]
    public void SetAuthCookies_WithConfiguredDomain_ShouldSetItOnEveryCookie()
    {
        SetAuthCookies(ProductionDomain).Values.Should().OnlyContain(c => c.Domain.Value == ProductionDomain);
    }

    [Fact]
    public void SetAuthCookies_WithTokenContainingReservedCharacters_ShouldEncodeValue()
    {
        var (provider, context) = Create();
        const string token = "abc+/=;, def";

        provider.SetAuthCookies(token, AccessExpiresAt, token, RefreshExpiresAt);

        var cookie = ReadSetCookies(context)[AuthCookies.RefreshToken];
        Uri.UnescapeDataString(cookie.Value.Value!).Should().Be(token);
        cookie.Value.Value.Should().NotContainAny(";", ",", " ");
    }

    #endregion

    #region RemoveAuthCookies

    [Fact]
    public void RemoveAuthCookies_ShouldDeleteExactlyTheThreeAuthCookies()
    {
        var cookies = RemoveAuthCookies();

        cookies.Keys.Should().BeEquivalentTo(AuthCookieNames);
        cookies.Values.Should().OnlyContain(c => c.Value.Value == string.Empty);
        cookies.Values.Should().OnlyContain(c => c.Expires < DateTimeOffset.UnixEpoch.AddDays(1));
    }

    [Theory]
    [InlineData(null)]
    [InlineData(ProductionDomain)]
    public void RemoveAuthCookies_ShouldUseSamePathAndDomainAsSetAuthCookies(string? domain)
    {
        // A browser keeps the cookie if the deletion differs in path or domain from the original.
        var set = SetAuthCookies(domain);
        var removed = RemoveAuthCookies(domain);

        foreach (var name in AuthCookieNames)
        {
            removed[name].Path.Value.Should().Be(set[name].Path.Value, $"path of '{name}' must match");
            removed[name].Domain.Value.Should().Be(set[name].Domain.Value, $"domain of '{name}' must match");
        }
    }

    [Fact]
    public void RemoveAuthCookies_WithConfiguredDomain_ShouldSetItOnEveryDeletion()
    {
        RemoveAuthCookies(ProductionDomain).Values.Should().OnlyContain(c => c.Domain.Value == ProductionDomain);
    }

    #endregion

    #region GetRefreshToken

    [Fact]
    public void GetRefreshToken_WithRefreshCookie_ShouldReturnItsValue()
    {
        var (provider, context) = Create();
        context.Request.Headers.Cookie = $"{AuthCookies.AccessToken}={AccessToken}; {AuthCookies.RefreshToken}={RefreshToken}";

        provider.GetRefreshToken().Should().Be(RefreshToken);
    }

    [Fact]
    public void GetRefreshToken_WithEncodedRefreshCookie_ShouldReturnDecodedValue()
    {
        var (provider, context) = Create();
        const string token = "abc+/=def";
        context.Request.Headers.Cookie = $"{AuthCookies.RefreshToken}={Uri.EscapeDataString(token)}";

        provider.GetRefreshToken().Should().Be(token);
    }

    [Fact]
    public void GetRefreshToken_WithOnlyAccessCookie_ShouldReturnNull()
    {
        var (provider, context) = Create();
        context.Request.Headers.Cookie = $"{AuthCookies.AccessToken}={AccessToken}";

        provider.GetRefreshToken().Should().BeNull();
    }

    [Fact]
    public void GetRefreshToken_WithoutCookies_ShouldReturnNull()
    {
        Create().Provider.GetRefreshToken().Should().BeNull();
    }

    #endregion

    #region Without HTTP context

    [Fact]
    public void AnyMethod_WithoutHttpContext_ShouldThrowInvalidOperation()
    {
        var provider = new CookieProvider(Options.Create(new AuthCookieOptions()), new HttpContextAccessor());

        provider.Invoking(p => p.GetRefreshToken()).Should().Throw<InvalidOperationException>();
        provider.Invoking(p => p.SetAuthCookies(AccessToken, AccessExpiresAt, RefreshToken, RefreshExpiresAt))
            .Should().Throw<InvalidOperationException>();
        provider.Invoking(p => p.RemoveAuthCookies()).Should().Throw<InvalidOperationException>();
    }

    #endregion
}
