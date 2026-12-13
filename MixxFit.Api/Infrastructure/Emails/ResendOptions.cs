using System.ComponentModel.DataAnnotations;

namespace MixxFit.Api.Infrastructure.Emails;

public sealed class ResendOptions
{
    public const string SectionName = "Resend";

    [Required]
    public string ApiToken { get; init; } = null!;

    /// <summary>Sender address; its domain must be verified in Resend.</summary>
    [Required, EmailAddress]
    public string EmailSender { get; init; } = null!;
}
