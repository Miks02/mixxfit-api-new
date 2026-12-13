using Microsoft.EntityFrameworkCore;
using MixxFit.Api.Domain.Entities.RefreshTokens;
using MixxFit.Api.Infrastructure.Persistence;
using UAParser;

namespace MixxFit.Api.Features.Authentication.Common;

public static class ActiveSessionsQuery
{
    public static async Task<IReadOnlyList<ActiveSessionItem>> GetActiveSessionsAsync(
        this AppDbContext context,
        Parser uaParser,
        string userId,
        Guid currentSessionId,
        DateTime utcNow,
        CancellationToken ct = default)
    {
        var sessions = await context.RefreshTokens
            .AsNoTracking()
            .Where(rt => rt.UserId == userId && rt.RevokedAt == null && rt.ExpiresAt > utcNow)
            .Select(rt => new
            {
                rt.SessionId,
                rt.ClientType,
                rt.UserAgent,
                rt.DeviceName,
                rt.Platform,
                ActiveSince = context.RefreshTokens
                    .Where(s => s.UserId == userId && s.SessionId == rt.SessionId)
                    .Min(s => s.CreatedAt)
            })
            .OrderByDescending(s => s.ActiveSince)
            .ToListAsync(ct);

        return sessions
            .Select(s =>
            {
                var client = uaParser.Parse(s.UserAgent);
                var isMobile = s.ClientType == ClientType.Mobile;

                return new ActiveSessionItem
                {
                    SessionId = s.SessionId,
                    ClientType = s.ClientType,
                    DeviceName = s.DeviceName,
                    Os = isMobile && s.Platform is { } platform ? platform.ToString() : client.OS.Family,
                    Device = isMobile ? SessionDevice.Mobile : SessionDeviceResolver.Resolve(client),
                    Browser = isMobile ? null : client.UA.Family,
                    ActiveSince = s.ActiveSince,
                    IsCurrentSession = s.SessionId == currentSessionId
                };
            })
            .ToList();
    }
}
