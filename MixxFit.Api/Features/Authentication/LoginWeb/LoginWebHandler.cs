using Microsoft.AspNetCore.Identity;
using MixxFit.Api.Common.Interfaces;
using MixxFit.Api.Common.Results;
using MixxFit.Api.Domain.Entities.Auth;
using MixxFit.Api.Domain.Entities.Users;
using MixxFit.Api.Features.Authentication.Common;
using MixxFit.Api.Infrastructure.Persistence;
using UAParser;

namespace MixxFit.Api.Features.Authentication.LoginWeb;

public class LoginWebHandler(
    UserManager<User> userManager,
    SignInManager<User> signInManager,
    ITokenService tokenService,
    ICookieProvider cookieProvider,
    AppDbContext context,
    TimeProvider timeProvider,
    Parser uaParser) : IHandler<LoginWebRequest, LoginWebResponse>
{
    public async Task<Result<LoginWebResponse>> HandleAsync(LoginWebRequest request, CancellationToken ct = default)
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

        user.UpdateLastLogin(utcNow);
        
        var session = await tokenService.CreateWebSessionAsync(user, roles, ct);
        
        cookieProvider.SetAuthCookies(
            session.AccessToken,
            session.AccessTokenExpiresAt,
            session.RefreshToken,
            session.RefreshTokenExpiresAt);

        var activeSessions = await context.GetActiveSessionsAsync(uaParser, user.Id, session.SessionId, utcNow, ct);

        return new LoginWebResponse
        {
            FirstName = user.FirstName,
            LastName = user.LastName,
            Email = user.Email!,
            Roles = roles,
            ActiveSessions = activeSessions
        };
    }
}
