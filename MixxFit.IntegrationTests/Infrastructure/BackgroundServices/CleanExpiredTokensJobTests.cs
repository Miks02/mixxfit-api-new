using System.Net;
using System.Net.Http.Json;
using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using MixxFit.Api.Domain.Entities.RefreshTokens;
using MixxFit.Api.Infrastructure.BackgroundServices;
using MixxFit.Api.Infrastructure.Security;
using MixxFit.IntegrationTests.Common;
using MixxFit.IntegrationTests.Features.Authentication;

namespace MixxFit.IntegrationTests.Infrastructure.BackgroundServices;

public class CleanExpiredTokensJobTests(IntegrationTestFactory factory) : IClassFixture<IntegrationTestFactory>, IAsyncLifetime
{
    public async ValueTask InitializeAsync() => await factory.ResetDatabaseAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    private RefreshTokenOptions Options => factory.GetRefreshTokenOptions();

    private TimeSpan Retention => TimeSpan.FromDays(Options.RetentionThresholdInDays);

    private CleanExpiredTokensJob CreateJob() => new(
        NullLogger<CleanExpiredTokensJob>.Instance,
        factory.Services.GetRequiredService<IServiceScopeFactory>(),
        factory.Services.GetRequiredService<IOptions<RefreshTokenOptions>>(),
        factory.Time);

    private Task<int> CleanAsync() => CreateJob().CleanAsync(TestContext.Current.CancellationToken);

    private async Task<Guid> LoginWebAsync() => (await factory.CreateAdminWebClientAsync()).Login.ActiveSessions.CurrentSessionId();

    #region Expired sessions

    [Fact]
    public async Task Clean_ActiveSession_ShouldKeepIt()
    {
        var sessionId = await LoginWebAsync();

        (await CleanAsync()).Should().Be(0);
        (await factory.GetSessionTokensAsync(sessionId)).Should().ContainSingle();
    }

    [Fact]
    public async Task Clean_ExpiredSessionWithinRetention_ShouldKeepIt()
    {
        var sessionId = await LoginWebAsync();
        var expiresAt = (await factory.GetSessionTokensAsync(sessionId)).Single().ExpiresAt;

        factory.Time.SetUtcNow(new DateTimeOffset(expiresAt + Retention, TimeSpan.Zero));

        (await CleanAsync()).Should().Be(0);
        (await factory.GetSessionTokensAsync(sessionId)).Should().ContainSingle();
    }

    [Fact]
    public async Task Clean_ExpiredSessionPastRetention_ShouldDeleteIt()
    {
        var sessionId = await LoginWebAsync();
        var expiresAt = (await factory.GetSessionTokensAsync(sessionId)).Single().ExpiresAt;

        factory.Time.SetUtcNow(new DateTimeOffset(expiresAt + Retention + TimeSpan.FromSeconds(1), TimeSpan.Zero));

        (await CleanAsync()).Should().Be(1);
        (await factory.GetSessionTokensAsync(sessionId)).Should().BeEmpty();
    }

    [Fact]
    public async Task Clean_MobileSession_ShouldFollowItsLongerLifetime()
    {
        var (_, mobile) = await factory.CreateAdminMobileClientAsync();
        var webSessionId = await LoginWebAsync();
        var webExpiresAt = (await factory.GetSessionTokensAsync(webSessionId)).Single().ExpiresAt;

        factory.Time.SetUtcNow(new DateTimeOffset(webExpiresAt + Retention + TimeSpan.FromSeconds(1), TimeSpan.Zero));
        await CleanAsync();

        (await factory.GetSessionTokensAsync(webSessionId)).Should().BeEmpty();
        (await factory.GetSessionTokensAsync(mobile.ActiveSessions.CurrentSessionId())).Should().ContainSingle();
    }

    #endregion

    #region Revoked sessions

    [Fact]
    public async Task Clean_LoggedOutSessionWithinRetention_ShouldKeepIt()
    {
        var (client, login) = await factory.CreateAdminWebClientAsync();
        await client.PostAsync("/auth/logout", null, TestContext.Current.CancellationToken);

        factory.Time.Advance(Retention);

        (await CleanAsync()).Should().Be(0);
        (await factory.GetSessionTokensAsync(login.ActiveSessions.CurrentSessionId())).Should().ContainSingle();
    }

    [Fact]
    public async Task Clean_LoggedOutSessionPastRetention_ShouldDeleteItBeforeItsTokenExpires()
    {
        var (client, login) = await factory.CreateAdminWebClientAsync();
        await client.PostAsync("/auth/logout", null, TestContext.Current.CancellationToken);

        factory.Time.Advance(Retention + TimeSpan.FromSeconds(1));

        (await CleanAsync()).Should().Be(1);
        (await factory.GetSessionTokensAsync(login.ActiveSessions.CurrentSessionId())).Should().BeEmpty();
    }

    #endregion

    #region Long-lived sessions

    /// <summary>Keeps a web session alive by rotating every 6 days for <paramref name="rotations"/> rotations.</summary>
    private async Task<(HttpClient Client, Guid SessionId, string FirstRefreshToken)> KeepWebSessionAliveAsync(int rotations)
    {
        var client = factory.CreateHttpsClient();
        var login = await client.PostAsJsonAsync("/auth/login",
            new { email = TestConstants.AdminEmail, password = TestConstants.AdminPassword },
            HttpResponseExtensions.JsonOptions, TestContext.Current.CancellationToken);
        var firstRefreshToken = login.ReadCookieValue(AuthCookies.RefreshToken);
        var sessionId = AuthTestUtilities.ReadSessionId(login.ReadCookieValue(AuthCookies.AccessToken));

        for (var i = 0; i < rotations; i++)
        {
            factory.Time.Advance(TimeSpan.FromDays(6));
            (await client.PostAsync("/auth/rotate-tokens", null, TestContext.Current.CancellationToken))
                .StatusCode.Should().Be(HttpStatusCode.NoContent);
        }

        return (client, sessionId, firstRefreshToken);
    }

