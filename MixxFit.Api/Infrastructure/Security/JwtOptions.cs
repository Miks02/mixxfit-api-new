using System.ComponentModel.DataAnnotations;

namespace MixxFit.Api.Infrastructure.Security;

public sealed class JwtOptions
{
    public const string SectionName = "JwtConfig";

    /// <summary>HMAC-SHA256 signing key. At least 32 characters (256 bits), as HS256 requires.</summary>
    [Required, MinLength(32)]
    public string Token { get; init; } = null!;

    [Required]
    public string Issuer { get; init; } = null!;

    [Required]
    public string Audience { get; init; } = null!;

    [Range(1, 1440)]
    public int ExpirationInMinutes { get; init; }

    public TimeSpan AccessTokenLifetime => TimeSpan.FromMinutes(ExpirationInMinutes);
}
