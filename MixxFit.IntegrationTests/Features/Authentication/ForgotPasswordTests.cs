using System.Net;
using System.Text;
using AwesomeAssertions;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using MixxFit.Api.Domain.Entities.Users;
using MixxFit.IntegrationTests.Common;

namespace MixxFit.IntegrationTests.Features.Authentication;

public class ForgotPasswordTests(IntegrationTestFactory factory) : IClassFixture<IntegrationTestFactory>, IAsyncLifetime
{
    private const string Url = "/auth/forgot-password";

    private readonly HttpClient _client = factory.CreateHttpsClient();

    public async ValueTask InitializeAsync() => await factory.ResetDatabaseAsync();

    public ValueTask DisposeAsync()
    {
        _client.Dispose();
        return ValueTask.CompletedTask;
    }

    private Task<HttpResponseMessage> ForgotAsync(string email, string? ip = null)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, Url)
        {
            Content = JsonContent.Create(new { email }, options: HttpResponseExtensions.JsonOptions)
        };

        if (ip is not null)
            request.Headers.Add(IntegrationTestFactory.RemoteIpHeader, ip);

        return _client.SendAsync(request, TestContext.Current.CancellationToken);
    }

    private async Task<bool> IsValidResetTokenAsync(string email, string token)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<User>>();
        var user = (await userManager.FindByEmailAsync(email))!;

        return await userManager.VerifyUserTokenAsync(user, userManager.Options.Tokens.PasswordResetTokenProvider,
            UserManager<User>.ResetPasswordTokenPurpose, token);
    }

    #region Existing account

    [Fact]
    public async Task Forgot_ForExistingAccount_ShouldReturnNoContentAndSendOneResetEmail()
    {
        var response = await ForgotAsync(TestConstants.AdminEmail);

        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
        var user = await factory.GetUserAsync(TestConstants.AdminEmail);

        var email = factory.Emails.Sent.Should().ContainSingle().Subject;
        email.Kind.Should().Be(SentEmailKind.PasswordReset);
        email.To.Should().Be(TestConstants.AdminEmail);
        email.UserId.Should().Be(user.Id);
    }

    [Fact]
    public async Task Forgot_ForExistingAccount_ShouldSendAValidResetToken()
    {
        await ForgotAsync(TestConstants.AdminEmail);

        var token = factory.Emails.Sent.Single().Token!;

        (await IsValidResetTokenAsync(TestConstants.AdminEmail, token)).Should().BeTrue();
    }

    [Theory]
    [InlineData("ADMIN@TEST.COM")]
    [InlineData("  admin@test.com  ")]
    public async Task Forgot_WithEmailInDifferentCaseOrWithSpaces_ShouldSendToStoredAddress(string email)
    {
        await ForgotAsync(email);

        factory.Emails.Sent.Should().ContainSingle().Which.To.Should().Be(TestConstants.AdminEmail);
    }

    [Fact]
    public async Task Forgot_ShouldNotChangePasswordOrSessions()
    {
        var (_, login) = await factory.CreateAdminWebClientAsync();

        await ForgotAsync(TestConstants.AdminEmail);

        (await factory.GetSessionTokensAsync(login.ActiveSessions.CurrentSessionId())).Single().RevokedAt.Should().BeNull();
        await factory.CreateAdminWebClientAsync();
    }

    [Fact]
    public async Task Forgot_WhenEmailProviderFails_ShouldStillReturnNoContent()
    {
        factory.Emails.Fail = true;

        var response = await ForgotAsync(TestConstants.AdminEmail);

        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    #endregion

    #region Unknown account

    [Fact]
    public async Task Forgot_ForUnknownEmail_ShouldReturnNoContentWithoutSendingEmail()
    {
        var response = await ForgotAsync("unknown@test.com");

        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
        factory.Emails.Sent.Should().BeEmpty();
    }

    [Fact]
    public async Task Forgot_ExistingAndUnknownEmail_ShouldReturnIdenticalResponses()
    {
        var existing = await ForgotAsync(TestConstants.AdminEmail);
        var unknown = await ForgotAsync("unknown@test.com");

        unknown.StatusCode.Should().Be(existing.StatusCode);
        (await unknown.Content.ReadAsStringAsync(TestContext.Current.CancellationToken))
            .Should().Be(await existing.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }

    #endregion

    #region Rate limiting

    [Fact]
    public async Task Forgot_SecondRequestFromSameIpWithinAMinute_ShouldReturnTooManyRequests()
    {
        const string ip = "10.20.30.40";

        var first = await ForgotAsync(TestConstants.AdminEmail, ip);
        var second = await ForgotAsync(TestConstants.AdminEmail, ip);

        first.StatusCode.Should().Be(HttpStatusCode.NoContent);
        second.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
        factory.Emails.Sent.Should().ContainSingle();
    }

    #endregion

    #region Validation

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("not-an-email")]
    public async Task Forgot_WithInvalidEmail_ShouldReturnValidationProblemWithoutSending(string email)
    {
        var response = await ForgotAsync(email);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.ReadValidationProblemAsync()).Errors.Should().ContainKey("Email");
        factory.Emails.Sent.Should().BeEmpty();
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("{\"email\":null}")]
    [InlineData("not json")]
    public async Task Forgot_WithMalformedBody_ShouldReturnBadRequest(string json)
    {
        var response = await _client.PostAsync(Url, new StringContent(json, Encoding.UTF8, "application/json"),
            TestContext.Current.CancellationToken);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    #endregion
}
