using System.Net;
using System.Net.Http.Json;
using System.Text;
using AwesomeAssertions;
using Microsoft.Net.Http.Headers;
using MixxFit.Api.Domain.Entities.Users;
using MixxFit.IntegrationTests.Common;

namespace MixxFit.IntegrationTests.Features.Authentication;

public class ResetPasswordTests(IntegrationTestFactory factory) : IClassFixture<IntegrationTestFactory>, IAsyncLifetime
{
    private const string Url = "/auth/reset-password";
    private const string NewPassword = "BrandNewPassword1";

    private readonly HttpClient _client = factory.CreateHttpsClient();

    public async ValueTask InitializeAsync() => await factory.ResetDatabaseAsync();

    public ValueTask DisposeAsync()
    {
        _client.Dispose();
        return ValueTask.CompletedTask;
    }

    /// <summary>Requests a reset link and returns user id and token from the captured email.</summary>
    private async Task<(string UserId, string Token)> RequestResetAsync(string email = TestConstants.AdminEmail)
    {
        (await _client.PostAsJsonAsync("/auth/forgot-password", new { email }, HttpResponseExtensions.JsonOptions,
            TestContext.Current.CancellationToken)).EnsureSuccessStatusCode();

        var sent = factory.Emails.Sent.Last(e => e.Kind == SentEmailKind.PasswordReset && e.To == email);
        return (sent.UserId!, sent.Token!);
    }

    private Task<HttpResponseMessage> ResetAsync(
        string userId, string token, string password = NewPassword, string? confirmPassword = null)
        => _client.PostAsJsonAsync(Url,
            new { userId, token, password, confirmPassword = confirmPassword ?? password },
            HttpResponseExtensions.JsonOptions, TestContext.Current.CancellationToken);

    private async Task<HttpStatusCode> LoginStatusAsync(string email, string password)
    {
        using var client = factory.CreateHttpsClient();
        return (await client.PostAsJsonAsync("/auth/login", new { email, password }, HttpResponseExtensions.JsonOptions,
            TestContext.Current.CancellationToken)).StatusCode;
    }

    private async Task AssertInvalidTokenAsync(HttpResponseMessage response)
    {
        var result = await response.ToEndpointResponse();
        result.Response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        result.ProblemDetails.ErrorCode().Should().Be("Auth.InvalidPasswordResetToken");
    }

    #region Success

    [Fact]
    public async Task Reset_WithValidToken_ShouldReturnNoContentAndChangePassword()
    {
        var (userId, token) = await RequestResetAsync();

        var response = await ResetAsync(userId, token);

        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await LoginStatusAsync(TestConstants.AdminEmail, NewPassword)).Should().Be(HttpStatusCode.OK);
        (await LoginStatusAsync(TestConstants.AdminEmail, TestConstants.AdminPassword)).Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Reset_WithValidToken_ShouldRevokeEverySessionOfTheUser()
    {
        await factory.CreateAdminWebClientAsync();
        await factory.CreateAdminMobileClientAsync();
        var (userId, token) = await RequestResetAsync();

        await ResetAsync(userId, token);

        (await factory.GetRefreshTokensAsync(userId)).Should().HaveCount(2).And.OnlyContain(t => t.RevokedAt != null);
    }

    [Fact]
    public async Task Reset_WithValidToken_ShouldNotTouchOtherUsersSessions()
    {
        var clientUser = await factory.CreateClientUserAsync();
        await factory.CreateWebClientAsync(TestConstants.ClientEmail, TestConstants.ClientPassword);
        var (userId, token) = await RequestResetAsync();

        await ResetAsync(userId, token);

        (await factory.GetRefreshTokensAsync(clientUser.Id)).Single().RevokedAt.Should().BeNull();
    }

    [Fact]
    public async Task Reset_WithValidToken_ShouldRemoveAuthCookies()
    {
        var (userId, token) = await RequestResetAsync();

        var response = await ResetAsync(userId, token);

        response.ShouldRemoveAuthCookies();
    }

    [Fact]
    public async Task Reset_WithValidToken_ShouldSendPasswordChangedEmail()
    {
        var (userId, token) = await RequestResetAsync();

        await ResetAsync(userId, token);

        factory.Emails.Sent.Should().ContainSingle(e => e.Kind == SentEmailKind.PasswordChanged)
            .Which.To.Should().Be(TestConstants.AdminEmail);
    }

    [Fact]
    public async Task Reset_WhenPasswordChangedEmailFails_ShouldStillSucceed()
    {
        var (userId, token) = await RequestResetAsync();
        factory.Emails.Fail = true;

        var response = await ResetAsync(userId, token);

        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await LoginStatusAsync(TestConstants.AdminEmail, NewPassword)).Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Reset_ForLockedOutAccount_ShouldClearLockoutSoNewPasswordWorksImmediately()
    {
        var maxAttempts = factory.GetMaxFailedAccessAttempts();
        for (var i = 0; i < maxAttempts; i++)
            await LoginStatusAsync(TestConstants.AdminEmail, "WrongPassword123");
        (await LoginStatusAsync(TestConstants.AdminEmail, TestConstants.AdminPassword)).Should().Be(HttpStatusCode.TooManyRequests);
        var (userId, token) = await RequestResetAsync();

        await ResetAsync(userId, token);

        (await LoginStatusAsync(TestConstants.AdminEmail, NewPassword)).Should().Be(HttpStatusCode.OK);
        (await factory.GetUserAsync(TestConstants.AdminEmail)).AccessFailedCount.Should().Be(0);
    }

