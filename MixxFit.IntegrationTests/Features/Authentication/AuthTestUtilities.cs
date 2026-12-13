using System.Net.Http.Json;
using AwesomeAssertions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using MixxFit.Api.Common.Results;
using MixxFit.Api.Domain.Entities.RefreshTokens;
using MixxFit.Api.Domain.Entities.Users;
using MixxFit.Api.Features.Authentication.Common;
using MixxFit.Api.Infrastructure.Persistence;
using MixxFit.Api.Infrastructure.Security;
using MixxFit.IntegrationTests.Common;

namespace MixxFit.IntegrationTests.Features.Authentication;

public static class AuthTestUtilities
{
    public const string DesktopChromeUserAgent =
        "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/126.0.0.0 Safari/537.36";

    public static async Task<User> GetUserAsync(this IntegrationTestFactory factory, string email)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        return await context.Users
            .AsNoTracking()
            .SingleAsync(u => u.NormalizedEmail == email.ToUpperInvariant());
    }

    /// <summary>Creates a second user (role Client) for tests that must not touch other users' data.</summary>
    public static async Task<User> CreateClientUserAsync(this IntegrationTestFactory factory)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<User>>();

        var user = User.CreateClient(TestConstants.ClientFirstName, TestConstants.ClientLastName, TestConstants.ClientEmail) switch
        {
            User created => created,
            Error error => throw new InvalidOperationException($"Invalid test client: {error.Code}")
        };

        EnsureSucceeded(await userManager.CreateAsync(user, TestConstants.ClientPassword));
        EnsureSucceeded(await userManager.AddToRoleAsync(user, UserRoles.Client));

        return user;
    }

    public static async Task<List<RefreshToken>> GetSessionTokensAsync(this IntegrationTestFactory factory, Guid sessionId)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        return await context.RefreshTokens
            .AsNoTracking()
            .Where(rt => rt.SessionId == sessionId)
            .ToListAsync();
    }

    public static Guid CurrentSessionId(this IReadOnlyList<ActiveSessionItem> sessions)
        => sessions.Single(s => s.IsCurrentSession).SessionId;

    public static RefreshTokenOptions GetRefreshTokenOptions(this IntegrationTestFactory factory)
        => factory.Services.GetRequiredService<IOptions<RefreshTokenOptions>>().Value;

    /// <summary>Client without a cookie container, for sending a chosen (e.g. old) refresh token cookie by hand.</summary>
    public static HttpClient CreateClientWithoutCookies(this IntegrationTestFactory factory)
        => factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            HandleCookies = false
        });

    public static string ReadCookieValue(this HttpResponseMessage response, string cookieName)
        => Uri.UnescapeDataString(response.GetCookie(cookieName)!.Value.Value!);

    public static Guid ReadSessionId(string accessToken)
        => Guid.Parse(new JsonWebToken(accessToken).GetClaim(JwtRegisteredClaimNames.Sid).Value);

    public static string ErrorCode(this ProblemDetails? problem)
        => problem!.Extensions["errorCode"]!.ToString()!;

    /// <summary>Asserts the claims and times of an access token issued at <paramref name="issuedAt"/>.</summary>
    public static void ShouldBeAccessTokenFor(
        this string accessToken, User user, Guid sessionId, DateTimeOffset issuedAt, params string[] roles)
    {
        var jwt = new JsonWebToken(accessToken);

        jwt.Subject.Should().Be(user.Id);
        jwt.GetClaim(JwtRegisteredClaimNames.Email).Value.Should().Be(user.Email);
        jwt.GetClaim(JwtRegisteredClaimNames.Sid).Value.Should().Be(sessionId.ToString());
        Guid.TryParse(jwt.Id, out _).Should().BeTrue("jti must be a GUID");
        jwt.Claims.Where(c => c.Type == "role").Select(c => c.Value).Should().BeEquivalentTo(roles);

        jwt.Issuer.Should().Be("test");
        jwt.Audiences.Should().Equal("test");
        jwt.IssuedAt.Should().Be(issuedAt.UtcDateTime);
        jwt.ValidFrom.Should().Be(issuedAt.UtcDateTime);
        jwt.ValidTo.Should().Be(issuedAt.UtcDateTime.AddMinutes(15));
    }

    /// <summary>Asserts that the response deletes all three auth cookies with the paths they were set with.</summary>
    public static void ShouldRemoveAuthCookies(this HttpResponseMessage response)
    {
        foreach (var (name, path) in new[]
                 {
                     (AuthCookies.AccessToken, "/"),
                     (AuthCookies.RefreshToken, AuthCookies.RefreshTokenPath),
                     (AuthCookies.Session, "/")
                 })
        {
            var cookie = response.GetCookie(name);
            cookie.Should().NotBeNull($"cookie '{name}' should be deleted");
            cookie!.Value.Value.Should().BeEmpty();
            cookie.Expires.Should().BeBefore(DateTimeOffset.UnixEpoch.AddDays(1));
            cookie.Path.Value.Should().Be(path);
        }
    }

    private static void EnsureSucceeded(IdentityResult result)
    {
        if (!result.Succeeded)
            throw new InvalidOperationException(string.Join(", ", result.Errors.Select(e => e.Description)));
    }

    public static async Task<List<RefreshToken>> GetRefreshTokensAsync(this IntegrationTestFactory factory, string userId)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        return await context.RefreshTokens
            .AsNoTracking()
            .Where(rt => rt.UserId == userId)
            .ToListAsync();
    }

    public static int GetMaxFailedAccessAttempts(this IntegrationTestFactory factory)
        => factory.Services.GetRequiredService<IOptions<IdentityOptions>>().Value.Lockout.MaxFailedAccessAttempts;

    public static async Task<HttpValidationProblemDetails> ReadValidationProblemAsync(this HttpResponseMessage response)
        => (await response.Content.ReadFromJsonAsync<HttpValidationProblemDetails>(HttpResponseExtensions.JsonOptions))!;
}
