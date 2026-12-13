using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using AwesomeAssertions;
using MixxFit.Api.Infrastructure.Security;
using MixxFit.IntegrationTests.Common;

namespace MixxFit.IntegrationTests.Features.Authentication;

public class LogoutTests(IntegrationTestFactory factory) : IClassFixture<IntegrationTestFactory>, IAsyncLifetime
{
    private const string Url = "/auth/logout";

    public async ValueTask InitializeAsync() => await factory.ResetDatabaseAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    private static Task<HttpResponseMessage> LogoutAsync(HttpClient client)
        => client.PostAsync(Url, null, TestContext.Current.CancellationToken);

    #region Authentication

    [Fact]
    public async Task Logout_WithoutAccessToken_ShouldReturnUnauthorized()
    {
        using var client = factory.CreateHttpsClient();

        var response = await LogoutAsync(client);

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Logout_WithExpiredAccessToken_ShouldReturnUnauthorizedAndKeepSessionActive()
    {
        var (client, login) = await factory.CreateAdminMobileClientAsync();
        factory.Time.SetUtcNow(login.AccessTokenExpiresAt);

        var response = await LogoutAsync(client);

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        var tokens = await factory.GetSessionTokensAsync(login.ActiveSessions.CurrentSessionId());
        tokens.Should().ContainSingle().Which.RevokedAt.Should().BeNull();
    }

    [Fact]
    public async Task Logout_WithTamperedAccessToken_ShouldReturnUnauthorized()
    {
        var (client, login) = await factory.CreateAdminMobileClientAsync();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login.AccessToken[..^2] + "xx");

        var response = await LogoutAsync(client);

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    #endregion

    #region Web

    [Fact]
    public async Task Logout_Web_ShouldRevokeCurrentSessionAndRemoveCookies()
    {
        var (client, login) = await factory.CreateAdminWebClientAsync();
        var sessionId = login.ActiveSessions.CurrentSessionId();

        var response = await LogoutAsync(client);

        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
        response.ShouldRemoveAuthCookies();

        var token = (await factory.GetSessionTokensAsync(sessionId)).Should().ContainSingle().Subject;
        token.RevokedAt.Should().Be(factory.Time.GetUtcNow().UtcDateTime);
        token.UpdatedAt.Should().Be(factory.Time.GetUtcNow().UtcDateTime);
        token.ReplacedByTokenHash.Should().BeNull();
    }

    [Fact]
    public async Task Logout_Web_ShouldMakeFurtherAuthenticatedRequestsFail()
    {
        var (client, _) = await factory.CreateAdminWebClientAsync();

        await LogoutAsync(client);
        var second = await LogoutAsync(client);

        // The client dropped the deleted cookies, so it has no access token anymore.
        second.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Logout_Web_ShouldPreventRefreshWithTheOldRefreshToken()
    {
        using var client = factory.CreateHttpsClient();
        var login = await client.PostAsJsonAsync("/auth/login",
            new { email = TestConstants.AdminEmail, password = TestConstants.AdminPassword },
            HttpResponseExtensions.JsonOptions, TestContext.Current.CancellationToken);
        var refreshToken = Uri.UnescapeDataString(login.GetCookie(AuthCookies.RefreshToken)!.Value.Value!);

        await LogoutAsync(client);

        using var request = new HttpRequestMessage(HttpMethod.Post, "/auth/rotate-tokens");
        request.SetCookie(AuthCookies.RefreshToken, refreshToken);
        using var bareClient = factory.CreateClient(new() { BaseAddress = new Uri("https://localhost"), HandleCookies = false });

        var response = await bareClient.SendAsync(request, TestContext.Current.CancellationToken);

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Logout_Web_ShouldNotRevokeOtherSessionsOfTheSameUser()
    {
        var (first, firstLogin) = await factory.CreateAdminWebClientAsync();
        var (_, mobileLogin) = await factory.CreateAdminMobileClientAsync();

        await LogoutAsync(first);

        (await factory.GetSessionTokensAsync(firstLogin.ActiveSessions.CurrentSessionId()))
            .Single().RevokedAt.Should().NotBeNull();
        (await factory.GetSessionTokensAsync(mobileLogin.ActiveSessions.CurrentSessionId()))
            .Single().RevokedAt.Should().BeNull();
    }

    [Fact]
    public async Task Logout_Web_ShouldNotTouchOtherUsersSessions()
    {
        var clientUser = await factory.CreateClientUserAsync();
        await factory.CreateWebClientAsync(TestConstants.ClientEmail, TestConstants.ClientPassword);
        var (admin, _) = await factory.CreateAdminWebClientAsync();

        await LogoutAsync(admin);

        (await factory.GetRefreshTokensAsync(clientUser.Id)).Should().ContainSingle()
            .Which.RevokedAt.Should().BeNull();
    }

    [Fact]
    public async Task Logout_Web_AfterRotation_ShouldRevokeActiveTokenAndKeepRotationHistory()
    {
        var (client, login) = await factory.CreateAdminWebClientAsync();
        var sessionId = login.ActiveSessions.CurrentSessionId();

        factory.Time.Advance(TimeSpan.FromMinutes(1));
        (await client.PostAsync("/auth/rotate-tokens", null, TestContext.Current.CancellationToken))
            .StatusCode.Should().Be(HttpStatusCode.NoContent);
        var rotatedAt = factory.Time.GetUtcNow().UtcDateTime;

        factory.Time.Advance(TimeSpan.FromMinutes(1));
        await LogoutAsync(client);

        var tokens = await factory.GetSessionTokensAsync(sessionId);
        tokens.Should().HaveCount(2).And.OnlyContain(t => t.RevokedAt != null);

        var rotated = tokens.Single(t => t.ReplacedByTokenHash != null);
        rotated.RevokedAt.Should().Be(rotatedAt);

        var successor = tokens.Single(t => t.ReplacedByTokenHash == null);
        successor.RevokedAt.Should().Be(factory.Time.GetUtcNow().UtcDateTime);
    }

    #endregion

    #region Mobile

    [Fact]
    public async Task Logout_Mobile_ShouldRevokeCurrentSession()
    {
        var (client, login) = await factory.CreateAdminMobileClientAsync();

        var response = await LogoutAsync(client);

        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await factory.GetSessionTokensAsync(login.ActiveSessions.CurrentSessionId()))
            .Single().RevokedAt.Should().Be(factory.Time.GetUtcNow().UtcDateTime);
    }

    [Fact]
    public async Task Logout_Mobile_ShouldSendHarmlessCookieDeletion()
    {
        var (client, _) = await factory.CreateAdminMobileClientAsync();

        var response = await LogoutAsync(client);

        response.ShouldRemoveAuthCookies();
    }

    [Fact]
    public async Task Logout_Mobile_ShouldPreventRefreshWithTheOldRefreshToken()
    {
        var (client, login) = await factory.CreateAdminMobileClientAsync();

        await LogoutAsync(client);

        var result = await (await client.PostAsJsonAsync("/auth/mobile/rotate-tokens",
                new { refreshToken = login.RefreshToken }, HttpResponseExtensions.JsonOptions,
                TestContext.Current.CancellationToken))
            .ToEndpointResponse();

        result.Response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        result.ProblemDetails!.Extensions["errorCode"]!.ToString().Should().Be("Auth.ExpiredToken");
    }

    [Fact]
    public async Task Logout_Mobile_Twice_ShouldStayNoContentAndKeepFirstRevocationTime()
    {
        var (client, login) = await factory.CreateAdminMobileClientAsync();

        await LogoutAsync(client);
        var revokedAt = factory.Time.GetUtcNow().UtcDateTime;

        factory.Time.Advance(TimeSpan.FromMinutes(1));
        var second = await LogoutAsync(client);

        // The access token is a JWT and stays valid until it expires, so the second call is authenticated.
        second.StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await factory.GetSessionTokensAsync(login.ActiveSessions.CurrentSessionId()))
            .Single().RevokedAt.Should().Be(revokedAt);
    }

    #endregion
}
