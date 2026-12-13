namespace MixxFit.Api.Features.Authentication.RotateTokensMobile;

public record RotateTokensMobileRequest
{
    public required string RefreshToken { get; init; }
}
