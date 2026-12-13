namespace MixxFit.Api.Features.Authentication.LogoutBySessionId;

public record LogoutBySessionIdRequest
{
    public required Guid SessionId { get; init; }
}