    [Fact]
    public async Task Clean_LiveSessionWithLongExpiredRotatedTokens_ShouldKeepEveryToken()
    {
        // After 4 rotations 6 days apart the first tokens expired far beyond the retention threshold.
        var (_, sessionId, _) = await KeepWebSessionAliveAsync(rotations: 4);
        var tokens = await factory.GetSessionTokensAsync(sessionId);
        tokens.Min(t => t.ExpiresAt).Should().BeBefore(factory.Time.GetUtcNow().UtcDateTime - Retention);

        (await CleanAsync()).Should().Be(0);
        (await factory.GetSessionTokensAsync(sessionId)).Should().HaveCount(5);
    }

    [Fact]
    public async Task Clean_LiveSession_ShouldKeepReuseDetectionForItsOldestToken()
    {
        var (_, _, firstRefreshToken) = await KeepWebSessionAliveAsync(rotations: 4);
        await CleanAsync();

        using var attacker = factory.CreateClientWithoutCookies();
        using var request = new HttpRequestMessage(HttpMethod.Post, "/auth/rotate-tokens");
        request.SetCookie(AuthCookies.RefreshToken, firstRefreshToken);
        var result = await (await attacker.SendAsync(request, TestContext.Current.CancellationToken)).ToEndpointResponse();

        result.ProblemDetails.ErrorCode().Should().Be("Auth.SecurityBreach");
    }

    [Fact]
    public async Task Clean_LiveSession_ShouldKeepItsStartTime()
    {
        var startedAt = factory.Time.GetUtcNow().UtcDateTime;
        var (client, _, _) = await KeepWebSessionAliveAsync(rotations: 4);
        await CleanAsync();

        var me = await client.GetFromJsonAsync<MixxFit.Api.Features.Authentication.GetMe.GetMeResponse>("/auth/me",
            HttpResponseExtensions.JsonOptions, TestContext.Current.CancellationToken);

        me!.ActiveSessions.Single().ActiveSince.Should().Be(startedAt);
    }

    #endregion

    #region Scope

    [Fact]
    public async Task Clean_ShouldDeleteOnlyEndedSessionsAcrossUsers()
    {
        var clientUser = await factory.CreateClientUserAsync();
        var (clientWeb, _) = await factory.CreateWebClientAsync(TestConstants.ClientEmail, TestConstants.ClientPassword);
        await clientWeb.PostAsync("/auth/logout", null, TestContext.Current.CancellationToken);
        var (adminWeb, adminLogin) = await factory.CreateAdminWebClientAsync();

        factory.Time.Advance(TimeSpan.FromDays(6));
        (await adminWeb.PostAsync("/auth/rotate-tokens", null, TestContext.Current.CancellationToken))
            .StatusCode.Should().Be(HttpStatusCode.NoContent);
        factory.Time.Advance(Retention - TimeSpan.FromDays(6) + TimeSpan.FromSeconds(1));

        (await CleanAsync()).Should().Be(1);
        (await factory.GetRefreshTokensAsync(clientUser.Id)).Should().BeEmpty();
        (await factory.GetSessionTokensAsync(adminLogin.ActiveSessions.CurrentSessionId())).Should().HaveCount(2);
    }

    [Fact]
    public async Task Clean_WithNothingToDelete_ShouldReturnZero()
    {
        (await CleanAsync()).Should().Be(0);
    }

    #endregion

    #region Schedule

    [Fact]
    public async Task Job_ShouldCleanOnStartAndAgainOnEveryInterval()
    {
        var (firstClient, first) = await factory.CreateAdminWebClientAsync();
        await firstClient.PostAsync("/auth/logout", null, TestContext.Current.CancellationToken);
        factory.Time.Advance(Retention + TimeSpan.FromSeconds(1));

        var job = CreateJob();
        await job.StartAsync(TestContext.Current.CancellationToken);

        try
        {
            await WaitUntilAsync(async () => (await factory.GetSessionTokensAsync(first.ActiveSessions.CurrentSessionId())).Count == 0);

            var (secondClient, second) = await factory.CreateAdminWebClientAsync();
            await secondClient.PostAsync("/auth/logout", null, TestContext.Current.CancellationToken);
            factory.Time.Advance(TimeSpan.FromDays(Options.CleanupIntervalInDays) + Retention);

            await WaitUntilAsync(async () => (await factory.GetSessionTokensAsync(second.ActiveSessions.CurrentSessionId())).Count == 0);
        }
        finally
        {
            await job.StopAsync(TestContext.Current.CancellationToken);
        }
    }

    private static async Task WaitUntilAsync(Func<Task<bool>> condition)
    {
        // The job runs on its own task, so its effect becomes visible shortly after the timer fires.
        for (var i = 0; i < 50; i++)
        {
            if (await condition())
                return;

            await Task.Delay(100, TestContext.Current.CancellationToken);
        }

        throw new TimeoutException("The cleanup job did not run in time.");
    }

    #endregion
}