    [Fact]
    public async Task Reset_WithPasswordAtMinLength_ShouldSucceed()
    {
        var (userId, token) = await RequestResetAsync();

        var response = await ResetAsync(userId, token, new string('p', UserConstants.MinPasswordLength));

        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    #endregion

    #region Invalid token

    [Fact]
    public async Task Reset_WithSameTokenTwice_ShouldRejectTheSecondUse()
    {
        var (userId, token) = await RequestResetAsync();
        await ResetAsync(userId, token);

        var second = await ResetAsync(userId, token, "AnotherPassword1");

        await AssertInvalidTokenAsync(second);
        (await LoginStatusAsync(TestConstants.AdminEmail, NewPassword)).Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Reset_WithOlderTokenAfterAnotherReset_ShouldRejectIt()
    {
        var (userId, firstToken) = await RequestResetAsync();
        var (_, secondToken) = await RequestResetAsync();
        await ResetAsync(userId, secondToken);

        await AssertInvalidTokenAsync(await ResetAsync(userId, firstToken, "AnotherPassword1"));
    }

    [Fact]
    public async Task Reset_WithGarbageToken_ShouldReturnInvalidTokenAndKeepPassword()
    {
        var user = await factory.GetUserAsync(TestConstants.AdminEmail);

        await AssertInvalidTokenAsync(await ResetAsync(user.Id, "garbage-token"));
        (await LoginStatusAsync(TestConstants.AdminEmail, TestConstants.AdminPassword)).Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Reset_WithUnknownUserId_ShouldReturnSameErrorAsInvalidToken()
    {
        var (_, token) = await RequestResetAsync();

        await AssertInvalidTokenAsync(await ResetAsync(Guid.NewGuid().ToString(), token));
    }

    [Fact]
    public async Task Reset_WithTokenOfAnotherUser_ShouldBeRejected()
    {
        var clientUser = await factory.CreateClientUserAsync();
        var (_, adminToken) = await RequestResetAsync();

        await AssertInvalidTokenAsync(await ResetAsync(clientUser.Id, adminToken));
        (await LoginStatusAsync(TestConstants.ClientEmail, TestConstants.ClientPassword)).Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Reset_WithInvalidToken_ShouldNotRevokeSessionsOrSendEmail()
    {
        var (_, login) = await factory.CreateAdminWebClientAsync();
        var user = await factory.GetUserAsync(TestConstants.AdminEmail);

        var response = await ResetAsync(user.Id, "garbage-token");

        response.Headers.Contains(HeaderNames.SetCookie).Should().BeFalse();
        (await factory.GetSessionTokensAsync(login.ActiveSessions.CurrentSessionId())).Single().RevokedAt.Should().BeNull();
        factory.Emails.Sent.Should().BeEmpty();
    }

    #endregion

    #region Validation

    [Fact]
    public async Task Reset_WithPasswordOneUnderMinLength_ShouldReturnValidationProblemAndKeepToken()
    {
        var (userId, token) = await RequestResetAsync();

        var response = await ResetAsync(userId, token, new string('p', UserConstants.MinPasswordLength - 1));

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.ReadValidationProblemAsync()).Errors.Should().ContainKey("Password");
        (await ResetAsync(userId, token)).StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task Reset_WithPasswordOneOverMaxLength_ShouldReturnValidationProblem()
    {
        var (userId, token) = await RequestResetAsync();

        var response = await ResetAsync(userId, token, new string('p', UserConstants.MaxPasswordLength + 1));

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.ReadValidationProblemAsync()).Errors.Should().ContainKey("Password");
    }

    [Theory]
    [InlineData("")]
    [InlineData("DifferentPassword1")]
    [InlineData("brandnewpassword1")]
    public async Task Reset_WithNonMatchingConfirmPassword_ShouldReturnValidationProblem(string confirmPassword)
    {
        var (userId, token) = await RequestResetAsync();

        var response = await ResetAsync(userId, token, confirmPassword: confirmPassword);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.ReadValidationProblemAsync()).Errors.Should().ContainKey("ConfirmPassword");
    }

    [Theory]
    [InlineData("", "token", "UserId")]
    [InlineData("user-id", "", "Token")]
    [InlineData("   ", "token", "UserId")]
    public async Task Reset_WithBlankUserIdOrToken_ShouldReturnValidationProblem(string userId, string token, string expectedKey)
    {
        var response = await ResetAsync(userId, token);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.ReadValidationProblemAsync()).Errors.Should().ContainKey(expectedKey);
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("{\"userId\":null,\"token\":\"t\",\"password\":\"BrandNewPassword1\",\"confirmPassword\":\"BrandNewPassword1\"}")]
    [InlineData("{\"userId\":\"u\",\"token\":\"t\",\"password\":null,\"confirmPassword\":null}")]
    [InlineData("not json")]
    public async Task Reset_WithMalformedBody_ShouldReturnBadRequest(string json)
    {
        var response = await _client.PostAsync(Url, new StringContent(json, Encoding.UTF8, "application/json"),
            TestContext.Current.CancellationToken);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    #endregion
}
