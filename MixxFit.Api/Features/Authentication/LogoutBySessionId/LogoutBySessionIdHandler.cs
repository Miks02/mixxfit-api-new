using MixxFit.Api.Common.Interfaces;
using MixxFit.Api.Common.Results;

namespace MixxFit.Api.Features.Authentication.LogoutBySessionId;

public class LogoutBySessionIdHandler(
    ITokenService tokenService,
    IUserProvider userProvider,
    ICookieProvider cookieProvider) : IHandler<LogoutBySessionIdRequest, Updated>
{
    public async Task<Result<Updated>> HandleAsync(LogoutBySessionIdRequest request, CancellationToken ct = default)
    {
        await tokenService.RevokeSessionAsync(userProvider.GetUserId(), request.SessionId, ct);

        if (request.SessionId == userProvider.GetSessionId())
            cookieProvider.RemoveAuthCookies();

        return new Updated();
    }
}
