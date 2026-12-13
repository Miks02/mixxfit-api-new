using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using AwesomeAssertions;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.Net.Http.Headers;
using MixxFit.Api.Domain.Entities.RefreshTokens;
using MixxFit.Api.Domain.Entities.Users;
using MixxFit.Api.Features.Authentication.Common;
using MixxFit.Api.Features.Authentication.LoginMobile;
using MixxFit.IntegrationTests.Common;

namespace MixxFit.IntegrationTests.Features.Authentication;

public class LoginMobileTests(IntegrationTestFactory factory) : IClassFixture<IntegrationTestFactory>, IAsyncLifetime
{
    private const string Url = "/auth/mobile/login";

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
        string deviceName = TestConstants.MobileDeviceName,
        object platform = null!)
        => _client.PostAsJsonAsync(Url,
            new { email, password, deviceName, platform = platform ?? MobilePlatform.Android },
            HttpResponseExtensions.JsonOptions,
            TestContext.Current.CancellationToken);

    private Task<HttpResponseMessage> PostRawAsync(string json)
        => _client.PostAsync(Url, new StringContent(json, Encoding.UTF8, "application/json"),
            TestContext.Current.CancellationToken);

    private static string ErrorCode(EndpointResponse<LoginMobileResponse> result)
        => result.ProblemDetails!.Extensions["errorCode"]!.ToString()!;

    #region Success

    [Fact]
    public async Task Login_WithValidCredentials_ShouldReturnUserDataAndTokens()
    {
        var result = await (await LoginAsync()).ToEndpointResponse<LoginMobileResponse>();

        result.Response.StatusCode.Should().Be(HttpStatusCode.OK);
        result.Data!.FirstName.Should().Be(TestConstants.AdminFirstName);
        result.Data.LastName.Should().Be(TestConstants.AdminLastName);
        result.Data.Email.Should().Be(TestConstants.AdminEmail);
        result.Data.Roles.Should().Equal(UserRoles.Admin);
        result.Data.AccessToken.Should().NotBeNullOrWhiteSpace();
        result.Data.RefreshToken.Should().NotBeNullOrWhiteSpace();
        result.Data.RefreshTokenExpiresAt.Should().BeAfter(result.Data.AccessTokenExpiresAt);
    }

    [Fact]
    public async Task Login_WithValidCredentials_ShouldUseConfiguredTokenLifetimes()
    {
        var now = factory.Time.GetUtcNow();

        var result = await (await LoginAsync()).ToEndpointResponse<LoginMobileResponse>();

        // Factory settings: access token 15 minutes, mobile refresh token 30 days.
        result.Data!.AccessTokenExpiresAt.Should().Be(now.AddMinutes(15));
        result.Data.RefreshTokenExpiresAt.Should().Be(now.AddDays(30));
    }

    [Fact]
    public async Task Login_WithValidCredentials_ShouldNotSetCookies()
    {
        var response = await LoginAsync();

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Headers.Contains(HeaderNames.SetCookie).Should().BeFalse();
    }

    [Fact]
    public async Task Login_WithValidCredentials_ShouldPersistHashedMobileRefreshToken()
    {
        var result = await (await LoginAsync(platform: MobilePlatform.Ios)).ToEndpointResponse<LoginMobileResponse>();

        var user = await factory.GetUserAsync(TestConstants.AdminEmail);
        var token = (await factory.GetRefreshTokensAsync(user.Id)).Should().ContainSingle().Subject;

        token.TokenHash.Should().Be(RefreshToken.HashToken(result.Data!.RefreshToken));
        token.TokenHash.Should().NotBe(result.Data.RefreshToken);
        token.ClientType.Should().Be(ClientType.Mobile);
        token.DeviceName.Should().Be(TestConstants.MobileDeviceName);
        token.Platform.Should().Be(MobilePlatform.Ios);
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

    [Theory]
    [InlineData(MobilePlatform.Android)]
    [InlineData(MobilePlatform.Ios)]
    public async Task Login_WithValidCredentials_ShouldReturnCurrentMobileSession(MobilePlatform platform)
    {
        var result = await (await LoginAsync(platform: platform)).ToEndpointResponse<LoginMobileResponse>();

        var session = result.Data!.ActiveSessions.Should().ContainSingle().Subject;
        session.IsCurrentSession.Should().BeTrue();
        session.ClientType.Should().Be(ClientType.Mobile);
        session.DeviceName.Should().Be(TestConstants.MobileDeviceName);
        session.Os.Should().Be(platform.ToString());
        session.Device.Should().Be(SessionDevice.Mobile);
        session.Browser.Should().BeNull();
    }

    [Fact]
    public async Task Login_AfterWebLogin_ShouldListBothSessions()
    {
        await factory.CreateAdminWebClientAsync();

        var result = await (await LoginAsync()).ToEndpointResponse<LoginMobileResponse>();

        result.Data!.ActiveSessions.Should().HaveCount(2);
        result.Data.ActiveSessions.Should().ContainSingle(s => s.ClientType == ClientType.Web && !s.IsCurrentSession);
        result.Data.ActiveSessions.Should().ContainSingle(s => s.ClientType == ClientType.Mobile && s.IsCurrentSession);
    }

    [Fact]
    public async Task Login_WithValidCredentials_ShouldAuthenticateFollowingRequestsWithBearerToken()
    {
        var result = await (await LoginAsync()).ToEndpointResponse<LoginMobileResponse>();

        using var request = new HttpRequestMessage(HttpMethod.Post, "/auth/logout");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", result.Data!.AccessToken);

        var response = await _client.SendAsync(request, TestContext.Current.CancellationToken);

        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task Login_WithDeviceNameSurroundedByWhitespace_ShouldStoreTrimmedName()
    {
        await LoginAsync(deviceName: "  Pixel 8  ");

        var user = await factory.GetUserAsync(TestConstants.AdminEmail);
        (await factory.GetRefreshTokensAsync(user.Id)).Single().DeviceName.Should().Be("Pixel 8");
    }

    [Fact]
    public async Task Login_WithDeviceNameAtMaxLength_ShouldSucceed()
    {
        var deviceName = new string('a', RefreshTokenConstants.MaxDeviceNameLength);

        var response = await LoginAsync(deviceName: deviceName);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var user = await factory.GetUserAsync(TestConstants.AdminEmail);
        (await factory.GetRefreshTokensAsync(user.Id)).Single().DeviceName.Should().Be(deviceName);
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
    public async Task Login_WithUnknownEmail_ShouldReturnUnauthorized()
    {
        var result = await (await LoginAsync(email: "unknown@test.com")).ToEndpointResponse<LoginMobileResponse>();

        result.Response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        ErrorCode(result).Should().Be("Auth.LoginFailed");
    }

    [Fact]
    public async Task Login_WithWrongPassword_ShouldReturnUnauthorizedWithoutCreatingSession()
    {
        var result = await (await LoginAsync(password: "WrongPassword123")).ToEndpointResponse<LoginMobileResponse>();

        result.Response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        ErrorCode(result).Should().Be("Auth.LoginFailed");

        var user = await factory.GetUserAsync(TestConstants.AdminEmail);
        user.LastLogin.Should().BeNull();
        user.AccessFailedCount.Should().Be(1);
        (await factory.GetRefreshTokensAsync(user.Id)).Should().BeEmpty();
    }

    [Fact]
    public async Task Login_UnknownEmailAndWrongPassword_ShouldReturnIdenticalProblems()
    {
        var unknownEmail = await (await LoginAsync(email: "unknown@test.com")).ToEndpointResponse<LoginMobileResponse>();
        var wrongPassword = await (await LoginAsync(password: "WrongPassword123")).ToEndpointResponse<LoginMobileResponse>();

        unknownEmail.Response.StatusCode.Should().Be(wrongPassword.Response.StatusCode);
        unknownEmail.ProblemDetails!.Detail.Should().Be(wrongPassword.ProblemDetails!.Detail);
        ErrorCode(unknownEmail).Should().Be(ErrorCode(wrongPassword));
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

        var result = await (await LoginAsync(password: "WrongPassword123")).ToEndpointResponse<LoginMobileResponse>();

        result.Response.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
        ErrorCode(result).Should().Be("Auth.AccountLocked");
    }

    [Fact]
    public async Task Login_WhenLockedOut_ShouldRejectCorrectPasswordWithoutTokens()
    {
        for (var i = 0; i < factory.GetMaxFailedAccessAttempts(); i++)
            await LoginAsync(password: "WrongPassword123");

        var result = await (await LoginAsync()).ToEndpointResponse<LoginMobileResponse>();

        result.Response.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
        ErrorCode(result).Should().Be("Auth.AccountLocked");
        result.Data.Should().BeNull();

        var user = await factory.GetUserAsync(TestConstants.AdminEmail);
        (await factory.GetRefreshTokensAsync(user.Id)).Should().BeEmpty();
    }

    [Fact]
    public async Task Login_LockedOutOnWeb_ShouldAlsoBeLockedOutOnMobile()
    {
        using var webClient = factory.CreateHttpsClient();

        for (var i = 0; i < factory.GetMaxFailedAccessAttempts(); i++)
            await webClient.PostAsJsonAsync("/auth/login",
                new { email = TestConstants.AdminEmail, password = "WrongPassword123" },
                HttpResponseExtensions.JsonOptions,
                TestContext.Current.CancellationToken);

        var response = await LoginAsync();

        response.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
    }

    #endregion

    #region Access token

    [Fact]
    public async Task Login_WithValidCredentials_AccessTokenShouldCarryUserSessionAndRoleClaims()
    {
        var issuedAt = factory.Time.GetUtcNow();

        var result = await (await LoginAsync()).ToEndpointResponse<LoginMobileResponse>();

        var user = await factory.GetUserAsync(TestConstants.AdminEmail);
        result.Data!.AccessToken
            .ShouldBeAccessTokenFor(user, result.Data.ActiveSessions.CurrentSessionId(), issuedAt, UserRoles.Admin);
    }

    [Fact]
    public async Task Login_AsClient_AccessTokenShouldCarryOnlyClientRole()
    {
        var clientUser = await factory.CreateClientUserAsync();
        var issuedAt = factory.Time.GetUtcNow();

        var result = await (await LoginAsync(TestConstants.ClientEmail, TestConstants.ClientPassword))
            .ToEndpointResponse<LoginMobileResponse>();

        result.Data!.Roles.Should().Equal(UserRoles.Client);
        result.Data.AccessToken
            .ShouldBeAccessTokenFor(clientUser, result.Data.ActiveSessions.CurrentSessionId(), issuedAt, UserRoles.Client);
    }

    [Fact]
    public async Task Login_WithValidCredentials_AccessTokenExpiryShouldMatchResponse()
    {
        var result = await (await LoginAsync()).ToEndpointResponse<LoginMobileResponse>();

        new JsonWebToken(result.Data!.AccessToken).ValidTo.Should().Be(result.Data.AccessTokenExpiresAt.UtcDateTime);
    }

    #endregion

    #region Time

    private async Task<HttpStatusCode> LogoutWithBearerAsync(string accessToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/auth/logout");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);

        return (await _client.SendAsync(request, TestContext.Current.CancellationToken)).StatusCode;
    }

    [Fact]
    public async Task Login_AccessToken_ShouldWorkUntilOneTickBeforeExpiry()
    {
        var result = await (await LoginAsync()).ToEndpointResponse<LoginMobileResponse>();

        factory.Time.SetUtcNow(result.Data!.AccessTokenExpiresAt - TimeSpan.FromTicks(1));

        (await LogoutWithBearerAsync(result.Data.AccessToken)).Should().Be(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task Login_AccessToken_ShouldBeRejectedExactlyAtExpiry()
    {
        var result = await (await LoginAsync()).ToEndpointResponse<LoginMobileResponse>();

        factory.Time.SetUtcNow(result.Data!.AccessTokenExpiresAt);

        (await LogoutWithBearerAsync(result.Data.AccessToken)).Should().Be(HttpStatusCode.Unauthorized);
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

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Login_WithBlankDeviceName_ShouldReturnValidationProblem(string deviceName)
    {
        var response = await LoginAsync(deviceName: deviceName);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.ReadValidationProblemAsync()).Errors.Should().ContainKey("DeviceName");
    }

    [Fact]
    public async Task Login_WithDeviceNameOneOverMaxLength_ShouldReturnValidationProblem()
    {
        var response = await LoginAsync(deviceName: new string('a', RefreshTokenConstants.MaxDeviceNameLength + 1));

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.ReadValidationProblemAsync()).Errors.Should().ContainKey("DeviceName");
    }

    [Fact]
    public async Task Login_WithUndefinedNumericPlatform_ShouldReturnValidationProblem()
    {
        var response = await LoginAsync(platform: 999);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.ReadValidationProblemAsync()).Errors.Should().ContainKey("Platform");
    }

    [Fact]
    public async Task Login_WithInvalidInput_ShouldNotCountAsFailedAttempt()
    {
        await LoginAsync(password: "WrongPassword123", deviceName: "");

        (await factory.GetUserAsync(TestConstants.AdminEmail)).AccessFailedCount.Should().Be(0);
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("{\"email\":\"admin@test.com\",\"password\":\"AdminPassword123\",\"deviceName\":\"Pixel\"}")]
    [InlineData("{\"email\":\"admin@test.com\",\"password\":\"AdminPassword123\",\"deviceName\":\"Pixel\",\"platform\":\"Windows\"}")]
    [InlineData("{\"email\":\"admin@test.com\",\"password\":\"AdminPassword123\",\"deviceName\":null,\"platform\":\"Android\"}")]
    [InlineData("not json")]
    public async Task Login_WithMalformedOrIncompleteBody_ShouldReturnBadRequest(string json)
    {
        var response = await PostRawAsync(json);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    #endregion
}
