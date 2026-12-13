using System.Net;
using System.Net.Http.Json;
using AwesomeAssertions;
using MixxFit.IntegrationTests.Common;

namespace MixxFit.IntegrationTests.Features.Authentication;

public class AuthRateLimiterTests(IntegrationTestFactory factory) : IClassFixture<IntegrationTestFactory>, IAsyncLifetime
{
    private const int PermitLimit = 5;

    public async ValueTask InitializeAsync() => await factory.ResetDatabaseAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    // A fresh IP per test, because the limiter's window runs on the real clock and is not reset with the database.
    private static string NewIp() => $"10.{Random.Shared.Next(256)}.{Random.Shared.Next(256)}.{Random.Shared.Next(1, 255)}";

    private async Task<HttpResponseMessage> PostAsync(string url, object body, string ip)
    {
        using var client = factory.CreateHttpsClient();
        client.DefaultRequestHeaders.Add(IntegrationTestFactory.RemoteIpHeader, ip);

        return await client.PostAsJsonAsync(url, body, HttpResponseExtensions.JsonOptions, TestContext.Current.CancellationToken);
    }

    // Unknown email: 401 without counting towards the account lockout, which would also answer 429.
    private Task<HttpResponseMessage> FailedLoginAsync(string ip)
        => PostAsync("/auth/login", new { email = "unknown@test.com", password = "WrongPassword123" }, ip);

    [Fact]
    public async Task AuthEndpoint_UpToPermitLimit_ShouldNotBeLimited()
    {
        var ip = NewIp();

        for (var i = 0; i < PermitLimit; i++)
            (await FailedLoginAsync(ip)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task AuthEndpoint_OneOverPermitLimit_ShouldReturnTooManyRequests()
    {
        var ip = NewIp();

        for (var i = 0; i < PermitLimit; i++)
            await FailedLoginAsync(ip);

        var result = await (await FailedLoginAsync(ip)).ToEndpointResponse();

        result.Response.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
        result.ProblemDetails.ErrorCode().Should().Be("General.TooManyRequests");
    }

    [Fact]
    public async Task AuthEndpoints_ShouldShareOneBudgetPerIp()
    {
        var ip = NewIp();

        for (var i = 0; i < PermitLimit; i++)
            await FailedLoginAsync(ip);

        var response = await PostAsync("/auth/mobile/rotate-tokens", new { refreshToken = "unknown" }, ip);

        response.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
    }

    [Fact]
    public async Task AuthEndpoint_WhenOneIpIsLimited_ShouldNotLimitAnotherIp()
    {
        var limitedIp = NewIp();

        for (var i = 0; i <= PermitLimit; i++)
            await FailedLoginAsync(limitedIp);

        (await FailedLoginAsync(NewIp())).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task AuthEndpoint_WhenLimited_ShouldRejectEvenValidCredentials()
    {
        var ip = NewIp();

        for (var i = 0; i < PermitLimit; i++)
            await FailedLoginAsync(ip);

        var response = await PostAsync("/auth/login",
            new { email = TestConstants.AdminEmail, password = TestConstants.AdminPassword }, ip);

        response.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
    }
}
