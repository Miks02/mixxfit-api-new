using Microsoft.AspNetCore.Identity;
using MixxFit.Api.Domain.Entities.Auth;

namespace MixxFit.Api.Common.Results;

public static class IdentityResultExtensions
{
    /// <summary>
    /// Maps a failed <see cref="IdentityResult"/> to the matching <see cref="AuthError"/>.
    /// Throws for a succeeded result and for Identity errors the client cannot cause, since those mean our own data or rules are wrong.
    /// </summary>
    public static Error ToError(this IdentityResult result, string email)
    {
        if (result.Succeeded)
            throw new InvalidOperationException("A succeeded IdentityResult has no error to map.");

        var codes = result.Errors.Select(e => e.Code).ToHashSet();

        // Identity uses the IdentityErrorDescriber method names as error codes.
        // This needs to be readjusted if 'UserName' becomes a separate field in the future
        if (codes.Contains(nameof(IdentityErrorDescriber.DuplicateEmail))
            || codes.Contains(nameof(IdentityErrorDescriber.DuplicateUserName)))
            return AuthError.EmailAlreadyInUse(email);

        if (codes.Contains(nameof(IdentityErrorDescriber.InvalidToken)))
            return AuthError.InvalidPasswordResetToken();

        if (codes.Contains(nameof(IdentityErrorDescriber.PasswordTooShort)))
            return AuthError.PasswordTooShort();

        if (codes.Contains(nameof(IdentityErrorDescriber.PasswordRequiresDigit)))
            return AuthError.PasswordRequiresDigit();

        if (codes.Contains(nameof(IdentityErrorDescriber.PasswordRequiresUpper)))
            return AuthError.PasswordRequiresUpper();

        if (codes.Contains(nameof(IdentityErrorDescriber.PasswordRequiresNonAlphanumeric)))
            return AuthError.PasswordRequiresNonAlphanumeric();

        throw new InvalidOperationException($"Unexpected Identity errors: {string.Join(", ", codes)}");
    }

    /// <summary>
    /// Throws when an Identity operation that cannot fail because of client input (role assignment, seeding) failed anyway.
    /// </summary>
    public static void EnsureSucceeded(this IdentityResult result, string message)
    {
        if (result.Succeeded)
            return;

        var errors = string.Join(", ", result.Errors.Select(e => $"{e.Code}: {e.Description}"));
        throw new InvalidOperationException($"{message}. Errors: {errors}");
    }
}
