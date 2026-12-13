using System.ComponentModel.DataAnnotations;

namespace MixxFit.Api.Infrastructure.Emails;

public sealed class WebClientOptions
{
    public const string SectionName = "Web";

    /// <summary>Base URL of the web app; links in emails point to its pages (e.g. /reset-password).</summary>
    [Required, Url]
    public string ClientUrl { get; init; } = null!;
}
