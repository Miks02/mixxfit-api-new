using MixxFit.Api.Domain.Entities.RefreshTokens;

namespace MixxFit.Api.Features.Authentication.Common;

public record ActiveSessionItem
{
    public Guid SessionId { get; init; }
    public ClientType ClientType { get; init; }
    public string? DeviceName { get; init; }
    public string Os { get; init; } = null!;
    public SessionDevice Device { get; init; }
    public string? Browser { get; init; }
    public DateTime ActiveSince { get; init; }
    public bool IsCurrentSession { get; init; }
}
