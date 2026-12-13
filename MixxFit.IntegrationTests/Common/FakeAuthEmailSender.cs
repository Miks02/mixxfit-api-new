using System.Collections.Concurrent;
using MixxFit.Api.Common.Interfaces;

namespace MixxFit.IntegrationTests.Common;

public enum SentEmailKind
{
    PasswordReset,
    PasswordChanged
}

public sealed record SentEmail(SentEmailKind Kind, string To, string? UserId = null, string? Token = null);

/// <summary>Records emails instead of sending them, so tests can read the reset token from the "inbox".</summary>
public sealed class FakeAuthEmailSender : IAuthEmailSender
{
    private readonly ConcurrentQueue<SentEmail> _sent = new();

    public IReadOnlyList<SentEmail> Sent => _sent.ToArray();

    /// <summary>When set, every send throws, to simulate an outage of the email provider.</summary>
    public bool Fail { get; set; }

    public Task SendPasswordResetEmailAsync(string email, string userId, string token, CancellationToken ct = default)
        => Record(new SentEmail(SentEmailKind.PasswordReset, email, userId, token));

    public Task SendPasswordChangedEmailAsync(string email, CancellationToken ct = default)
        => Record(new SentEmail(SentEmailKind.PasswordChanged, email));

    public void Reset()
    {
        _sent.Clear();
        Fail = false;
    }

    private Task Record(SentEmail email)
    {
        if (Fail)
            throw new HttpRequestException("Simulated email provider outage.");

        _sent.Enqueue(email);
        return Task.CompletedTask;
    }
}
