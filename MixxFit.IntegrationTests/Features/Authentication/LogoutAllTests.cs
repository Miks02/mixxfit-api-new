using System.Net;
using System.Net.Http.Json;
using AwesomeAssertions;
using MixxFit.IntegrationTests.Common;

namespace MixxFit.IntegrationTests.Features.Authentication;

public class LogoutAllTests(IntegrationTestFactory factory) : IClassFixture<IntegrationTestFactory>, IAsyncLifetime
{
    private const string Url = "/auth/logout-all";

    public async ValueTask InitializeAsync() => await factory.ResetDatabaseAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    private static Task<HttpResponseMessage> LogoutAllAsync(HttpClient client)
        => client.PostAsync(Url, null, TestContext.Current.CancellationToken);

    [Fact]
    public async Task LogoutAll_WithoutAccessToken_ShouldReturnUnauthorized()
    {
        using var client = factory.CreateHttpsClient();

        var response = await LogoutAllAsync(client);

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task LogoutAll_WithExpiredAccessToken_ShouldReturnUnauthorizedAndKeepSessionsActive()
    {
        var (client, login) = await factory.CreateAdminMobileClientAsync();
        await factory.CreateAdminWebClientAsync();
        factory.Time.SetUtcNow(login.AccessTokenExpiresAt);

        var response = await LogoutAllAsync(client);

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        var user = await factory.GetUserAsync(TestConstants.AdminEmail);
        (await factory.GetRefreshTokensAsync(user.Id)).Should().OnlyContain(t => t.RevokedAt == null);
    }

    [Fact]
    public async Task LogoutAll_FromWeb_ShouldRevokeWebAndMobileSessionsAndRemoveCookies()
    {
        var (web, _) = await factory.CreateAdminWebClientAsync();
        await factory.CreateAdminWebClientAsync();
        await factory.CreateAdminMobileClientAsync();

        var response = await LogoutAllAsync(web);

        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
        response.ShouldRemoveAuthCookies();

        var user = await factory.GetUserAsync(TestConstants.AdminEmail);
        var tokens = await factory.GetRefreshTokensAsync(user.Id);
        tokens.Should().HaveCount(3);
        tokens.Should().OnlyContain(t => t.RevokedAt == factory.Time.GetUtcNow().UtcDateTime);
        tokens.Should().OnlyContain(t => t.UpdatedAt == factory.Time.GetUtcNow().UtcDateTime);
    }

    [Fact]
    public async Task LogoutAll_FromMobile_ShouldRevokeAllSessions()
    {
        await factory.CreateAdminWebClientAsync();
        var (mobile, _) = await factory.CreateAdminMobileClientAsync();

        var response = await LogoutAllAsync(mobile);

        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
        var user = await factory.GetUserAsync(TestConstants.AdminEmail);
        (await factory.GetRefreshTokensAsync(user.Id)).Should().HaveCount(2).And.OnlyContain(t => t.RevokedAt != null);
    }

    [Fact]
    public async Task LogoutAll_ShouldNotTouchOtherUsersSessions()
    {
        var clientUser = await factory.CreateClientUserAsync();
        await factory.CreateWebClientAsync(TestConstants.ClientEmail, TestConstants.ClientPassword);
        await factory.CreateMobileClientAsync(TestConstants.ClientEmail, TestConstants.ClientPassword);
        var (admin, _) = await factory.CreateAdminWebClientAsync();

        await LogoutAllAsync(admin);

        (await factory.GetRefreshTokensAsync(clientUser.Id)).Should().HaveCount(2)
            .And.OnlyContain(t => t.RevokedAt == null);
    }

    [Fact]
    public async Task LogoutAll_ShouldKeepRevocationTimeAndHistoryOfAlreadyRotatedTokens()
    {
        var (web, login) = await factory.CreateAdminWebClientAsync();

        factory.Time.Advance(TimeSpan.FromMinutes(1));
        (await web.PostAsync("/auth/rotate-tokens", null, TestContext.Current.CancellationToken))
            .StatusCode.Should().Be(HttpStatusCode.NoContent);
        var rotatedAt = factory.Time.GetUtcNow().UtcDateTime;

        factory.Time.Advance(TimeSpan.FromMinutes(1));
        await LogoutAllAsync(web);

        var tokens = await factory.GetSessionTokensAsync(login.ActiveSessions.CurrentSessionId());
        var rotated = tokens.Single(t => t.ReplacedByTokenHash != null);
        rotated.RevokedAt.Should().Be(rotatedAt);

        tokens.Single(t => t.ReplacedByTokenHash == null).RevokedAt.Should().Be(factory.Time.GetUtcNow().UtcDateTime);
    }

    [Fact]
    public async Task LogoutAll_ShouldPreventRefreshForEveryMobileSession()
    {
        var (first, firstLogin) = await factory.CreateAdminMobileClientAsync();
        var (_, secondLogin) = await factory.CreateAdminMobileClientAsync();

        await LogoutAllAsync(first);

        foreach (var refreshToken in new[] { firstLogin.RefreshToken, secondLogin.RefreshToken })
        {
            var response = await first.PostAsJsonAsync("/auth/mobile/rotate-tokens",
                new { refreshToken }, HttpResponseExtensions.JsonOptions, TestContext.Current.CancellationToken);

            response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        }
    }

    [Fact]
    public async Task LogoutAll_Twice_ShouldStayNoContentAndKeepFirstRevocationTime()
    {
        var (mobile, login) = await factory.CreateAdminMobileClientAsync();

        await LogoutAllAsync(mobile);
        var revokedAt = factory.Time.GetUtcNow().UtcDateTime;

        factory.Time.Advance(TimeSpan.FromMinutes(1));
        var second = await LogoutAllAsync(mobile);

        second.StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await factory.GetSessionTokensAsync(login.ActiveSessions.CurrentSessionId()))
            .Single().RevokedAt.Should().Be(revokedAt);
    }
}
