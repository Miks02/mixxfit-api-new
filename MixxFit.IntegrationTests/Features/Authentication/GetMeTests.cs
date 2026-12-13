using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using AwesomeAssertions;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using MixxFit.Api.Common.Results;
using MixxFit.Api.Domain.Entities.RefreshTokens;
using MixxFit.Api.Domain.Entities.Users;
using MixxFit.Api.Features.Authentication.Common;
using MixxFit.Api.Features.Authentication.GetMe;
using MixxFit.IntegrationTests.Common;

namespace MixxFit.IntegrationTests.Features.Authentication;

public class GetMeTests(IntegrationTestFactory factory) : IClassFixture<IntegrationTestFactory>, IAsyncLifetime
{
    private const string Url = "/auth/me";

    public async ValueTask InitializeAsync() => await factory.ResetDatabaseAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    private static async Task<EndpointResponse<GetMeResponse>> GetMeAsync(HttpClient client)
        => await (await client.GetAsync(Url, TestContext.Current.CancellationToken)).ToEndpointResponse<GetMeResponse>();

    #region Authentication

    [Fact]
    public async Task GetMe_WithoutAccessToken_ShouldReturnUnauthorized()
    {
        using var client = factory.CreateHttpsClient();

        var result = await GetMeAsync(client);

        result.Response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task GetMe_WithExpiredAccessToken_ShouldReturnUnauthorized()
    {
        var (client, login) = await factory.CreateAdminMobileClientAsync();
        factory.Time.SetUtcNow(login.AccessTokenExpiresAt);

        var result = await GetMeAsync(client);

        result.Response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task GetMe_AfterLogout_ShouldReturnUnauthorizedOnWeb()
    {
        var (client, _) = await factory.CreateAdminWebClientAsync();
        await client.PostAsync("/auth/logout", null, TestContext.Current.CancellationToken);

        var result = await GetMeAsync(client);

        result.Response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    #endregion

    #region Web

    [Fact]
    public async Task GetMe_OnWeb_ShouldReturnSameDataAsLogin()
    {
        var (client, login) = await factory.CreateAdminWebClientAsync();

        var result = await GetMeAsync(client);

        result.Response.StatusCode.Should().Be(HttpStatusCode.OK);
        result.Data.Should().BeEquivalentTo(login);
    }

    [Fact]
    public async Task GetMe_OnWeb_ShouldMarkTheCookieSessionAsCurrent()
    {
        var (_, other) = await factory.CreateAdminWebClientAsync();
        var (client, login) = await factory.CreateAdminWebClientAsync();

        var result = await GetMeAsync(client);

        result.Data!.ActiveSessions.Should().HaveCount(2);
        result.Data.ActiveSessions.CurrentSessionId().Should().Be(login.ActiveSessions.CurrentSessionId());
        result.Data.ActiveSessions.Should().ContainSingle(s => s.SessionId == other.ActiveSessions.CurrentSessionId() && !s.IsCurrentSession);
    }

    [Fact]
    public async Task GetMe_ShouldNotReturnTokens()
    {
        var (client, _) = await factory.CreateAdminWebClientAsync();

        var body = await (await client.GetAsync(Url, TestContext.Current.CancellationToken)).Content
            .ReadAsStringAsync(TestContext.Current.CancellationToken);

        body.Should().NotContainEquivalentOf("accessToken");
        body.Should().NotContainEquivalentOf("refreshToken");
    }

    #endregion

    #region Mobile

    [Fact]
    public async Task GetMe_OnMobile_ShouldReturnUserDataAndMobileCurrentSession()
    {
        var (client, login) = await factory.CreateMobileClientAsync(TestConstants.AdminEmail, TestConstants.AdminPassword, MobilePlatform.Ios);

        var result = await GetMeAsync(client);

        result.Response.StatusCode.Should().Be(HttpStatusCode.OK);
        result.Data!.Email.Should().Be(TestConstants.AdminEmail);
        result.Data.FirstName.Should().Be(TestConstants.AdminFirstName);
        result.Data.LastName.Should().Be(TestConstants.AdminLastName);
        result.Data.Roles.Should().Equal(UserRoles.Admin);

        var session = result.Data.ActiveSessions.Should().ContainSingle().Subject;
        session.SessionId.Should().Be(login.ActiveSessions.CurrentSessionId());
        session.IsCurrentSession.Should().BeTrue();
        session.ClientType.Should().Be(ClientType.Mobile);
        session.Os.Should().Be(nameof(MobilePlatform.Ios));
        session.Device.Should().Be(SessionDevice.Mobile);
    }

    #endregion

    #region Data

    [Fact]
    public async Task GetMe_AsClient_ShouldReturnOnlyClientRole()
    {
        await factory.CreateClientUserAsync();
        var (client, _) = await factory.CreateWebClientAsync(TestConstants.ClientEmail, TestConstants.ClientPassword);

        var result = await GetMeAsync(client);

        result.Data!.Email.Should().Be(TestConstants.ClientEmail);
        result.Data.Roles.Should().Equal(UserRoles.Client);
    }

    [Fact]
    public async Task GetMe_ShouldReturnOnlyTheCallersData()
    {
        await factory.CreateClientUserAsync();
        await factory.CreateWebClientAsync(TestConstants.ClientEmail, TestConstants.ClientPassword);
        var (admin, _) = await factory.CreateAdminWebClientAsync();

        var result = await GetMeAsync(admin);

        result.Data!.Email.Should().Be(TestConstants.AdminEmail);
        result.Data.ActiveSessions.Should().ContainSingle();
    }

    [Fact]
    public async Task GetMe_ShouldNotListRevokedSessions()
    {
        var (_, revoked) = await factory.CreateAdminWebClientAsync();
        var (client, _) = await factory.CreateAdminWebClientAsync();
        await client.PostAsJsonAsync("/auth/logout-session", new { sessionId = revoked.ActiveSessions.CurrentSessionId() },
            HttpResponseExtensions.JsonOptions, TestContext.Current.CancellationToken);

        var result = await GetMeAsync(client);

        result.Data!.ActiveSessions.Should().ContainSingle().Which.IsCurrentSession.Should().BeTrue();
    }

    [Fact]
    public async Task GetMe_AfterRotation_ShouldKeepSessionStartTime()
    {
        var (client, login) = await factory.CreateAdminWebClientAsync();
        var activeSince = login.ActiveSessions.Single().ActiveSince;

        factory.Time.Advance(TimeSpan.FromMinutes(10));
        await client.PostAsync("/auth/rotate-tokens", null, TestContext.Current.CancellationToken);

        var result = await GetMeAsync(client);

        result.Data!.ActiveSessions.Single().ActiveSince.Should().Be(activeSince);
    }

    [Fact]
    public async Task GetMe_WhenUserWasDeletedButTokenIsStillValid_ShouldReturnNotFound()
    {
        var clientUser = await factory.CreateClientUserAsync();
        var (client, _) = await factory.CreateMobileClientAsync(TestConstants.ClientEmail, TestConstants.ClientPassword);

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var userManager = scope.ServiceProvider.GetRequiredService<UserManager<User>>();
            var user = (await userManager.FindByIdAsync(clientUser.Id))!;
            (await userManager.DeleteAsync(user)).EnsureSucceeded("Failed to delete the test client");
        }

        var result = await GetMeAsync(client);

        result.Response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        result.ProblemDetails.ErrorCode().Should().Be("User.NotFound");
    }

    #endregion

    #region Rate limiting

    [Fact]
    public async Task GetMe_ShouldNotUseTheAuthRateLimiter()
    {
        var (client, _) = await factory.CreateAdminWebClientAsync();
        client.DefaultRequestHeaders.Add(IntegrationTestFactory.RemoteIpHeader, "10.99.99.99");

        for (var i = 0; i < 10; i++)
            (await GetMeAsync(client)).Response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    #endregion
}
