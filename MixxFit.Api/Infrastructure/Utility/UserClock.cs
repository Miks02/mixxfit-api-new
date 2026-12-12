using MixxFit.Api.Common.Interfaces;

namespace MixxFit.Api.Infrastructure.Utility;

public class UserClock(IHttpContextAccessor http, TimeProvider timeProvider) : IUserClock
{
    public TimeZoneInfo TimeZone => field ??= ResolveTimeZone();
    
    public DateTimeOffset LocalNow => TimeZoneInfo.ConvertTime(timeProvider.GetUtcNow(), TimeZone);
    
    public DateOnly Today => DateOnly.FromDateTime(LocalNow.DateTime);

    private TimeZoneInfo ResolveTimeZone()
    {
        var clientTimeZoneId = http.HttpContext?.Request.Headers["TimeZoneId"].ToString();

        if (!string.IsNullOrWhiteSpace(clientTimeZoneId) &&
            TimeZoneInfo.TryFindSystemTimeZoneById(clientTimeZoneId, out var clientTimeZone))
        {
            return clientTimeZone;
        }

        return TimeZoneInfo.Utc;
    }
}