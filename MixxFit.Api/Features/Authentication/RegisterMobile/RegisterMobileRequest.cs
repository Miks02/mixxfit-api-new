using MixxFit.Api.Domain.Entities.RefreshTokens;

namespace MixxFit.Api.Features.Authentication.RegisterMobile;

public record RegisterMobileRequest
{
    public required string FirstName { get; init; }
    public required string LastName { get; init; }
    public required string Email { get; init; }
    public required string Password { get; init; }
    public required string ConfirmPassword { get; init; }
    public required string DeviceName { get; init; }
    public required MobilePlatform Platform { get; init; }
}
