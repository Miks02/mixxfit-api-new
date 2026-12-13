namespace MixxFit.Api.Common.Interfaces;

public interface IAuthEmailSender
{
    Task SendPasswordResetEmailAsync(string email, string userId, string token, CancellationToken ct = default);
    Task SendPasswordChangedEmailAsync(string email, CancellationToken ct = default);
}
