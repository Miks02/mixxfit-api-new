using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using MixxFit.Api.Infrastructure.Persistence;
using MixxFit.Api.Infrastructure.Security;

namespace MixxFit.Api.Infrastructure.BackgroundServices;

public class CleanExpiredTokensJob(
    ILogger<CleanExpiredTokensJob> logger,
    IServiceScopeFactory serviceScopeFactory,
    IOptions<RefreshTokenOptions> refreshOptions,
    TimeProvider timeProvider) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromDays(refreshOptions.Value.CleanupIntervalInDays), timeProvider);

        do
        {
            try
            {
                await CleanAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                logger.LogInformation("A job for clearing expired refresh tokens was cancelled during application shutdown");
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "An error occurred while cleaning expired refresh tokens");
            }
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    /// <summary>
    /// Deletes every token of sessions that ended (all tokens revoked or expired) longer than the retention threshold ago.
    /// Tokens of a live session are never deleted, however old: rotated ones are the evidence for reuse detection
    /// and the oldest one is the session start.
    /// </summary>
    public async Task<int> CleanAsync(CancellationToken ct = default)
    {
        await using var scope = serviceScopeFactory.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var cutoff = timeProvider.GetUtcNow().UtcDateTime - TimeSpan.FromDays(refreshOptions.Value.RetentionThresholdInDays);

        var endedSessions = context.RefreshTokens
            .GroupBy(rt => rt.SessionId)
            .Where(session => session.Max(rt => rt.RevokedAt ?? rt.ExpiresAt) < cutoff)
            .Select(session => session.Key);

        var deleted = await context.RefreshTokens
            .Where(rt => endedSessions.Contains(rt.SessionId))
            .ExecuteDeleteAsync(ct);

        if (deleted > 0)
            logger.LogInformation("{AffectedRows} refresh tokens of ended sessions were deleted", deleted);

        return deleted;
    }
}
