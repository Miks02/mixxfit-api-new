using MixxFit.Api.Features.Authentication.Common;

namespace MixxFit.Api.Features.Authentication.RegisterWeb;

public record RegisterWebResponse
{
    public string? FirstName { get; init; }
    public string? LastName { get; init; }
    public required string Email { get; init; }
    public IReadOnlyList<string> Roles { get; init; } = [];
    public IReadOnlyList<ActiveSessionItem> ActiveSessions { get; init; } = [];
}
