using System.Net;
using System.Security.Claims;
using AwesomeAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.IdentityModel.JsonWebTokens;
using MixxFit.Api.Infrastructure.Security;

namespace MixxFit.UnitTests.Infrastructure.Security;

public class UserProviderTests
{
    private const string UserId = "user-1";
    private static readonly Guid SessionId = Guid.Parse("3f2b8c1e-7d4a-4e9b-9c61-2a5d8e0f1b7c");

    private static UserProvider Create(Action<DefaultHttpContext>? configure = null)
    {
        var context = new DefaultHttpContext();
        configure?.Invoke(context);
        return new UserProvider(new HttpContextAccessor { HttpContext = context });
    }

    private static UserProvider CreateWithClaims(params Claim[] claims)
        => Create(c => c.User = new ClaimsPrincipal(new ClaimsIdentity(claims, "Test")));

    #region GetUserId

    [Fact]
    public void GetUserId_WithNameIdentifierClaim_ShouldReturnIt()
    {
        var provider = CreateWithClaims(new Claim(ClaimTypes.NameIdentifier, UserId));

        provider.GetUserId().Should().Be(UserId);
    }

    [Fact]
    public void GetUserId_WithoutNameIdentifierClaim_ShouldThrowUnauthorized()
    {
        var provider = CreateWithClaims(new Claim(JwtRegisteredClaimNames.Sid, SessionId.ToString()));

        var act = () => provider.GetUserId();

        act.Should().Throw<UnauthorizedAccessException>();
    }

    [Fact]
    public void GetUserId_ForAnonymousUser_ShouldThrowUnauthorized()
    {
        var act = () => Create().GetUserId();

        act.Should().Throw<UnauthorizedAccessException>();
    }

    #endregion

    #region GetSessionId

    [Fact]
    public void GetSessionId_WithValidSidClaim_ShouldReturnGuid()
    {
        var provider = CreateWithClaims(new Claim(JwtRegisteredClaimNames.Sid, SessionId.ToString()));

        provider.GetSessionId().Should().Be(SessionId);
    }

    [Fact]
    public void GetSessionId_WithoutSidClaim_ShouldThrowUnauthorized()
    {
        var provider = CreateWithClaims(new Claim(ClaimTypes.NameIdentifier, UserId));

        var act = () => provider.GetSessionId();

        act.Should().Throw<UnauthorizedAccessException>();
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("not-a-guid")]
    [InlineData("3f2b8c1e-7d4a-4e9b-9c61")]
    public void GetSessionId_WithMalformedSidClaim_ShouldThrowUnauthorized(string sid)
    {
        var provider = CreateWithClaims(new Claim(JwtRegisteredClaimNames.Sid, sid));

        var act = () => provider.GetSessionId();

        act.Should().Throw<UnauthorizedAccessException>();
    }

    #endregion

    #region GetUserRoles

    [Fact]
    public void GetUserRoles_WithSeveralRoleClaims_ShouldReturnAllInOrder()
    {
        var provider = CreateWithClaims(
            new Claim(ClaimTypes.Role, "Admin"),
            new Claim(ClaimTypes.Role, "Coach"));

        provider.GetUserRoles().Should().Equal("Admin", "Coach");
    }

    [Fact]
    public void GetUserRoles_WithoutRoleClaims_ShouldReturnEmpty()
    {
        var provider = CreateWithClaims(new Claim(ClaimTypes.NameIdentifier, UserId));

        provider.GetUserRoles().Should().BeEmpty();
    }

    [Fact]
    public void GetUserRoles_ForAnonymousUser_ShouldReturnEmpty()
    {
        Create().GetUserRoles().Should().BeEmpty();
    }

    #endregion

    #region GetUserAgent

    [Fact]
    public void GetUserAgent_WithHeader_ShouldReturnIt()
    {
        const string userAgent = "Mozilla/5.0 (X11; Linux x86_64)";
        var provider = Create(c => c.Request.Headers.UserAgent = userAgent);

        provider.GetUserAgent().Should().Be(userAgent);
    }

    [Fact]
    public void GetUserAgent_WithoutHeader_ShouldReturnUnknown()
    {
        Create().GetUserAgent().Should().Be("Unknown");
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void GetUserAgent_WithBlankHeader_ShouldReturnUnknown(string userAgent)
    {
        var provider = Create(c => c.Request.Headers.UserAgent = userAgent);

        provider.GetUserAgent().Should().Be("Unknown");
    }

    #endregion

    #region GetUserIpAddress

    [Theory]
    [InlineData("203.0.113.7", "203.0.113.7")]
    [InlineData("2001:db8::1", "2001:db8::1")]
    [InlineData("::ffff:203.0.113.7", "203.0.113.7")]
    [InlineData("127.0.0.1", "127.0.0.1")]
    public void GetUserIpAddress_WithRemoteIp_ShouldReturnNormalizedAddress(string remoteIp, string expected)
    {
        var provider = Create(c => c.Connection.RemoteIpAddress = IPAddress.Parse(remoteIp));

        provider.GetUserIpAddress().Should().Be(expected);
    }

    [Fact]
    public void GetUserIpAddress_WithoutRemoteIp_ShouldReturnUnknown()
    {
        Create().GetUserIpAddress().Should().Be("Unknown");
    }

    #endregion

    #region Without HTTP context

    public static TheoryData<string> Methods =>
        [nameof(UserProvider.GetUserId), nameof(UserProvider.GetSessionId), nameof(UserProvider.GetUserRoles),
         nameof(UserProvider.GetUserAgent), nameof(UserProvider.GetUserIpAddress)];

    [Theory]
    [MemberData(nameof(Methods))]
    public void AnyMethod_WithoutHttpContext_ShouldThrowInvalidOperation(string method)
    {
        var provider = new UserProvider(new HttpContextAccessor());

        Action act = method switch
        {
            nameof(UserProvider.GetUserId) => () => provider.GetUserId(),
            nameof(UserProvider.GetSessionId) => () => provider.GetSessionId(),
            nameof(UserProvider.GetUserRoles) => () => provider.GetUserRoles(),
            nameof(UserProvider.GetUserAgent) => () => provider.GetUserAgent(),
            nameof(UserProvider.GetUserIpAddress) => () => provider.GetUserIpAddress(),
            _ => throw new ArgumentOutOfRangeException(nameof(method), method, null)
        };

        act.Should().Throw<InvalidOperationException>();
    }

    #endregion
}
