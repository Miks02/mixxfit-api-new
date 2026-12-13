using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using AwesomeAssertions;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Net.Http.Headers;
using MixxFit.Api.Domain.Entities.RefreshTokens;
using MixxFit.Api.Domain.Entities.Users;
using MixxFit.Api.Features.Authentication.Common;
using MixxFit.Api.Features.Authentication.RegisterMobile;
using MixxFit.Api.Infrastructure.Persistence;
using MixxFit.IntegrationTests.Common;

namespace MixxFit.IntegrationTests.Features.Authentication;

public class RegisterMobileTests(IntegrationTestFactory factory) : IClassFixture<IntegrationTestFactory>, IAsyncLifetime
{
    private const string Url = "/auth/mobile/register";
    private const string Email = "new.user@test.com";
    private const string Password = "NewUserPassword1";
    private const string FirstName = "Ana";
    private const string LastName = "Anic";

    private readonly HttpClient _client = factory.CreateHttpsClient();

    public async ValueTask InitializeAsync() => await factory.ResetDatabaseAsync();

    public ValueTask DisposeAsync()
    {
        _client.Dispose();
        return ValueTask.CompletedTask;
    }

    private Task<HttpResponseMessage> RegisterAsync(
        string firstName = FirstName,
        string lastName = LastName,
        string email = Email,
        string password = Password,
        string? confirmPassword = null,
        string deviceName = TestConstants.MobileDeviceName,
        object? platform = null)
        => _client.PostAsJsonAsync(Url,
            new
            {
                firstName, lastName, email, password,
                confirmPassword = confirmPassword ?? password,
                deviceName,
                platform = platform ?? MobilePlatform.Android
            },
            HttpResponseExtensions.JsonOptions,
            TestContext.Current.CancellationToken);

    private Task<HttpResponseMessage> PostRawAsync(string json)
        => _client.PostAsync(Url, new StringContent(json, Encoding.UTF8, "application/json"),
            TestContext.Current.CancellationToken);

