using System.Net;
using System.Net.Http.Json;
using System.Text;
using AwesomeAssertions;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Net.Http.Headers;
using MixxFit.Api.Domain.Entities.RefreshTokens;
using MixxFit.Api.Domain.Entities.Users;
using MixxFit.Api.Features.Authentication.RegisterWeb;
using MixxFit.Api.Infrastructure.Persistence;
using MixxFit.Api.Infrastructure.Security;
using MixxFit.IntegrationTests.Common;

namespace MixxFit.IntegrationTests.Features.Authentication;

public class RegisterWebTests(IntegrationTestFactory factory) : IClassFixture<IntegrationTestFactory>, IAsyncLifetime
{
    private const string Url = "/auth/register";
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
        string? confirmPassword = null)
        => _client.PostAsJsonAsync(Url,
            new { firstName, lastName, email, password, confirmPassword = confirmPassword ?? password },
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
        response.Headers.Contains(HeaderNames.SetCookie).Should().BeFalse();
        (await CountUsersAsync()).Should().Be(1, "only the seeded admin may exist");
    }

    #region Success

    [Fact]
    public async Task Register_WithValidData_ShouldReturnCreatedWithUserData()
    {
        var response = await RegisterAsync();
        var result = await response.ToEndpointResponse<RegisterWebResponse>();

        result.Response.StatusCode.Should().Be(HttpStatusCode.Created);
        response.Headers.Location!.OriginalString.Should().Be("/users/me");
        result.Data!.FirstName.Should().Be(FirstName);
        result.Data.LastName.Should().Be(LastName);
        result.Data.Email.Should().Be(Email);
        result.Data.Roles.Should().Equal(UserRoles.Client);
        result.Data.ActiveSessions.Should().ContainSingle().Which.IsCurrentSession.Should().BeTrue();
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
    public async Task Register_WithValidData_ShouldSignInWithWebSessionAndCookies()
    {
        var issuedAt = factory.Time.GetUtcNow();

        var response = await RegisterAsync();
        var result = await response.ToEndpointResponse<RegisterWebResponse>();

        var user = await factory.GetUserAsync(Email);
        var token = (await factory.GetRefreshTokensAsync(user.Id)).Should().ContainSingle().Subject;
        token.ClientType.Should().Be(ClientType.Web);
        token.TokenHash.Should().Be(RefreshToken.HashToken(response.ReadCookieValue(AuthCookies.RefreshToken)));

        response.GetCookie(AuthCookies.Session).Should().NotBeNull();
        response.ReadCookieValue(AuthCookies.AccessToken)
            .ShouldBeAccessTokenFor(user, result.Data!.ActiveSessions.CurrentSessionId(), issuedAt, UserRoles.Client);
    }

    [Fact]
    public async Task Register_WithValidData_ShouldNotReturnTokensInBody()
    {
        var body = await (await RegisterAsync()).Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

        body.Should().NotContainEquivalentOf("accessToken");
        body.Should().NotContainEquivalentOf("refreshToken");
    }

    [Fact]
    public async Task Register_ThenAuthenticatedRequest_ShouldSucceedWithIssuedCookies()
    {
        await RegisterAsync();

        var response = await _client.PostAsync("/auth/logout", null, TestContext.Current.CancellationToken);

        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task Register_ThenLogin_ShouldSucceedWithChosenPassword()
    {
        await RegisterAsync();

        var (_, login) = await factory.CreateWebClientAsync(Email, Password);

        login.Roles.Should().Equal(UserRoles.Client);
    }

    [Fact]
    public async Task Register_WithSurroundingWhitespace_ShouldStoreTrimmedNamesAndEmail()
    {
        var result = await (await RegisterAsync("  Ana  ", "  Anic  ", $"  {Email}  "))
            .ToEndpointResponse<RegisterWebResponse>();

        result.Response.StatusCode.Should().Be(HttpStatusCode.Created);
        var user = await factory.GetUserAsync(Email);
        user.FirstName.Should().Be(FirstName);
        user.LastName.Should().Be(LastName);
        user.Email.Should().Be(Email);
    }

    [Fact]
    public async Task Register_WithNamesAtMaxLength_ShouldSucceed()
    {
        var name = new string('a', UserConstants.MaxNameLength);

        var response = await RegisterAsync(name, name);

        response.StatusCode.Should().Be(HttpStatusCode.Created);
    }

    [Fact]
    public async Task Register_WithNameAtMaxLengthPlusSurroundingSpaces_ShouldSucceed()
    {
        var name = $"  {new string('a', UserConstants.MaxNameLength)}  ";

        var response = await RegisterAsync(firstName: name);

        response.StatusCode.Should().Be(HttpStatusCode.Created);
    }

    [Theory]
    [InlineData(UserConstants.MinPasswordLength)]
    [InlineData(UserConstants.MaxPasswordLength)]
    public async Task Register_WithPasswordAtLengthLimit_ShouldSucceed(int length)
    {
        var response = await RegisterAsync(password: new string('p', length));

        response.StatusCode.Should().Be(HttpStatusCode.Created);
    }

    #endregion

    #region Duplicate email

    [Theory]
    [InlineData(TestConstants.AdminEmail)]
    [InlineData("ADMIN@TEST.COM")]
    [InlineData("  admin@test.com  ")]
    public async Task Register_WithEmailOfExistingUser_ShouldReturnEmailAlreadyInUse(string email)
    {
        var response = await RegisterAsync(email: email);
        var result = await response.ToEndpointResponse();

        result.Response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        result.ProblemDetails.ErrorCode().Should().Be("Auth.EmailAlreadyInUse");
        response.Headers.Contains(HeaderNames.SetCookie).Should().BeFalse();
        (await CountUsersAsync()).Should().Be(1);
    }

    [Fact]
    public async Task Register_SameEmailTwice_ShouldKeepFirstAccountUntouched()
    {
        await RegisterAsync();
        var firstId = (await factory.GetUserAsync(Email)).Id;

        var second = await RegisterAsync(firstName: "Other", password: "OtherPassword1");

        second.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var user = await factory.GetUserAsync(Email);
        user.Id.Should().Be(firstId);
        user.FirstName.Should().Be(FirstName);
    }

    [Fact]
    public async Task Register_ParallelWithSameEmail_ShouldCreateExactlyOneAccount()
    {
        using var otherClient = factory.CreateHttpsClient();

        var responses = await Task.WhenAll(
            RegisterAsync(),
            otherClient.PostAsJsonAsync(Url,
                new { firstName = FirstName, lastName = LastName, email = Email, password = Password, confirmPassword = Password },
                HttpResponseExtensions.JsonOptions, TestContext.Current.CancellationToken));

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

    [Fact]
    public async Task Register_WithLastNameOneOverMaxLength_ShouldReturnValidationProblem()
        => await AssertBadRequestWithoutSideEffectsAsync(
            await RegisterAsync(lastName: new string('a', UserConstants.MaxNameLength + 1)), "LastName");

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("not-an-email")]
    [InlineData("@test.com")]
    [InlineData("user@")]
    public async Task Register_WithInvalidEmail_ShouldReturnValidationProblem(string email)
        => await AssertBadRequestWithoutSideEffectsAsync(await RegisterAsync(email: email), "Email");

    [Fact]
    public async Task Register_WithEmailOneOverMaxLength_ShouldReturnValidationProblem()
    {
        var email = new string('a', UserConstants.MaxEmailLength - "@test.com".Length + 1) + "@test.com";

        await AssertBadRequestWithoutSideEffectsAsync(await RegisterAsync(email: email), "Email");
    }

    [Fact]
    public async Task Register_WithEmailThatOnlyTheDomainRejects_ShouldReturnDomainError()
    {
        // FluentValidation only checks for an '@' in the middle; the domain parses the full address.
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
    [InlineData("   ")]
    public async Task Register_WithBlankPassword_ShouldReturnValidationProblem(string password)
        => await AssertBadRequestWithoutSideEffectsAsync(await RegisterAsync(password: password), "Password");

    [Theory]
    [InlineData("")]
    [InlineData("DifferentPassword1")]
    [InlineData("newuserpassword1")]
    [InlineData("NewUserPassword1 ")]
    public async Task Register_WithNonMatchingConfirmPassword_ShouldReturnValidationProblem(string confirmPassword)
        => await AssertBadRequestWithoutSideEffectsAsync(
            await RegisterAsync(confirmPassword: confirmPassword), "ConfirmPassword");

    [Theory]
    [InlineData("{}")]
    [InlineData("{\"firstName\":\"Ana\",\"lastName\":\"Anic\",\"email\":\"new.user@test.com\",\"password\":\"NewUserPassword1\"}")]
    [InlineData("{\"firstName\":null,\"lastName\":\"Anic\",\"email\":\"new.user@test.com\",\"password\":\"NewUserPassword1\",\"confirmPassword\":\"NewUserPassword1\"}")]
    [InlineData("{\"firstName\":\"Ana\",\"lastName\":null,\"email\":\"new.user@test.com\",\"password\":\"NewUserPassword1\",\"confirmPassword\":\"NewUserPassword1\"}")]
    [InlineData("{\"firstName\":\"Ana\",\"lastName\":\"Anic\",\"email\":null,\"password\":\"NewUserPassword1\",\"confirmPassword\":\"NewUserPassword1\"}")]
    [InlineData("{\"firstName\":\"Ana\",\"lastName\":\"Anic\",\"email\":\"new.user@test.com\",\"password\":null,\"confirmPassword\":null}")]
    [InlineData("not json")]
    public async Task Register_WithMalformedOrIncompleteBody_ShouldReturnBadRequest(string json)
    {
        var response = await PostRawAsync(json);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await CountUsersAsync()).Should().Be(1);
    }

    #endregion
}
