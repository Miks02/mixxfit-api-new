using System.ComponentModel.DataAnnotations;
using MixxFit.Api.Domain.Entities.Users;

namespace MixxFit.Api.Infrastructure.Security;

/// <summary>Shared shape of the users created by the DatabaseSeeder, one derived class per role.</summary>
public abstract class SeedUserOptions
{
    [Required, EmailAddress]
    public string Email { get; init; } = null!;

    // Matches IdentityOptions.Password.RequiredLength in SecurityRegistration.
    [Required, MinLength(8)]
    public string Password { get; init; } = null!;

    [Required, MaxLength(UserConstants.MaxNameLength)]
    public string FirstName { get; init; } = null!;

    [Required, MaxLength(UserConstants.MaxNameLength)]
    public string LastName { get; init; } = null!;
}

public sealed class AdminSeedOptions : SeedUserOptions
{
    public const string SectionName = "Seed:Admin";
}

public sealed class CoachSeedOptions : SeedUserOptions
{
    public const string SectionName = "Seed:Coach";
}

public sealed class ClientSeedOptions : SeedUserOptions
{
    public const string SectionName = "Seed:Client";
}
