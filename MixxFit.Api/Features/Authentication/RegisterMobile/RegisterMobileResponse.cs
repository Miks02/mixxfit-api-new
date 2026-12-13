using MixxFit.Api.Features.Authentication.Common;

namespace MixxFit.Api.Features.Authentication.RegisterMobile;

public record RegisterMobileResponse
{
    public string? FirstName { get; init; }
    public string? LastName { get; init; }
    public required string Email { get; init; }
    public IReadOnlyList<string> Roles { get; init; } = [];
    public IReadOnlyList<ActiveSessionItem> ActiveSessions { get; init; } = [];

    public required string AccessToken { get; init; }
    public required DateTimeOffset AccessTokenExpiresAt { get; init; }
    public required string RefreshToken { get; init; }
    public required DateTimeOffset RefreshTokenExpiresAt { get; init; }
}
