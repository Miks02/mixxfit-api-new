using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using AwesomeAssertions;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.Net.Http.Headers;
using MixxFit.Api.Domain.Entities.RefreshTokens;
using MixxFit.Api.Features.Authentication.LoginMobile;
using MixxFit.Api.Features.Authentication.RotateTokensMobile;
using MixxFit.Api.Infrastructure.Security;
using MixxFit.IntegrationTests.Common;

namespace MixxFit.IntegrationTests.Features.Authentication;

public class RotateTokensMobileTests(IntegrationTestFactory factory) : IClassFixture<IntegrationTestFactory>, IAsyncLifetime
{
    private const string Url = "/auth/mobile/rotate-tokens";

    public async ValueTask InitializeAsync() => await factory.ResetDatabaseAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    private DateTime Now => factory.Time.GetUtcNow().UtcDateTime;

    private TimeSpan GracePeriod => TimeSpan.FromSeconds(factory.GetRefreshTokenOptions().ReuseGracePeriodInSeconds);

    private async Task<LoginMobileResponse> LoginAsync() => (await factory.CreateAdminMobileClientAsync()).Login;

    /// <summary>Rotation is anonymous: sent without any bearer header or cookies.</summary>
    private async Task<HttpResponseMessage> RotateAsync(string refreshToken)
    {
        using var client = factory.CreateClientWithoutCookies();

        return await client.PostAsJsonAsync(Url, new { refreshToken }, HttpResponseExtensions.JsonOptions,
            TestContext.Current.CancellationToken);
    }

    private async Task<HttpResponseMessage> PostRawAsync(string json)
    {
        using var client = factory.CreateClientWithoutCookies();

        return await client.PostAsync(Url, new StringContent(json, Encoding.UTF8, "application/json"),
            TestContext.Current.CancellationToken);
    }

    private async Task<RotateTokensMobileResponse> RotateSuccessfullyAsync(string refreshToken)
    {
        var result = await (await RotateAsync(refreshToken)).ToEndpointResponse<RotateTokensMobileResponse>();
        result.Response.StatusCode.Should().Be(HttpStatusCode.OK);
        return result.Data!;
    }

    #region Success

    [Fact]
    public async Task Rotate_WithValidToken_ShouldReturnNewTokensWithFreshExpiries()
    {
        var login = await LoginAsync();
        factory.Time.Advance(TimeSpan.FromMinutes(10));

        var tokens = await RotateSuccessfullyAsync(login.RefreshToken);

        tokens.AccessToken.Should().NotBe(login.AccessToken);
        tokens.RefreshToken.Should().NotBe(login.RefreshToken);
        tokens.AccessTokenExpiresAt.Should().Be(factory.Time.GetUtcNow().AddMinutes(15));
        tokens.RefreshTokenExpiresAt.Should().Be(factory.Time.GetUtcNow() + factory.GetRefreshTokenOptions().GetLifetime(ClientType.Mobile));
    }

    [Fact]
    public async Task Rotate_WithValidToken_ShouldNotSetCookies()
    {
        var login = await LoginAsync();

        var response = await RotateAsync(login.RefreshToken);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Headers.Contains(HeaderNames.SetCookie).Should().BeFalse();
    }

    [Fact]
    public async Task Rotate_WithValidToken_ShouldRevokeOldTokenAndCarryOverSessionAndDevice()
    {
        var login = await LoginAsync();
        var sessionId = login.ActiveSessions.CurrentSessionId();
        factory.Time.Advance(TimeSpan.FromMinutes(5));

        var tokens = await RotateSuccessfullyAsync(login.RefreshToken);

        var stored = await factory.GetSessionTokensAsync(sessionId);
        stored.Should().HaveCount(2);

        var old = stored.Single(t => t.TokenHash == RefreshToken.HashToken(login.RefreshToken));
        old.RevokedAt.Should().Be(Now);
        old.ReplacedByTokenHash.Should().Be(RefreshToken.HashToken(tokens.RefreshToken));

        var successor = stored.Single(t => t.TokenHash == RefreshToken.HashToken(tokens.RefreshToken));
        successor.RevokedAt.Should().BeNull();
        successor.ClientType.Should().Be(ClientType.Mobile);
        successor.DeviceName.Should().Be(TestConstants.MobileDeviceName);
        successor.Platform.Should().Be(MobilePlatform.Android);
    }

