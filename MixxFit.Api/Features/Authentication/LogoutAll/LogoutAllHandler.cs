using MixxFit.Api.Common.Interfaces;
using MixxFit.Api.Common.Results;

namespace MixxFit.Api.Features.Authentication.LogoutAll;

public class LogoutAllHandler(
    ITokenService tokenService,
    IUserProvider userProvider,
    ICookieProvider cookieProvider) : IHandler<LogoutAllRequest, Updated>
{
    public async Task<Result<Updated>> HandleAsync(LogoutAllRequest request, CancellationToken ct = default)
    {
        await tokenService.RevokeAllUserTokensAsync(userProvider.GetUserId(), ct);

        cookieProvider.RemoveAuthCookies();

        return new Updated();
    }
}
