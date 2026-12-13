

namespace MixxFit.Api.Features.Authentication.LoginWeb;

public record LoginWebRequest
{
    public required string Email { get; init; } 
    public required string Password { get; init; }
}