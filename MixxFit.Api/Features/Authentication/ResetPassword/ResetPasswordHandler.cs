using Microsoft.AspNetCore.Identity;
using MixxFit.Api.Common.Interfaces;
using MixxFit.Api.Common.Results;
using MixxFit.Api.Domain.Entities.Auth;
using MixxFit.Api.Domain.Entities.Users;

namespace MixxFit.Api.Features.Authentication.ResetPassword;

public class ResetPasswordHandler(
    UserManager<User> userManager,
    ITokenService tokenService,
    ICookieProvider cookieProvider,
    IAuthEmailSender authEmailSender,
    ILogger<ResetPasswordHandler> logger) : IHandler<ResetPasswordRequest, Updated>
{
    public async Task<Result<Updated>> HandleAsync(ResetPasswordRequest request, CancellationToken ct = default)
    {
        var user = await userManager.FindByIdAsync(request.UserId);

        if (user is null)
            return AuthError.InvalidPasswordResetToken();

        var resetResult = await userManager.ResetPasswordAsync(user, request.Token, request.Password);

        if (!resetResult.Succeeded)
            return resetResult.ToError(user.Email!);

        (await userManager.SetLockoutEndDateAsync(user, null)).EnsureSucceeded("Failed to clear the lockout");
        (await userManager.ResetAccessFailedCountAsync(user)).EnsureSucceeded("Failed to reset the failed login count");

        await tokenService.RevokeAllUserTokensAsync(user.Id, ct);
        cookieProvider.RemoveAuthCookies();

        try
        {
            await authEmailSender.SendPasswordChangedEmailAsync(user.Email!, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Sending the password changed email failed for user {UserId}", user.Id);
        }

        return new Updated();
    }
}
