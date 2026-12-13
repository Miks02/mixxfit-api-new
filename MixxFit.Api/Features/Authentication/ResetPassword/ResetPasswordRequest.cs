namespace MixxFit.Api.Features.Authentication.ResetPassword;

public record ResetPasswordRequest
{
    public required string UserId { get; init; }
    public required string Token { get; init; }
    public required string Password { get; init; }
    public required string ConfirmPassword { get; init; }
}
