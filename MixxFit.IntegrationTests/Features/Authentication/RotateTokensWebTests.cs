using System.Net;
using System.Net.Http.Json;
using AwesomeAssertions;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.Net.Http.Headers;
using MixxFit.Api.Domain.Entities.RefreshTokens;
using MixxFit.Api.Infrastructure.Security;
using MixxFit.IntegrationTests.Common;

namespace MixxFit.IntegrationTests.Features.Authentication;

public class RotateTokensWebTests(IntegrationTestFactory factory) : IClassFixture<IntegrationTestFactory>, IAsyncLifetime
{
    private const string Url = "/auth/rotate-tokens";

    public async ValueTask InitializeAsync() => await factory.ResetDatabaseAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    private DateTime Now => factory.Time.GetUtcNow().UtcDateTime;

    private TimeSpan GracePeriod => TimeSpan.FromSeconds(factory.GetRefreshTokenOptions().ReuseGracePeriodInSeconds);

    /// <summary>Logs in on a cookie-handling client and also returns the raw refresh token and session id.</summary>
    private async Task<(HttpClient Client, string RefreshToken, Guid SessionId)> LoginAsync()
    {
        var client = factory.CreateHttpsClient();

        var response = await client.PostAsJsonAsync("/auth/login",
            new { email = TestConstants.AdminEmail, password = TestConstants.AdminPassword },
            HttpResponseExtensions.JsonOptions, TestContext.Current.CancellationToken);
        response.EnsureSuccessStatusCode();

        var refreshToken = response.ReadCookieValue(AuthCookies.RefreshToken);
        var sessionId = AuthTestUtilities.ReadSessionId(response.ReadCookieValue(AuthCookies.AccessToken));

        return (client, refreshToken, sessionId);
    }

    private static Task<HttpResponseMessage> RotateAsync(HttpClient client)
        => client.PostAsync(Url, null, TestContext.Current.CancellationToken);

    /// <summary>Sends exactly the given refresh token cookie, regardless of what a browser would hold.</summary>
    private async Task<HttpResponseMessage> RotateWithCookieAsync(string refreshToken)
    {
        using var client = factory.CreateClientWithoutCookies();
        using var request = new HttpRequestMessage(HttpMethod.Post, Url);
        request.SetCookie(AuthCookies.RefreshToken, refreshToken);

        return await client.SendAsync(request, TestContext.Current.CancellationToken);
    }

    #region Success

    [Fact]
    public async Task Rotate_WithValidCookie_ShouldReturnNoContentAndSetNewCookies()
    {
        var (client, oldRefresh, _) = await LoginAsync();

        var response = await RotateAsync(client);

        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).Should().BeEmpty();

