namespace MixxFit.Api.Common.Interfaces;

public interface IUserClock
{
    TimeZoneInfo TimeZone { get; }
    DateOnly Today { get; }
    DateTimeOffset LocalNow { get; }
}