    private async Task<int> CountUsersAsync()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().Users.CountAsync();
    }

    private async Task AssertBadRequestWithoutSideEffectsAsync(HttpResponseMessage response, string expectedKey)
    {
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.ReadValidationProblemAsync()).Errors.Should().ContainKey(expectedKey);
        (await CountUsersAsync()).Should().Be(1, "only the seeded admin may exist");
    }

    #region Success

    [Fact]
    public async Task Register_WithValidData_ShouldReturnCreatedWithUserDataAndTokens()
    {
        var now = factory.Time.GetUtcNow();

        var response = await RegisterAsync();
        var result = await response.ToEndpointResponse<RegisterMobileResponse>();

        result.Response.StatusCode.Should().Be(HttpStatusCode.Created);
        response.Headers.Location!.OriginalString.Should().Be("/users/me");
        result.Data!.FirstName.Should().Be(FirstName);
        result.Data.LastName.Should().Be(LastName);
        result.Data.Email.Should().Be(Email);
        result.Data.Roles.Should().Equal(UserRoles.Client);
        result.Data.AccessToken.Should().NotBeNullOrWhiteSpace();
        result.Data.RefreshToken.Should().NotBeNullOrWhiteSpace();
        result.Data.AccessTokenExpiresAt.Should().Be(now.AddMinutes(15));
        result.Data.RefreshTokenExpiresAt.Should().Be(now + factory.GetRefreshTokenOptions().GetLifetime(ClientType.Mobile));
    }

    [Fact]
    public async Task Register_WithValidData_ShouldNotSetCookies()
    {
        var response = await RegisterAsync();

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        response.Headers.Contains(HeaderNames.SetCookie).Should().BeFalse();
    }

    [Fact]
    public async Task Register_WithValidData_ShouldPersistClientWithProfileRoleAndUnconfirmedEmail()
    {
        await RegisterAsync();

        await using var scope = factory.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<User>>();

        var user = await context.Users.Include(u => u.Client).SingleAsync(u => u.Email == Email,
            TestContext.Current.CancellationToken);

        user.UserName.Should().Be(Email);
        user.EmailConfirmed.Should().BeFalse();
        user.Client.Should().NotBeNull();
        user.LastLogin.Should().Be(factory.Time.GetUtcNow().UtcDateTime);
        (await userManager.GetRolesAsync(user)).Should().Equal(UserRoles.Client);
        (await userManager.CheckPasswordAsync(user, Password)).Should().BeTrue();
        user.PasswordHash.Should().NotContain(Password);
    }

    [Fact]
    public async Task Register_WithValidData_ShouldPersistHashedMobileRefreshTokenWithDevice()
    {
        var result = await (await RegisterAsync(platform: MobilePlatform.Ios)).ToEndpointResponse<RegisterMobileResponse>();

        var user = await factory.GetUserAsync(Email);
        var token = (await factory.GetRefreshTokensAsync(user.Id)).Should().ContainSingle().Subject;

        token.TokenHash.Should().Be(RefreshToken.HashToken(result.Data!.RefreshToken));
        token.ClientType.Should().Be(ClientType.Mobile);
        token.DeviceName.Should().Be(TestConstants.MobileDeviceName);
        token.Platform.Should().Be(MobilePlatform.Ios);
    }

    [Fact]
    public async Task Register_WithValidData_AccessTokenShouldCarryClientClaims()
    {
        var issuedAt = factory.Time.GetUtcNow();

        var result = await (await RegisterAsync()).ToEndpointResponse<RegisterMobileResponse>();

        var user = await factory.GetUserAsync(Email);
        result.Data!.AccessToken
            .ShouldBeAccessTokenFor(user, result.Data.ActiveSessions.CurrentSessionId(), issuedAt, UserRoles.Client);
    }

    [Theory]
    [InlineData(MobilePlatform.Android)]
    [InlineData(MobilePlatform.Ios)]
    public async Task Register_WithValidData_ShouldReturnCurrentMobileSession(MobilePlatform platform)
    {
        var result = await (await RegisterAsync(platform: platform)).ToEndpointResponse<RegisterMobileResponse>();

        var session = result.Data!.ActiveSessions.Should().ContainSingle().Subject;
        session.IsCurrentSession.Should().BeTrue();
        session.ClientType.Should().Be(ClientType.Mobile);
        session.DeviceName.Should().Be(TestConstants.MobileDeviceName);
        session.Os.Should().Be(platform.ToString());
        session.Device.Should().Be(SessionDevice.Mobile);
        session.Browser.Should().BeNull();
    }

    [Fact]
    public async Task Register_ThenBearerRequest_ShouldSucceedWithIssuedAccessToken()
    {
        var result = await (await RegisterAsync()).ToEndpointResponse<RegisterMobileResponse>();

        using var request = new HttpRequestMessage(HttpMethod.Post, "/auth/logout");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", result.Data!.AccessToken);

        (await _client.SendAsync(request, TestContext.Current.CancellationToken))
            .StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task Register_ThenRotate_ShouldSucceedWithIssuedRefreshToken()
    {
        var result = await (await RegisterAsync()).ToEndpointResponse<RegisterMobileResponse>();

        var response = await _client.PostAsJsonAsync("/auth/mobile/rotate-tokens",
            new { refreshToken = result.Data!.RefreshToken }, HttpResponseExtensions.JsonOptions,
            TestContext.Current.CancellationToken);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Register_ThenLogin_ShouldSucceedWithChosenPassword()
    {
        await RegisterAsync();

        var (_, login) = await factory.CreateMobileClientAsync(Email, Password);

        login.Roles.Should().Equal(UserRoles.Client);
    }

    [Fact]
    public async Task Register_WithSurroundingWhitespace_ShouldStoreTrimmedValues()
    {
        var response = await RegisterAsync("  Ana  ", "  Anic  ", $"  {Email}  ", deviceName: "  Pixel 8  ");

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var user = await factory.GetUserAsync(Email);
        user.FirstName.Should().Be(FirstName);
        user.LastName.Should().Be(LastName);
        user.Email.Should().Be(Email);
        (await factory.GetRefreshTokensAsync(user.Id)).Single().DeviceName.Should().Be("Pixel 8");
    }

    [Fact]
    public async Task Register_WithNamesAtMaxLength_ShouldSucceed()
    {
        var name = new string('a', UserConstants.MaxNameLength);

        (await RegisterAsync(name, name)).StatusCode.Should().Be(HttpStatusCode.Created);
    }

    [Theory]
    [InlineData(UserConstants.MinPasswordLength)]
    [InlineData(UserConstants.MaxPasswordLength)]
    public async Task Register_WithPasswordAtLengthLimit_ShouldSucceed(int length)
    {
        (await RegisterAsync(password: new string('p', length))).StatusCode.Should().Be(HttpStatusCode.Created);
    }

    [Fact]
    public async Task Register_WithDeviceNameAtMaxLength_ShouldSucceed()
    {
        var deviceName = new string('d', RefreshTokenConstants.MaxDeviceNameLength);

        (await RegisterAsync(deviceName: deviceName)).StatusCode.Should().Be(HttpStatusCode.Created);
    }

    #endregion

    #region Duplicate email

    [Theory]
    [InlineData(TestConstants.AdminEmail)]
    [InlineData("ADMIN@TEST.COM")]
    [InlineData("  admin@test.com  ")]
    public async Task Register_WithEmailOfExistingUser_ShouldReturnEmailAlreadyInUse(string email)
    {
        var result = await (await RegisterAsync(email: email)).ToEndpointResponse<RegisterMobileResponse>();

        result.Response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        result.ProblemDetails.ErrorCode().Should().Be("Auth.EmailAlreadyInUse");
        result.Data.Should().BeNull();
        (await CountUsersAsync()).Should().Be(1);
    }

    [Fact]
    public async Task Register_WithEmailRegisteredOnWeb_ShouldReturnEmailAlreadyInUse()
    {
        await _client.PostAsJsonAsync("/auth/register",
            new { firstName = FirstName, lastName = LastName, email = Email, password = Password, confirmPassword = Password },
            HttpResponseExtensions.JsonOptions, TestContext.Current.CancellationToken);

        var result = await (await RegisterAsync()).ToEndpointResponse();

        result.Response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        result.ProblemDetails.ErrorCode().Should().Be("Auth.EmailAlreadyInUse");
        (await CountUsersAsync()).Should().Be(2);
    }

    [Fact]
    public async Task Register_ParallelWithSameEmail_ShouldCreateExactlyOneAccount()
    {
        var responses = await Task.WhenAll(RegisterAsync(), RegisterAsync());

        responses.Select(r => r.StatusCode).Should()
            .BeEquivalentTo([HttpStatusCode.Created, HttpStatusCode.BadRequest]);

        var loser = await responses.Single(r => r.StatusCode == HttpStatusCode.BadRequest).ToEndpointResponse();
        loser.ProblemDetails.ErrorCode().Should().Be("Auth.EmailAlreadyInUse");
        (await CountUsersAsync()).Should().Be(2);
    }

    #endregion

    #region Validation

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Register_WithBlankFirstName_ShouldReturnValidationProblem(string firstName)
        => await AssertBadRequestWithoutSideEffectsAsync(await RegisterAsync(firstName: firstName), "FirstName");

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Register_WithBlankLastName_ShouldReturnValidationProblem(string lastName)
        => await AssertBadRequestWithoutSideEffectsAsync(await RegisterAsync(lastName: lastName), "LastName");

    [Fact]
    public async Task Register_WithFirstNameOneOverMaxLength_ShouldReturnValidationProblem()
        => await AssertBadRequestWithoutSideEffectsAsync(
            await RegisterAsync(firstName: new string('a', UserConstants.MaxNameLength + 1)), "FirstName");

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("not-an-email")]
    [InlineData("@test.com")]
    [InlineData("user@")]
    public async Task Register_WithInvalidEmail_ShouldReturnValidationProblem(string email)
        => await AssertBadRequestWithoutSideEffectsAsync(await RegisterAsync(email: email), "Email");

    [Fact]
    public async Task Register_WithEmailThatOnlyTheDomainRejects_ShouldReturnDomainError()
    {
        var result = await (await RegisterAsync(email: "john doe@test.com")).ToEndpointResponse();

        result.Response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        result.ProblemDetails.ErrorCode().Should().Be("User.EmailInvalid");
        (await CountUsersAsync()).Should().Be(1);
    }

    [Fact]
    public async Task Register_WithPasswordOneUnderMinLength_ShouldReturnValidationProblem()
        => await AssertBadRequestWithoutSideEffectsAsync(
            await RegisterAsync(password: new string('p', UserConstants.MinPasswordLength - 1)), "Password");

    [Fact]
    public async Task Register_WithPasswordOneOverMaxLength_ShouldReturnValidationProblem()
        => await AssertBadRequestWithoutSideEffectsAsync(
            await RegisterAsync(password: new string('p', UserConstants.MaxPasswordLength + 1)), "Password");

    [Theory]
    [InlineData("")]
    [InlineData("DifferentPassword1")]
    [InlineData("newuserpassword1")]
    public async Task Register_WithNonMatchingConfirmPassword_ShouldReturnValidationProblem(string confirmPassword)
        => await AssertBadRequestWithoutSideEffectsAsync(
            await RegisterAsync(confirmPassword: confirmPassword), "ConfirmPassword");

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Register_WithBlankDeviceName_ShouldReturnValidationProblem(string deviceName)
        => await AssertBadRequestWithoutSideEffectsAsync(await RegisterAsync(deviceName: deviceName), "DeviceName");

    [Fact]
    public async Task Register_WithDeviceNameOneOverMaxLength_ShouldReturnValidationProblem()
        => await AssertBadRequestWithoutSideEffectsAsync(
            await RegisterAsync(deviceName: new string('d', RefreshTokenConstants.MaxDeviceNameLength + 1)), "DeviceName");

    [Fact]
    public async Task Register_WithUndefinedNumericPlatform_ShouldReturnValidationProblem()
        => await AssertBadRequestWithoutSideEffectsAsync(await RegisterAsync(platform: 999), "Platform");

    [Theory]
    [InlineData("{}")]
    [InlineData("{\"firstName\":\"Ana\",\"lastName\":\"Anic\",\"email\":\"new.user@test.com\",\"password\":\"NewUserPassword1\",\"confirmPassword\":\"NewUserPassword1\",\"deviceName\":\"Pixel\"}")]
    [InlineData("{\"firstName\":\"Ana\",\"lastName\":\"Anic\",\"email\":\"new.user@test.com\",\"password\":\"NewUserPassword1\",\"confirmPassword\":\"NewUserPassword1\",\"deviceName\":\"Pixel\",\"platform\":\"Windows\"}")]
    [InlineData("{\"firstName\":\"Ana\",\"lastName\":\"Anic\",\"email\":\"new.user@test.com\",\"password\":\"NewUserPassword1\",\"confirmPassword\":\"NewUserPassword1\",\"deviceName\":null,\"platform\":\"Android\"}")]
    [InlineData("{\"firstName\":null,\"lastName\":\"Anic\",\"email\":\"new.user@test.com\",\"password\":\"NewUserPassword1\",\"confirmPassword\":\"NewUserPassword1\",\"deviceName\":\"Pixel\",\"platform\":\"Android\"}")]
    [InlineData("not json")]
    public async Task Register_WithMalformedOrIncompleteBody_ShouldReturnBadRequest(string json)
    {
        var response = await PostRawAsync(json);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await CountUsersAsync()).Should().Be(1);
    }

    #endregion
}
