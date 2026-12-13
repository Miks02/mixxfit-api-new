using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using MixxFit.Api.Common.Interfaces;
using MixxFit.Api.Common.Results;
using MixxFit.Api.Domain.Entities.Auth;
using MixxFit.Api.Domain.Entities.Users;
using MixxFit.Api.Features.Authentication.Common;
using MixxFit.Api.Infrastructure.Persistence;
using Npgsql;
using UAParser;

namespace MixxFit.Api.Features.Authentication.RegisterMobile;

public class RegisterMobileHandler(
    UserManager<User> userManager,
    ITokenService tokenService,
    AppDbContext context,
    TimeProvider timeProvider,
    Parser uaParser) : IHandler<RegisterMobileRequest, RegisterMobileResponse>
{
    public async Task<Result<RegisterMobileResponse>> HandleAsync(RegisterMobileRequest request, CancellationToken ct = default)
    {
        var email = request.Email.Trim();

        if (await userManager.FindByEmailAsync(email) is not null)
            return AuthError.EmailAlreadyInUse(email);

        var created = User.CreateClient(request.FirstName, request.LastName, email);

        if (created is Error domainError)
            return domainError;

        var user = (User)created.Value!;

        var roles = new List<string> { UserRoles.Client };
        var utcNow = timeProvider.GetUtcNow().UtcDateTime;

        AuthTokens session;

        await using (var transaction = await context.Database.BeginTransactionAsync(ct))
        {
            try
            {
                var createResult = await userManager.CreateAsync(user, request.Password);

                if (!createResult.Succeeded)
                    return createResult.ToError(email);

                (await userManager.AddToRoleAsync(user, UserRoles.Client)).EnsureSucceeded("Failed to assign the Client role");

                user.UpdateLastLogin(utcNow);
                session = await tokenService.CreateMobileSessionAsync(user, roles, request.DeviceName, request.Platform, ct);

                await transaction.CommitAsync(ct);
            }
            catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
            {
                return AuthError.EmailAlreadyInUse(email);
            }
        }

        var activeSessions = await context.GetActiveSessionsAsync(uaParser, user.Id, session.SessionId, utcNow, ct);

        return new RegisterMobileResponse
        {
            FirstName = user.FirstName,
            LastName = user.LastName,
            Email = user.Email!,
            Roles = roles,
            ActiveSessions = activeSessions,
            AccessToken = session.AccessToken,
            AccessTokenExpiresAt = session.AccessTokenExpiresAt,
            RefreshToken = session.RefreshToken,
            RefreshTokenExpiresAt = session.RefreshTokenExpiresAt
        };
    }
}
