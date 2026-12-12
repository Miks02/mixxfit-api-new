using System.Security.Claims;
using Microsoft.IdentityModel.JsonWebTokens;
using MixxFit.Api.Common.Interfaces;

namespace MixxFit.Api.Infrastructure.Security;

public class UserProvider(IHttpContextAccessor http) : IUserProvider
{
    private HttpContext Context
        => http.HttpContext ?? throw new InvalidOperationException("No active HTTP context.");

    public string GetUserId()
        => Context.User.FindFirstValue(ClaimTypes.NameIdentifier)
           ?? throw new UnauthorizedAccessException("User is not authenticated.");

    public Guid GetSessionId()
        => Guid.TryParse(Context.User.FindFirstValue(JwtRegisteredClaimNames.Sid), out var sessionId)
            ? sessionId
            : throw new UnauthorizedAccessException("User is not authenticated.");

    public IReadOnlyList<string> GetUserRoles()
        => Context.User.FindAll(ClaimTypes.Role).Select(c => c.Value).ToList();

    public string GetUserAgent()
    {
        var userAgent = Context.Request.Headers.UserAgent.ToString();
        return string.IsNullOrWhiteSpace(userAgent) ? "Unknown" : userAgent;
    }

    public string GetUserIpAddress()
    {
        var ip = Context.Connection.RemoteIpAddress;
        if (ip is null)
            return "Unknown";

        return ip.IsIPv4MappedToIPv6 ? ip.MapToIPv4().ToString() : ip.ToString();
    }
}
