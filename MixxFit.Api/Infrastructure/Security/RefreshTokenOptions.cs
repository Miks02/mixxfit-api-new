using System.ComponentModel.DataAnnotations;
using MixxFit.Api.Domain.Entities.RefreshTokens;

namespace MixxFit.Api.Infrastructure.Security;

public sealed class RefreshTokenOptions
{
    public const string SectionName = "RefreshConfig";

    [Range(1, 365)]
    public int ExpirationInDays { get; init; }

    [Range(1, 365)]
    public int MobileExpirationInDays { get; init; }

    /// <summary>How long expired tokens are kept before the cleanup job deletes them.</summary>
    [Range(1, 365)]
    public int RetentionThresholdInDays { get; init; }

    [Range(1, 30)]
    public int CleanupIntervalInDays { get; init; }
    
    /// <summary>How long after a rotation the old token is answered with TokenAlreadyRotated instead of being treated as reuse.</summary>
    [Range(5, 60)]
    public int ReuseGracePeriodInSeconds { get; init; }

    public TimeSpan GetLifetime(ClientType clientType) => clientType switch
    {
        ClientType.Web => TimeSpan.FromDays(ExpirationInDays),
        ClientType.Mobile => TimeSpan.FromDays(MobileExpirationInDays),
        _ => throw new ArgumentOutOfRangeException(nameof(clientType), clientType, "Unknown client type.")
    };
}
