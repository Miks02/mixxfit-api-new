using Microsoft.AspNetCore.Identity;
using MixxFit.Api.Common.Interfaces;
using MixxFit.Api.Common.Results;
using MixxFit.Api.Domain.Entities.Users;

namespace MixxFit.Api.Features.Authentication.ForgotPassword;

public class ForgotPasswordHandler(
    UserManager<User> userManager,
    IAuthEmailSender authEmailSender,
    ILogger<ForgotPasswordHandler> logger) : IHandler<ForgotPasswordRequest, Updated>
{
    public async Task<Result<Updated>> HandleAsync(ForgotPasswordRequest request, CancellationToken ct = default)
    {
        var user = await userManager.FindByEmailAsync(request.Email.Trim());

        if (user is null)
            return new Updated();

        var token = await userManager.GeneratePasswordResetTokenAsync(user);

        try
        {
            await authEmailSender.SendPasswordResetEmailAsync(user.Email!, user.Id, token, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Sending the password reset email failed for user {UserId}", user.Id);
        }

        return new Updated();
    }
}
