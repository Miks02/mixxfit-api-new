using MixxFit.Api.Domain.Entities.RefreshTokens;

namespace MixxFit.Api.Features.Authentication.LoginMobile;

public record LoginMobileRequest
{
    public required string Email { get; init; }
    public required string Password { get; init; }
    public required string DeviceName { get; init; }
    public required MobilePlatform Platform { get; init; }
}
