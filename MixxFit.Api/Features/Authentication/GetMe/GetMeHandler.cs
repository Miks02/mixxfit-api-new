using Microsoft.EntityFrameworkCore;
using MixxFit.Api.Common.Interfaces;
using MixxFit.Api.Common.Results;
using MixxFit.Api.Domain.Entities.Users;
using MixxFit.Api.Features.Authentication.Common;
using MixxFit.Api.Infrastructure.Persistence;
using UAParser;

namespace MixxFit.Api.Features.Authentication.GetMe;

public class GetMeHandler(
    AppDbContext context,
    IUserProvider userProvider,
    TimeProvider timeProvider,
    Parser uaParser) : IHandler<GetMeRequest, GetMeResponse>
{
    public async Task<Result<GetMeResponse>> HandleAsync(GetMeRequest request, CancellationToken ct = default)
    {
        var userId = userProvider.GetUserId();

        var user = await context.Users
            .AsNoTracking()
            .Where(u => u.Id == userId)
            .Select(u => new { u.FirstName, u.LastName, u.Email })
            .FirstOrDefaultAsync(ct);

        if (user is null)
            return UserError.NotFound();

        var utcNow = timeProvider.GetUtcNow().UtcDateTime;
        var activeSessions = await context.GetActiveSessionsAsync(uaParser, userId, userProvider.GetSessionId(), utcNow, ct);

        return new GetMeResponse
        {
            FirstName = user.FirstName,
            LastName = user.LastName,
            Email = user.Email!,
            Roles = userProvider.GetUserRoles(),
            ActiveSessions = activeSessions
        };
    }
}
