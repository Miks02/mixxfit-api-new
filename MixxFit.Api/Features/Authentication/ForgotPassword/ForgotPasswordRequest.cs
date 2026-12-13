namespace MixxFit.Api.Features.Authentication.ForgotPassword;

public record ForgotPasswordRequest
{
    public required string Email { get; init; }
}