        response.ReadCookieValue(AuthCookies.RefreshToken).Should().NotBe(oldRefresh);
        response.GetCookie(AuthCookies.AccessToken)!.Value.Length.Should().BeGreaterThan(0);
        response.GetCookie(AuthCookies.Session).Should().NotBeNull();
    }

    [Fact]
    public async Task Rotate_WithValidCookie_ShouldRevokeOldTokenAndLinkItToSuccessorInSameSession()
    {
        var (client, oldRefresh, sessionId) = await LoginAsync();
        factory.Time.Advance(TimeSpan.FromMinutes(5));

        var response = await RotateAsync(client);
        var newRefresh = response.ReadCookieValue(AuthCookies.RefreshToken);

        var tokens = await factory.GetSessionTokensAsync(sessionId);
        tokens.Should().HaveCount(2);

        var old = tokens.Single(t => t.TokenHash == RefreshToken.HashToken(oldRefresh));
        old.RevokedAt.Should().Be(Now);
        old.ReplacedByTokenHash.Should().Be(RefreshToken.HashToken(newRefresh));

        var successor = tokens.Single(t => t.TokenHash == RefreshToken.HashToken(newRefresh));
        successor.RevokedAt.Should().BeNull();
        successor.ClientType.Should().Be(ClientType.Web);
        successor.CreatedAt.Should().Be(Now);
        successor.ExpiresAt.Should().Be(Now + factory.GetRefreshTokenOptions().GetLifetime(ClientType.Web));
    }

    [Fact]
    public async Task Rotate_WithValidCookie_ShouldIssueAccessTokenForSameSessionWithFreshExpiry()
    {
        var (client, _, sessionId) = await LoginAsync();
        factory.Time.Advance(TimeSpan.FromMinutes(10));

        var response = await RotateAsync(client);
        var accessToken = new JsonWebToken(response.ReadCookieValue(AuthCookies.AccessToken));

        AuthTestUtilities.ReadSessionId(accessToken.EncodedToken).Should().Be(sessionId);
        accessToken.ValidTo.Should().Be(Now.AddMinutes(15));
    }

    [Fact]
    public async Task Rotate_WithExpiredAccessToken_ShouldStillSucceed()
    {
        var (client, _, _) = await LoginAsync();
        factory.Time.Advance(TimeSpan.FromMinutes(16));

        var response = await RotateAsync(client);

        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await client.PostAsync("/auth/logout", null, TestContext.Current.CancellationToken))
            .StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task Rotate_Repeatedly_ShouldBuildChainWithSingleActiveToken()
    {
        var (client, _, sessionId) = await LoginAsync();

        for (var i = 0; i < 3; i++)
        {
            factory.Time.Advance(TimeSpan.FromMinutes(1));
            (await RotateAsync(client)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        }

        var tokens = await factory.GetSessionTokensAsync(sessionId);
        tokens.Should().HaveCount(4);
        tokens.Should().ContainSingle(t => t.RevokedAt == null);
        tokens.Where(t => t.RevokedAt != null).Should().OnlyContain(t => t.ReplacedByTokenHash != null);
        tokens.Select(t => t.ReplacedByTokenHash).Where(h => h != null)
            .Should().BeEquivalentTo(tokens.OrderBy(t => t.CreatedAt).Skip(1).Select(t => t.TokenHash));
    }

    [Fact]
    public async Task Rotate_OneTickBeforeRefreshExpiry_ShouldSucceed()
    {
        var (client, refresh, _) = await LoginAsync();
        var token = (await factory.GetRefreshTokensAsync((await factory.GetUserAsync(TestConstants.AdminEmail)).Id)).Single();
        factory.Time.SetUtcNow(new DateTimeOffset(token.ExpiresAt, TimeSpan.Zero) - TimeSpan.FromTicks(1));

        var response = await RotateWithCookieAsync(refresh);

        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    #endregion

    #region Rejected without reuse

    [Fact]
    public async Task Rotate_WithoutCookie_ShouldReturnMissingTokenWithoutTouchingCookies()
    {
        using var client = factory.CreateClientWithoutCookies();

        var response = await RotateAsync(client);
        var result = await response.ToEndpointResponse();

        result.Response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        result.ProblemDetails.ErrorCode().Should().Be("Auth.MissingToken");
        response.Headers.Contains(HeaderNames.SetCookie).Should().BeFalse();
    }

    [Fact]
    public async Task Rotate_WithUnknownToken_ShouldReturnExpiredTokenAndRemoveCookies()
    {
        var response = await RotateWithCookieAsync("unknown-refresh-token");
        var result = await response.ToEndpointResponse();

        result.Response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        result.ProblemDetails.ErrorCode().Should().Be("Auth.ExpiredToken");
        response.ShouldRemoveAuthCookies();
    }

    [Fact]
    public async Task Rotate_ExactlyAtRefreshExpiry_ShouldReturnExpiredTokenAndNotRevokeOtherSessions()
    {
        var (_, refresh, sessionId) = await LoginAsync();
        var (_, mobile) = await factory.CreateAdminMobileClientAsync();
        var token = (await factory.GetSessionTokensAsync(sessionId)).Single();
        factory.Time.SetUtcNow(new DateTimeOffset(token.ExpiresAt, TimeSpan.Zero));

        var response = await RotateWithCookieAsync(refresh);
        var result = await response.ToEndpointResponse();

        result.Response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        result.ProblemDetails.ErrorCode().Should().Be("Auth.ExpiredToken");
        response.ShouldRemoveAuthCookies();
        (await factory.GetSessionTokensAsync(mobile.ActiveSessions.CurrentSessionId()))
            .Single().RevokedAt.Should().BeNull();
    }

    [Fact]
    public async Task Rotate_WithLoggedOutToken_ShouldReturnExpiredTokenWithoutReuseHandling()
    {
        var (_, refresh, sessionId) = await LoginAsync();
        var (other, otherLogin) = await factory.CreateAdminWebClientAsync();
        await other.PostAsJsonAsync("/auth/logout-session", new { sessionId }, HttpResponseExtensions.JsonOptions,
            TestContext.Current.CancellationToken);

        var result = await (await RotateWithCookieAsync(refresh)).ToEndpointResponse();

        result.Response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        result.ProblemDetails.ErrorCode().Should().Be("Auth.ExpiredToken");
        (await factory.GetSessionTokensAsync(otherLogin.ActiveSessions.CurrentSessionId()))
            .Single().RevokedAt.Should().BeNull();
    }

    [Fact]
    public async Task Rotate_WithMobileRefreshToken_ShouldReturnExpiredTokenAndKeepMobileSession()
    {
        var (_, mobile) = await factory.CreateAdminMobileClientAsync();

        var result = await (await RotateWithCookieAsync(mobile.RefreshToken)).ToEndpointResponse();

        result.Response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        result.ProblemDetails.ErrorCode().Should().Be("Auth.ExpiredToken");
        var token = (await factory.GetSessionTokensAsync(mobile.ActiveSessions.CurrentSessionId())).Single();
        token.RevokedAt.Should().BeNull();
    }

    #endregion

    #region Grace period and reuse

    [Fact]
    public async Task Rotate_OldTokenWithinGracePeriod_ShouldReturnConflictAndKeepEverything()
    {
        var (client, oldRefresh, sessionId) = await LoginAsync();
        await RotateAsync(client);
        factory.Time.Advance(GracePeriod - TimeSpan.FromTicks(1));

        var response = await RotateWithCookieAsync(oldRefresh);
        var result = await response.ToEndpointResponse();

        result.Response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        result.ProblemDetails.ErrorCode().Should().Be("Auth.TokenAlreadyRotated");
        response.Headers.Contains(HeaderNames.SetCookie).Should().BeFalse();
        (await factory.GetSessionTokensAsync(sessionId)).Should().ContainSingle(t => t.RevokedAt == null);
    }

    [Fact]
    public async Task Rotate_OldTokenExactlyAtGracePeriodEnd_ShouldBeTreatedAsReuse()
    {
        var (client, oldRefresh, _) = await LoginAsync();
        await RotateAsync(client);
        factory.Time.Advance(GracePeriod);

        var result = await (await RotateWithCookieAsync(oldRefresh)).ToEndpointResponse();

        result.Response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        result.ProblemDetails.ErrorCode().Should().Be("Auth.SecurityBreach");
    }

    [Fact]
    public async Task Rotate_OldTokenAfterGracePeriod_ShouldRevokeAllUserSessionsAndRemoveCookies()
    {
        var (client, oldRefresh, _) = await LoginAsync();
        await factory.CreateAdminMobileClientAsync();
        await RotateAsync(client);
        factory.Time.Advance(GracePeriod + TimeSpan.FromSeconds(1));

        var response = await RotateWithCookieAsync(oldRefresh);
        var result = await response.ToEndpointResponse();

        result.Response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        result.ProblemDetails.ErrorCode().Should().Be("Auth.SecurityBreach");
        response.ShouldRemoveAuthCookies();

        var user = await factory.GetUserAsync(TestConstants.AdminEmail);
        (await factory.GetRefreshTokensAsync(user.Id)).Should().OnlyContain(t => t.RevokedAt != null);
    }

    [Fact]
    public async Task Rotate_AfterReuseDetection_ShouldRejectTheLegitimateSuccessorToo()
    {
        var (client, oldRefresh, _) = await LoginAsync();
        var newRefresh = (await RotateAsync(client)).ReadCookieValue(AuthCookies.RefreshToken);
        factory.Time.Advance(GracePeriod + TimeSpan.FromSeconds(1));
        await RotateWithCookieAsync(oldRefresh);

        var result = await (await RotateWithCookieAsync(newRefresh)).ToEndpointResponse();

        result.Response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        result.ProblemDetails.ErrorCode().Should().Be("Auth.ExpiredToken");
    }

    [Fact]
    public async Task Rotate_ReuseDetection_ShouldNotTouchOtherUsersSessions()
    {
        var clientUser = await factory.CreateClientUserAsync();
        await factory.CreateWebClientAsync(TestConstants.ClientEmail, TestConstants.ClientPassword);
        var (client, oldRefresh, _) = await LoginAsync();
        await RotateAsync(client);
        factory.Time.Advance(GracePeriod + TimeSpan.FromSeconds(1));

        await RotateWithCookieAsync(oldRefresh);

        (await factory.GetRefreshTokensAsync(clientUser.Id)).Single().RevokedAt.Should().BeNull();
    }

    [Fact]
    public async Task Rotate_ParallelRequestsWithSameToken_ShouldRotateOnceAndAnswerTheOtherWithConflict()
    {
        var (_, refresh, sessionId) = await LoginAsync();

        var responses = await Task.WhenAll(RotateWithCookieAsync(refresh), RotateWithCookieAsync(refresh));

        responses.Select(r => r.StatusCode).Should()
            .BeEquivalentTo([HttpStatusCode.NoContent, HttpStatusCode.Conflict]);
        (await factory.GetSessionTokensAsync(sessionId)).Should().HaveCount(2)
            .And.ContainSingle(t => t.RevokedAt == null);
    }

    #endregion
}
