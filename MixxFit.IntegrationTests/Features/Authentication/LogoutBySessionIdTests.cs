using System.Net;
using System.Net.Http.Json;
using System.Text;
using AwesomeAssertions;
using Microsoft.Net.Http.Headers;
using MixxFit.IntegrationTests.Common;

namespace MixxFit.IntegrationTests.Features.Authentication;

public class LogoutBySessionIdTests(IntegrationTestFactory factory) : IClassFixture<IntegrationTestFactory>, IAsyncLifetime
{
    private const string Url = "/auth/logout-session";

    public async ValueTask InitializeAsync() => await factory.ResetDatabaseAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    private static Task<HttpResponseMessage> LogoutSessionAsync(HttpClient client, Guid sessionId)
        => client.PostAsJsonAsync(Url, new { sessionId }, HttpResponseExtensions.JsonOptions,
            TestContext.Current.CancellationToken);

    private static Task<HttpResponseMessage> PostRawAsync(HttpClient client, string json)
        => client.PostAsync(Url, new StringContent(json, Encoding.UTF8, "application/json"),
            TestContext.Current.CancellationToken);

    #region Authentication

    [Fact]
    public async Task LogoutSession_WithoutAccessToken_ShouldReturnUnauthorized()
    {
        var (_, login) = await factory.CreateAdminWebClientAsync();
        using var anonymous = factory.CreateHttpsClient();

        var response = await LogoutSessionAsync(anonymous, login.ActiveSessions.CurrentSessionId());

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await factory.GetSessionTokensAsync(login.ActiveSessions.CurrentSessionId()))
            .Single().RevokedAt.Should().BeNull();
    }

    [Fact]
    public async Task LogoutSession_WithExpiredAccessToken_ShouldReturnUnauthorized()
    {
        var (_, target) = await factory.CreateAdminWebClientAsync();
        var (mobile, login) = await factory.CreateAdminMobileClientAsync();
        factory.Time.SetUtcNow(login.AccessTokenExpiresAt);

        var response = await LogoutSessionAsync(mobile, target.ActiveSessions.CurrentSessionId());

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await factory.GetSessionTokensAsync(target.ActiveSessions.CurrentSessionId()))
            .Single().RevokedAt.Should().BeNull();
    }

    #endregion

    #region Revoking

    [Fact]
    public async Task LogoutSession_OtherOwnSession_ShouldRevokeItAndKeepCurrentSessionAndCookies()
    {
        var (_, other) = await factory.CreateAdminWebClientAsync();
        var (current, currentLogin) = await factory.CreateAdminWebClientAsync();

        var response = await LogoutSessionAsync(current, other.ActiveSessions.CurrentSessionId());

        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
        response.Headers.Contains(HeaderNames.SetCookie).Should().BeFalse();

        var revoked = (await factory.GetSessionTokensAsync(other.ActiveSessions.CurrentSessionId())).Single();
        revoked.RevokedAt.Should().Be(factory.Time.GetUtcNow().UtcDateTime);
        revoked.UpdatedAt.Should().Be(factory.Time.GetUtcNow().UtcDateTime);

        (await factory.GetSessionTokensAsync(currentLogin.ActiveSessions.CurrentSessionId()))
            .Single().RevokedAt.Should().BeNull();
    }

    [Fact]
    public async Task LogoutSession_OtherOwnSession_ShouldKeepCurrentClientAuthenticated()
    {
        var (_, other) = await factory.CreateAdminWebClientAsync();
        var (current, _) = await factory.CreateAdminWebClientAsync();

        await LogoutSessionAsync(current, other.ActiveSessions.CurrentSessionId());
        var next = await current.PostAsync("/auth/logout", null, TestContext.Current.CancellationToken);

        next.StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task LogoutSession_CurrentSession_ShouldRevokeItAndRemoveCookies()
    {
        var (client, login) = await factory.CreateAdminWebClientAsync();
        var sessionId = login.ActiveSessions.CurrentSessionId();

        var response = await LogoutSessionAsync(client, sessionId);

        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
        response.ShouldRemoveAuthCookies();
        (await factory.GetSessionTokensAsync(sessionId)).Single().RevokedAt.Should().NotBeNull();
    }

    [Fact]
    public async Task LogoutSession_FromMobile_ShouldRevokeWebSession()
    {
        var (_, web) = await factory.CreateAdminWebClientAsync();
        var (mobile, mobileLogin) = await factory.CreateAdminMobileClientAsync();

        var response = await LogoutSessionAsync(mobile, web.ActiveSessions.CurrentSessionId());

        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await factory.GetSessionTokensAsync(web.ActiveSessions.CurrentSessionId()))
            .Single().RevokedAt.Should().NotBeNull();
        (await factory.GetSessionTokensAsync(mobileLogin.ActiveSessions.CurrentSessionId()))
            .Single().RevokedAt.Should().BeNull();
    }

    [Fact]
    public async Task LogoutSession_RevokedMobileSession_ShouldNotBeRefreshable()
    {
        var (_, target) = await factory.CreateAdminMobileClientAsync();
        var (current, _) = await factory.CreateAdminWebClientAsync();

        await LogoutSessionAsync(current, target.ActiveSessions.CurrentSessionId());

        var response = await current.PostAsJsonAsync("/auth/mobile/rotate-tokens",
            new { refreshToken = target.RefreshToken }, HttpResponseExtensions.JsonOptions,
            TestContext.Current.CancellationToken);

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task LogoutSession_AfterRotation_ShouldRevokeActiveTokenAndKeepRotationHistory()
    {
        var (target, targetLogin) = await factory.CreateAdminWebClientAsync();
        var sessionId = targetLogin.ActiveSessions.CurrentSessionId();

        factory.Time.Advance(TimeSpan.FromMinutes(1));
        (await target.PostAsync("/auth/rotate-tokens", null, TestContext.Current.CancellationToken))
            .StatusCode.Should().Be(HttpStatusCode.NoContent);
        var rotatedAt = factory.Time.GetUtcNow().UtcDateTime;

        var (current, _) = await factory.CreateAdminMobileClientAsync();
        factory.Time.Advance(TimeSpan.FromMinutes(1));
        await LogoutSessionAsync(current, sessionId);

        var tokens = await factory.GetSessionTokensAsync(sessionId);
        tokens.Single(t => t.ReplacedByTokenHash != null).RevokedAt.Should().Be(rotatedAt);
        tokens.Single(t => t.ReplacedByTokenHash == null).RevokedAt.Should().Be(factory.Time.GetUtcNow().UtcDateTime);
    }

    #endregion

    #region Nothing to revoke

    [Fact]
    public async Task LogoutSession_OtherUsersSession_ShouldReturnNoContentWithoutRevokingIt()
    {
        await factory.CreateClientUserAsync();
        var (_, victim) = await factory.CreateWebClientAsync(TestConstants.ClientEmail, TestConstants.ClientPassword);
        var (admin, _) = await factory.CreateAdminWebClientAsync();

        var response = await LogoutSessionAsync(admin, victim.ActiveSessions.CurrentSessionId());

        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
        response.Headers.Contains(HeaderNames.SetCookie).Should().BeFalse();
        (await factory.GetSessionTokensAsync(victim.ActiveSessions.CurrentSessionId()))
            .Single().RevokedAt.Should().BeNull();
    }

    [Fact]
    public async Task LogoutSession_UnknownSession_ShouldReturnNoContentAndChangeNothing()
    {
        var (client, login) = await factory.CreateAdminWebClientAsync();

        var response = await LogoutSessionAsync(client, Guid.NewGuid());

        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await factory.GetSessionTokensAsync(login.ActiveSessions.CurrentSessionId()))
            .Single().RevokedAt.Should().BeNull();
    }

    [Fact]
    public async Task LogoutSession_AlreadyRevokedSession_ShouldReturnNoContentAndKeepFirstRevocationTime()
    {
        var (_, other) = await factory.CreateAdminWebClientAsync();
        var (current, _) = await factory.CreateAdminWebClientAsync();
        var sessionId = other.ActiveSessions.CurrentSessionId();

        await LogoutSessionAsync(current, sessionId);
        var revokedAt = factory.Time.GetUtcNow().UtcDateTime;

        factory.Time.Advance(TimeSpan.FromMinutes(1));
        var second = await LogoutSessionAsync(current, sessionId);

        second.StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await factory.GetSessionTokensAsync(sessionId)).Single().RevokedAt.Should().Be(revokedAt);
    }

    #endregion

    #region Validation and binding

    [Fact]
    public async Task LogoutSession_WithEmptyGuid_ShouldReturnValidationProblem()
    {
        var (client, _) = await factory.CreateAdminWebClientAsync();

        var response = await LogoutSessionAsync(client, Guid.Empty);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.ReadValidationProblemAsync()).Errors.Should().ContainKey("SessionId");
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("{\"sessionId\":null}")]
    [InlineData("{\"sessionId\":\"not-a-guid\"}")]
    [InlineData("not json")]
    public async Task LogoutSession_WithMalformedOrIncompleteBody_ShouldReturnBadRequest(string json)
    {
        var (client, _) = await factory.CreateAdminWebClientAsync();

        var response = await PostRawAsync(client, json);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task LogoutSession_WithoutBody_ShouldReturnBadRequest()
    {
        var (client, _) = await factory.CreateAdminWebClientAsync();

        var response = await client.PostAsync(Url, null, TestContext.Current.CancellationToken);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    #endregion
}
