using MixxFit.Api.Common.Interfaces;
using MixxFit.Api.Common.Results;

namespace MixxFit.Api.Features.Authentication.Logout;

public class LogoutHandler(
    ITokenService tokenService,
    IUserProvider userProvider,
    ICookieProvider cookieProvider) : IHandler<LogoutRequest, Updated>
{
    public async Task<Result<Updated>> HandleAsync(LogoutRequest request, CancellationToken ct = default)
    {
        await tokenService.RevokeSessionAsync(userProvider.GetUserId(), userProvider.GetSessionId(), ct);

        cookieProvider.RemoveAuthCookies();

        return new Updated();
    }
}
