using System.Net;
using System.Net.Http.Json;
using System.Text;
using AwesomeAssertions;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.Net.Http.Headers;
using MixxFit.Api.Domain.Entities.RefreshTokens;
using MixxFit.Api.Domain.Entities.Users;
using MixxFit.Api.Features.Authentication.Common;
using MixxFit.Api.Features.Authentication.LoginWeb;
using MixxFit.Api.Infrastructure.Security;
using MixxFit.IntegrationTests.Common;

namespace MixxFit.IntegrationTests.Features.Authentication;

public class LoginWebTests(IntegrationTestFactory factory) : IClassFixture<IntegrationTestFactory>, IAsyncLifetime
{
    private const string Url = "/auth/login";

    private readonly HttpClient _client = factory.CreateHttpsClient();

    public async ValueTask InitializeAsync() => await factory.ResetDatabaseAsync();

    public ValueTask DisposeAsync()
    {
        _client.Dispose();
        return ValueTask.CompletedTask;
    }

    private Task<HttpResponseMessage> LoginAsync(
        string email = TestConstants.AdminEmail,
        string password = TestConstants.AdminPassword,
        string? userAgent = null)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, Url)
        {
            Content = JsonContent.Create(new { email, password }, options: HttpResponseExtensions.JsonOptions)
        };

        if (userAgent is not null)
            request.Headers.UserAgent.ParseAdd(userAgent);

        return _client.SendAsync(request, TestContext.Current.CancellationToken);
    }

    private Task<HttpResponseMessage> PostRawAsync(string json)
        => _client.PostAsync(Url, new StringContent(json, Encoding.UTF8, "application/json"),
            TestContext.Current.CancellationToken);

    #region Success

    [Fact]
    public async Task Login_WithValidCredentials_ShouldReturnUserData()
    {
        var result = await (await LoginAsync()).ToEndpointResponse<LoginWebResponse>();

        result.Response.StatusCode.Should().Be(HttpStatusCode.OK);
        result.Data!.FirstName.Should().Be(TestConstants.AdminFirstName);
        result.Data.LastName.Should().Be(TestConstants.AdminLastName);
        result.Data.Email.Should().Be(TestConstants.AdminEmail);
        result.Data.Roles.Should().Equal(UserRoles.Admin);
    }

    [Fact]
    public async Task Login_WithValidCredentials_ShouldNotReturnTokensInBody()
    {
        var response = await LoginAsync();

        var body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

        body.Should().NotContainEquivalentOf("accessToken");
        body.Should().NotContainEquivalentOf("refreshToken");
    }

    [Fact]
    public async Task Login_WithValidCredentials_ShouldSetAuthCookies()
    {
        var response = await LoginAsync();

        var access = response.GetCookie(AuthCookies.AccessToken);
        access.Should().NotBeNull();
        access!.Value.Length.Should().BeGreaterThan(0);
        access.HttpOnly.Should().BeTrue();
        access.Secure.Should().BeTrue();
        access.SameSite.Should().Be(SameSiteMode.Lax);
        access.Path.Value.Should().Be("/");
        access.Expires.Should().NotBeNull();

        var refresh = response.GetCookie(AuthCookies.RefreshToken);
        refresh.Should().NotBeNull();
        refresh!.Value.Length.Should().BeGreaterThan(0);
        refresh.HttpOnly.Should().BeTrue();
        refresh.Secure.Should().BeTrue();
        refresh.Path.Value.Should().Be(AuthCookies.RefreshTokenPath);
        refresh.Expires.Should().BeAfter(access.Expires!.Value);

        var session = response.GetCookie(AuthCookies.Session);
        session.Should().NotBeNull();
        session!.HttpOnly.Should().BeFalse();
        session.Path.Value.Should().Be("/");
        session.Expires.Should().Be(refresh.Expires);
    }

    [Fact]
    public async Task Login_WithValidCredentials_ShouldPersistHashedWebRefreshToken()
    {
        var response = await LoginAsync();
        var rawRefreshToken = Uri.UnescapeDataString(response.GetCookie(AuthCookies.RefreshToken)!.Value.Value!);

        var user = await factory.GetUserAsync(TestConstants.AdminEmail);
        var tokens = await factory.GetRefreshTokensAsync(user.Id);

        var token = tokens.Should().ContainSingle().Subject;
        token.TokenHash.Should().Be(RefreshToken.HashToken(rawRefreshToken));
        token.TokenHash.Should().NotBe(rawRefreshToken);
        token.ClientType.Should().Be(ClientType.Web);
        token.DeviceName.Should().BeNull();
        token.Platform.Should().BeNull();
        token.RevokedAt.Should().BeNull();
    }

    [Fact]
    public async Task Login_WithValidCredentials_ShouldUpdateLastLogin()
    {
        (await factory.GetUserAsync(TestConstants.AdminEmail)).LastLogin.Should().BeNull();

        await LoginAsync();

        var user = await factory.GetUserAsync(TestConstants.AdminEmail);
        user.LastLogin.Should().Be(factory.Time.GetUtcNow().UtcDateTime);
    }

    [Fact]
    public async Task Login_WithValidCredentials_ShouldReturnCurrentSessionParsedFromUserAgent()
    {
        var result = await (await LoginAsync(userAgent: AuthTestUtilities.DesktopChromeUserAgent))
            .ToEndpointResponse<LoginWebResponse>();

        var session = result.Data!.ActiveSessions.Should().ContainSingle().Subject;
        session.IsCurrentSession.Should().BeTrue();
        session.ClientType.Should().Be(ClientType.Web);
        session.Browser.Should().Be("Chrome");
        session.Os.Should().Be("Windows");
        session.Device.Should().Be(SessionDevice.Desktop);
        session.DeviceName.Should().BeNull();
    }

    [Fact]
    public async Task Login_Twice_ShouldKeepBothSessionsAndMarkOnlyTheNewOneAsCurrent()
    {
        var first = await (await LoginAsync()).ToEndpointResponse<LoginWebResponse>();
        var second = await (await LoginAsync()).ToEndpointResponse<LoginWebResponse>();

        var firstSessionId = first.Data!.ActiveSessions.Single().SessionId;

        second.Data!.ActiveSessions.Should().HaveCount(2);
        second.Data.ActiveSessions.Should().ContainSingle(s => s.IsCurrentSession)
            .Which.SessionId.Should().NotBe(firstSessionId);
        second.Data.ActiveSessions.Should().ContainSingle(s => s.SessionId == firstSessionId && !s.IsCurrentSession);
    }

    [Fact]
    public async Task Login_WithValidCredentials_ShouldAuthenticateFollowingRequestsWithCookie()
    {
        await LoginAsync();

        var response = await _client.PostAsync("/auth/logout", null, TestContext.Current.CancellationToken);

        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task Login_WithEmailInDifferentCase_ShouldSucceed()
    {
        var response = await LoginAsync(email: TestConstants.AdminEmail.ToUpperInvariant());

        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Login_AfterFailedAttempts_ShouldResetAccessFailedCount()
    {
        await LoginAsync(password: "WrongPassword123");
        await LoginAsync(password: "WrongPassword123");

        var response = await LoginAsync();

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await factory.GetUserAsync(TestConstants.AdminEmail)).AccessFailedCount.Should().Be(0);
    }

    #endregion

    #region Invalid credentials and lockout

    [Fact]
    public async Task Login_WithUnknownEmail_ShouldReturnUnauthorizedWithoutCookies()
    {
        var response = await LoginAsync(email: "unknown@test.com");
        var result = await response.ToEndpointResponse<LoginWebResponse>();

        result.Response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        result.ProblemDetails!.Extensions["errorCode"]!.ToString().Should().Be("Auth.LoginFailed");
        response.Headers.Contains(HeaderNames.SetCookie).Should().BeFalse();
    }

    [Fact]
    public async Task Login_WithWrongPassword_ShouldReturnUnauthorizedWithoutCookies()
    {
        var response = await LoginAsync(password: "WrongPassword123");
        var result = await response.ToEndpointResponse<LoginWebResponse>();

        result.Response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        result.ProblemDetails!.Extensions["errorCode"]!.ToString().Should().Be("Auth.LoginFailed");
        response.Headers.Contains(HeaderNames.SetCookie).Should().BeFalse();
    }

    [Fact]
    public async Task Login_WithWrongPassword_ShouldNotCreateSessionOrUpdateLastLogin()
    {
        await LoginAsync(password: "WrongPassword123");

        var user = await factory.GetUserAsync(TestConstants.AdminEmail);
        user.LastLogin.Should().BeNull();
        user.AccessFailedCount.Should().Be(1);
        (await factory.GetRefreshTokensAsync(user.Id)).Should().BeEmpty();
    }

    [Fact]
    public async Task Login_UnknownEmailAndWrongPassword_ShouldReturnIdenticalProblems()
    {
        var unknownEmail = await (await LoginAsync(email: "unknown@test.com")).ToEndpointResponse<LoginWebResponse>();
        var wrongPassword = await (await LoginAsync(password: "WrongPassword123")).ToEndpointResponse<LoginWebResponse>();

        unknownEmail.Response.StatusCode.Should().Be(wrongPassword.Response.StatusCode);
        unknownEmail.ProblemDetails!.Detail.Should().Be(wrongPassword.ProblemDetails!.Detail);
        unknownEmail.ProblemDetails.Extensions["errorCode"]!.ToString()
            .Should().Be(wrongPassword.ProblemDetails.Extensions["errorCode"]!.ToString());
    }

    [Fact]
    public async Task Login_OneAttemptBeforeLockout_ShouldStillReturnUnauthorized()
    {
        var maxAttempts = factory.GetMaxFailedAccessAttempts();

        for (var i = 0; i < maxAttempts - 2; i++)
            await LoginAsync(password: "WrongPassword123");

        var response = await LoginAsync(password: "WrongPassword123");

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Login_AtMaxFailedAttempts_ShouldLockAccount()
    {
        var maxAttempts = factory.GetMaxFailedAccessAttempts();

        for (var i = 0; i < maxAttempts - 1; i++)
            await LoginAsync(password: "WrongPassword123");

        var result = await (await LoginAsync(password: "WrongPassword123")).ToEndpointResponse<LoginWebResponse>();

        result.Response.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
        result.ProblemDetails!.Extensions["errorCode"]!.ToString().Should().Be("Auth.AccountLocked");
    }

    [Fact]
    public async Task Login_WhenLockedOut_ShouldRejectCorrectPasswordWithoutCookies()
    {
        for (var i = 0; i < factory.GetMaxFailedAccessAttempts(); i++)
            await LoginAsync(password: "WrongPassword123");

        var response = await LoginAsync();
        var result = await response.ToEndpointResponse<LoginWebResponse>();

        result.Response.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
        result.ProblemDetails!.Extensions["errorCode"]!.ToString().Should().Be("Auth.AccountLocked");
        response.Headers.Contains(HeaderNames.SetCookie).Should().BeFalse();

        var user = await factory.GetUserAsync(TestConstants.AdminEmail);
        (await factory.GetRefreshTokensAsync(user.Id)).Should().BeEmpty();
    }

    #endregion

    #region Access token

    [Fact]
    public async Task Login_WithValidCredentials_AccessTokenShouldCarryUserSessionAndRoleClaims()
    {
        var issuedAt = factory.Time.GetUtcNow();

        var response = await LoginAsync();
        var login = await response.ToEndpointResponse<LoginWebResponse>();

        var user = await factory.GetUserAsync(TestConstants.AdminEmail);
        response.ReadCookieValue(AuthCookies.AccessToken)
            .ShouldBeAccessTokenFor(user, login.Data!.ActiveSessions.CurrentSessionId(), issuedAt, UserRoles.Admin);
    }

    [Fact]
    public async Task Login_AsClient_AccessTokenShouldCarryOnlyClientRole()
    {
        var clientUser = await factory.CreateClientUserAsync();
        var issuedAt = factory.Time.GetUtcNow();

        var response = await LoginAsync(TestConstants.ClientEmail, TestConstants.ClientPassword);
        var login = await response.ToEndpointResponse<LoginWebResponse>();

        login.Data!.Roles.Should().Equal(UserRoles.Client);
        response.ReadCookieValue(AuthCookies.AccessToken)
            .ShouldBeAccessTokenFor(clientUser, login.Data.ActiveSessions.CurrentSessionId(), issuedAt, UserRoles.Client);
    }

    [Fact]
    public async Task Login_Twice_ShouldIssueAccessTokensWithDifferentIdAndSession()
    {
        var first = new JsonWebToken((await LoginAsync()).ReadCookieValue(AuthCookies.AccessToken));
        var second = new JsonWebToken((await LoginAsync()).ReadCookieValue(AuthCookies.AccessToken));

        second.Id.Should().NotBe(first.Id);
        second.GetClaim(JwtRegisteredClaimNames.Sid).Value.Should().NotBe(first.GetClaim(JwtRegisteredClaimNames.Sid).Value);
    }

    #endregion

    #region Time

    [Fact]
    public async Task Login_AccessTokenCookie_ShouldWorkUntilOneTickBeforeExpiry()
    {
        await LoginAsync();

        factory.Time.Advance(TimeSpan.FromMinutes(15) - TimeSpan.FromTicks(1));
        var response = await _client.PostAsync("/auth/logout", null, TestContext.Current.CancellationToken);

        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task Login_AccessTokenCookie_ShouldBeRejectedExactlyAtExpiry()
    {
        await LoginAsync();

        factory.Time.Advance(TimeSpan.FromMinutes(15));
        var response = await _client.PostAsync("/auth/logout", null, TestContext.Current.CancellationToken);

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    #endregion

    #region Validation and binding

    [Theory]
    [InlineData("", "Email")]
    [InlineData("   ", "Email")]
    [InlineData("not-an-email", "Email")]
    public async Task Login_WithInvalidEmail_ShouldReturnValidationProblem(string email, string expectedKey)
    {
        var response = await LoginAsync(email: email);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.ReadValidationProblemAsync()).Errors.Should().ContainKey(expectedKey);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Login_WithBlankPassword_ShouldReturnValidationProblem(string password)
    {
        var response = await LoginAsync(password: password);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.ReadValidationProblemAsync()).Errors.Should().ContainKey("Password");
    }

    [Fact]
    public async Task Login_WithInvalidInput_ShouldNotCountAsFailedAttempt()
    {
        await LoginAsync(password: "");

        (await factory.GetUserAsync(TestConstants.AdminEmail)).AccessFailedCount.Should().Be(0);
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("{\"email\":\"admin@test.com\"}")]
    [InlineData("{\"email\":null,\"password\":null}")]
    [InlineData("not json")]
    public async Task Login_WithMalformedOrIncompleteBody_ShouldReturnBadRequest(string json)
    {
        var response = await PostRawAsync(json);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    #endregion
}
