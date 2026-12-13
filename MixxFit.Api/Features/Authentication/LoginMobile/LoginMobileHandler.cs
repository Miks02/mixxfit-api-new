using Microsoft.AspNetCore.Identity;
using MixxFit.Api.Common.Interfaces;
using MixxFit.Api.Common.Results;
using MixxFit.Api.Domain.Entities.Auth;
using MixxFit.Api.Domain.Entities.Users;
using MixxFit.Api.Features.Authentication.Common;
using MixxFit.Api.Infrastructure.Persistence;
using UAParser;

namespace MixxFit.Api.Features.Authentication.LoginMobile;

public class LoginMobileHandler(
    UserManager<User> userManager,
    SignInManager<User> signInManager,
    ITokenService tokenService,
    AppDbContext context,
    TimeProvider timeProvider,
    Parser uaParser) : IHandler<LoginMobileRequest, LoginMobileResponse>
{
    public async Task<Result<LoginMobileResponse>> HandleAsync(LoginMobileRequest request, CancellationToken ct = default)
    {
        var user = await userManager.FindByEmailAsync(request.Email);

        if (user is null)
            return AuthError.LoginFailed();

        var passwordCheck = await signInManager.CheckPasswordSignInAsync(user, request.Password, lockoutOnFailure: true);

        if (passwordCheck.IsLockedOut)
            return AuthError.AccountLocked();

        if (!passwordCheck.Succeeded)
            return AuthError.LoginFailed();

        var roles = (await userManager.GetRolesAsync(user)).ToList();
        var utcNow = timeProvider.GetUtcNow().UtcDateTime;

        // Saved together with the new refresh token in the token service's SaveChanges.
        user.UpdateLastLogin(utcNow);

        var session = await tokenService.CreateMobileSessionAsync(
            user,
            roles,
            request.DeviceName,
            request.Platform,
            ct);

        var activeSessions = await context.GetActiveSessionsAsync(uaParser, user.Id, session.SessionId, utcNow, ct);

        return new LoginMobileResponse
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