    [Fact]
    public async Task Rotate_WithValidToken_ShouldIssueWorkingAccessTokenForSameSession()
    {
        var login = await LoginAsync();

        var tokens = await RotateSuccessfullyAsync(login.RefreshToken);

        AuthTestUtilities.ReadSessionId(tokens.AccessToken).Should().Be(login.ActiveSessions.CurrentSessionId());

        using var client = factory.CreateClientWithoutCookies();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tokens.AccessToken);
        (await client.PostAsync("/auth/logout", null, TestContext.Current.CancellationToken))
            .StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task Rotate_WithExpiredAccessToken_ShouldStillSucceed()
    {
        var login = await LoginAsync();
        factory.Time.SetUtcNow(login.AccessTokenExpiresAt + TimeSpan.FromMinutes(1));

        var response = await RotateAsync(login.RefreshToken);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Rotate_Repeatedly_ShouldBuildChainWithSingleActiveToken()
    {
        var login = await LoginAsync();
        var refreshToken = login.RefreshToken;

        for (var i = 0; i < 3; i++)
        {
            factory.Time.Advance(TimeSpan.FromMinutes(1));
            refreshToken = (await RotateSuccessfullyAsync(refreshToken)).RefreshToken;
        }

        var tokens = await factory.GetSessionTokensAsync(login.ActiveSessions.CurrentSessionId());
        tokens.Should().HaveCount(4);
        tokens.Should().ContainSingle(t => t.RevokedAt == null)
            .Which.TokenHash.Should().Be(RefreshToken.HashToken(refreshToken));
    }

    [Fact]
    public async Task Rotate_OneTickBeforeRefreshExpiry_ShouldSucceed()
    {
        var login = await LoginAsync();
        factory.Time.SetUtcNow(login.RefreshTokenExpiresAt - TimeSpan.FromTicks(1));

        var response = await RotateAsync(login.RefreshToken);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    #endregion

    #region Rejected without reuse

    [Fact]
    public async Task Rotate_WithUnknownToken_ShouldReturnExpiredToken()
    {
        var result = await (await RotateAsync("unknown-refresh-token")).ToEndpointResponse();

        result.Response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        result.ProblemDetails.ErrorCode().Should().Be("Auth.ExpiredToken");
    }

    [Fact]
    public async Task Rotate_ExactlyAtRefreshExpiry_ShouldReturnExpiredTokenAndNotRevokeOtherSessions()
    {
        var login = await LoginAsync();
        var (_, web) = await factory.CreateAdminWebClientAsync();
        factory.Time.SetUtcNow(login.RefreshTokenExpiresAt);

        var result = await (await RotateAsync(login.RefreshToken)).ToEndpointResponse();

        result.Response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        result.ProblemDetails.ErrorCode().Should().Be("Auth.ExpiredToken");
        (await factory.GetSessionTokensAsync(web.ActiveSessions.CurrentSessionId()))
            .Single().RevokedAt.Should().BeNull();
    }

    [Fact]
    public async Task Rotate_WithLoggedOutToken_ShouldReturnExpiredTokenWithoutReuseHandling()
    {
        var (client, login) = await factory.CreateAdminMobileClientAsync();
        var (_, web) = await factory.CreateAdminWebClientAsync();
        await client.PostAsync("/auth/logout", null, TestContext.Current.CancellationToken);

        var result = await (await RotateAsync(login.RefreshToken)).ToEndpointResponse();

        result.Response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        result.ProblemDetails.ErrorCode().Should().Be("Auth.ExpiredToken");
        (await factory.GetSessionTokensAsync(web.ActiveSessions.CurrentSessionId()))
            .Single().RevokedAt.Should().BeNull();
    }

    [Fact]
    public async Task Rotate_WithWebRefreshToken_ShouldReturnExpiredTokenAndKeepWebSession()
    {
        using var webClient = factory.CreateHttpsClient();
        var webLogin = await webClient.PostAsJsonAsync("/auth/login",
            new { email = TestConstants.AdminEmail, password = TestConstants.AdminPassword },
            HttpResponseExtensions.JsonOptions, TestContext.Current.CancellationToken);
        var webRefresh = webLogin.ReadCookieValue(AuthCookies.RefreshToken);

        var result = await (await RotateAsync(webRefresh)).ToEndpointResponse();

        result.Response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        result.ProblemDetails.ErrorCode().Should().Be("Auth.ExpiredToken");

        var user = await factory.GetUserAsync(TestConstants.AdminEmail);
        (await factory.GetRefreshTokensAsync(user.Id)).Single().RevokedAt.Should().BeNull();
    }

    #endregion

    #region Grace period and reuse

    [Fact]
    public async Task Rotate_OldTokenWithinGracePeriod_ShouldReturnConflictAndKeepSuccessorActive()
    {
        var login = await LoginAsync();
        await RotateSuccessfullyAsync(login.RefreshToken);
        factory.Time.Advance(GracePeriod - TimeSpan.FromTicks(1));

        var result = await (await RotateAsync(login.RefreshToken)).ToEndpointResponse();

        result.Response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        result.ProblemDetails.ErrorCode().Should().Be("Auth.TokenAlreadyRotated");
        (await factory.GetSessionTokensAsync(login.ActiveSessions.CurrentSessionId()))
            .Should().ContainSingle(t => t.RevokedAt == null);
    }

    [Fact]
    public async Task Rotate_OldTokenExactlyAtGracePeriodEnd_ShouldBeTreatedAsReuse()
    {
        var login = await LoginAsync();
        await RotateSuccessfullyAsync(login.RefreshToken);
        factory.Time.Advance(GracePeriod);

        var result = await (await RotateAsync(login.RefreshToken)).ToEndpointResponse();

        result.Response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        result.ProblemDetails.ErrorCode().Should().Be("Auth.SecurityBreach");
    }

    [Fact]
    public async Task Rotate_OldTokenAfterGracePeriod_ShouldRevokeAllUserSessions()
    {
        var login = await LoginAsync();
        await factory.CreateAdminWebClientAsync();
        await RotateSuccessfullyAsync(login.RefreshToken);
        factory.Time.Advance(GracePeriod + TimeSpan.FromSeconds(1));

        var result = await (await RotateAsync(login.RefreshToken)).ToEndpointResponse();

        result.Response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        result.ProblemDetails.ErrorCode().Should().Be("Auth.SecurityBreach");

        var user = await factory.GetUserAsync(TestConstants.AdminEmail);
        (await factory.GetRefreshTokensAsync(user.Id)).Should().OnlyContain(t => t.RevokedAt != null);
    }

    [Fact]
    public async Task Rotate_AfterReuseDetection_ShouldRejectTheLegitimateSuccessorToo()
    {
        var login = await LoginAsync();
        var successor = await RotateSuccessfullyAsync(login.RefreshToken);
        factory.Time.Advance(GracePeriod + TimeSpan.FromSeconds(1));
        await RotateAsync(login.RefreshToken);

        var result = await (await RotateAsync(successor.RefreshToken)).ToEndpointResponse();

        result.Response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        result.ProblemDetails.ErrorCode().Should().Be("Auth.ExpiredToken");
    }

    [Fact]
    public async Task Rotate_RotatedWebTokenOnMobileEndpoint_ShouldStillBeDetectedAsReuse()
    {
        using var webClient = factory.CreateHttpsClient();
        var webLogin = await webClient.PostAsJsonAsync("/auth/login",
            new { email = TestConstants.AdminEmail, password = TestConstants.AdminPassword },
            HttpResponseExtensions.JsonOptions, TestContext.Current.CancellationToken);
        var oldWebRefresh = webLogin.ReadCookieValue(AuthCookies.RefreshToken);
        await webClient.PostAsync("/auth/rotate-tokens", null, TestContext.Current.CancellationToken);
        factory.Time.Advance(GracePeriod + TimeSpan.FromSeconds(1));

        var result = await (await RotateAsync(oldWebRefresh)).ToEndpointResponse();

        result.Response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        result.ProblemDetails.ErrorCode().Should().Be("Auth.SecurityBreach");
    }

    [Fact]
    public async Task Rotate_ReuseDetection_ShouldNotTouchOtherUsersSessions()
    {
        var clientUser = await factory.CreateClientUserAsync();
        await factory.CreateMobileClientAsync(TestConstants.ClientEmail, TestConstants.ClientPassword);
        var login = await LoginAsync();
        await RotateSuccessfullyAsync(login.RefreshToken);
        factory.Time.Advance(GracePeriod + TimeSpan.FromSeconds(1));

        await RotateAsync(login.RefreshToken);

        (await factory.GetRefreshTokensAsync(clientUser.Id)).Single().RevokedAt.Should().BeNull();
    }

    [Fact]
    public async Task Rotate_ParallelRequestsWithSameToken_ShouldRotateOnceAndAnswerTheOtherWithConflict()
    {
        var login = await LoginAsync();

        var responses = await Task.WhenAll(RotateAsync(login.RefreshToken), RotateAsync(login.RefreshToken));

        responses.Select(r => r.StatusCode).Should().BeEquivalentTo([HttpStatusCode.OK, HttpStatusCode.Conflict]);
        (await factory.GetSessionTokensAsync(login.ActiveSessions.CurrentSessionId())).Should().HaveCount(2)
            .And.ContainSingle(t => t.RevokedAt == null);
    }

    #endregion

    #region Validation and binding

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Rotate_WithBlankRefreshToken_ShouldReturnValidationProblem(string refreshToken)
    {
        var response = await RotateAsync(refreshToken);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.ReadValidationProblemAsync()).Errors.Should().ContainKey("RefreshToken");
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("{\"refreshToken\":null}")]
    [InlineData("not json")]
    public async Task Rotate_WithMalformedOrIncompleteBody_ShouldReturnBadRequest(string json)
    {
        var response = await PostRawAsync(json);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    #endregion
}
